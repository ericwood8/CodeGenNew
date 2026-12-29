using CodeGenNew.Core;
using Mono.TextTemplating;

namespace CodeGenNew.TemplateEngine;

public class TemplateResult
{
    public bool Success { get; init; }
    public string? GeneratedText { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
}

/// <summary>
/// Runs a .tt template in-process via Mono.TextTemplating, passing a TableModel in as a T4 parameter
/// through the session dictionary (Docs/ARCHITECTURE.md). No intermediate file, no
/// caching/preprocessing -- loads and transforms the .tt file fresh from disk on every call, so editing
/// a template takes effect on the very next generation.
///
/// This needs a real .NET SDK on the machine: compiling the generated template class shells out to a
/// "dotnet"-hosted csc, located by walking a fixed number of parent directories up from the current
/// runtime's own directory. That's correct for a normal framework-dependent app (whose runtime directory
/// is the shared framework under Program Files\dotnet\shared\...) but breaks for a self-contained
/// deployment (whose "runtime directory" is just its own output folder), producing a nonsensical path and
/// failing with "The system cannot find the file specified." -- which is why
/// CodeGenNew.App is framework-dependent (SelfContained=false in its csproj) even though the Windows App
/// SDK's own native runtime is still bundled (WindowsAppSDKSelfContained=true). Fine for "a developer's
/// own box" (README) -- that box already has the .NET SDK installed, or this project wouldn't build.
/// </summary>
public static class TemplateRunner
{
    public static Task<TemplateResult> RunAsync(string templateFilePath, TableModel model, ProjectSettings? project = null, CancellationToken cancellationToken = default) =>
        RunCoreAsync(templateFilePath, "Model", model, project, cancellationToken);

    /// <summary> Runs a database-level template (TemplateConfig.DatabaseOnly): it receives every table as the <c>Database</c> parameter. </summary>
    public static Task<TemplateResult> RunAsync(string templateFilePath, DatabaseModel database, ProjectSettings? project = null, CancellationToken cancellationToken = default) =>
        RunCoreAsync(templateFilePath, "Database", database, project, cancellationToken);

    /// <summary> Runs a template that needs no database (TemplateConfig.NoDatabase): it receives only the <c>Project</c> settings. </summary>
    public static Task<TemplateResult> RunAsync(string templateFilePath, ProjectSettings project, CancellationToken cancellationToken = default) =>
        RunCoreAsync(templateFilePath, null, null, project, cancellationToken);

    /// <summary> What every template's output goes through, here and in TemplateCache. </summary>
    internal static string Finish(string text, string templatePath, ProjectSettings? project)
    {
        text = PythonUtcImports.Add(text);
        return XunitTestCode.AppliesTo(templatePath, project) ? XunitTestCode.Convert(text) : text;
    }

    private static async Task<TemplateResult> RunCoreAsync(string templateFilePath, string? parameterName, object? model, ProjectSettings? project, CancellationToken cancellationToken)
    {
        var generator = new TemplateGenerator();

        // Make CodeGenNew.Core (and therefore TableModel/ColumnModel/ForeignKeyModel) resolvable
        // when the T4 engine compiles the generated template class.
        generator.Refs.Add(typeof(TableModel).Assembly.Location);
        CoreNamespaces.AddTo(generator);

        var session = generator.GetOrCreateSession();
        if (parameterName is not null)
            session[parameterName] = model;
        // the project decides which column is the user table's password hash; every template then sees it as a credential
        if (model is TableModel markTable)
            UserTable.MarkCredentials(markTable, project ?? ProjectSettings.None);
        else if (model is DatabaseModel markDatabase)
            UserTable.MarkCredentials(markDatabase, project ?? ProjectSettings.None);
        session["Project"] = project ?? ProjectSettings.None;
        var (textPath, variant) = TemplateAlias.Resolve(templateFilePath);
        if (variant is not null)
            session["Variant"] = variant;

        string tempOutputFile = Path.GetTempFileName();
        try
        {
            bool success = await generator.ProcessTemplateAsync(textPath, tempOutputFile, cancellationToken);

            var errors = generator.Errors.Cast<System.CodeDom.Compiler.CompilerError>()
                .Select(e => e.ToString())
                .ToList();

            if (!success)
                return new TemplateResult { Success = false, Errors = errors };

            string generatedText = await File.ReadAllTextAsync(tempOutputFile, cancellationToken);
            return new TemplateResult { Success = true, GeneratedText = Finish(generatedText, templateFilePath, project), Errors = errors };
        }
        finally
        {
            if (File.Exists(tempOutputFile))
                File.Delete(tempOutputFile);
        }
    }
}
