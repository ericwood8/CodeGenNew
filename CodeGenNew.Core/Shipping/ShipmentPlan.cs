using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Shipping;

public static class ShipmentWords
{
    public const string RuleType = ProblemTypes.Prefix + "shipment-rule";
    public const string RuleTitle = "Shipment not allowed";
    public const string InvalidType = ProblemTypes.Prefix + "shipment-invalid";
    public const string InvalidTitle = "Not a valid shipment request";

    public const string NeedsOrder = "Give the order (order=).";
    public const string NeedsCarrier = "Give the carrier (carrier=).";
    public const string OrderMissing = "The order does not exist.";
    public const string ShipmentMissing = "The shipment does not exist.";
    public const string OrderNotShippable = "The order is not in a status that can be shipped.";
    public const string NothingOpen = "Every line of the order is already on a shipment.";
    public const string OverShipped = "A line would be shipped in a greater quantity than was ordered.";
    public const string ZeroShipped = "A shipment item must ship at least one.";
    public const string WrongOrder ="A shipment can only hold lines of its own order.";
    public const string DerivedStatus = "Whether an order is shipped follows from its shipments, not from a change of its status.";
}

/// <summary> <c>ShipmentTables=Shipment:ShipmentItem[:Quantity[:OrderedQuantity]]</c>: a shipment of an order, its items that each ship a quantity of one order line, and the order whose status follows from them.
/// The quantity on all the shipments of a line that were not returned never exceeds the quantity ordered. </summary>
public sealed record ShipmentShape(
    TableModel Shipment, ColumnModel Key, ColumnModel Order, ColumnModel Status, ColumnModel? Carrier, ColumnModel? Tracking, ColumnModel? ShippedOn,
    TableModel Item, ColumnModel ItemKey, ColumnModel ItemShipment, ColumnModel ItemLine, ColumnModel Quantity,
    TableModel Line, ColumnModel LineKey, ColumnModel LineOrder, ColumnModel Ordered, ColumnModel? Description,
    TableModel OrderTable, ColumnModel OrderKey, ColumnModel OrderStatus,
    string Placed, string Partly, string Shipped);

public static class ShipmentPlan
{
    public const string DefaultQuantity = "Quantity";
    public const string StatusName = "Status";

    // the statuses of a shipment
    public const string Packing = "packing";
    public const string Sent = "shipped";
    public const string Delivered = "delivered";
    public const string Returned = "returned";
    public const string Cancelled = "cancelled";

    public const string DefaultPlaced = "placed";
    public const string DefaultPartly = "part-shipped";
    public const string DefaultShipped = "shipped";

    public const string OpenRoute = "open";
    public const string ShipOpenRoute = "ship-open";
    public const string SlipRoute = "slip";
    public const string TrackingRoute = "tracking";
    public const string NumberMark = "{number}";

