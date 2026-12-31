using CodeGenNew.Core;
using CodeGenNew.Core.Globals;
using CodeGenNew.Core.Manufacturer;
using CodeGenNew.SchemaIntrospection;
using CodeGenNew.TemplateEngine;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Party;
using CodeGenNew.Core.Payment;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Stock;

namespace CodeGenNew.Generation;

public sealed class GenerateOptions
{
    public required ProjectSettings Project { get; init; }
    /// <summary> The stacks to generate (Api, WinUI3, React, Angular, Blazor, Uno, Rust, Python). </summary>
    public required IReadOnlyList<string> Stacks { get; init; }
    /// <summary> The folder every stack folder sits under (the stack folders come from the project's OutputApi, OutputWinUI3 ... settings). </summary>
    public required string OutputDirectory { get; init; }
    public required string DatabaseName { get; init; }
    public required string Schema { get; init; }
    public bool DryRun { get; init; }
    /// <summary> Also write the essentials groups of the stacks (the files no table drives): only the missing files, unless <see cref="ReplaceEssentials"/>. </summary>
    public bool Essentials { get; init; }
    /// <summary> The essentials groups to write; null = every group that is ticked by default. </summary>
    public IReadOnlyList<string>? EssentialsGroups { get; init; }
    /// <summary> Groups written besides the ones ticked by default, when <see cref="EssentialsGroups"/> is null (Generate All's Docker check box adds <c>Docker</c>). </summary>
    public IReadOnlyList<string> AlsoEssentialsGroups { get; init; } = [];
    public bool ReplaceEssentials { get; init; }
    /// <summary> Carry the line diff of every file that exists with other content (a dry run then shows what regenerating would change). </summary>
    public bool WithDiff { get; init; }
    /// <summary> Run only these templates (by name, <c>SP_Search</c> or <c>CS_Entity_v1.tt</c>); null = the whole plan. </summary>
    public IReadOnlyList<string>? OnlyTemplates { get; init; }
    /// <summary> Run only for these tables (by generated or database name): a quick regenerate after one table changed. The templates that cover the whole database (the context, the
    /// registration, the screens list) and the essentials are left out, and no file is reported stale. </summary>
    public IReadOnlyList<string>? Tables { get; init; }
    /// <summary> With <see cref="Tables"/>: keep the templates that cover the whole database too (they write what a shape of a table adds, such as a tree's routes), so a table's setting is written without
    /// running every other table's templates. </summary>
    public bool WithDatabaseTemplates { get; init; }
    /// <summary> Delete the stale files (files an earlier run wrote that the plan no longer produces) that nobody has edited since. Edited ones are only reported. </summary>
    public bool DeleteStale { get; init; }
    /// <summary> Overwrite a file even when it differs from what the last run wrote (a hand edit) or no earlier run recorded it. Off: such a file is kept and reported. </summary>
    public bool Force { get; init; }
    /// <summary> Write the new text of a kept file beside it as <c>.generated</c>. Ignored with <see cref="Force"/>. </summary>
    public bool WriteBeside { get; init; }
    /// <summary> Also list the tables no template of the stacks fits and the child tables a master-detail screen links to without a screen of their own (<see cref="GenerateReport.TableNotes"/>). </summary>
    public bool ReportTableShapes { get; init; }
}

/// <summary> One run of one template over one table (or the whole database): its files and how each went. </summary>
public sealed record StepOutcome(string Template, string? Table, IReadOnlyList<FileOutcome> Files);

public sealed class GenerateReport
{
    public List<StepOutcome> Steps { get; } = [];
    /// <summary> A template that declined a table with its reason (a name/active table has no CRUD API ...): reported, not a failure. </summary>
    public List<string> Refusals { get; } = [];
    /// <summary> A template that failed to compile or run. </summary>
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];
    /// <summary> Tables that got fewer files than their neighbours, each with its reason (only when <see cref="GenerateOptions.ReportTableShapes"/> is set). Not a failure. </summary>
    public List<string> TableNotes { get; } = [];
    public EssentialsRun? Essentials { get; set; }
    /// <summary> Files an earlier whole-project run wrote that this run does not produce (a table or template that is gone). Empty after a partial run (--only, --table). </summary>
    public List<StaleFile> Stale { get; } = [];
    /// <summary> True when the run wrote <c>.codegen-manifest.json</c> (not on a dry run); false means the next run has no list to compare with. </summary>
    public bool ManifestWritten { get; set; }

    public IEnumerable<FileOutcome> AllFiles => Steps.SelectMany(s => s.Files).Concat(Essentials?.Outcomes ?? []);
    public int Count(FileOutcomeKind kind) => AllFiles.Count(f => f.Kind == kind);
    public bool Success => Errors.Count == 0 && (Essentials?.Success ?? true);
}

