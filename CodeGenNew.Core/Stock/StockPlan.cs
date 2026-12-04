using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Stock;

public static class StockWords
{
    public const string InvalidType = ProblemTypes.Prefix + "stock-invalid";
    public const string InvalidTitle = "Not a valid stock request";
    public const string ShortType = ProblemTypes.Prefix + "insufficient-stock";
    public const string ShortTitle = "Not enough stock";
    public const string ClosedType = ProblemTypes.Prefix + "reservation-closed";
    public const string ClosedTitle = "Reservation closed";
    public const string UnknownType = ProblemTypes.Prefix + "stock-unknown";
    public const string UnknownTitle = "No such stock row";
    public const string ManagedType = ProblemTypes.Prefix + "stock-managed";
    public const string ManagedTitle = "Stock is kept by the ledger";
    public const string BelowReservedType = ProblemTypes.Prefix + "stock-below-reserved";
    public const string BelowReservedTitle = "Count below what is reserved";
    public const string ConflictType = ProblemTypes.Prefix + "stock-conflict";
    public const string ConflictTitle = "Stock changed";

    public const string NeedsItem = "Give the item (item=).";
    public const string ItemMissing = "The item does not exist.";
    public const string ItemUnknown = "There is no stock row for that item.";
    public const string QuantityPositive = "The quantity must be a whole number above zero.";
    public const string CountNeeded = "Give the counted quantity (counted), zero or more.";
    public const string KindBad = "The kind must be receipt or return.";
    public const string MinutesBad = "The minutes a hold lasts must be above zero.";
    public const string ShortStock = "There is not enough stock available.";
    public const string ReservationMissing = "The reservation does not exist.";
    public const string ReservationClosed = "The reservation is no longer held: it was committed, released or has expired.";
    public const string ReservationInconsistent = "The stock level does not hold that reservation.";
    public const string BelowReserved = "The count is below what is reserved.";
    public const string Conflict = "The stock changed while it was counted: count again.";
    public const string Managed = "The quantity on hand and the quantity reserved change through the stock routes (receive, reserve, commit, release, adjust), not by editing the level.";
    public const string InUse = "A stock level that still has stock or reservations cannot be deleted.";

    // stock per location (StockLocationTables)
    public const string NeedsLocation = "Give the location (location=).";
    public const string LocationMissing = "The location does not exist.";
    public const string LocationUnknown = "There is no such item or location.";
    public const string NeedsTarget = "Give the location the stock moves to (to), another than the one it leaves.";
    public const string LotBad = "The lot does not exist, or is a lot of another item.";
    public const string RangeBad = "The minimum, the reorder quantity and the lead time cannot be below zero, and the maximum cannot be below the minimum.";
}

/// <summary> The ledger of a stock table: every change of the level is a row of it. </summary>
public sealed record StockLedgerShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Kind, ColumnModel Quantity, ColumnModel Stamp, ColumnModel? Reference, ColumnModel? Expires);

/// <summary> The holds of a stock table: a quantity held for a buyer until it is committed, released or expires. </summary>
public sealed record StockReservationShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Quantity, ColumnModel Status, ColumnModel Created, ColumnModel Expires, ColumnModel? Resolved, ColumnModel? Reference);

/// <summary> <c>StockTables=Table[:ItemColumn[:OnHandColumn[:ReservedColumn[:LedgerTable[:ReservationTable[:ReorderColumn]]]]]]</c>: a stock level table (a row for each item with what is on hand and what is reserved), the append-only ledger that explains it
/// and the table of holds. The quantities change only through the routes of the ledger table (receive, reserve, commit, release, expire, adjust); each of them moves the level with one guarded update, so two buyers never take the last item. </summary>
public sealed record StockShape(TableModel Level, ColumnModel Key, ColumnModel Item, ColumnModel OnHand, ColumnModel Reserved, ColumnModel? Reorder, TableModel ItemTable, ColumnModel ItemKey, StockLedgerShape Ledger, StockReservationShape Reservation,
    StockPlaceShape? Place = null)
{
    /// <summary> The C# type of the quantities (<c>int</c> or <c>long</c>). </summary>
    public string QuantityType => OnHand.CSharpBase();
}

