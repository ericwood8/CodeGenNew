using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Shipping;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Packing;

public static class PackingWords
{
    public const string HazardType = ProblemTypes.Prefix + "packing-hazard";
    public const string HazardTitle = "Hazardous goods not allowed";
    public const string Hazard = "A hazardous item cannot be packed in a unit that is marked not for hazardous goods, or in a unit inside one.";
    public const string HazardInside = "The unit holds hazardous goods, so it cannot be marked not for hazardous goods or moved into a unit that is.";
    public const string OverType = ProblemTypes.Prefix + "packing-over";
    public const string OverTitle = "More packed than shipped";
    public const string Over = "More of the shipment item would be packed than the shipment ships.";
    public const string WrongShipmentType = ProblemTypes.Prefix + "packing-wrong-shipment";
    public const string WrongShipmentTitle = "Wrong shipment";
    public const string WrongShipment = "The shipment item belongs to another shipment than the unit it is packed in.";
    public const string BelowType = ProblemTypes.Prefix + "packing-below";
    public const string BelowTitle = "Less than is packed";
    public const string Below = "The shipment item cannot ship less than is already packed of it.";
    public const string InvalidType = ProblemTypes.Prefix + "packing-invalid";
    public const string InvalidTitle = "Not a valid packing request";
    public const string NeedsShipment = "Give the shipment (shipment=) or the unit (unit=).";
    public const string NeedsShipmentOnly = "Give the shipment (shipment=).";
    public const string UnitMissing = "The unit does not exist.";
    public const string Untitled = "Packing list";
}

/// <summary> <c>PackingTables=Unit[:Content]</c> resolved: the unit table (a tree of <c>TreeTables</c>), its measures, its seal and its hazardous-goods flag, and the table of what each unit holds. <c>Forbids</c> is true when the
/// flag column reads "not for hazardous goods" (<c>NotForHazardous</c>) and false when it reads "allows hazardous goods" (<c>AllowsHazardous</c>). Each of the length, width and height is in the unit of <c>DimensionDivisor</c>
/// per cubic metre of the product of the three (1000000 for centimetres). <c>Shipped</c> is set when the contents point at a shipment item. </summary>
public sealed record PackingShape(
    TableModel Unit, ColumnModel Key, ColumnModel Parent, ColumnModel? Code, ColumnModel? UnitType, ColumnModel? Seal, ColumnModel? Weight, ColumnModel? Length, ColumnModel? Width, ColumnModel? Height, decimal DimensionDivisor,
    ColumnModel? Shipment, ColumnModel? Flag, bool Forbids,
    TableModel Content, ColumnModel ContentKey, ColumnModel ContentUnit, ColumnModel Quantity, ColumnModel? ShipmentItem, ColumnModel? Hazardous, ColumnModel? TempMin, ColumnModel? TempMax,
    PackingShipped? Shipped)
{
    public bool HasVolume => Length is not null && Width is not null && Height is not null;
}

/// <summary> The shipment item table a unit's contents point at (the item of a <c>ShipmentTables</c> entry): what each item ships, and the shipment and order line each belongs to. </summary>
public sealed record PackingShipped(ShipmentShape Shape);

/// <summary> A table seen as the content table of <c>PackingTables</c>. </summary>
public sealed record PackingContentOf(PackingShape Shape);

/// <summary> <c>PackingTables=HandlingUnit[:HandlingUnitItem]</c>: a unit (a pallet, a carton, a box, a container) that holds other units and goods, with a weight, a size, a seal number and a hazardous-goods flag; the unit table is
/// also a <c>TreeTables</c> table, which keeps a unit from holding itself or a unit already inside it. The content table says how much of which shipment item sits in a unit, and whether it is hazardous. A hazardous item is refused
/// in a unit marked not for hazardous goods and in any unit inside one (400); a unit that holds hazardous goods cannot be marked, or moved into a marked unit; the packed quantity of a shipment item is never more than the shipment ships
/// (400). <c>GET {id}/rollup</c> answers the weight, the volume and the contents of a unit with everything inside it, <c>GET packing-check?shipment=</c> compares what was shipped with what was packed, and
/// <c>GET packing-list?shipment=</c> is a page to print. </summary>
public static class PackingPlan
{
    public const string RollupRoute = "rollup";
    public const string ListRoute = "packing-list";
    public const string CheckRoute = "packing-check";

