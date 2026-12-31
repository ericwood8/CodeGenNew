using System.Text;

namespace CodeGenNew.Core.Globals;

/// <summary> Which columns the project's <see cref="GlobalVariable"/>s stand for, and what that means for a screen. Written for the WinUI3 app and for the ASP.NET API with its React screens: the app or the API knows the values itself (globals.config). </summary>
public static class GlobalVariablePlan
{
    public const string FileName = "globals.config";

    // the stacks that would share the screens' form model or the context and do not read globals.config
    private static readonly string[] OtherStacks = ["Angular", "Blazor", "Uno", "Rust", "Python"];

    /// <summary> The tokens a dashboard statement of the API holds where <c>GlobalValues.Fill</c> puts the values at run time. </summary>
    public const string OffToken = "{globals-off}";

    public static string ValueToken(string name, string type) => $"{{global:{name}:{type}}}";

    public static bool IsEnabled(ProjectSettings project) => project.GlobalVariables.Count > 0 && !project.Stacks.Intersect(OtherStacks, StringComparer.OrdinalIgnoreCase).Any();

    /// <summary> Some variable limits the rows read, which is a query filter of the EF context. </summary>
    public static bool HasScope(ProjectSettings project) => IsEnabled(project) && project.GlobalVariables.Any(v => v.Kind == GlobalVariableKind.Scope);

    /// <summary> The variable that stands for this column, or null. A table's own single key is matched only when named as <c>Table.Column</c> (it limits the rows and is never filled in), and no other
    /// column the database writes is matched. </summary>
    public static GlobalVariable? Of(ProjectSettings project, TableModel table, ColumnModel column) =>
        Of(project, table.TableName, column, IsWholeKey(table, column));

    public static GlobalVariable? Of(ProjectSettings project, string table, ColumnModel column, bool isWholeKey)
    {
        if (!IsEnabled(project) || column.IsComputed || (column.IsIdentity && !isWholeKey) || column.IsCredentialColumn)
            return null;
        return project.GlobalVariables.FirstOrDefault(v => v.Matches.Any(entry => Names(entry, table, column, isWholeKey)));
    }

    private static bool Names(string entry, string table, ColumnModel column, bool isWholeKey)
    {
        entry = entry.TrimEnd('?');
        bool Named(string name) => name.EqualsIgnoreCase(column.Name) || name.EqualsIgnoreCase(column.DbName);
        return entry.IndexOf('.') is var dot && dot >= 0
            ? entry[..dot].Trim().EqualsIgnoreCase(table) && Named(entry[(dot + 1)..].Trim())
            : !isWholeKey && Named(entry);
    }

    /// <summary> The column is filled by the app and is on no screen (<see cref="GlobalVariableKind.Scope"/> or <see cref="GlobalVariableKind.Stamp"/>). </summary>
    public static bool IsFixed(ProjectSettings project, TableModel table, ColumnModel column) =>
        IsFixed(project, table.TableName, column, IsWholeKey(table, column));

    public static bool IsFixed(ProjectSettings project, string table, ColumnModel column, bool isWholeKey) =>
        !isWholeKey && Of(project, table, column, isWholeKey) is { Kind: not GlobalVariableKind.Default };

    public static bool IsWholeKey(TableModel table, ColumnModel column) => column.IsPrimaryKey && table.PrimaryKeyColumns.Count == 1;

    /// <summary> Which rows of each table a Scope variable lets through. A table with a column of the variable is limited by it. A table with none, whose required (NOT NULL) foreign key points at a
    /// limited table, follows that parent: an order line is read with its order. </summary>
    public static IReadOnlyDictionary<TableModel, List<GlobalScope>> Scopes(ProjectSettings project, IReadOnlyList<TableModel> tables)
    {
        var scopes = new Dictionary<TableModel, List<GlobalScope>>();
        if (!IsEnabled(project))
            return scopes;
        foreach (var variable in project.GlobalVariables.Where(v => v.Kind == GlobalVariableKind.Scope))
        {
            var limited = new HashSet<TableModel>();
            foreach (var table in tables)
                foreach (var column in table.Columns.Where(c => Of(project, table, c)?.Name == variable.Name && ValueType(c) is not null))
                {
                    bool shared = column.IsNullable && variable.Matches.Any(e => e.EndsWith('?') && Names(e, table.TableName, column, IsWholeKey(table, column)));
                    Add(table, new GlobalScope(column, variable, shared, null, null));
                    limited.Add(table);
                }
            // one level of children at a time, so a chain of parents never turns back on itself
            while (true)
            {
                var found = tables.Where(t => !limited.Contains(t)).Select(t => (Table: t, Parents: RequiredParents(t, limited))).Where(x => x.Parents.Count > 0).ToList();
                if (found.Count == 0)
                    break;
                foreach (var (table, parents) in found)
                {
                    foreach (var (column, parent, key) in parents)
                        if (!(scopes.GetValueOrDefault(table)?.Any(s => s.Column == column && s.Parent == parent) ?? false))
                            Add(table, new GlobalScope(column, null, false, parent, key));
                    limited.Add(table);
                }
            }
        }
        return scopes;

        void Add(TableModel table, GlobalScope scope)
        {
            if (!scopes.TryGetValue(table, out var list))
                scopes[table] = list = [];
            list.Add(scope);
        }
    }

