using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Stock;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Traceability;

public static class TraceWords
{
    public const string InvalidType = ProblemTypes.Prefix + "trace-invalid";
    public const string InvalidTitle = "Not a valid trace request";
    public const string TakenType = ProblemTypes.Prefix + "identifier-taken";
    public const string TakenTitle = "Identifier already used";
    public const string Taken = "That identifier is already used by an item: a scheme and a value belong to one row.";
    public const string WrongLotType = ProblemTypes.Prefix + "serial-wrong-lot";
    public const string WrongLotTitle = "Wrong lot";
    public const string WrongLot = "The lot does not exist, or is a lot of another item.";
    public const string NeedsLookup = "Give the value (value=), and the scheme (scheme=) if you know it.";
    public const string NeedsPick = "Give the item (item=) and a quantity above zero (quantity=).";
    public const string NoIdentifier = "No item has that identifier.";
    public const string NoLot = "There is no such lot.";
    public const string NoItem = "There is no such item.";
    public const string UnknownLot = "The lot does not exist.";
}

/// <summary> A table that moves stock by lot: its lot, item, kind and quantity columns. A line counts toward what is on hand when its kind is one of <see cref="TracePlan.OnHandKinds"/>. </summary>
public sealed record LotLedger(TableModel Table, ColumnModel Key, ColumnModel Lot, ColumnModel Item, ColumnModel Kind, ColumnModel Quantity, ColumnModel? Stamp, ColumnModel? Reference);

/// <summary> The table of serial numbers: each names its item, may name a lot, has a status and may name the document line that sold it. </summary>
public sealed record LotSerial(TableModel Table, ColumnModel Key, ColumnModel Lot, ColumnModel Item, ColumnModel Serial, ColumnModel? Status, ColumnModel? SaleLine);

/// <summary> <c>LotTables=Lot[:SerialNumber]</c> resolved: the lot table (item, number, manufacture and best-before dates), every ledger table that names a lot, and the optional serial table. </summary>
public sealed record LotShape(TableModel Lot, ColumnModel Key, ColumnModel Item, ColumnModel Number, ColumnModel? Made, ColumnModel? BestBefore, TableModel ItemTable, ColumnModel ItemKey,
    IReadOnlyList<LotLedger> Ledgers, LotSerial? Serial);

/// <summary> A table seen as the serial table of <c>LotTables</c>. </summary>
public sealed record LotSerialOf(LotShape Shape);

/// <summary> <c>IdentifierTables=ItemIdentifier</c> resolved: the table of identifiers (a scheme and a value) each of which names an item. </summary>
public sealed record IdentifierShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Scheme, ColumnModel Value);

/// <summary> Lots, serial numbers and item identifiers (item 42). <c>LotTables=Lot[:SerialNumber]</c> gives the lot table <c>GET {id}/trace</c> (every ledger line that moved the lot and every serial of it, for a recall) and
/// <c>GET pick?item=&amp;quantity=</c> (the lots to take from, the first to expire first); a serial row must name a lot of its own item (400). <c>IdentifierTables=ItemIdentifier</c> gives the table
/// <c>GET identify?value=&amp;scheme=</c> and refuses a scheme and value that another row holds (409). </summary>
public static class TracePlan
{
    public const string TraceRoute = "trace";
    public const string PickRoute = "pick";
    public const string LookupRoute = "identify";

    public static readonly string[] NumberColumns = ["LotNumber", "BatchNumber", "Lot", "Batch", "Number", "Code"];
    public static readonly string[] MadeColumns = ["ManufacturedOn", "ProducedOn", "ManufactureDate", "MadeOn"];
    public static readonly string[] BestBeforeColumns = ["BestBefore", "BestBeforeDate", "ExpiresOn", "ExpiryDate", "UseBy"];
    public static readonly string[] SerialColumns = ["Serial", "SerialNumber", "SerialNo"];
    public static readonly string[] StatusColumns = ["Status", "State"];
    public static readonly string[] StampColumns = ["OccurredOn", "CreatedOn", "MovedOn", "At"];
    public static readonly string[] SchemeColumns = ["SchemeCode", "Scheme", "IdentifierType", "IdentifierScheme", "Type"];
    public static readonly string[] ValueColumns = ["IdentifierValue", "Value", "Identifier", "Code"];

