using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Stock;

/// <summary> What the generated stock tests of the Python and Rust APIs send (PY_TestStock, RS_TestStock): the rows they add (an item, and for stock per location two locations) and the route of the ledger. The tests add rows of their own
/// for each case and leave them in the scratch database, since a ledger is never deleted. A row is a JSON object the test reads: its <c>route</c>, its <c>key</c>, its <c>body</c>, the <c>unique</c> text members to fill with a value of their own
/// (with its length) and the <c>parents</c>: members that take the key of a row added first, itself such an object. </summary>
public sealed record StockTestPlan(StockShape Shape, string ItemRow, string LedgerRoute, string? PlaceRow = null)
{
    private const int MaxDepth = 3, MaxUniqueLength = 12;

    /// <summary> The plan of the first stock table the tests can fill, or null: an item (and, with <paramref name="placed"/>, a location) needs a value the tests cannot make. </summary>
    public static StockTestPlan? For(DatabaseModel database, ProjectSettings project, bool placed = false)
    {
        foreach (var table in database.Tables.OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase))
        {
            if (StockPlan.ForLevel(table, project, database) is not { } shape || !shape.ItemKey.IsIdentity || !shape.Ledger.Key.IsIdentity || (shape.Place is not null) != placed)
                continue;
            if (RowOf(shape.ItemTable, database, project, 0) is not { } item)
                continue;
            var plan = new StockTestPlan(shape, item, ApiRequests.Route(shape.Ledger.Table));
            if (shape.Place is not { } place)
                return plan;
            if (RowOf(place.Table, database, project, 0) is { } at)
                return plan with { PlaceRow = at };
        }
        return null;
    }

    // a column that may be empty is left out when it is a key to another row or unique; a required foreign key adds its parent first, and a required unique text gets a value of its own
    internal static string? RowOf(TableModel table, DatabaseModel database, ProjectSettings project, int depth)
    {
        if (depth > MaxDepth || table.PrimaryKeyColumns is not [{ IsIdentity: true } key] || project.NoApiFor(table.TableName, table.LookupShape))
            return null;
        List<string> body = [], unique = [], parents = [];
        foreach (var c in ApiSampleValues.BodyColumns(table))
        {
            string name = ApiSampleValues.Json(JsonNames.Camel(c.Name));
            if (c.Name.EqualsIgnoreCase(key.Name))
            {
                body.Add(name + ": 0");
                continue;
            }
            var foreign = table.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Any(r => r.EqualsIgnoreCase(c.Name)));
            if (c.IsNullable)
            {
                if (foreign is null && !c.IsInUniqueIndex)
                    body.Add(name + ": " + c.ValidExample(project, table.TableName));
                continue;
            }
            if (foreign is not null)
            {
                if (foreign.ReferencingColumns.Count != 1 || foreign.ReferencedTable.EqualsIgnoreCase(table.TableName)
                    || database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(foreign.ReferencedTable)) is not { } parent || RowOf(parent, database, project, depth + 1) is not { } row)
                    return null;
                parents.Add(name + ": " + row);
            }
            else if (c.IsInUniqueIndex && c.IsStringColumn)
            {
                if (c.RuleOf(project, table.TableName) is { Choices: not null } or { Shape: not TextShape.None })
                    return null;
                int length = c.CharacterLength is > 0 and < MaxUniqueLength ? c.CharacterLength : MaxUniqueLength;
                unique.Add(name + ": " + length);
            }
            else if (c.IsInUniqueIndex && !table.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && table.Indexes.Any(i => i.IsUnique && i.Columns.Any(x => x.EqualsIgnoreCase(c.DbName)) && i.Columns.Any(x => x.EqualsIgnoreCase(f.ReferencingColumns[0])))))
            {
                return null;   // a unique number or date on its own would repeat
            }
            else
            {
                string value = c.ValidExample(project, table.TableName);
                if (value == "null")
                    return null;
                body.Add(name + ": " + value);
            }
        }
        static string Object(List<string> parts) => parts.Count == 0 ? "{}" : "{ " + string.Join(", ", parts) + " }";
        return Object([
            "\"route\": " + ApiSampleValues.Json(ApiRequests.Route(table)), "\"key\": " + ApiSampleValues.Json(JsonNames.Camel(key.Name)),
            "\"body\": " + Object(body), "\"unique\": " + Object(unique), "\"parents\": " + Object(parents),
        ]);
    }

    public string LedgerKeyJson => JsonNames.Camel(Shape.Ledger.Key.Name);
    public string LedgerItemJson => JsonNames.Camel(Shape.Ledger.Item.Name);
}
