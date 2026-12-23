using CodeGenNew.Core.Desktop;
using CodeGenNew.Core.Api;





namespace CodeGenNew.Core;

/// <summary> Everything a database-level template needs: every table of one schema, each read the same way a single-table template reads
/// its table. Passed to a template as the <c>Database</c> parameter (TemplateConfig.DatabaseOnly). </summary>
public class DatabaseModel
{
    public required string DatabaseName { get; init; }
    public required string SchemaName { get; init; }
    public SqlDialect Dialect { get; init; } = SqlDialect.SqlServer;
    public bool IsPostgreSql => Dialect == SqlDialect.PostgreSql;
    public required List<TableModel> Tables { get; init; }

    /// <summary> The server's own version text (<c>SELECT VERSION()</c>: <c>8.0.36</c>, <c>10.11.6-MariaDB-0ubuntu0.23.10.2</c>); null when the provider does not read it. </summary>
    public string? ServerVersion { get; init; }

    /// <summary> True when the server says it is MariaDB, which speaks the MySQL protocol under the same <see cref="SqlDialect.MySql"/>. </summary>
    public bool ServerIsMariaDb => ServerVersion?.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary> Whether the generated code treats the server as MariaDB: the project's <c>MySqlFlavour</c> when it names one, else what the server said. </summary>
    public bool UsesMariaDb(ProjectSettings project) => Dialect == SqlDialect.MySql && (project.MariaDbSetting ?? ServerIsMariaDb);

