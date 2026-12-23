using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Api;

/// <summary> A table whose rows have a place in their group (<c>SortedTables</c>): the whole-number sort column, and the columns that make the group (the product whose attribute values these are). </summary>
public sealed record SortedRowShape(TableModel Table, ColumnModel Key, ColumnModel Sort, IReadOnlyList<ColumnModel> Groups, bool Hidden = false);

/// <summary> <c>SortedTables=ProductAttributeValue:SortOrder:ProductId</c>: the table, its sort column (<c>SortOrder</c> when left out) and the group columns joined by a plus. A row's place is at least 1 and never past the
/// end of its group, a blank or zero place means the next free one, and a row put on a place another row holds pushes that row and the ones after it down by one. </summary>
public static class SortedRowPlan
{
    public static IReadOnlyList<(string Table, string? Sort, string? Groups, bool Hidden)> Entries(ProjectSettings project) =>
        SettingParts.Items(project.SortedTables).Select(p => (p[0], SettingParts.At(p, 1), SettingParts.At(p, 2), SettingParts.At(p, 3)?.EqualsIgnoreCase("hidden") == true)).ToList();

    public static bool IsListed(string table, ProjectSettings project) => Entries(project).Any(e => e.Table.EqualsIgnoreCase(table));

    public static SortedRowShape? For(TableModel table, ProjectSettings project) => IsListed(table.TableName, project) && Resolve(table, project, out _) is { } shape ? shape : null;

    /// <summary> The sort column of a table whose entry says hidden: no form shows it, and a new row gets the next free place. </summary>
    public static bool IsHiddenColumn(TableModel table, ProjectSettings project, ColumnModel column) =>
        TableShapes.For(table, project).SortedRow is { Hidden: true } shape && shape.Sort.Name.EqualsIgnoreCase(column.Name);

    public static string? Problem(TableModel table, ProjectSettings project)
    {
        if (!IsListed(table.TableName, project))
            return null;
        Resolve(table, project, out string? problem);
        return problem;
    }

    private static SortedRowShape? Resolve(TableModel table, ProjectSettings project, out string? problem)
    {
        problem = null;
        var entry = Entries(project).First(e => e.Table.EqualsIgnoreCase(table.TableName));
        string prefix = $"SortedTables: {table.TableName}";
        string syntax = $"SortedTables={table.TableName}:SortOrder:GroupColumn+GroupColumn";
        if (table.PrimaryKeyColumns is not [{ } key])
        {
            problem = $"{prefix} needs a single-column key.";
            return null;
        }
        var sort = table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(entry.Sort ?? "SortOrder"));
        if (sort is not { IsIntegerColumn: true, IsNullable: false } || sort.CSharpBase() is not ("int" or "short" or "long"))
        {
            problem = $"{prefix}: {entry.Sort ?? "SortOrder"} must be a whole-number column that cannot be NULL ({syntax}).";
            return null;
        }
        var groups = new List<ColumnModel>();
        foreach (string name in (entry.Groups ?? "").Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var column = table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name));
            if (column is not { IsIntegerColumn: true } || column.Name.EqualsIgnoreCase(sort.Name) || column.Name.EqualsIgnoreCase(key.Name))
            {
                problem = $"{prefix}: {name} must be a whole-number column other than the key and {sort.Name}.";
                return null;
            }
            groups.Add(column);
        }
        if (groups.Count == 0)
        {
            problem = $"{prefix} needs at least one group column ({syntax}).";
            return null;
        }
        return new SortedRowShape(table, key, sort, groups, entry.Hidden);
    }
}