/// <summary> Where the stock is (<c>StockLocationTables</c>): the location column of the level, the ledger and the holds, the table of locations, and the optional columns of the level (the maximum, the quantity to order and the lead time in days)
/// and of the ledger (the value the two rows of a transfer share, and the lot). The minimum is <see cref="StockShape.Reorder"/>. </summary>
public sealed record StockPlaceShape(ColumnModel Level, ColumnModel Ledger, ColumnModel Hold, TableModel Table, ColumnModel Key, ColumnModel? Maximum, ColumnModel? OrderQuantity, ColumnModel? LeadTime, ColumnModel? TransferGroup,
    StockLotShape? Lot = null);

/// <summary> The lot a ledger row may name: the ledger's column, the table of lots, its key and its item column (null when the lots are not kept by item). </summary>
public sealed record StockLotShape(ColumnModel Ledger, TableModel Table, ColumnModel Key, ColumnModel? Item);

/// <summary> The shape of a ledger table of <c>StockTables</c>: the whole stock it belongs to. </summary>
public sealed record StockLedgerOf(StockShape Stock);

public static class StockPlan
{
    public const string DefaultItem = "ItemId";
    public const string DefaultOnHand = "OnHand";
    public const string DefaultReserved = "Reserved";
    public const string DefaultReorder = "ReorderLevel";
    public const string KindName = "Kind";
    public const string QuantityName = "Quantity";
    public const string ReferenceName = "Reference";
    public const string ExpiresName = "ExpiresOn";
    public const string StatusName = "Status";
    public const string ResolvedName = "ResolvedOn";
    public const string DefaultLocation = "LocationId";
    public const string DefaultMinimum = "MinQuantity";

    public const string Receipt = "receipt";
    public const string Sale = "sale";
    public const string Return = "return";
    public const string Adjustment = "adjustment";
    public const string Reservation = "reservation";
    public const string Release = "release";
    public const string TransferOut = "transfer-out";
    public const string TransferIn = "transfer-in";

    public const string Held = "held";
    public const string Committed = "committed";
    public const string Released = "released";
    public const string Expired = "expired";

    public const string AvailableRoute = "available";
    public const string LowRoute = "low";
    public const string CheckRoute = "check";
    public const string ReceiveRoute = "receive";
    public const string ReserveRoute = "reserve";
    public const string CommitRoute = "commit";
    public const string ReleaseRoute = "release";
    public const string ExpireRoute = "expire";
    public const string AdjustRoute = "adjust";
    public const string TransferRoute = "transfer";

    /// <summary> One entry of <c>StockTables</c>, or of <c>StockLocationTables</c> when <c>Location</c> is set. </summary>
    public sealed record Entry(string Level, string Item, string OnHand, string Reserved, string Ledger, string ReservationTable, string Reorder, string? Location = null);

    /// <summary> The table name without a trailing Level: what the ledger and the holds are named after. </summary>
    private static string Stem(string level) => level.EndsWith("Level", StringComparison.OrdinalIgnoreCase) && level.Length > 5 ? level[..^5] : level;