    /// <summary> The MariaDB version for <c>MariaDbServerVersion</c>: the major and minor numbers the server reported, else the oldest long-term-support release, 10.6. </summary>
    public Version MariaDbVersion => ServerIsMariaDb && System.Text.RegularExpressions.Regex.Match(ServerVersion!, @"^(?:\d+\.\d+\.\d+-)?(\d+)\.(\d+)") is { Success: true } m
        ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), 0)
        : new Version(10, 6, 0);

    /// <summary> The views of the schema (only the create script uses them). </summary>
    public IReadOnlyList<ViewModel> Views { get; init; } = [];

    /// <summary> The tables that get an entity class, a repository and an API: a table with a single-column primary key. </summary>
    public List<TableModel> EntityTables => _entityTables ??= Tables.Where(t => t.PrimaryKeyColumns.Count == 1).OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase).ToList();
    private List<TableModel>? _entityTables;
    private Dictionary<string, TableModel>? _entityTablesByName;

    /// <summary> The tables with a composite primary key (a junction table): CS_Entity writes an entity for them and the context names the key in OnModelCreating, but they get no repository or API. </summary>
    public List<TableModel> CompositeKeyTables => _compositeKeyTables ??= Tables.Where(t => t.PrimaryKeyColumns.Count > 1).OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase).ToList();
    private List<TableModel>? _compositeKeyTables;

    /// <summary> Every table the context has a DbSet for: <see cref="EntityTables"/> and <see cref="CompositeKeyTables"/>, by name. </summary>
    public List<TableModel> ContextTables => _contextTables ??= EntityTables.Concat(CompositeKeyTables).OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase).ToList();
    private List<TableModel>? _contextTables;

    private Dictionary<string, TableModel> EntityTablesByName => _entityTablesByName ??= BuildByName(EntityTables);

    private static Dictionary<string, TableModel> BuildByName(List<TableModel> tables)
    {
        var byName = new Dictionary<string, TableModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var table in tables)
            byName.TryAdd(table.TableName, table);
        return byName;
    }

    /// <summary> The tables API_Crud writes an API for: a single int key, no name/active shape, and not an enum or other table the project
    /// says has no repository. API_Search is registered for the same tables. </summary>
    public List<TableModel> ApiTables(ProjectSettings project) => EntityTables.Where(t => t.HasCrudApi(project)).ToList();

    /// <summary> The tables with a plain CRUD API of any key type (<see cref="TableModel.HasCrudApiOfAnyKey"/>); not the name/active tables. </summary>
    public List<TableModel> CrudApiTables(ProjectSettings project) => EntityTables.Where(t => t.HasCrudApiOfAnyKey(project)).ToList();

    /// <summary> The tables the Python and Rust APIs serve: <see cref="CrudApiTables"/> and the name/active tables (<see cref="NameActiveShape"/>). </summary>
    public List<TableModel> PythonRustApiTables(ProjectSettings project) => EntityTables.Where(t => t.HasPythonRustApi(project)).ToList();

    /// <summary> The tables the ASP.NET API serves:<see cref="ApiTables"/>, the name/active tables (<see cref="TableModel.HasNameActiveApi"/>) and the tables with a uniqueidentifier or text key (<see cref="TableModel.HasKeyedCrudApi"/>), which the other stacks do not handle yet. </summary>
    public List<TableModel> AspNetApiTables(ProjectSettings project) => EntityTables.Where(t => t.HasCrudApi(project) || t.HasNameActiveApi(project) || t.HasKeyedCrudApi(project)).ToList();

    /// <summary> The tables that also get a search endpoint: the API tables minus bare lookup tables (a few rows, no pager worth having; the
    /// samples write no search function for them) that <c>Screens</c> does not list. </summary>
    public List<TableModel> SearchApiTables(ProjectSettings project) => ApiTables(project).Where(t => t.HasSearchApi(project)).ToList();

    /// <summary> The tables the ASP.NET API gives a search endpoint: <see cref="SearchApiTables"/> and the uniqueidentifier and text key tables, under the same lookup rule. </summary>
    public List<TableModel> AspNetSearchApiTables(ProjectSettings project) => EntityTables.Where(t => t.HasSearchApi(project) || t.HasKeyedSearchApi(project)).ToList();

    /// <summary> The tables that get a screen and a menu entry, in menu order: the project's <c>Screens</c> list when it has one, else every table that has an API and
    /// a search endpoint, alphabetically. A listed name that is not a table with a single-column key is in <see cref="UnknownScreens"/>.
    /// <paramref name="stacks"/> names the stack(s) asking; when all of them handle every key type (<see cref="KeyType.StackHandlesEveryKey"/>) the tables with a uniqueidentifier or text key are listed too. </summary>
    public List<TableModel> ScreenTables(ProjectSettings project, params string?[] stacks)
    {
        if (project.Screens.Length == 0)
            return (KeyType.StackHandlesEveryKey(stacks) ? AspNetSearchApiTables(project) : SearchApiTables(project))
                .Concat(BusinessNameActiveScreens(project, stacks))
                .OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase).ToList();

        var listed = project.Screens
            .Select(name => EntityTablesByName.GetValueOrDefault(name))
            .OfType<TableModel>().ToList();
        bool everyKey = KeyType.StackHandlesEveryKey(stacks);
        return listed.Concat(RequiredParentScreens.Names(this, project)
            .Select(name => EntityTablesByName.GetValueOrDefault(name))
            .OfType<TableModel>().Where(t => everyKey ? t.HasCrudApi(project) || t.HasKeyedCrudApi(project) : t.HasCrudApi(project))).ToList();
    }

    /// <summary> A name / active table with many columns of its own, or fewer with a key to another table (a product, a customer, a job of a customer), is a business table, not a short list of choices: the React
    /// screens list it by default, as they do a plain table. A short name / active table (a status, a type) still gets a screen only when <c>Screens</c> lists it. </summary>
    private IEnumerable<TableModel> BusinessNameActiveScreens(ProjectSettings project, string?[] stacks) =>
        stacks.Length > 0 && stacks.All(s => string.Equals(s, "React", StringComparison.OrdinalIgnoreCase))
            ? EntityTables.Where(t => t.HasNameActiveApi(project) && t.Columns.Count(c => !c.IsPrimaryKey && !c.IsAuditColumn) >= (t.ForeignKeys.Count > 0 ? BusinessNameActiveColumnsWithParent : BusinessNameActiveColumns))
            : [];

    /// <summary> How many columns besides the key and the audit stamps make a name / active table a business table. </summary>
    public const int BusinessNameActiveColumns = 7;

    /// <summary> The same for a table with a key to another table (a job of a customer): it needs fewer columns of its own. </summary>
    public const int BusinessNameActiveColumnsWithParent = 5;

    /// <summary> The tables whose CRUD API takes an input type and answers a transfer class (<see cref="DtoShape.Uses"/>): the tables CS_Dto, CS_DtoInput and CS_Mapper run for in the plan. </summary>
    public List<TableModel> DtoTables(ProjectSettings project) => EntityTables.Where(t => DtoShape.Uses(t, project)).ToList();

    /// <summary> The tables the project's <c>SeedTables</c> names, in that order (a parent before its children), that have an entity: the tables <c>CS_Seed</c> and <c>CS_SeedData</c> write the rows of. </summary>
    public List<TableModel> SeedTables(ProjectSettings project) => project.SeedTables
        .Select(name => EntityTablesByName.GetValueOrDefault(name))
        .OfType<TableModel>().Where(t => project.NoRepository(t.TableName, t.LookupShape) != true).ToList();

    public List<string> UnknownScreens(ProjectSettings project) => project.Screens
        .Where(name => !EntityTablesByName.ContainsKey(name)).ToList();

    /// <summary> Whether the table's screen is the master-detail kind (its add/edit dialog also shows the child tables): the project's <c>DetailMasterTables</c>
    /// when it lists any, else every table that has at least one child table. </summary>
    public static bool IsDetailMaster(TableModel table, ProjectSettings project) =>
        IsDetailMaster(table.TableName, table.HasAtLeastOneChildForeignKey, project);

    /// <summary> The same rule for a table known by name and by whether it has child tables (a child grid's link knows the child only that way). </summary>
    public static bool IsDetailMaster(string tableName, bool hasChildTables, ProjectSettings project) =>
        !LogTablePlan.IsListed(tableName, project)   // a log table is a read-only list, never a master with an edit dialog
        && project.DetailMasterTables is { Length: > 0 } listed
            ? listed.Contains(tableName, StringComparer.OrdinalIgnoreCase)
            : hasChildTables;

    /// <summary> Child tables a master-detail screen in <paramref name="screens"/> links to, but that have no screen themselves (the link would open nothing). </summary>
    public static List<string> ChildrenWithoutScreen(IReadOnlyList<TableModel> screens, ProjectSettings project)
    {
        var screenNames = screens.Select(s => s.TableName).ToHashSet(StringComparer.Ordinal);
        return screens
            .Where(t => IsDetailMaster(t, project))
            .SelectMany(t => ChildGrid.ForWeb(t, project).Where(g => !screenNames.Contains(g.Table)).Select(g => $"{g.Table} (a child of {t.TableName})"))
            .Distinct().ToList();
    }

    /// <summary> The enum / lookup tables the project (or the schema's shape) says have no API of their own. </summary>
    public List<TableModel> EnumTables(ProjectSettings project) => EntityTables
        .Where(t => project.NoRepository(t.TableName, t.LookupShape) == true)
        .ToList();
}

