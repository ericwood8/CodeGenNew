using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Rust;

namespace CodeGenNew.Core.OrderQuantity;

/// <summary> A row the generated tests add: <c>Body</c> holds an example value for every column that has none to be looked up, <c>Parents</c> the keys the test takes from the first row of a parent's list,
/// and <c>Unique</c> the text columns of a unique index the test gives a new ending. </summary>
public sealed record OrderQuantityTestRow(string Route, string Body, IReadOnlyList<(string Field, string Route, string Key)> Parents, IReadOnlyList<(string Field, int Length)> Unique);

/// <summary> What the generated Python and Rust tests of <c>OrderQuantityTables</c> send: a product with a rule of its own and a line of it. </summary>
public sealed record OrderQuantityTestPlan(OrderQuantityShape Shape, OrderQuantityTestRow Product, OrderQuantityTestRow Line)
{
    /// <summary> The rule the tests give their product, in the columns it has. </summary>
    public const int Minimum = 10, Multiple = 4;

    /// <summary> A quantity both parts allow. </summary>
    public const int Allowed = 12;

    /// <summary> The words of the test product's rule. </summary>
    public static string Words(OrderQuantityShape shape) =>
        shape.Minimum is null ? OrderQuantityWords.OnlyMultipleWord + Multiple
        : OrderQuantityWords.MinimumWord + Minimum + (shape.Multiple is null ? "" : OrderQuantityWords.AlsoMultipleWord + Multiple);

    /// <summary> The quantities the test product's rule refuses: off the multiple, below the minimum, or both. </summary>
    public static IReadOnlyList<int> Refused(OrderQuantityShape shape) => [.. shape.Multiple is null ? [] : new[] { Allowed + 2 }, .. shape.Minimum is null ? [] : new[] { 8 }];

    /// <summary> The plan of the first line table the tests can fill, or null. </summary>
    public static OrderQuantityTestPlan? For(DatabaseModel database, ProjectSettings project)
    {
        foreach (var shape in OrderQuantityPlan.All(database, project).OrderBy(s => s.Line.TableName, StringComparer.OrdinalIgnoreCase))
        {
            if (!shape.Key.IsIdentity || !shape.ProductKey.IsIdentity)
                continue;
            if (Row(database, project, shape.Product, [shape.Minimum, shape.Multiple, shape.ProductTenant]) is { } product
                && Row(database, project, shape.Line, [shape.Link, shape.Quantity, shape.Tenant]) is { } line)
                return new OrderQuantityTestPlan(shape, product, line);
        }
        return null;
    }

    // the columns the test or the API fills are left out of the body (a tenant column is put there by the API, which is sent 0)
    private static OrderQuantityTestRow? Row(DatabaseModel database, ProjectSettings project, TableModel table, ColumnModel?[] filled)
    {
        var parts = new List<string>();
        var parents = new List<(string, string, string)>();
        var unique = new List<(string, int)>();
        foreach (var c in ApiSampleValues.BodyColumns(table))
        {
            string json = JsonNames.Camel(c.Name);
            var foreign = table.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Any(r => r.EqualsIgnoreCase(c.Name)));
            string value;
            if (c.IsPrimaryKey || filled.Any(f => f is not null && f.Name.EqualsIgnoreCase(c.Name)))
                value = "0";
            else if (foreign is not null)
            {
                if (c.IsNullable)
                    value = "null";
                else if (foreign.ReferencingColumns.Count == 1 && database.Tables.Any(t => t.TableName.EqualsIgnoreCase(foreign.ReferencedTable) && !t.TableName.EqualsIgnoreCase(table.TableName)))
                {
                    parents.Add((json, RustTestBodies.Route(foreign.ReferencedTable), JsonNames.Camel(foreign.ReferencedColumns[0])));
                    value = "0";
                }
                else
                    return null;
            }
            else if (c.IsInUniqueIndex)
            {
                if (!c.IsStringColumn || c.CharacterLength is > 0 and < 8)
                    return null;
                unique.Add((json, c.CharacterLength > 0 ? c.CharacterLength : 40));
                value = "\"\"";
            }
            else
                value = c.ValidExample(project, table.TableName);
            parts.Add(ApiSampleValues.Json(json) + ": " + value);
        }
        return new OrderQuantityTestRow(RustTestBodies.Route(table.TableName), "{ " + string.Join(", ", parts) + " }", parents, unique);
    }
}
