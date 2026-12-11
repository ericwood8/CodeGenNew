using CodeGenNew.Core;

namespace CodeGenNew.Generation;

/// <summary> Whether a stack's folder already holds a project: the file a build needs (a .csproj, package.json, requirements.txt or Cargo.toml). Generate All ticks "Also the essentials" for a stack
/// that has none, since the files of the tables alone do not build. </summary>
public static class ProjectFolders
{
    /// <summary> The file pattern that says a stack's folder holds a project; null for a stack this check does not know. </summary>
    public static string? Marker(string stack) => stack.ToLowerInvariant() switch
    {
        "api" or "winui3" or "blazor" or "uno" => "*.csproj",
        "react" or "angular" => "package.json",
        "python" => "requirements.txt",
        "rust" => "Cargo.toml",
        _ => null,
    };

    /// <summary> The stacks whose folder under <paramref name="outputDirectory"/> is missing or holds no project yet. </summary>
    public static List<string> WithoutProject(string outputDirectory, ProjectSettings project, IEnumerable<string> stacks) => stacks
        .Where(stack => Marker(stack) is { } marker && !HasFile(Path.Combine(outputDirectory, project.OutputFolderOf(stack)), marker))
        .ToList();

    private static bool HasFile(string folder, string pattern) => Directory.Exists(folder) && Directory.EnumerateFiles(folder, pattern).Any();
}