/// <summary> Generates every file of a project in one process: the schema is read once, the templates and tables come from <see cref="ProjectPlan"/>, and files whose text did not change are
/// left alone. This is what each sample's Regenerate.sh did with one command-line run per file. </summary>
public static class ProjectGenerator
{
    public static async Task<GenerateReport> RunAsync(ISchemaProvider provider, string templatesDirectory, GenerateOptions options, Action<string>? progress = null,
        CancellationToken cancellationToken = default, TemplateCache? templateCache = null)
    {
        var report = new GenerateReport();
        var project = options.Project;
        // a project file with no Stacks setting still has stacks: the ones this run was asked for. The derived namespaces depend on them (an API-only run is all <Name>.Api.*).
        if (project.Stacks is not { Length: > 0 } && options.Stacks.Any())
            project = project.WithOverrides([new("Stacks", string.Join(",", options.Stacks))]);
        using var ownCache = templateCache is null ? new TemplateCache() : null;
        var cache = templateCache ?? ownCache!;

        progress?.Invoke("Reading the schema...");
        var database = await provider.BuildAsync(options.DatabaseName, options.Schema, cancellationToken);
        project = project.ForServer(database.ServerVersion);
        DropForeignKeysToUnreadTables(database, report);
        PolymorphicPlan.ApplyChoices(database, project);
        SnapshotPlan.Remember(database, project);
        PartyPlan.Remember(database, project);
        ManufacturerNumberPlan.Remember(database, project);
        Core.PostalCode.PostalCodePlan.Remember(database, project);
        Core.OrderQuantity.OrderQuantityPlan.Remember(database, project);
        Core.Cart.CartScreens.Remember(database, project);
        RatePlan.Remember(database, project);
        progress?.Invoke($"Read {database.Tables.Count} tables of [{options.Schema}].");
        var keptTables = LeaveOutTables(database, project, report);
        RequiredParentScreens.Remember(database, project);

        if (options.Stacks.Contains("Rust", StringComparer.OrdinalIgnoreCase) && database.Dialect == SqlDialect.SqlServer)
        {
            report.Errors.Add("The Rust stack is not written for SQL Server: sqlx, the database layer it uses, supports PostgreSQL, MySQL and SQLite. Leave Rust out of the project's Stacks or read one of those databases.");
            return report;
        }

        var authProblems = AuthProviderPlan.Problems(project);
        if (authProblems.Count > 0)
        {
            report.Errors.AddRange(authProblems);
            return report;
        }

        // an enum table has no entity class, so its columns cannot clash with anything
        var withEntity = database.Tables.Where(t => project.NoRepository(t.TableName, t.LookupShape) != true).ToList();
        foreach (var table in withEntity)
            foreach (var column in table.Columns.Where(c => c.Name == table.TableName))
                report.Warnings.Add($"column {table.DbTableName}.{column.DbName} has the name of its table, which C# does not allow for a member of the class; list {table.DbTableName}.{column.DbName} in IgnoredColumns to leave it out.");
        foreach (var table in database.Tables)
            if (ContentPlan.For(table, project) is { } content && !table.Indexes.Any(i => i.IsUnique && i.Columns.Count == 1 && i.Columns[0].EqualsIgnoreCase(content.Slug.DbName)))
                report.Warnings.Add($"{table.DbTableName}.{content.Slug.DbName} is a content table's slug without a unique index: two requests at once can still store the same slug. Add a unique index on it; the server then refuses the second one.");
        foreach (string missing in PartyPlan.MissingIndexes(database, project).Concat(RatePlan.MissingIndexes(database, project)).Concat(PriceListPlan.MissingIndexes(database, project)).Concat(PaymentPlan.MissingIndexes(database, project)).Concat(LedgerPlan.MissingIndexes(database, project)).Concat(StockPlan.MissingIndexes(database, project)).Concat(ManufacturerNumberPlan.MissingIndexes(database, project)))
            report.Warnings.Add(missing);
        if (AuthProviderPlan.MissingFrontEndSignIn(project, options.Stacks) is { } noSignIn)
            report.Warnings.Add(noSignIn);
        bool desktop = options.Stacks.Any(s => s.EqualsIgnoreCase("WinUI3") || s.EqualsIgnoreCase("Uno"));
        if (desktop && project.Naming != NamingStyle.Pascal)
        {
            var lowerCase = withEntity.SelectMany(t => t.Columns.Where(c => char.IsLower(c.Name[0])).Select(c => $"{t.DbTableName}.{c.DbName}")).ToList();
            if (lowerCase.Count > 0)
                report.Warnings.Add($"column {string.Join(", ", lowerCase.Take(3))}{(lowerCase.Count > 3 ? " and others" : "")} starts with a lower-case letter, which the WinUI3 and Uno view models cannot use as a property name; set NamingStyle=Pascal in the project (the SQL keeps the real names).");
        }
        foreach (var table in database.Tables)
            foreach (var column in table.UnsupportedColumns)
                report.Warnings.Add($"column {table.DbTableName}.{column.DbName} has the type '{column.SqlTypeDeclaration}', which CodeGenNew does not map; list it in IgnoredColumns to leave it out.");

        var templates = TemplateCatalog.Discover(templatesDirectory);
        foreach (var template in templates.Where(t => !t.IsSuperseded && t.Config.UnknownKeys.Count > 0))
            report.Warnings.Add($"{template.FileStem}.tt.config has a key CodeGenNew does not know ({string.Join(", ", template.Config.UnknownKeys)}); the restriction it was meant to state is not applied.");
        var steps = ProjectPlan.Build(templates, database, project, options.Stacks);
        bool partial = options.OnlyTemplates is { Count: > 0 } || options.Tables is { Count: > 0 };
        if (options.ReportTableShapes && !partial)
            report.TableNotes.AddRange(TableShapeNotes.Of(steps, database, project, options.Stacks));
        if (options.Tables is { Count: > 0 } wantedTables)
        {
            var knownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in database.Tables)
            {
                knownNames.Add(t.TableName);
                knownNames.Add(t.DbTableName);
            }
            foreach (string name in wantedTables.Where(n => !knownNames.Contains(n)))
                report.Warnings.Add($"--table {name}: no such table in [{options.Schema}].");
            var wantedSet = wantedTables.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var wantedGenerated = database.Tables.Where(t => wantedSet.Contains(t.TableName) || wantedSet.Contains(t.DbTableName)).Select(t => t.TableName).ToHashSet(StringComparer.Ordinal);
            bool Wanted(string table) => wantedGenerated.Contains(table);
            steps = steps.Where(s => options.WithDatabaseTemplates || !s.IsDatabaseLevel).Select(s => s.IsDatabaseLevel ? s : s with { TableNames = s.TableNames.Where(Wanted).ToList() })
                .Where(s => s.IsDatabaseLevel || s.TableNames.Count > 0).ToList();
        }
        if (options.OnlyTemplates is { Count: > 0 } only)
        {
            var wanted = only.Select(n => TemplateCatalog.ParseName(n.EndsWithIgnoreCase(".tt") ? n[..^3] : n).BaseName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            steps = steps.Where(s => wanted.Contains(s.Template.Name)).ToList();
        }

        cache.Prepare(steps.Select(s => s.Template.FilePath).Distinct());

        // a table's model is built per depth a template asks for (its rows, its parents' display columns); most templates share the one in the database model
        var tablesByName = new Dictionary<string, TableModel>(StringComparer.Ordinal);
        foreach (var t in database.Tables)
            tablesByName.TryAdd(t.TableName, t);
        var models = new Dictionary<(string Table, bool Rows, bool Display), TableModel>();
        async Task<TableModel> ModelOf(string tableName, bool rows, bool display)
        {
            var key = (tableName, rows, display);
            if (models.TryGetValue(key, out var cached))
                return cached;
            var model = !rows && !display
                ? tablesByName[tableName]
                : await provider.BuildTableModelAsync(options.Schema, tablesByName[tableName].DbTableName, rows, display, cancellationToken);
            if (rows || display)
                PolymorphicPlan.ApplyChoices(model, database, project);
            if (keptTables is not null)
                model.ChildForeignKeys.RemoveAll(c => !keptTables.Contains(c.ReferencingTable) && !keptTables.Contains(c.ReferencingDbTable));
            return models[key] = model;
        }

        var recorded = GenerationManifest.Load(options.OutputDirectory).Entries
            .GroupBy(e => e.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last().Sha256, StringComparer.OrdinalIgnoreCase);
        string? RecordedHash(string fullPath) => recorded.GetValueOrDefault(GenerationManifest.Relative(options.OutputDirectory, fullPath));

        foreach (var step in steps)
        {
            var template = step.Template;
            var config = template.Config;
            if (config.DatabaseOnly)
            {
                progress?.Invoke(template.Name);
                var result = await cache.RunAsync(template.FilePath, database, project, cancellationToken);
                if (!result.Success) { report.Errors.Add($"{template.Name}: {string.Join(" | ", result.Errors)}"); continue; }
                var files = OutputWriter.FilesOf(template, project.ContextName ?? database.DatabaseName + "Context", result.GeneratedText!);
                report.Steps.Add(new StepOutcome(template.Name, null, await WriteForStacksAsync(options, step, files, RecordedHash, cancellationToken)));
                continue;
            }

            foreach (string tableName in step.TableNames)
            {
                var model = await ModelOf(tableName, config.NeedsRowData, config.NeedsReferencedDisplayColumns);
                if (config.Refuse(model) is { } refusal)
                {
                    report.Refusals.Add($"{template.Name} for {tableName}: {refusal}");
                    continue;
                }
                progress?.Invoke($"{template.Name} {tableName}");
                var result = await cache.RunAsync(template.FilePath, model, project, cancellationToken);
                if (!result.Success) { report.Errors.Add($"{template.Name} for {tableName}: {string.Join(" | ", result.Errors)}"); continue; }
                var files = OutputWriter.FilesOf(template, tableName, result.GeneratedText!);
                report.Steps.Add(new StepOutcome(template.Name, tableName, await WriteForStacksAsync(options, step, files, RecordedHash, cancellationToken)));
            }
        }

        await UpdateManifestAsync(report, options, partial);
        if (GlobalVariablePlan.IsEnabled(project))
        {
            // the file sits beside whatever reads it: the WinUI3 app, or the API
            foreach (string stack in new[] { "winui3", "api" }.Where(t => options.Stacks.Contains(t, StringComparer.OrdinalIgnoreCase)))
                await WriteGlobalVariablesFileAsync(options, project, stack, report, cancellationToken);
        }

        if (options.Essentials && options.Tables is not { Count: > 0 })
        {
            var groups = options.Stacks.SelectMany(s => EssentialsCatalog.Groups(templatesDirectory, s)).ToList();
            if (options.EssentialsGroups is { Count: > 0 } named)
                groups = groups.Where(g => named.Contains(g.Name, StringComparer.OrdinalIgnoreCase)).ToList();
            else
                groups = groups.Where(g => EssentialsCatalog.IsOnFor(g, project) || options.AlsoEssentialsGroups.Contains(g.Name, StringComparer.OrdinalIgnoreCase)).ToList();
            progress?.Invoke("Essentials...");
            report.Essentials = await EssentialsCatalog.GenerateAsync(groups, project, options.OutputDirectory, options.ReplaceEssentials, options.DryRun, options.WithDiff, cancellationToken, cache);
        }
        if (options.DeleteStale && !options.DryRun && !project.ApiAuth && options.Stacks.Contains("Api", StringComparer.OrdinalIgnoreCase))
            DeleteSignInFiles(options, project, report);
        return report;
    }

