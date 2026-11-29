using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Manufacturer;

/// <summary> What the generated tests of <c>ManufacturerNumberTables</c> send: a product row and a row of old numbers, each with an example value for every column that must have one.
/// The tests fill the manufacturer code, the catalog number, the link and the number value themselves. <c>NumberBody</c> is null when there is no numbers table the tests can fill. </summary>
public sealed record ManufacturerTestPlan(ManufacturerNumberShape Shape, string ProductBody, string? NumberBody)
{
    /// <summary> The length of every value the tests store: two characters and a tag of eight. </summary>
    public const int ValueLength = 10;

    /// <summary> The plan of the first product table the tests can fill, or null. </summary>
    public static ManufacturerTestPlan? For(DatabaseModel database, ProjectSettings project)
    {
        foreach (var entry in ManufacturerNumberPlan.Entries(project).OrderBy(e => e.Product, StringComparer.OrdinalIgnoreCase))
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Product)) is not { } table || ManufacturerNumberPlan.For(table, project, database) is not { } shape)
                continue;
            if (!shape.Key.IsIdentity || !Fits(shape.Maker) || !Fits(shape.Number))
                continue;
            if (Body(shape.Product, project, Given(shape.Tenant, shape.Maker, shape.Number)) is { } product)
                return new ManufacturerTestPlan(shape, product, NumberRow(shape, project));
        }
        return null;
    }

    /// <summary> The body of a row of old numbers, or null when the tests cannot fill one. </summary>
    public static string? NumberRow(ManufacturerNumberShape shape, ProjectSettings project) =>
        shape.Numbers is { } numbers && numbers.PrimaryKeyColumns is [{ IsIdentity: true }] && Fits(shape.Value!) ? Body(numbers, project, Given(shape.NumberTenant, shape.Link!, shape.Value!)) : null;

    // the columns the test or the API fills: the tenant column is sent as 0 and the API puts the caller's tenant there
    private static List<ColumnModel> Given(ColumnModel? tenant, params ColumnModel[] filled) => tenant is null ? [.. filled] : [.. filled, tenant];

    public static bool Fits(ColumnModel column) => column.CharacterLength <= 0 || column.CharacterLength >= ValueLength;

    private static string? Body(TableModel table, ProjectSettings project, IReadOnlyList<ColumnModel> filled)
    {
        var parts = new List<string>();
        foreach (var c in ApiSampleValues.BodyColumns(table))
        {
            bool shared = c.IsInUniqueIndex || table.ForeignKeys.Any(f => f.ReferencingColumns.Any(r => r.EqualsIgnoreCase(c.Name)));
            string value = c.IsPrimaryKey ? "0"
                : filled.Any(f => f.Name.EqualsIgnoreCase(c.Name)) ? c.IsStringColumn ? "\"\"" : "0"
                : shared ? c.IsNullable ? "null" : ""
                : c.ValidExample(project, table.TableName);
            if (value.Length == 0 || (value == "null" && !c.IsNullable))
                return null;
            parts.Add(ApiSampleValues.Json(JsonNames.Camel(c.Name)) + ": " + value);
        }
        return "{ " + string.Join(", ", parts) + " }";
    }
}
