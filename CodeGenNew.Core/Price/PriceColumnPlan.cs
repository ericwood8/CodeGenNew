using CodeGenNew.Core.Api;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Core.Price;

/// <summary> One column of <c>PriceColumns</c>. </summary>
public sealed record PriceColumn(TableModel Table, ColumnModel Column);

/// <summary> An API route whose answers can hold a price column: the table's own and those of the tables joined to it by a foreign key. <c>Names</c> are written as <see cref="PriceColumnPlan.Plain"/> writes them. </summary>
public sealed record PriceRoute(string Segment, IReadOnlyList<string> Names);

/// <summary> <c>PriceColumns=Product.ListPrice,OrderLine.UnitPrice</c> with <c>HiddenPriceText</c> and <c>PriceViewRoles</c>: columns only the price roles are sent. Everyone else, buyers among them, reads the rows without them and does not change those tables;
/// a buyer still gets their own price from the cart routes and the price lookup. </summary>
public static class PriceColumnPlan
{
    /// <summary> A column or property name as the API filters compare it: lower case with no underscore, so <c>list_price</c>, <c>ListPrice</c> and <c>listPrice</c> are one. </summary>
    public static string Plain(string name) => name.Replace("_", "").ToLowerInvariant();

    private static IEnumerable<(string Table, string Column)> Entries(ProjectSettings project) =>
        project.PriceColumns.Select(e => e.Split('.', StringSplitOptions.TrimEntries)).Where(p => p.Length == 2).Select(p => (p[0], p[1]));

    /// <summary> Whether the columns are limited at all: prices are hidden, only some roles see them, and columns are named. </summary>
    public static bool IsOn(ProjectSettings project) => project.ApiAuth && project.HiddenPriceText.Length > 0 && project.PriceViewRoles.Length > 0 && Entries(project).Any();

    /// <summary> Whether the table holds a limited price column, so only the price roles may change its rows. </summary>
    public static bool HasColumns(ProjectSettings project, string table) => IsOn(project) && Entries(project).Any(e => e.Table.EqualsIgnoreCase(table));

    public static bool IsHidden(ProjectSettings project, string table, string? column) =>
        column is not null && IsOn(project) && Entries(project).Any(e => e.Table.EqualsIgnoreCase(table) && e.Column.EqualsIgnoreCase(column));

    /// <summary> The ids of the dashboard widgets that add up a limited column, which only the price roles are given. </summary>
    public static IReadOnlyList<string> WidgetIds(ProjectSettings project, IEnumerable<DashboardWidget> widgets) =>
        widgets.Where(w => IsHidden(project, w.Table, w.Column)).Select(w => w.Id).Distinct().ToList();

    /// <summary> The limited columns of one table, by name; empty for most. </summary>
    public static IReadOnlyList<string> ColumnsOf(ProjectSettings project, TableModel table) =>
        table.Columns.Where(c => IsHidden(project, table.TableName, c.Name)).Select(c => c.Name).ToList();

    public static IReadOnlyList<PriceColumn> For(DatabaseModel database, ProjectSettings project) => !IsOn(project) ? [] :
        database.Tables.SelectMany(t => t.Columns.Where(c => IsHidden(project, t.TableName, c.Name)).Select(c => new PriceColumn(t, c))).ToList();

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        if (project.PriceColumns.Length == 0)
            return problems;
        if (project.HiddenPriceText.Length == 0 || project.PriceViewRoles.Length == 0)
            problems.Add("PriceColumns needs HiddenPriceText and PriceViewRoles: with no price role every signed-in person sees prices.");
        foreach (string entry in project.PriceColumns)
        {
            var parts = entry.Split('.', StringSplitOptions.TrimEntries);
            var table = parts.Length == 2 ? database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(parts[0])) : null;
            var column = table?.FindColumn(parts[^1]);
            if (table is null || column is null)
                problems.Add($"PriceColumns: {entry} must be Table.Column of the database.");
            else if (table.PrimaryKeyColumns.Any(k => k.Name.EqualsIgnoreCase(column.Name)) || table.ForeignKeys.Any(f => f.ReferencingColumns.Any(c => c.EqualsIgnoreCase(column.Name))))
                problems.Add($"PriceColumns: {entry} is a key, which every screen needs.");
        }
        if (!IsOn(project))
            return problems;
        // a role that writes a table without seeing its prices would save the row with its price gone
        var viewers = WriteRolePlan.PriceViewFor(project);
        foreach (var table in database.Tables.Where(t => HasColumns(project, t.TableName)))
            if (WriteRolePlan.For(project, table.TableName).Except(viewers, StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } blind)
                problems.Add($"TableWriteRoles lets {string.Join(", ", blind)} change {table.TableName}, which has a column of PriceColumns they do not see; add the role to PriceViewRoles or take it off the table.");
        return problems;
    }

    /// <summary> The routes whose answers are filtered, by the segment after /api or /odata. </summary>
    public static IReadOnlyList<PriceRoute> Routes(DatabaseModel database, ProjectSettings project)
    {
        var columns = For(database, project);
        var routes = new List<PriceRoute>();
        foreach (var table in database.Tables)
        {
            var near = table.ForeignKeys.Select(f => f.ReferencedTable).Concat(table.ChildForeignKeys.Select(f => f.ReferencingTable)).Append(table.TableName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var names = columns.Where(c => near.Contains(c.Table.TableName)).SelectMany(c => new[] { Plain(c.Column.Name), Plain(c.Column.CSharpName()) }).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
            if (names.Count > 0)
                routes.Add(new PriceRoute(ApiRequests.Route(table)["/api/".Length..], names));
        }
        return routes.OrderBy(r => r.Segment, StringComparer.Ordinal).ToList();
    }

    /// <summary> The routes that answer a caller's own price and are left whole: the cart's own actions and the price lookup. A regular expression over the lower case path. </summary>
    public static string ExemptPattern(DatabaseModel database, ProjectSettings project)
    {
        var parts = new List<string>();
        if (CartPlan.For(database, project) is { } cart)
        {
            string at = "^/api/" + ApiRequests.Route(cart.Cart)["/api/".Length..];
            parts.Add(at + "/(mine|choices|catalog|open|open-anonymous|expire)$");
            parts.Add(at + "/[^/]+/(view|products/[^/]+|quick-order|reorder|add-list|checkout|claim)$");
        }
        parts.AddRange(PriceListPlan.Entries(project).Select(e => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(e.Table))).OfType<TableModel>()
            .Select(t => "^/api/" + ApiRequests.Route(t)["/api/".Length..] + "/price$"));
        return parts.Count == 0 ? "^$" : string.Join("|", parts);
    }
}