    /// <summary> The ledger kinds that change what is on hand (the holds a reservation makes do not). </summary>
    public static readonly string[] OnHandKinds = [StockPlan.Receipt, StockPlan.Sale, StockPlan.Return, StockPlan.Adjustment, StockPlan.TransferIn, StockPlan.TransferOut];

    public sealed record Entry(string Lot, string? Serial);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) => SettingParts.Items(project.LotTables).Select(p => new Entry(p[0], SettingParts.At(p, 1))).ToList();

    public static bool IsLot(string table, ProjectSettings project) => Entries(project).Any(e => e.Lot.EqualsIgnoreCase(table));

    public static bool IsSerial(string table, ProjectSettings project) => Entries(project).Any(e => e.Serial?.EqualsIgnoreCase(table) == true);

    public static bool IsIdentifier(string table, ProjectSettings project) => project.IdentifierTables.Any(t => t.EqualsIgnoreCase(table));

    public static bool IsListed(string table, ProjectSettings project) => IsLot(table, project) || IsSerial(table, project) || IsIdentifier(table, project);

    public static IReadOnlyList<LotShape> All(DatabaseModel database, ProjectSettings project) =>
        Entries(project).Select(e => Resolve(e, project, database, out _)).OfType<LotShape>().ToList();

    public static LotShape? ForLot(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Lot.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, project, database, out _) : null;

    public static LotShape? ForLot(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForLot(table, project, d) : null;

    public static LotShape? ForSerial(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Serial?.EqualsIgnoreCase(table.TableName) == true) is { } entry ? Resolve(entry, project, database, out _) : null;

    public static LotShape? ForSerial(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForSerial(table, project, d) : null;

    public static IdentifierShape? ForIdentifier(TableModel table, ProjectSettings project, DatabaseModel database) =>
        IsIdentifier(table.TableName, project) ? ResolveIdentifier(table, project, out _) : null;

    public static IdentifierShape? ForIdentifier(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForIdentifier(table, project, d) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (var entry in Entries(project))
        {
            Resolve(entry, project, database, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        foreach (string name in project.IdentifierTables)
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name)) is not { } table)
                problems.Add($"IdentifierTables: {name} is not a table of the database.");
            else
            {
                ResolveIdentifier(table, project, out string? problem);
                if (problem is not null)
                    problems.Add(problem);
            }
        }
        return problems;
    }

    private static bool Limited(TableModel t, ProjectSettings project) => OwnedTable.OwnerColumn(t, project) is not null || OwnedTable.Through(t, project) is not null || TenantPlan.OwnedBy(t, project) is not null;

    private static ColumnModel? Pick(TableModel t, string[] names, Func<ColumnModel, bool> kind) => names.Select(t.FindColumn).FirstOrDefault(c => c is not null && kind(c));

    private static ColumnModel? Link(TableModel t, string referenced) =>
        t.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(referenced)).Select(f => t.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true });

    public static LotShape? Resolve(Entry entry, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        const string setting = "LotTables";
        string syntax = $"{setting}={entry.Lot}[:{entry.Serial ?? "SerialNumber"}]";
        TableModel? Find(string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        if (Find(entry.Lot) is not { } lot || (entry.Serial is not null && Find(entry.Serial) is null))
        {
            problem = $"{setting}: {entry.Lot}{(entry.Serial is null ? "" : " and " + entry.Serial)} must be tables of the database ({syntax}).";
            return null;
        }
        if (lot.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } key])
        {
            problem = $"{setting}: {lot.TableName} needs a single whole-number key numbered by the database.";
            return null;
        }
        var number = Pick(lot, NumberColumns, c => c.IsStringColumn);
        var itemLink = lot.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1).Select(f => (Column: lot.FindColumn(f.ReferencingColumns[0]), f.ReferencedTable))
            .FirstOrDefault(x => x.Column is { IsIntegerColumn: true, IsNullable: false } && !x.ReferencedTable.EqualsIgnoreCase(lot.TableName));
        if (number is null || itemLink.Column is null || Find(itemLink.ReferencedTable) is not { } itemTable || itemTable.PrimaryKeyColumns is not [{ IsIntegerColumn: true } itemKey])
        {
            problem = $"{setting}: {lot.TableName} needs a text lot number ({NumberColumns[0]}) and a whole-number key to its item that cannot be NULL ({syntax}).";
            return null;
        }
        var ledgers = new List<LotLedger>();
        foreach (var table in database.Tables.Where(t => !t.TableName.EqualsIgnoreCase(lot.TableName) && !t.TableName.EqualsIgnoreCase(entry.Serial ?? "")))
        {
            if (Link(table, lot.TableName) is not { } lotColumn || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } ledgerKey]
                || table.FindColumn(StockPlan.KindName) is not { IsStringColumn: true } kind || table.FindColumn(StockPlan.QuantityName) is not { IsIntegerColumn: true } quantity
                || Link(table, itemTable.TableName) is not { } ledgerItem)
                continue;
            ledgers.Add(new LotLedger(table, ledgerKey, lotColumn, ledgerItem, kind, quantity, Pick(table, StampColumns, c => c.IsDateColumn), Pick(table, [StockPlan.ReferenceName], c => c.IsStringColumn)));
        }
        LotSerial? serial = null;
        if (entry.Serial is not null)
        {
            var table = Find(entry.Serial)!;
            var serialItem = Link(table, itemTable.TableName);
            var serialLot = Link(table, lot.TableName);
            var serialColumn = Pick(table, SerialColumns, c => c.IsStringColumn);
            if (table.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } serialKey] || serialItem is null || serialLot is null || serialColumn is null)
            {
                problem = $"{setting}: {table.TableName} needs a single whole-number key numbered by the database, a key to {itemTable.TableName}, a key to {lot.TableName} and a text serial ({syntax}).";
                return null;
            }
            var saleLine = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1).Select(f => table.FindColumn(f.ReferencingColumns[0]))
                .FirstOrDefault(c => c is { IsIntegerColumn: true } && c.Name != serialItem.Name && c.Name != serialLot.Name);
            serial = new LotSerial(table, serialKey, serialLot, serialItem, serialColumn, Pick(table, StatusColumns, c => c.IsStringColumn), saleLine);
        }
        var restricted = new[] { lot }.Concat(ledgers.Select(l => l.Table)).Concat(serial is null ? [] : [serial.Table]);
        if (restricted.Any(t => Limited(t, project)))
        {
            problem = $"{setting}: {lot.TableName}, its ledgers and its serials are limited to an owner or a tenant, which the lot routes do not read yet.";
            return null;
        }
        return new LotShape(lot, key, itemLink.Column, number, Pick(lot, MadeColumns, c => c.IsDateColumn), Pick(lot, BestBeforeColumns, c => c.IsDateColumn), itemTable, itemKey, ledgers, serial);
    }

    public static IdentifierShape? ResolveIdentifier(TableModel table, ProjectSettings project, out string? problem)
    {
        problem = null;
        const string setting = "IdentifierTables";
        var item = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1).Select(f => table.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true, IsNullable: false });
        var scheme = Pick(table, SchemeColumns, c => c is { IsStringColumn: true, IsNullable: false });
        var value = Pick(table, ValueColumns, c => c is { IsStringColumn: true, IsNullable: false });
        if (table.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } key] || item is null || scheme is null || value is null)
        {
            problem = $"{setting}: {table.TableName} needs a single whole-number key numbered by the database, a key to its item, and a scheme ({SchemeColumns[0]}) and a value ({ValueColumns[0]}) that are text and cannot be NULL.";
            return null;
        }
        if (Limited(table, project))
        {
            problem = $"{setting}: {table.TableName} is limited to an owner or a tenant, which the lookup route does not read yet.";
            return null;
        }
        return new IdentifierShape(table, key, item, scheme, value);
    }
}