    /// <summary> As <see cref="Stem"/>, and without a leading Item: ItemLocationStock keeps LocationStockLedger and LocationStockReservation. </summary>
    public static string PlaceStem(string level)
    {
        string stem = Stem(level);
        return stem.StartsWith("Item", StringComparison.OrdinalIgnoreCase) && stem.Length > 4 ? stem[4..] : stem;
    }

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.StockTables).Select(p =>
        {
            string stem = Stem(p[0]);
            return new Entry(p[0], SettingParts.At(p, 1) ?? DefaultItem, SettingParts.At(p, 2) ?? DefaultOnHand, SettingParts.At(p, 3) ?? DefaultReserved, SettingParts.At(p, 4) ?? stem + "Ledger", SettingParts.At(p, 5) ?? stem + "Reservation",
                SettingParts.At(p, 6) ?? DefaultReorder);
        })
        .Concat(SettingParts.Items(project.StockLocationTables).Select(p =>
        {
            string stem = PlaceStem(p[0]);
            return new Entry(p[0], SettingParts.At(p, 2) ?? DefaultItem, SettingParts.At(p, 3) ?? DefaultOnHand, SettingParts.At(p, 4) ?? DefaultReserved, SettingParts.At(p, 5) ?? stem + "Ledger", SettingParts.At(p, 6) ?? stem + "Reservation",
                SettingParts.At(p, 7) ?? DefaultMinimum, SettingParts.At(p, 1) ?? DefaultLocation);
        })).ToList();

    /// <summary> Whether the table is the level, the ledger or the holds of stock kept per location, judged from the settings alone. </summary>
    public static bool IsPlaced(string table, ProjectSettings project) =>
        Entries(project).Any(e => e.Location is not null && (e.Level.EqualsIgnoreCase(table) || e.Ledger.EqualsIgnoreCase(table) || e.ReservationTable.EqualsIgnoreCase(table)));

    public static bool IsLevel(string table, ProjectSettings project) => Entries(project).Any(e => e.Level.EqualsIgnoreCase(table));

    /// <summary> Whether the column is the on hand or the reserved quantity of a stock level table: a test sends 0 for it and never changes it, since a save leaves both to the stock routes. </summary>
    public static bool IsManagedQuantity(string table, string column, ProjectSettings project) =>
        Entries(project).Any(e => e.Level.EqualsIgnoreCase(table) && (e.OnHand.EqualsIgnoreCase(column) || e.Reserved.EqualsIgnoreCase(column)));

    public static bool IsLedger(string table, ProjectSettings project) => Entries(project).Any(e => e.Ledger.EqualsIgnoreCase(table));

    public static bool IsReservation(string table, ProjectSettings project) => Entries(project).Any(e => e.ReservationTable.EqualsIgnoreCase(table));

    /// <summary> The ledger and the hold tables: both are read-only lists, newest first, so they join the log tables. </summary>
    public static IEnumerable<string> LogTableNames(ProjectSettings project) => Entries(project).SelectMany(e => new[] { e.Ledger, e.ReservationTable });

    /// <summary> The stock the level table belongs to (null when the table is not a listed level table or the entry has a problem). </summary>
    public static StockShape? ForLevel(TableModel table, ProjectSettings project, DatabaseModel database) =>
        IsLevel(table.TableName, project) && Resolve(Entries(project).First(e => e.Level.EqualsIgnoreCase(table.TableName)), project, database, out _) is { } shape ? shape : null;

    /// <summary> The stock of the table whose rows are the items (the product table), or null. </summary>
    public static StockShape? ForItemTable(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).Select(e => Resolve(e, project, database, out _)).FirstOrDefault(s => s is not null && s.ItemTable.TableName.EqualsIgnoreCase(table.TableName));

    public static StockShape? ForLevel(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForLevel(table, project, d) : null;

    /// <summary> The stock the ledger table belongs to: the ledger table is the one that carries the routes. </summary>
    public static StockShape? ForLedger(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Ledger.EqualsIgnoreCase(table.TableName)) is { } entry && Resolve(entry, project, database, out _) is { } shape ? shape : null;

    public static StockShape? ForLedger(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForLedger(table, project, d) : null;

    public static StockShape? ForReservation(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.ReservationTable.EqualsIgnoreCase(table.TableName)) is { } entry && Resolve(entry, project, database, out _) is { } shape ? shape : null;

    /// <summary> Whether the API frees the holds that have run out on its own: <c>StockSweepMinutes</c> is set and some stock table resolves. </summary>
    public static bool HasSweep(DatabaseModel database, ProjectSettings project) =>
        project.StockSweepMinutes > 0 && database.Tables.Any(t => ForLedger(t, project, database) is not null);

    /// <summary> The ledger tables whose holds the sweep frees, in table order. </summary>
    public static IEnumerable<TableModel> SweptLedgers(DatabaseModel database, ProjectSettings project) =>
        database.Tables.Where(t => ForLedger(t, project, database) is not null).OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase);

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        if (project.StockSweepMinutes > 0 && Entries(project).Count == 0)
            problems.Add("StockSweepMinutes needs StockTables or StockLocationTables: there are no holds to free.");
        var used = Entries(project).SelectMany(e => new[] { e.Level, e.Ledger, e.ReservationTable }.Distinct(StringComparer.OrdinalIgnoreCase)).GroupBy(t => t, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (used.Count > 0)
            problems.Add($"StockTables and StockLocationTables: {string.Join(", ", used)} belongs to two stock entries; each needs its own level, ledger and holds.");
        foreach (var entry in Entries(project))
        {
            Resolve(entry, project, database, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    /// <summary> One sentence for each stock level table that has no unique index on its item column: two requests at once could each add the first row of an item. </summary>
    public static List<string> MissingIndexes(DatabaseModel database, ProjectSettings project)
    {
        var missing = new List<string>();
        foreach (var table in database.Tables)
        {
            if (ForLevel(table, project, database) is not { } shape)
                continue;
            string[] wanted = shape.Place is null ? [shape.Item.DbName] : [shape.Item.DbName, shape.Place.Level.DbName];
            if (!table.Indexes.Any(i => i.IsUnique && i.Columns.Count == wanted.Length && wanted.All(w => i.Columns.Any(c => c.EqualsIgnoreCase(w)))))
                missing.Add(shape.Place is null
                    ? $"{table.DbTableName} is a stock level table without a unique index on {shape.Item.DbName}: two requests at once can still add two rows for one item. Add a unique index on the column."
                    : $"{table.DbTableName} is a stock level table without a unique index on {string.Join(" and ", wanted)}: two requests at once can still add two rows for one item and location. Add a unique index on the two columns.");
        }
        return missing;
    }

    /// <summary> The level, the ledger and the hold table with the columns the routes read, or null and the reason. </summary>
    public static StockShape? Resolve(Entry entry, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        string setting = entry.Location is null ? "StockTables" : "StockLocationTables";
        string syntax = entry.Location is null
            ? $"StockTables={entry.Level}[:ItemColumn[:OnHandColumn[:ReservedColumn[:LedgerTable[:ReservationTable[:ReorderColumn]]]]]]"
            : $"StockLocationTables={entry.Level}[:LocationColumn[:ItemColumn[:OnHandColumn[:ReservedColumn[:LedgerTable[:ReservationTable[:MinimumColumn]]]]]]]";
        TableModel? Find(string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        if (Find(entry.Level) is not { } level)
        {
            problem = $"{setting}: {entry.Level} is not a table of the database.";
            return null;
        }
        if (Find(entry.Ledger) is not { } ledger || Find(entry.ReservationTable) is not { } holds)
        {
            problem = $"{setting}: {level.TableName} needs a ledger table ({entry.Ledger}) and a table of holds ({entry.ReservationTable}); name them in the setting ({syntax}).";
            return null;
        }
        if (new[] { level, ledger, holds }.Select(t => t.TableName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 3)
        {
            problem = $"{setting}: the level, the ledger and the holds must be three different tables ({syntax}).";
            return null;
        }
        if (level.PrimaryKeyColumns is not [{ IsIntegerColumn: true } levelKey] || ledger.PrimaryKeyColumns is not [{ IsIntegerColumn: true } ledgerKey] || holds.PrimaryKeyColumns is not [{ IsIntegerColumn: true } holdKey])
        {
            problem = $"{setting}: {level.TableName}, {ledger.TableName} and {holds.TableName} each need a single whole-number key.";
            return null;
        }
        var item = level.FindColumn(entry.Item);
        var onHand = level.FindColumn(entry.OnHand);
        var reserved = level.FindColumn(entry.Reserved);
        // stock per location names its minimum MinQuantity; a ReorderLevel column serves when there is none
        var reorder = level.FindColumn(entry.Reorder) ?? (entry.Location is not null && entry.Reorder == DefaultMinimum ? level.FindColumn(DefaultReorder) : null);
        if (item is not { IsIntegerColumn: true, IsNullable: false })
            problem = $"{setting}: {level.TableName}.{entry.Item} must be a whole-number column that cannot be NULL ({syntax}).";
        else if (onHand is not { IsIntegerColumn: true, IsNullable: false } || reserved is not { IsIntegerColumn: true, IsNullable: false } || onHand.CSharpBase() is not ("int" or "long") || onHand.CSharpBase() != reserved.CSharpBase())
            problem = $"{setting}: {level.TableName}.{entry.OnHand} and {entry.Reserved} must be int or bigint columns of one type that cannot be NULL.";
        else if (reorder is not null && (!reorder.IsIntegerColumn || reorder.IsNullable || reorder.CSharpBase() != onHand.CSharpBase()))
            reorder = null;
        if (problem is not null)
            return null;
        if (level.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(item!.Name)) is not { } fk || Find(fk.ReferencedTable) is not { } itemTable
            || itemTable.PrimaryKeyColumns is not [{ IsIntegerColumn: true } itemKey] || itemKey.CSharpBase() != item!.CSharpBase())
        {
            problem = $"{setting}: {level.TableName}.{entry.Item} must be a foreign key to the table of the items, with a whole-number key of the same type ({syntax}).";
            return null;
        }
        var ledgerItem = ledger.FindColumn(entry.Item);
        var kind = ledger.FindColumn(KindName);
        var ledgerQuantity = ledger.FindColumn(QuantityName);
        var stamp = LogTablePlan.Guess(ledger);
        var holdItem = holds.FindColumn(entry.Item);
        var holdQuantity = holds.FindColumn(QuantityName);
        var status = holds.FindColumn(StatusName);
        var expires = holds.FindColumn(ExpiresName);
        var created = LogTablePlan.Guess(holds);
        if (ledgerItem is not { IsIntegerColumn: true, IsNullable: false } || ledgerItem.CSharpBase() != item!.CSharpBase())
            problem = $"{setting}: {ledger.TableName} needs the item column {entry.Item} of the same type as the level's, that cannot be NULL.";
        else if (kind is not { IsStringColumn: true, IsNullable: false })
            problem = $"{setting}: {ledger.TableName}.{KindName} must be a text column that cannot be NULL (receipt, sale, return, adjustment, reservation or release).";
        else if (ledgerQuantity is not { IsIntegerColumn: true, IsNullable: false } || ledgerQuantity.CSharpBase() != onHand!.CSharpBase())
            problem = $"{setting}: {ledger.TableName}.{QuantityName} must be a column that cannot be NULL, of the same type as {level.TableName}.{entry.OnHand}.";
        else if (stamp is not { IsNullable: false } || stamp.CSharpBase() != "DateTime")
            problem = $"{setting}: {ledger.TableName} needs a date and time column that cannot be NULL (OccurredOn) for the time of a row.";
        else if (holdItem is not { IsIntegerColumn: true, IsNullable: false } || holdItem.CSharpBase() != item.CSharpBase())
            problem = $"{setting}: {holds.TableName} needs the item column {entry.Item} of the same type as the level's, that cannot be NULL.";
        else if (holdQuantity is not { IsIntegerColumn: true, IsNullable: false } || holdQuantity.CSharpBase() != onHand.CSharpBase())
            problem = $"{setting}: {holds.TableName}.{QuantityName} must be a column that cannot be NULL, of the same type as {level.TableName}.{entry.OnHand}.";
        else if (status is not { IsStringColumn: true, IsNullable: false })
            problem = $"{setting}: {holds.TableName}.{StatusName} must be a text column that cannot be NULL (held, committed, released or expired).";
        else if (expires is not { IsNullable: false } || expires.CSharpBase() != "DateTime" || created is not { IsNullable: false } || created.CSharpBase() != "DateTime" || created.Name.EqualsIgnoreCase(expires.Name))
            problem = $"{setting}: {holds.TableName} needs two date and time columns that cannot be NULL: when the hold was made (CreatedOn) and when it ends ({ExpiresName}).";
        else if (OwnedTable.OwnerColumn(level, project) is not null || OwnedTable.Through(level, project) is not null || TenantPlan.OwnedBy(level, project) is not null
            || OwnedTable.OwnerColumn(ledger, project) is not null || OwnedTable.OwnerColumn(holds, project) is not null || TenantPlan.OwnedBy(ledger, project) is not null || TenantPlan.OwnedBy(holds, project) is not null)
            problem = $"{setting}: {level.TableName} and its ledger and holds are limited to an owner or a tenant, which the stock routes do not read yet.";
        if (problem is not null)
            return null;
        StockPlaceShape? place = null;
        if (entry.Location is { } at)
        {
            var levelAt = level.FindColumn(at);
            if (levelAt is not { IsIntegerColumn: true, IsNullable: false } || levelAt.Name.EqualsIgnoreCase(item.Name)
                || level.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(levelAt.Name)) is not { } to || Find(to.ReferencedTable) is not { } places
                || places.PrimaryKeyColumns is not [{ IsIntegerColumn: true } placeKey] || placeKey.CSharpBase() != levelAt.CSharpBase())
            {
                problem = $"StockLocationTables: {level.TableName}.{at} must be a column that cannot be NULL and a foreign key to the table of the locations, with a whole-number key of the same type ({syntax}).";
                return null;
            }
            var ledgerAt = ledger.FindColumn(at);
            var holdAt = holds.FindColumn(at);
            if (ledgerAt is not { IsIntegerColumn: true, IsNullable: false } || ledgerAt.CSharpBase() != levelAt.CSharpBase() || holdAt is not { IsIntegerColumn: true, IsNullable: false } || holdAt.CSharpBase() != levelAt.CSharpBase())
            {
                problem = $"StockLocationTables: {ledger.TableName} and {holds.TableName} need the location column {at} of the same type as the level's, that cannot be NULL.";
                return null;
            }
            ColumnModel? Number(params string[] names) => names.Select(level.FindColumn).FirstOrDefault(c => c is { IsIntegerColumn: true });
            var maximum = Number("MaxQuantity", "MaximumQuantity") is { } m && m.CSharpBase() == onHand!.CSharpBase() ? m : null;
            var order = Number("ReorderQuantity", "OrderQuantity") is { IsNullable: false } o && o.CSharpBase() == onHand!.CSharpBase() ? o : null;
            var lead = Number("LeadTimeDays", "LeadTime");
            var group = new[] { "TransferGroup", "TransferId" }.Select(ledger.FindColumn).FirstOrDefault(c => c is { IsNullable: true } && (c.IsStringColumn || c.CSharpBase() == "Guid"));
            StockLotShape? lot = null;
            if (ledger.FindColumn("LotId") is { IsIntegerColumn: true, IsNullable: true } lotColumn
                && ledger.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(lotColumn.Name)) is { } lotKeyTo && Find(lotKeyTo.ReferencedTable) is { } lots
                && lots.PrimaryKeyColumns is [{ IsIntegerColumn: true } lotKey] && lotKey.CSharpBase() == lotColumn.CSharpBase())
                lot = new StockLotShape(lotColumn, lots, lotKey, lots.FindColumn(entry.Item) is { IsIntegerColumn: true } lotItem && lotItem.CSharpBase() == item.CSharpBase() ? lotItem : null);
            place = new StockPlaceShape(levelAt, ledgerAt, holdAt, places, placeKey, maximum, order, lead, group, lot);
        }
        var ledgerReference = ledger.FindColumn(ReferenceName) is { IsStringColumn: true } r1 ? r1 : null;
        var ledgerExpires = ledger.FindColumn(ExpiresName) is { IsNullable: true } e1 && e1.CSharpBase() == "DateTime" ? e1 : null;
        var holdReference = holds.FindColumn(ReferenceName) is { IsStringColumn: true } r2 ? r2 : null;
        var resolved = holds.FindColumn(ResolvedName) is { IsNullable: true } r3 && r3.CSharpBase() == "DateTime" ? r3 : null;
        return new StockShape(level, levelKey, item!, onHand!, reserved!, reorder, itemTable, itemKey,
            new StockLedgerShape(ledger, ledgerKey, ledgerItem!, kind!, ledgerQuantity!, stamp!, ledgerReference, ledgerExpires),
            new StockReservationShape(holds, holdKey, holdItem!, holdQuantity!, status!, created!, expires!, resolved, holdReference), place);
    }
}
