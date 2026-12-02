using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Units;

public static class UnitWords
{
    public const string QuantityType = ProblemTypes.Prefix + "unit-quantity";
    public const string QuantityTitle = "Quantity of the base unit";
    public const string Quantity = "A unit holds more than zero of the base unit.";
    public const string BaseQuantityType = ProblemTypes.Prefix + "unit-base-quantity";
    public const string BaseQuantityTitle = "Base unit quantity";
    public const string BaseQuantity = "The base unit holds exactly 1 of itself.";
    public const string TakenType = ProblemTypes.Prefix + "unit-taken";
    public const string TakenTitle = "Unit already recorded";
    public const string Taken = "This item already has that unit.";
    public const string BaseTakenType = ProblemTypes.Prefix + "unit-base-taken";
    public const string BaseTakenTitle = "Base unit already recorded";
    public const string BaseTaken = "This item already has a base unit.";
    public const string InvalidType = ProblemTypes.Prefix + "unit-invalid";
    public const string InvalidTitle = "Not a valid unit conversion";
    public const string NeedsConvert = "Give the item (item=), the unit the quantity is in (from=), the unit to convert to (to=) and the quantity (quantity=).";
    public const string UnknownType = ProblemTypes.Prefix + "unit-unknown";
    public const string UnknownTitle = "Unit not known for the item";
    public const string Unknown = "The item does not have that unit.";
    public const string FractionType = ProblemTypes.Prefix + "unit-fraction";
    public const string FractionTitle = "Not a whole number";
    public const string GtinType = ProblemTypes.Prefix + "unit-gtin-taken";
    public const string GtinTitle = "GTIN already used";
    public const string Gtin = "That GTIN belongs to another item.";
    public const string LineType = ProblemTypes.Prefix + "unit-line-quantity";
    public const string LineTitle = "Quantity in the unit";
    public const string Line = "Give the quantity in the unit (UnitQuantity) when a unit is chosen.";
    public const string Fraction ="That is not a whole number of the unit, and the item is not sold in fractions.";
}

/// <summary> <c>UnitTables=ItemUnit</c> resolved: the table of the pack levels of an item (the item, the unit, how many of the base unit one holds and, optionally, which one is the base unit), the unit table with its text code,
/// and the item column that says whether the item can be sold in fractions. </summary>
public sealed record UnitShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Unit, TableModel ItemTable, ColumnModel ItemKey, ColumnModel? Fractions, TableModel UnitTable, ColumnModel UnitKey,
    ColumnModel UnitCode, ColumnModel? UnitName, ColumnModel Quantity, ColumnModel? Base, ColumnModel? Gtin = null, ColumnModel? Price = null, Traceability.IdentifierShape? Identifier = null);

/// <summary> <c>UnitLineTables=SalesOrderLine</c> resolved: a line table with a key to the item, an optional key to the unit, the quantity in that unit (<see cref="Entered"/>) and the quantity of the base unit the line stores. </summary>
public sealed record UnitLineShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Unit, ColumnModel Quantity, ColumnModel Entered, UnitShape Pack, ColumnModel? Price = null, ColumnModel? PerUnit = null, IReadOnlyList<UnitHop>? Via = null);

/// <summary> One step from a line to the table that holds its item: the key to follow on the table it starts from, and the table and key it reaches. </summary>
public sealed record UnitHop(ColumnModel Fk, TableModel Target, ColumnModel TargetKey);

/// <summary> Units of measure and pack conversions (item 55). <c>UnitTables=ItemUnit</c> refuses a unit that holds nothing (400), a base unit that does not hold exactly 1 (400), a unit recorded twice for an item (409) and a second
/// base unit (409), and gives the table <c>GET convert?item=&amp;from=&amp;to=&amp;quantity=</c>: the quantity in the other unit, refused when it is not a whole number and the item is not sold in fractions. </summary>
public static class UnitPlan
{
    public const string ConvertRoute = "convert";

    public static readonly string[] QuantityColumns = ["BaseQuantity", "QuantityPerUnit", "Quantity", "ConversionFactor", "Factor"];
    public static readonly string[] BaseColumns = ["IsBase", "IsBaseUnit", "BaseUnit"];
    public static readonly string[] FractionColumns = ["IsDecimalAllowed", "AllowDecimal", "AllowFractions", "IsFractional"];
    public static readonly string[] CodeColumns = ["Code", "UnitCode", "Abbreviation"];
    public static readonly string[] NameColumns = ["Name", "Description", "Title"];
    public static readonly string[] GtinColumns = ["Gtin", "Barcode", "Ean"];
    public static readonly string[] PriceColumns = ["ListPrice", "UnitPrice", "Price"];