    public static readonly string[] CodeColumns = ["Code", "UnitCode", "Sscc", "SSCC", "Label"];
    public static readonly string[] TypeColumns = ["UnitType", "PackageType", "Type", "Kind"];
    public static readonly string[] SealColumns = ["SealNumber", "Seal", "SealNo"];
    public static readonly string[] WeightColumns = ["WeightKg", "GrossWeightKg", "Weight", "GrossWeight"];
    public static readonly string[] AllowsColumns = ["AllowsHazardous", "AllowHazardous", "HazardousAllowed"];
    public static readonly string[] ForbidsColumns = ["NotForHazardous", "NoHazardous", "ForbidsHazardous", "HazardousForbidden"];
    public static readonly string[] HazardousColumns = ["IsHazardous", "Hazardous", "DangerousGoods"];
    public static readonly string[] TempMinColumns = ["StorageTempMinC", "StorageTempMin", "MinTemperature", "TempMin"];
    public static readonly string[] TempMaxColumns = ["StorageTempMaxC", "StorageTempMax", "MaxTemperature", "TempMax"];
    public static readonly string[] QuantityColumns = ["Quantity", "Qty"];

    public sealed record Entry(string Unit, string Content);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.PackingTables).Select(p => new Entry(p[0], SettingParts.At(p, 1) ?? p[0] + "Item")).ToList();

    public static bool IsUnit(string table, ProjectSettings project) => Entries(project).Any(e => e.Unit.EqualsIgnoreCase(table));

    public static bool IsContent(string table, ProjectSettings project) => Entries(project).Any(e => e.Content.EqualsIgnoreCase(table));

    public static bool IsListed(string table, ProjectSettings project) => IsUnit(table, project) || IsContent(table, project);

    /// <summary> Whether the column is the quantity of a content table: a test never raises it, since no more is packed than is shipped. </summary>
    public static bool IsContentQuantity(string table, string column, ProjectSettings project) =>
        Entries(project).Any(e => e.Content.EqualsIgnoreCase(table)) && QuantityColumns.Any(q => q.EqualsIgnoreCase(column));

    /// <summary> Whether the column is a hazardous-goods flag of a unit or a content table: a test never flips it, since a flip can put a hazardous item in a unit marked against it. </summary>
    public static bool IsHazardColumn(string table, string column, ProjectSettings project) =>
        (IsContent(table, project) && HazardousColumns.Any(c => c.EqualsIgnoreCase(column))) || (IsUnit(table, project) && AllowsColumns.Concat(ForbidsColumns).Any(c => c.EqualsIgnoreCase(column)));

    public static IReadOnlyList<PackingShape> All(DatabaseModel database, ProjectSettings project) =>
        Entries(project).Select(e => Resolve(e, project, database, out _)).OfType<PackingShape>().ToList();

    public static PackingShape? ForUnit(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Unit.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, project, database, out _) : null;

    public static PackingShape? ForUnit(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForUnit(table, project, d) : null;

    public static PackingShape? ForItem(TableModel table, ProjectSettings project, DatabaseModel database) =>
        All(database, project).FirstOrDefault(s => s.Shipped?.Shape.Item.TableName.EqualsIgnoreCase(table.TableName) == true);

    public static PackingShape? ForItem(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForItem(table, project, d) : null;

    public static PackingShape? ForContent(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Content.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, project, database, out _) : null;

    public static PackingShape? ForContent(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForContent(table, project, d) : null;

    /// <summary> The shapes whose rows a write of <paramref name="table"/> can change: the table is the unit, its contents or a shipment item they point at. </summary>
    public static IReadOnlyList<PackingShape> Touching(TableModel table, ProjectSettings project, DatabaseModel database) =>
        All(database, project).Where(s => s.Unit.TableName.EqualsIgnoreCase(table.TableName) || s.Content.TableName.EqualsIgnoreCase(table.TableName)
            || s.Shipped?.Shape.Item.TableName.EqualsIgnoreCase(table.TableName) == true).ToList();

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (var entry in Entries(project))
        {
            Resolve(entry, project, database, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    public static PackingShape? Resolve(Entry entry, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        const string setting = "PackingTables";
        string syntax = $"{setting}={entry.Unit}[:{entry.Content}]";
        TableModel? Find(string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        if (Find(entry.Unit) is not { } unit || Find(entry.Content) is not { } content)
        {
            problem = $"{setting}: {entry.Unit} and {entry.Content} must be tables of the database ({syntax}).";
            return null;
        }
        if (unit.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } key] || content.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } contentKey])
        {
            problem = $"{setting}: {unit.TableName} and {content.TableName} each need a single whole-number key numbered by the database.";
            return null;
        }
        if (TreePlan.For(unit, project) is not { } tree)
        {
            problem = $"{setting}: {unit.TableName} must also be a tree table (TreeTables={unit.TableName}:Parent column), which keeps a unit from holding itself or a unit already inside it.";
            return null;
        }
        var quantity = QuantityColumns.Select(content.FindColumn).FirstOrDefault(c => c is { IsIntegerColumn: true, IsNullable: false });
        var contentUnit = content.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(unit.TableName))
            .Select(f => content.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true, IsNullable: false });
        if (quantity is null || contentUnit is null)
        {
            problem = $"{setting}: {content.TableName} needs a whole-number {QuantityColumns[0]} column that cannot be NULL and a key to {unit.TableName} that cannot be NULL ({syntax}).";
            return null;
        }
        if (new[] { unit, content }.Any(t => OwnedTable.OwnerColumn(t, project) is not null || OwnedTable.Through(t, project) is not null || TenantPlan.OwnedBy(t, project) is not null))
        {
            problem = $"{setting}: {unit.TableName} and {content.TableName} are limited to an owner or a tenant, which the packing routes do not read yet.";
            return null;
        }

        ColumnModel? Pick(TableModel t, string[] names, Func<ColumnModel, bool> kind) => names.Select(t.FindColumn).FirstOrDefault(c => c is not null && kind(c));
        static bool Number(ColumnModel c) => c.IsFractionalColumn || c.IsIntegerColumn;
        var allows = Pick(unit, AllowsColumns, c => c is { IsBooleanColumn: true, IsNullable: false });
        var forbids = allows is null ? Pick(unit, ForbidsColumns, c => c is { IsBooleanColumn: true, IsNullable: false }) : null;
        var length = unit.FindColumn(Dimension(unit, "Length", out decimal divisor));
        var width = unit.FindColumn(Dimension(unit, "Width", out _));
        var height = unit.FindColumn(Dimension(unit, "Height", out _));
        if (length is not { IsFractionalColumn: true } || width is not { IsFractionalColumn: true } || height is not { IsFractionalColumn: true })
            length = width = height = null;

        // the contents point at a shipment item when one of their keys goes to the item table of a ShipmentTables entry
        var shipped = ShipmentPlan.All(database, project).Where(s => content.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(s.Item.TableName)))
            .Select(s => new PackingShipped(s)).FirstOrDefault();
        var shipmentItem = shipped is null ? null : content.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(shipped.Shape.Item.TableName))
            .Select(f => content.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true });
        if (shipmentItem is null)
            shipped = null;
        else if (shipped!.Shape.Quantity.CSharpBase() != quantity.CSharpBase())
        {
            problem = $"{setting}: {content.TableName}.{quantity.Name} and {shipped.Shape.Item.TableName}.{shipped.Shape.Quantity.Name} must be of one type.";
            return null;
        }
        var shipment = unit.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && shipped is not null && f.ReferencedTable.EqualsIgnoreCase(shipped.Shape.Shipment.TableName))
            .Select(f => unit.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true });
        return new PackingShape(unit, key, tree.Parent, Pick(unit, CodeColumns, c => c.IsStringColumn), Pick(unit, TypeColumns, c => c.IsStringColumn), Pick(unit, SealColumns, c => c.IsStringColumn),
            Pick(unit, WeightColumns, Number), length, width, height, divisor, shipment, allows ?? forbids, allows is null,
            content, contentKey, contentUnit, quantity, shipmentItem, Pick(content, HazardousColumns, c => c is { IsBooleanColumn: true, IsNullable: false }),
            Pick(content, TempMinColumns, Number), Pick(content, TempMaxColumns, Number), shipped);
    }

    // the column of a size and what one cubic metre is in its unit: LengthCm (a million), LengthMm (a billion), LengthM or Length (one)
    private static string Dimension(TableModel unit, string word, out decimal divisor)
    {
        foreach (var (suffix, scale) in new[] { ("Cm", 1_000_000m), ("Mm", 1_000_000_000m), ("M", 1m), ("", 1m) })
            if (unit.FindColumn(word + suffix) is not null)
            {
                divisor = scale;
                return word + suffix;
            }
        divisor = 1m;
        return word;
    }
}