    // globals.config holds what a person typed, so it is neither in the manifest nor written over: only the variables it lacks are added
    private static async Task WriteGlobalVariablesFileAsync(GenerateOptions options, ProjectSettings project, string stack, GenerateReport report, CancellationToken cancellationToken)
    {
        string full = Path.GetFullPath(Path.Combine(options.OutputDirectory, project.OutputFolderOf(stack), GlobalVariablePlan.FileName));
        string? existing = File.Exists(full) ? await File.ReadAllTextAsync(full, cancellationToken) : null;
        string content = GlobalVariablePlan.ConfigText(project, existing);
        var kind = content == existing ? FileOutcomeKind.Unchanged : options.DryRun ? FileOutcomeKind.WouldWrite : existing is null ? FileOutcomeKind.Created : FileOutcomeKind.Updated;
        if (kind is FileOutcomeKind.Created or FileOutcomeKind.Updated)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, content, cancellationToken);
        }
        report.Steps.Add(new StepOutcome(GlobalVariable.Setting, null, [new FileOutcome(full, kind, "WinUI3", null, content)]));
    }

    private static readonly (string File, string Marker)[] SignInFiles = [("Auth.cs", "JwtBearer"), ("OwnerScope.cs", "OwnedTables")];

    /// <summary> Auth.cs and OwnerScope.cs are essentials, which the manifest does not track: a project that turned sign-in off would keep them, and they no longer compile without the packages and settings of sign-in. </summary>
    private static void DeleteSignInFiles(GenerateOptions options, ProjectSettings project, GenerateReport report)
    {
        string apis = Path.Combine(options.OutputDirectory, project.OutputFolderOf("Api"), "Apis");
        foreach (var (name, marker) in SignInFiles)
        {
            string full = Path.Combine(apis, name);
            if (!File.Exists(full) || !File.ReadAllText(full).Contains(marker))
                continue;
            File.Delete(full);
            report.Stale.Add(new StaleFile(GenerationManifest.Relative(options.OutputDirectory, full), "Api", true, false, true));
        }
    }

    /// <summary> A foreign key to a table the run did not read (another schema) leaves nothing to point at: the entity would name a type no file declares. The key is dropped from the model and reported. </summary>
    internal static void DropForeignKeysToUnreadTables(DatabaseModel database, GenerateReport report)
    {
        var read = database.Tables.SelectMany(t => new[] { (t.SchemaName, t.TableName), (t.SchemaName, t.DbTableName) }).ToHashSet(new SchemaTableComparer());
        foreach (var table in database.Tables)
        {
            foreach (var fk in table.ForeignKeys.Where(f => !read.Contains((f.ReferencedSchema, f.ReferencedTable)) && !read.Contains((f.ReferencedSchema, f.ReferencedDbTable))).ToList())
            {
                report.Warnings.Add($"{table.DbTableName} has a foreign key to [{fk.ReferencedSchema}].[{fk.ReferencedDbTable}], which this run does not read; the key is left out.");
                table.ForeignKeys.Remove(fk);
            }
            table.ChildForeignKeys.RemoveAll(c => !read.Contains((c.ReferencingSchema, c.ReferencingTable)) && !read.Contains((c.ReferencingSchema, c.ReferencingDbTable)));
        }
    }

    private sealed class SchemaTableComparer : IEqualityComparer<(string Schema, string Table)>
    {
        public bool Equals((string Schema, string Table) x, (string Schema, string Table) y) => x.Schema.EqualsIgnoreCase(y.Schema) && x.Table.EqualsIgnoreCase(y.Table);
        public int GetHashCode((string Schema, string Table) value) => HashCode.Combine(value.Schema.ToLowerInvariant(), value.Table.ToLowerInvariant());
    }

    /// <summary> Applies the project's <c>OnlyTables</c>: every other table is taken out of the model before any template sees it. A kept table with a foreign key to a table that was left out is reported,
    /// since the screens and the SQL would point at a table the run does not write. </summary>
    internal static HashSet<string>? LeaveOutTables(DatabaseModel database, ProjectSettings project, GenerateReport report)
    {
        if (project.OnlyTables.Length == 0)
            return null;
        var wanted = project.OnlyTables.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string name in wanted.Where(n => !database.Tables.Any(t => t.TableName.EqualsIgnoreCase(n) || t.DbTableName.EqualsIgnoreCase(n))))
            report.Warnings.Add($"OnlyTables: no such table in [{database.SchemaName}]: {name}.");
        database.Tables.RemoveAll(t => !wanted.Contains(t.TableName) && !wanted.Contains(t.DbTableName));
        var kept = database.Tables.SelectMany(t => new[] { t.TableName, t.DbTableName }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var table in database.Tables)
            table.ChildForeignKeys.RemoveAll(c => !kept.Contains(c.ReferencingTable) && !kept.Contains(c.ReferencingDbTable));
        foreach (var table in database.Tables)
            foreach (var fk in table.ForeignKeys.Where(f => !kept.Contains(f.ReferencedTable)))
                report.Warnings.Add($"OnlyTables: {table.DbTableName} has a foreign key to {fk.ReferencedTable}, which is left out; add it to OnlyTables.");
        return kept;
    }

    /// <summary> Compares what this run produced with the manifest of the last one: files that are no longer produced are stale; then saves the new manifest (not on a dry run). </summary>
    private static Task UpdateManifestAsync(GenerateReport report, GenerateOptions options, bool partial)
    {
        string output = options.OutputDirectory;
        var produced = new Dictionary<string, ManifestEntry>(StringComparer.OrdinalIgnoreCase);
        var keptPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in report.Steps.SelectMany(s => s.Files).Where(f => f.Kind != FileOutcomeKind.Skipped && f.Content is not null))
        {
            string relative = GenerationManifest.Relative(output, file.FullPath);
            if (file.Kind is FileOutcomeKind.Edited or FileOutcomeKind.Unknown)
            {
                keptPaths.Add(relative);   // the file on disk is not what was generated: its old entry (if any) stays, so it keeps being reported
                continue;
            }
            produced[relative] = new ManifestEntry(relative, file.Stack ?? "", GenerationManifest.Hash(file.Content!));
        }

        var manifest = GenerationManifest.Load(output);
        var scope = options.Stacks.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (scope.Contains("Api") || scope.Contains("WinUI3"))
            scope.Add("Sql");
        if (scope.Contains("Api"))
            scope.Add("ApiTests");
        if (scope.Contains("Blazor"))
            scope.Add("BlazorTests");
        if (scope.Contains("WinUI3"))
            scope.Add("WinUI3Tests");
        if (scope.Contains("Uno"))
            scope.Add("UnoTests");

        var kept = new List<ManifestEntry>();
        foreach (var old in manifest.Entries)
        {
            if (produced.ContainsKey(old.Path))
                continue;
            if (keptPaths.Contains(old.Path))
            {
                kept.Add(old);
                continue;
            }
            if (partial || !scope.Contains(old.Stack))
            {
                kept.Add(old);
                continue;
            }
            string full = Path.GetFullPath(Path.Combine(output, old.Path));
            bool exists = File.Exists(full);
            bool edited = exists && GenerationManifest.Hash(File.ReadAllText(full)) != old.Sha256;
            bool deleted = false;
            if (!exists)
                continue;   // already gone: nothing to report or remember
            if (options.DeleteStale && !options.DryRun && !edited)
            {
                File.Delete(full);
                deleted = true;
            }
            report.Stale.Add(new StaleFile(old.Path, old.Stack, exists, edited, deleted));
            if (!deleted)
                kept.Add(old);   // still on disk: it stays on the list until someone deals with it
        }

        if (!options.DryRun)
        {
            manifest.Entries = [.. kept, .. produced.Values];
            manifest.Save(output);
            report.ManifestWritten = true;
        }
        return Task.CompletedTask;
    }

    /// <summary> Writes one template's files into the folder of each stack it belongs to (the SQL root once, however many stacks share it). </summary>
    private static async Task<IReadOnlyList<FileOutcome>> WriteForStacksAsync(GenerateOptions options, PlanStep step, List<(string RelativePath, string Content)> files, Func<string, string?> recordedHash,
        CancellationToken cancellationToken)
    {
        var policy = options.Force ? OverwritePolicy.Overwrite : options.WriteBeside ? OverwritePolicy.KeepEditedWriteBeside : OverwritePolicy.KeepEdited;
        var config = step.Template.Config;
        var outcomes = new List<FileOutcome>();
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string stack in step.Stacks)
        {
            string root = config.OutputRoot.EqualsIgnoreCase("Stack") ? stack : config.OutputRoot;
            string folder = Path.Combine(options.OutputDirectory, options.Project.OutputFolderOf(root), config.OutputFolderFor(stack));
            if (!written.Add(Path.GetFullPath(folder)))
                continue;
            outcomes.AddRange(await OutputWriter.WriteAsync(folder, files, dryRun: options.DryRun, withDiff: options.WithDiff, stack: root, cancellationToken: cancellationToken,
                policy: policy, recordedHash: recordedHash));
        }
        return outcomes;
    }
}