    public static bool IsListed(string table, ProjectSettings project) => project.UnitTables.Any(t => t.EqualsIgnoreCase(table));

    public static UnitShape? For(TableModel table, ProjectSettings project, DatabaseModel database) => IsListed(table.TableName, project) ? Resolve(table, project, database, out _) : null;

    public static UnitShape? For(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? For(table, project, d) : null;

    public static IEnumerable<UnitShape> All(DatabaseModel database, ProjectSettings project) => database.Tables.Select(t => For(t, project, database)).OfType<UnitShape>();

    public static readonly string[] LineQuantityColumns = ["Quantity", "Qty", "OrderQuantity"];
    public static readonly string[] EnteredColumns = ["UnitQuantity", "EnteredQuantity", "QuantityInUnit"];
    public static readonly string[] LinePriceColumns = ["UnitPrice", "ItemPrice", "Price"];
    public static readonly string[] PerUnitColumns = ["PackPrice", "PricePerUnit", "UnitPackPrice"];

    public static bool IsLine(string table, ProjectSettings project) => project.UnitLineTables.Any(t => t.EqualsIgnoreCase(table));

    public static UnitLineShape? ForLine(TableModel table, ProjectSettings project, DatabaseModel database) => IsLine(table.TableName, project) ? ResolveLine(table, project, database, out _) : null;

    public static UnitLineShape? ForLine(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForLine(table, project, d) : null;

    public static IEnumerable<UnitLineShape> AllLines(DatabaseModel database, ProjectSettings project) => database.Tables.Select(t => ForLine(t, project, database)).OfType<UnitLineShape>();

    public static UnitLineShape? ResolveLine(TableModel table, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        const string setting = "UnitLineTables";
        var pack = All(database, project).FirstOrDefault();
        var via = new List<UnitHop>();
        var item = pack is null ? null : DirectItem(table, pack) ?? FindItem(table, pack, database, via);
        var unit = pack is null ? null : table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(pack.UnitTable.TableName)).Select(f => table.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true, IsNullable: true });
        var quantity = Pick(table, LineQuantityColumns, c => (c.IsFractionalColumn || c.IsIntegerColumn) && !c.IsNullable);
        var entered = Pick(table, EnteredColumns, c => c.IsFractionalColumn && c.IsNullable);
        if (pack is null || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } key] || item is null || unit is null || quantity is null || entered is null)
        {
            problem = $"{setting}: {table.TableName} needs UnitTables, a single whole-number key numbered by the database, a key to the item table, a key to the unit table that can be NULL, a quantity that cannot be NULL and a UnitQuantity (a decimal that can be NULL).";
            return null;
        }
        if (Limited(table, project))
        {
            problem = $"{setting}: {table.TableName} is limited to an owner or a tenant, which the unit rules do not read yet.";
            return null;
        }
        var perUnit = Pick(table, PerUnitColumns, c => (c.IsFractionalColumn || c.IsMoneyColumn) && c.IsNullable);
        var price = perUnit is null ? null : Pick(table, LinePriceColumns, c => (c.IsFractionalColumn || c.IsMoneyColumn) && !c.IsNullable);
        return new UnitLineShape(table, key, item, unit, quantity, entered, pack, price, price is null ? null : perUnit, via.Count == 0 ? null : via);
    }

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (string name in project.UnitTables)
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name)) is not { } table)
                problems.Add($"UnitTables: {name} is not a table of the database.");
            else if (Resolve(table, project, database, out string? problem) is null && problem is not null)
                problems.Add(problem);
        }
        foreach (string name in project.UnitLineTables)
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name)) is not { } table)
                problems.Add($"UnitLineTables: {name} is not a table of the database.");
            else if (ResolveLine(table, project, database, out string? problem) is null && problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    private static ColumnModel? DirectItem(TableModel table, UnitShape pack) =>
        table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(pack.ItemTable.TableName)).Select(f => table.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true, IsNullable: false });

    /// <summary> A line that has no key to the item (a shipment item, the contents of a handling unit) reaches it through the lines it points at, up to two steps; <paramref name="via"/> receives the steps and the result is the item column of the last table. </summary>
    private static ColumnModel? FindItem(TableModel table, UnitShape pack, DatabaseModel database, List<UnitHop> via)
    {
        foreach (var first in Hops(table, database))
        {
            if (DirectItem(first.Target, pack) is { } item)
            {
                via.Add(first);
                return item;
            }
        }
        foreach (var first in Hops(table, database))
            foreach (var second in Hops(first.Target, database))
                if (DirectItem(second.Target, pack) is { } item)
                {
                    via.Add(first);
                    via.Add(second);
                    return item;
                }
        return null;
    }

    private static IEnumerable<UnitHop> Hops(TableModel table, DatabaseModel database) =>
        table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && table.FindColumn(f.ReferencingColumns[0]) is { IsIntegerColumn: true, IsNullable: false })
            .Select(f => (Fk: table.FindColumn(f.ReferencingColumns[0])!, Target: database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(f.ReferencedTable))))
            .Where(x => x.Target is { PrimaryKeyColumns: [{ IsIntegerColumn: true }] } && !x.Target.TableName.EqualsIgnoreCase(table.TableName))
            .Select(x => new UnitHop(x.Fk, x.Target!, x.Target!.PrimaryKeyColumns[0]));

    private static bool Limited(TableModel t, ProjectSettings project) => OwnedTable.OwnerColumn(t, project) is not null || OwnedTable.Through(t, project) is not null || TenantPlan.OwnedBy(t, project) is not null;

    private static ColumnModel? Pick(TableModel t, string[] names, Func<ColumnModel, bool> kind) => names.Select(t.FindColumn).FirstOrDefault(c => c is not null && kind(c));

    /// <summary> Whether a unit table is the one a foreign key names: a single whole-number key and a text code. </summary>
    private static bool IsUnitTable(TableModel t) => t.PrimaryKeyColumns is [{ IsIntegerColumn: true }] && Pick(t, CodeColumns, c => c.IsStringColumn) is not null;

    public static UnitShape? Resolve(TableModel table, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        const string setting = "UnitTables";
        TableModel? Find(string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        var fks = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && table.FindColumn(f.ReferencingColumns[0]) is { IsIntegerColumn: true, IsNullable: false }).ToList();
        var unitFk = fks.Where(f => Find(f.ReferencedTable) is { } t && IsUnitTable(t))
            .OrderByDescending(f => f.ReferencedTable.ContainsIgnoreCase("Unit") || f.ReferencedTable.ContainsIgnoreCase("Measure")).FirstOrDefault();
        var itemFk = fks.FirstOrDefault(f => f != unitFk && Find(f.ReferencedTable) is { PrimaryKeyColumns: [{ IsIntegerColumn: true }] });
        var quantity = Pick(table, QuantityColumns, c => (c.IsFractionalColumn || c.IsIntegerColumn) && !c.IsNullable);
        if (table.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } key] || unitFk is null || itemFk is null || quantity is null
            || Find(unitFk.ReferencedTable) is not { } unitTable || Find(itemFk.ReferencedTable) is not { } itemTable)
        {
            problem = $"{setting}: {table.TableName} needs a single whole-number key numbered by the database, a key to an item table, a key to a unit table that has a text Code and a quantity of the base unit that cannot be NULL.";
            return null;
        }
        if (Limited(table, project) || Limited(unitTable, project))
        {
            problem = $"{setting}: {table.TableName} and {unitTable.TableName} are limited to an owner or a tenant, which the unit rules do not read yet.";
            return null;
        }
        return new UnitShape(table, key, table.FindColumn(itemFk.ReferencingColumns[0])!, table.FindColumn(unitFk.ReferencingColumns[0])!, itemTable, itemTable.PrimaryKeyColumns[0], Pick(itemTable, FractionColumns, c => c.IsBooleanColumn),
            unitTable, unitTable.PrimaryKeyColumns[0], Pick(unitTable, CodeColumns, c => c.IsStringColumn)!, Pick(unitTable, NameColumns, c => c.IsStringColumn), quantity, Pick(table, BaseColumns, c => c.IsBooleanColumn && !c.IsNullable),
            Pick(table, GtinColumns, c => c.IsStringColumn), Pick(itemTable, PriceColumns, c => c.IsFractionalColumn || c.IsMoneyColumn),
            project.IdentifierTables.Select(name => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name))).OfType<TableModel>().Select(t => Traceability.TracePlan.ResolveIdentifier(t, project, out _)).FirstOrDefault(s => s is not null && s.Item.Name == table.FindColumn(itemFk.ReferencingColumns[0])!.Name && s.Value is not null));
    }
}