    public sealed record Entry(string Shipment, string Item, string Quantity, string Ordered);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.ShipmentTables)
            .Select(p => new Entry(p[0], SettingParts.At(p, 1) ?? p[0] + "Item", SettingParts.At(p, 2) ?? DefaultQuantity, SettingParts.At(p, 3) ?? DefaultQuantity))
            .ToList();

    public static bool IsShipment(string table, ProjectSettings project) => Entries(project).Any(e => e.Shipment.EqualsIgnoreCase(table));

    public static bool IsItem(string table, ProjectSettings project) => Entries(project).Any(e => e.Item.EqualsIgnoreCase(table));

    /// <summary> Whether the column is the quantity of a shipment item table: a test never raises it, since no more is shipped than was ordered. </summary>
    public static bool IsItemQuantity(string table, string column, ProjectSettings project) =>
        Entries(project).Any(e => e.Item.EqualsIgnoreCase(table) && e.Quantity.EqualsIgnoreCase(column));

    /// <summary> The order statuses of <c>ShipmentOrderStatuses=placed:part-shipped:shipped</c>. </summary>
    public static (string Placed, string Partly, string Shipped) Statuses(ProjectSettings project)
    {
        var parts = project.ShipmentOrderStatuses.Split(':', StringSplitOptions.TrimEntries);
        return parts is [{ Length: > 0 } placed, { Length: > 0 } partly, { Length: > 0 } shipped] ? (placed, partly, shipped) : (DefaultPlaced, DefaultPartly, DefaultShipped);
    }

    /// <summary> <c>CarrierTrackingUrls=UPS=https://example.test/track?n={number},...</c>: for each carrier the address of its tracking page. </summary>
    public static IReadOnlyList<(string Carrier, string Url)> CarrierUrls(ProjectSettings project) =>
        project.CarrierTrackingUrls.Select(item => item.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(p => p is [{ Length: > 0 }, { Length: > 0 }])
            .Select(p => (p[0], p[1]))
            .ToList();

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        var entries = Entries(project);
        if (entries.Count == 0)
        {
            if (project.CarrierTrackingUrls.Length > 0 || project.ShipmentOrderStatuses.Length > 0)
                problems.Add("CarrierTrackingUrls and ShipmentOrderStatuses need ShipmentTables.");
            return problems;
        }
        if (project.ShipmentOrderStatuses.Length > 0 && project.ShipmentOrderStatuses.Split(':', StringSplitOptions.TrimEntries) is not [{ Length: > 0 }, { Length: > 0 }, { Length: > 0 }])
            problems.Add($"ShipmentOrderStatuses names three statuses: {DefaultPlaced}:{DefaultPartly}:{DefaultShipped}.");
        foreach (string item in project.CarrierTrackingUrls)
        {
            var parts = item.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts is not [{ Length: > 0 }, { Length: > 0 }] || !(parts[1].StartsWith("https://", StringComparison.OrdinalIgnoreCase) || parts[1].StartsWith("http://", StringComparison.OrdinalIgnoreCase)) || !parts[1].Contains(NumberMark, StringComparison.Ordinal))
                problems.Add($"CarrierTrackingUrls: {item} must read Carrier=https://...{NumberMark}...");
        }
        foreach (var entry in entries)
        {
            Resolve(entry, project, database, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        var orders = entries.Select(e => Resolve(e, project, database, out _)).OfType<ShipmentShape>().GroupBy(s => s.OrderTable.TableName).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (orders.Count > 0)
            problems.Add($"ShipmentTables: {string.Join(", ", orders)} is the order of two shipment entries.");
        return problems;
    }

    /// <summary> The tables besides the order whose writes can change the order's status: the shipments, their items and the order lines. </summary>
    public static IReadOnlyList<TableModel> MovingTables(DatabaseModel database, ProjectSettings project, TableModel order) =>
        All(database, project).Where(s => s.OrderTable.TableName.EqualsIgnoreCase(order.TableName)).SelectMany(s => new[] { s.Shipment, s.Item, s.Line }).ToList();

    public static IReadOnlyList<ShipmentShape> All(DatabaseModel database, ProjectSettings project) =>
        Entries(project).Select(e => Resolve(e, project, database, out _)).OfType<ShipmentShape>().ToList();

    public static ShipmentShape? ForShipment(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Shipment.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, project, database, out _) : null;

    public static ShipmentShape? ForShipment(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForShipment(table, project, d) : null;

    /// <summary> The shapes whose rows a write of <paramref name="table"/> can change: the table is the shipment, its item, the order line or the order. </summary>
    public static IReadOnlyList<ShipmentShape> Touching(TableModel table, ProjectSettings project, DatabaseModel database) =>
        All(database, project).Where(s => new[] { s.Shipment, s.Item, s.Line, s.OrderTable }.Any(t => t.TableName.EqualsIgnoreCase(table.TableName))).ToList();

    public static ShipmentShape? Resolve(Entry entry, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        const string setting = "ShipmentTables";
        string syntax = $"{setting}={entry.Shipment}[:ItemTable[:Quantity[:OrderedQuantity]]]";
        TableModel? Find(string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        if (Find(entry.Shipment) is not { } shipment || Find(entry.Item) is not { } item)
        {
            problem = $"{setting}: {entry.Shipment} and {entry.Item} must be tables of the database ({syntax}).";
            return null;
        }
        static ColumnModel? Single(TableModel t) => t.PrimaryKeyColumns is [{ IsIntegerColumn: true } key] ? key : null;
        (ColumnModel Column, TableModel Table)[] Parents(TableModel t) => t.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1)
            .Select(f => (Column: t.FindColumn(f.ReferencingColumns[0]), Table: Find(f.ReferencedTable)))
            .Where(p => p.Column is { IsIntegerColumn: true, IsNullable: false } && p.Table is not null && Single(p.Table) is { } k && k.CSharpBase() == p.Column.CSharpBase())
            .Select(p => (p.Column!, p.Table!)).ToArray();

        var key = Single(shipment);
        var itemKey = Single(item);
        if (key is null || itemKey is null)
        {
            problem = $"{setting}: {shipment.TableName} and {item.TableName} each need a single whole-number key.";
            return null;
        }
        var itemParents = Parents(item);
        var up = itemParents.FirstOrDefault(p => p.Table == shipment);
        // the order line is a parent of the item whose own parent is also a parent of the shipment: that shared table is the order
        var found = itemParents.Where(p => p.Table != shipment)
            .SelectMany(line => Parents(line.Table).SelectMany(order => Parents(shipment).Where(s => s.Table == order.Table).Select(s => (line.Column, Line: line.Table, LineOrder: order.Column, Order: order.Table, ShipmentOrder: s.Column))))
            .ToList();
        if (up.Column is null || found.Count != 1)
        {
            problem = $"{setting}: {item.TableName} needs a key to {shipment.TableName} and one to the order lines, and {shipment.TableName} a key to the order those lines belong to, none of them allowing NULL ({syntax}).";
            return null;
        }
        var (itemLine, lineTable, lineOrder, orderTable, shipmentOrder) = found[0];
        var lineKey = Single(lineTable)!;
        var orderKey = Single(orderTable)!;
        var quantity = item.FindColumn(entry.Quantity);
        var ordered = lineTable.FindColumn(entry.Ordered);
        var status = shipment.FindColumn(StatusName);
        var orderStatus = orderTable.FindColumn(StatusName);
        var (placed, partly, shipped) = Statuses(project);
        if (quantity is not { IsIntegerColumn: true, IsNullable: false, IsComputed: false } || ordered is not { IsIntegerColumn: true, IsNullable: false } || quantity.CSharpBase() != ordered.CSharpBase() || quantity.CSharpBase() is not ("int" or "long"))
            problem = $"{setting}: {item.TableName}.{entry.Quantity} and {lineTable.TableName}.{entry.Ordered} must be int or bigint columns of one type that cannot be NULL.";
        else if (status is not { IsStringColumn: true, IsNullable: false })
            problem = $"{setting}: {shipment.TableName}.{StatusName} must be a text column that cannot be NULL ({Packing}, {Sent}, {Delivered} or {Returned}).";
        else if (orderStatus is not { IsStringColumn: true, IsNullable: false })
            problem = $"{setting}: {orderTable.TableName}.{StatusName} must be a text column that cannot be NULL ({placed}, {partly}, {shipped}).";
        else if (orderStatus.CharacterLength is > 0 and var length && new[] { placed, partly, shipped }.Max(w => w.Length) > length)
            problem = $"{setting}: {orderTable.TableName}.{StatusName} is too short for {partly}.";
        else if (new[] { shipment, item, lineTable, orderTable }.Any(t => OwnedTable.OwnerColumn(t, project) is not null || OwnedTable.Through(t, project) is not null || TenantPlan.OwnedBy(t, project) is not null))
            problem = $"{setting}: {shipment.TableName}, its items, the order and its lines are limited to an owner or a tenant, which the shipment routes do not read yet.";
        if (problem is not null)
            return null;
        var carrier = shipment.FindColumn("Carrier") is { IsStringColumn: true } c ? c : null;
        var tracking = new[] { "TrackingNumber", "TrackingNo" }.Select(shipment.FindColumn).FirstOrDefault(c => c is { IsStringColumn: true });
        var shippedOn = new[] { "ShippedOn", "ShippedDate" }.Select(shipment.FindColumn).FirstOrDefault(c => c is { IsNullable: true } && c.CSharpBase() == "DateTime");
        // "ship the open lines" writes rows of its own, so every column it does not write must be able to stay empty
        static bool MustFill(ColumnModel c) => !c.IsNullable && !c.IsIdentity && !c.IsComputed && c.DatabaseDefaultSql is null;
        var written = new[] { shipmentOrder, status, carrier, tracking, shippedOn }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var left = shipment.Columns.Where(c => !c.IsPrimaryKey && MustFill(c) && !written.Contains(c.Name)).Select(c => $"{shipment.TableName}.{c.Name}")
            .Concat(item.Columns.Where(c => !c.IsPrimaryKey && MustFill(c) && !new[] { up.Column.Name, itemLine.Name, quantity!.Name }.Contains(c.Name, StringComparer.OrdinalIgnoreCase)).Select(c => $"{item.TableName}.{c.Name}"))
            .ToList();
        if (!key.IsIdentity || !itemKey.IsIdentity)
        {
            problem = $"{setting}: the keys of {shipment.TableName} and {item.TableName} must be numbered by the database.";
            return null;
        }
        if (left.Count > 0)
        {
            problem = $"{setting}: shipping the open lines cannot fill {string.Join(", ", left)}: allow NULL or give a default.";
            return null;
        }
        var description = new[] { "Description", "ItemDescription", "ProductName", "ItemName", "Name", "ItemNumber" }.Select(lineTable.FindColumn).FirstOrDefault(c => c is { IsStringColumn: true });
        return new ShipmentShape(shipment, key, shipmentOrder, status!, carrier, tracking, shippedOn, item, itemKey, up.Column, itemLine, quantity!,
            lineTable, lineKey, lineOrder, ordered!, description, orderTable, orderKey, orderStatus!, placed, partly, shipped);
    }
}
