using System.Text;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Globals;

/// <summary> The C# of the global variables in a generated WinUI3 app or ASP.NET API: the <c>GlobalValues</c> class that reads globals.config, and the parts of the context that filter the reads and fill the inserts.
/// Written by CS_DbContext into the context's file, so every insert of every screen passes one place. </summary>
public sealed class GlobalVariableWriter
{
    private readonly ProjectSettings _project;
    private readonly List<(TableModel Table, ColumnModel Column, GlobalVariable Variable)> _columns;

    private readonly IReadOnlyList<TableModel> _tables;

    private GlobalVariableWriter(ProjectSettings project, IReadOnlyList<TableModel> contextTables)
    {
        _project = project;
        _tables = contextTables;
        _columns = contextTables.OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase)
            .SelectMany(t => t.Columns.Select(c => (Table: t, Column: c, Variable: GlobalVariablePlan.Of(project, t, c))))
            .Where(x => x.Variable is { Kind: not GlobalVariableKind.Default })
            .Select(x => (x.Table, x.Column, x.Variable!))
            .ToList();
    }

    public static GlobalVariableWriter For(ProjectSettings project, IReadOnlyList<TableModel> contextTables) => new(project, contextTables);

    public bool Enabled => GlobalVariablePlan.IsEnabled(_project);

    // a table's own key is in _columns for the filters and the missing values, and is left out of what a save fills
    /// <summary> Whether some column is filled on a save, so the context subscribes <c>StampGlobals</c>. </summary>
    public bool Stamps => _columns.Any(x => !GlobalVariablePlan.IsWholeKey(x.Table, x.Column));

    public const string Subscribe = "        SavingChanges += StampGlobals;";

    /// <summary> Why the settings cannot be generated, in words. </summary>
    public IReadOnlyList<string> Problems(DbAccessMode mode)
    {
        if (_project.GlobalVariables.Count == 0)
            return [];
        if (!GlobalVariablePlan.IsEnabled(_project))
            return [$"{GlobalVariable.Setting} is for a WinUI3 app, and an API with React screens: take the other stacks out of Stacks, or remove the variables."];
        var problems = GlobalVariable.Problems(_project.GlobalVariables).ToList();
        if (mode != DbAccessMode.LinqOverEf && GlobalVariablePlan.HasScope(_project))
            problems.Add($"A {GlobalVariableKind.Scope} global variable needs AccessMode=Ef: the rows are limited by a query filter of the context, which a search that calls a routine cannot use.");
        problems.AddRange(_columns.Where(x => GlobalVariablePlan.ValueType(x.Column) is null)
            .Select(x => $"{x.Variable.Name}: {x.Table.TableName}.{x.Column.Name} is a {x.Column.CSharpBase()}, which a global variable cannot fill."));
        return problems;
    }

    private IEnumerable<(TableModel Table, ColumnModel Column, GlobalVariable Variable)> Filled => _columns.Where(x => GlobalVariablePlan.ValueType(x.Column) is not null);

    /// <summary> The members of the context class: what the query filters read and the handler that fills a new row. </summary>
    public string ContextMembers()
    {
        var o = new StringBuilder();
        void L(string s = "") => o.Append(s).Append('\n');
        var scoped = Filled.Where(x => x.Variable.Kind == GlobalVariableKind.Scope)
            .Select(x => (Member: GlobalVariablePlan.ContextMember(x.Variable, x.Column), x.Variable.Name, Type: GlobalVariablePlan.ValueType(x.Column)!))
            .DistinctBy(x => x.Member).ToList();
        if (scoped.Count > 0)
        {
            L();
            L("    // Read by the query filters: properties of the context, so EF asks for the value in every query.");
            L("    public bool GlobalsOff => GlobalValues.Off;");
            foreach (var (member, name, type) in scoped)
                L($"    public {type}? {member} => {GlobalVariablePlan.Read(name, type)};");
        }
        if (Stamps)
        {
            L();
            L("    // Every save passes here: a new row is given the global values, and an update leaves the columns as they were stored.");
            L("    private void StampGlobals(object? sender, SavingChangesEventArgs args)");
            L("    {");
            L("        foreach (var entry in ChangeTracker.Entries().ToList())");
            L("        {");
            L("            if (entry.State == EntityState.Added)");
            L("                GlobalValues.Apply(entry.Entity);");
            L("            else if (entry.State == EntityState.Modified)");
            L("                foreach (string property in GlobalValues.FixedProperties(entry.Entity.GetType()))");
            L("                    entry.Property(property).IsModified = false;");
            L("        }");
            L("    }");
        }
        return o.ToString();
    }

    /// <summary> For a query that ignores the query filters (the deleted rows of a soft-delete table): one <c>WithinGlobals</c> per such table, which puts the global conditions back. </summary>
    public string SoftDeleteMembers()
    {
        var o = new StringBuilder();
        if (!GlobalVariablePlan.HasScope(_project))
            return "";
        var scopes = GlobalVariablePlan.Scopes(_project, _tables);
        foreach (var table in _tables.Where(t => TableShapes.For(t, _project).SoftDelete is not null).OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase))
        {
            string where = string.Concat(GlobalVariablePlan.ScopeConditions(_project, scopes, table, "e", "", spelled: true).Select(c => $".Where(e => {c})"));
            o.Append('\n').Append($"    public IQueryable<{table.TableName}> WithinGlobals(IQueryable<{table.TableName}> rows) => rows{where};\n");
        }
        return o.ToString();
    }

    /// <summary> There is a Default variable, so the React screens ask the API what a new row starts on. </summary>
    public static bool HasDefaults(ProjectSettings project) => GlobalVariablePlan.IsEnabled(project) && project.GlobalVariables.Any(v => v.Kind == GlobalVariableKind.Default);

    /// <summary> Where the API answers <c>GlobalValues.NewRowDefaults()</c>. </summary>
    public const string DefaultsRoute = "/api/globals/defaults";

    /// <summary> The line a React screen's Add button ends with, or null when no column of the table starts on a Default variable. </summary>
    public static string? ReactNewRowLine(ProjectSettings project, TableModel table, string rowType) =>
        Defaults(project, [table]).Any() ? $"    setSelectedRow((row) => ({{ ...row, ...globalDefaults['{JsonNames.Camel(table.TableName)}'] }}) as {rowType});" : null;

    private static IEnumerable<(TableModel Table, ColumnModel Column, GlobalVariable Variable)> Defaults(ProjectSettings project, IReadOnlyList<TableModel> tables) =>
        tables.OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase)
            .SelectMany(t => t.Columns.Select(c => (Table: t, Column: c, Variable: GlobalVariablePlan.Of(project, t, c))))
            .Where(x => x.Variable is { Kind: GlobalVariableKind.Default } && GlobalVariablePlan.ValueType(x.Column) is not null)
            .Select(x => (x.Table, x.Column, x.Variable!));

    // the dashboard's statements, which the API and the WinUI3 app both run
    private void DashboardMembers(Action<string> L)
    {
        var scoped = Filled.Where(x => x.Variable.Kind == GlobalVariableKind.Scope)
            .Select(x => (x.Variable.Name, Type: GlobalVariablePlan.ValueType(x.Column)!)).Distinct().ToList();
        L("");
        L("    /// <summary> Puts the values into a dashboard statement: a number as itself, a text quoted, and NULL (no row) for a value that is not set. </summary>");
        L($"    public static string Fill(string sql) => sql.Replace(\"{GlobalVariablePlan.OffToken}\", Off ? \"1\" : \"0\")" + (scoped.Count == 0 ? ";" : ""));
        foreach (var (name, type) in scoped)
        {
            string literal = type is "string" or "Guid"
                ? $"Quoted({GlobalVariablePlan.Read(name, type)}{(type == "Guid" ? "?.ToString()" : "")})"
                : type == "bool" ? $"{GlobalVariablePlan.Read(name, type)} is {{ }} b_{name} ? (b_{name} ? \"'1'\" : \"'0'\") : \"NULL\""
                : $"Convert.ToString({GlobalVariablePlan.Read(name, type)}, System.Globalization.CultureInfo.InvariantCulture) is {{ Length: > 0 }} n_{name} ? n_{name} : \"NULL\"";
            L($"        .Replace(\"{GlobalVariablePlan.ValueToken(name, type)}\", {literal})" + (name == scoped[^1].Name && type == scoped[^1].Type ? ";" : ""));
        }
        if (scoped.Any(x => x.Type is "string" or "Guid"))
        {
            string backslash = _project.DatabaseDialect == SqlDialect.MySql ? ".Replace(\"\\\\\", \"\\\\\\\\\")" : "";
            L("");
            L("    // the braces are doubled because the statement is read as a format string");
            L($"    private static string Quoted(string? text) => text is null ? \"NULL\" : \"'\" + text{backslash}.Replace(\"'\", \"''\").Replace(\"{{\", \"{{{{\").Replace(\"}}\", \"}}}}\") + \"'\";");
        }
    }

    // the values a new row of a React screen starts on
    private void NewRowMembers(Action<string> L)
    {
        if (!HasDefaults(_project))
            return;
        var defaults = Defaults(_project, _tables).ToList();
        L("");
        L("    /// <summary> What a new row of each table starts on (the Default variables), by the names the screens use. </summary>");
        L("    public static Dictionary<string, Dictionary<string, object>> NewRowDefaults()");
        L("    {");
        L("        var rows = new Dictionary<string, Dictionary<string, object>>();");
        L("        void Add(string table, string column, object? value)");
        L("        {");
        L("            if (value is null)");
        L("                return;");
        L("            if (!rows.TryGetValue(table, out var row))");
        L("                rows[table] = row = [];");
        L("            row[column] = value;");
        L("        }");
        foreach (var (table, column, variable) in defaults)
            L($"        Add(\"{JsonNames.Camel(table.TableName)}\", \"{JsonNames.Camel(column.Name)}\", {GlobalVariablePlan.Read(variable.Name, GlobalVariablePlan.ValueType(column)!)});");
        L("        return rows;");
        L("    }");
    }

    /// <summary> The <c>GlobalValues</c> class, after the context class. </summary>
    public string ValuesClass()
    {
        var o = new StringBuilder();
        void L(string s = "") => o.Append(s).Append('\n');
        L("/// <summary> The global variables of the app (the project's GlobalVariables), read from globals.config beside the program. Code that learns a value later (at sign-in) calls Set. </summary>");
        L("public static class GlobalValues");
        L("{");
        L($"    public const string FileName = \"{GlobalVariablePlan.FileName}\";");
        L();
        L("    private static readonly Dictionary<string, string> Values = Read();");
        L();
        L("    private static Dictionary<string, string> Read()");
        L("    {");
        L("        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);");
        L("        string path = System.IO.Path.Combine(AppContext.BaseDirectory, FileName);");
        L("        if (!System.IO.File.Exists(path))");
        L("            return values;");
        L("        foreach (string line in System.IO.File.ReadAllLines(path))");
        L("        {");
        L("            int equals = line.IndexOf('=');");
        L("            if (equals > 0 && !line.TrimStart().StartsWith('#'))");
        L("                values[line[..equals].Trim()] = line[(equals + 1)..].Trim();");
        L("        }");
        L("        return values;");
        L("    }");
        L();
        L("    public static void Set(string name, string? value) => Values[name] = value?.Trim() ?? \"\";");
        L();
        L("    /// <summary> Values that differ from one request to the next: a sign-in sets this to read them from the signed-in person. A null answer falls back to the file. </summary>");
        L("    public static Func<string, string?>? Source { get; set; }");
        L();
        L("    /// <summary> Turns the variables off (every row is read, nothing is filled in), as a test of the screens' other rules does. </summary>");
        L("    public static bool Off { get; set; }");
        L();
        L("    /// <summary> The value as text; null when it is not set. </summary>");
        L("    public static string? Text(string name) =>");
        L("        Source?.Invoke(name) is { Length: > 0 } given ? given : Values.TryGetValue(name, out var value) && value.Length > 0 ? value : null;");
        L();
        L("    public static T? Get<T>(string name) where T : struct, IParsable<T> =>");
        L("        Text(name) is { } text && T.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : null;");
        L();
        L("    /// <summary> The value for a number box, whose blank is NaN. </summary>");
        L("    public static double Number(string name) => Get<double>(name) ?? double.NaN;");
        L();
        foreach (var variable in _project.GlobalVariables)
        {
            string type = Filled.Where(x => x.Variable.Name == variable.Name).Select(x => GlobalVariablePlan.ValueType(x.Column)!).FirstOrDefault() ?? "string";
            L($"    public static {type}? {variable.Name} => {GlobalVariablePlan.Read(variable.Name, type)};");
        }
        L();
        L("    // The columns the app fills itself.");
        L("    private static readonly (Type Entity, string Property, Func<object?> Value)[] Columns =");
        L("    [");
        foreach (var (table, column, variable) in Filled.Where(x => !GlobalVariablePlan.IsWholeKey(x.Table, x.Column)))
            L($"        (typeof({table.TableName}), \"{column.CSharpName().TrimStart('@')}\", () => {GlobalVariablePlan.Read(variable.Name, GlobalVariablePlan.ValueType(column)!)}),");
        L("    ];");
        L();
        L("    /// <summary> Gives a new row the global values. </summary>");
        L("    public static void Apply(object row)");
        L("    {");
        L("        if (Off)");
        L("            return;");
        L("        foreach (var (entity, property, value) in Columns)");
        L("            if (entity == row.GetType() && value() is { } set)");
        L("                entity.GetProperty(property)!.SetValue(row, set);");
        L("    }");
        L();
        L("    public static IEnumerable<string> FixedProperties(Type entity) => Off ? [] : Columns.Where(c => c.Entity == entity).Select(c => c.Property);");
        DashboardMembers(L);
        if (_project.Stacks.Contains("Api", StringComparer.OrdinalIgnoreCase))
            NewRowMembers(L);
        L();
        L("    /// <summary> The variables the screens cannot work without that have no readable value. </summary>");
        var needed = Filled.Select(x => (x.Variable.Name, Type: GlobalVariablePlan.ValueType(x.Column)!)).Distinct().ToList();
        L("    public static IReadOnlyList<string> Missing => new (string Name, bool Set)[]");
        L("    {");
        foreach (var (name, type) in needed)
            L($"        (\"{name}\", {GlobalVariablePlan.Read(name, type)} is not null),");
        L("    }.Where(v => !v.Set).Select(v => v.Name).Distinct().ToList();");
        L();
        L("    /// <summary> What to tell the person when a value is missing; null when the app can run. </summary>");
        L("    public static string? Problem => Missing is { Count: > 0 } missing");
        L("        ? $\"Set {string.Join(\", \", missing)} in {FileName} (in the project folder), then build and start the app again.\"");
        L("        : null;");
        L("}");
        return o.ToString();
    }
}