    // the required single-column foreign keys of a table into the limited ones; a parent pointed at twice (from and to) says nothing about who owns the row
    private static List<(ColumnModel Column, TableModel Parent, ColumnModel Key)> RequiredParents(TableModel table, HashSet<TableModel> limited) =>
        table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !table.IsSelfReferencing(f))
            .GroupBy(f => f.ReferencedTable, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() == 1).Select(g => g.Single())
            .Select(f => (Column: table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(f.ReferencingColumns[0])),
                Parent: limited.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(f.ReferencedTable)), Referenced: f.ReferencedColumns[0]))
            .Where(x => x.Column is { IsNullable: false } && x.Parent is not null)
            .Select(x => (x.Column!, x.Parent!, Key: x.Parent!.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(x.Referenced))))
            .Where(x => x.Key is not null)
            .Select(x => (x.Item1, x.Item2, x.Key!))
            .ToList();

    /// <summary> The conditions that keep a query of <paramref name="table"/> to the rows of the global values, over a row <paramref name="row"/>; <paramref name="context"/> is what reaches the context's members.
    /// <paramref name="spelled"/> writes a parent's conditions out inside its subquery, for a query that ignores the query filters. </summary>
    public static IReadOnlyList<string> ScopeConditions(ProjectSettings project, IReadOnlyDictionary<TableModel, List<GlobalScope>> scopes, TableModel table, string row, string context, bool spelled = false) =>
        (scopes.GetValueOrDefault(table) ?? []).Select(scope =>
        {
            string column = $"{row}.{scope.Column.CSharpName()}";
            if (scope.Parent is { } parent)
            {
                // the parent's own query filter is applied inside the subquery
                string inner = row + "p";
                string also = spelled ? string.Concat(ScopeConditions(project, scopes, parent, inner, context, true).Select(c => " && " + c)) : "";
                return $"{context}Set<{parent.TableName}>().Any({inner} => {inner}.{scope.ParentKey!.CSharpName()} == {column}{also})";
            }
            string member = context + ContextMember(scope.Variable!, scope.Column);
            // a missing value reads nothing; without the test, a null value would match the rows that hold null
            return $"({context}GlobalsOff || {(scope.Shared ? $"{column} == null || " : "")}({member} != null && {column} == {member}))";
        }).ToList();

    /// <summary> The C# type a global value is read as for this column; null when a column of this type cannot take one. </summary>
    public static string? ValueType(ColumnModel column) => column.CSharpBase() is var type && type is "string" or "int" or "long" or "short" or "byte" or "Guid" or "bool" or "decimal" or "double" or "float" ? type : null;

    /// <summary> The name of the context's property that the query filters read for this column: the variable and, when it is not an int, the type. </summary>
    public static string ContextMember(GlobalVariable variable, ColumnModel column) =>
        "Global" + variable.Name + (ValueType(column) is "int" or null ? "" : TemplateHelpers.UpperFirst(ValueType(column)!));

    /// <summary> The C# that reads a variable as the given type, null when it has no readable value. </summary>
    public static string Read(string name, string type) => type == "string" ? $"GlobalValues.Text(\"{name}\")" : $"GlobalValues.Get<{type}>(\"{name}\")";

    /// <summary> The text of a new globals.config, or of <paramref name="existing"/> with the variables it does not name added at the end: the values a person typed are never changed. </summary>
    public static string ConfigText(ProjectSettings project, string? existing)
    {
        var named = (existing ?? "").Split('\n').Select(line => line.Trim()).Where(line => !line.StartsWith('#') && line.Contains('='))
            .Select(line => line[..line.IndexOf('=')].Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = project.GlobalVariables.Where(v => !named.Contains(v.Name)).ToList();
        if (existing is not null && missing.Count == 0)
            return existing;
        string newline = existing is not null && !existing.Contains("\r\n") ? "\n" : "\r\n";
        var text = new StringBuilder(existing ?? "");
        if (existing is null)
            text.Append("# Global variables: values the app knows without asking. Set each one (name=value), then build and run.").Append(newline)
                .Append("# This file is copied next to the program; a value set here is kept when the project is generated again.").Append(newline);
        else if (text.Length > 0 && text[^1] != '\n')
            text.Append(newline);
        foreach (var variable in missing)
            text.Append(variable.Name).Append('=').Append(variable.Value).Append(newline);
        return text.ToString();
    }
}