/// <summary> What an EF Core provider needs for one database: the extension method, NuGet package and, where the .NET driver does not read it
/// itself, the environment variable that carries the password so appsettings.json never holds one. </summary>
public sealed record EfProviderInfo(string UseMethod, string Package, string? PasswordVariable, string? Note)
{
    public static EfProviderInfo For(SqlDialect dialect) => dialect switch
    {
        SqlDialect.PostgreSql => new("UseNpgsql", "Npgsql.EntityFrameworkCore.PostgreSQL", "PGPASSWORD",
            "Npgsql reads PGPASSWORD itself when the connection string has no password."),
        SqlDialect.MySql => new("UseMySql", "Microting.EntityFrameworkCore.MySql", "MYSQL_PWD",
            "The Microting build of the Pomelo provider, on the MySqlConnector driver. The driver does not read MYSQL_PWD, so the generated code adds it."),
        SqlDialect.Sqlite => new("UseSqlite", "Microsoft.EntityFrameworkCore.Sqlite", null, "A file database: the connection string is Data Source=<file>, so there is no password."),
        _ => new("UseSqlServer", "Microsoft.EntityFrameworkCore.SqlServer", null, null)
    };

    /// <summary> The NuGet package of the provider and the version the generated desktop apps and their test projects use. </summary>
    public static (string Package, string Version) PackageVersion(SqlDialect dialect) => (For(dialect).Package, "11.0.0");
}
