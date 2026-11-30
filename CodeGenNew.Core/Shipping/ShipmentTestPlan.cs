using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Stock;

namespace CodeGenNew.Core.Shipping;

/// <summary> What the generated shipment tests of the three APIs send: the order and the line they add (each case adds an order of its own with two lines, in the row form of <see cref="StockTestPlan"/>), the routes and the JSON names,
/// a status an order takes that is never shipped (null when the database names none) and the carrier, with the tracking page the project gives it. The rows stay in the scratch database. </summary>
public sealed record ShipmentTestPlan(ShipmentShape Shape, string OrderRow, string LineRow, string? UnshippedStatus, string Carrier, string? TrackingPage)
{
    public const string TrackingNumber = "T100";

    public static ShipmentTestPlan? For(DatabaseModel database, ProjectSettings project)
    {
        foreach (var shape in ShipmentPlan.All(database, project).OrderBy(s => s.Shipment.TableName, StringComparer.OrdinalIgnoreCase))
        {
            if (!shape.OrderKey.IsIdentity || !shape.LineKey.IsIdentity || new[] { shape.Shipment, shape.Item, shape.Line, shape.OrderTable }.Any(t => project.NoApiFor(t.TableName, t.LookupShape)))
                continue;
            if (StockTestPlan.RowOf(shape.OrderTable, database, project, 0) is not { } order || StockTestPlan.RowOf(shape.Line, database, project, 0) is not { } line)
                continue;
            var taken = new[] { shape.Placed, shape.Partly, shape.Shipped };
            string? other = shape.OrderStatus.RuleOf(project, shape.OrderTable.TableName)?.Choices?.FirstOrDefault(c => !taken.Contains(c, StringComparer.OrdinalIgnoreCase));
            var page = shape.Carrier is null || shape.Tracking is null ? default : ShipmentPlan.CarrierUrls(project).FirstOrDefault();
            string carrier = page.Carrier ?? "Mail";
            if (shape.Carrier?.CharacterLength is > 0 and var length && length < carrier.Length)
                (carrier, page) = (carrier[..length], default);
            return new ShipmentTestPlan(shape, order, line, other, carrier, page.Url?.Replace(ShipmentPlan.NumberMark, TrackingNumber));
        }
        return null;
    }

    private static string Json(ColumnModel column) => JsonNames.Camel(column.Name);

    /// <summary> The tokens of the cases, the same in the three languages. <paramref name="text"/> writes a text as the language's string. </summary>
    public (string Token, string Value)[] Tokens(Func<string, string> text) =>
    [
        ("§ORDERS", text(ApiRequests.Route(Shape.OrderTable))), ("§SHIPMENTS", text(ApiRequests.Route(Shape.Shipment))), ("§ITEMS", text(ApiRequests.Route(Shape.Item))),
        ("§SHIPMENTPATH", ApiRequests.Route(Shape.Shipment)), ("§ORDERPATH", ApiRequests.Route(Shape.OrderTable)), ("§ITEMPATH", ApiRequests.Route(Shape.Item)),
        ("§LINEORDER", Json(Shape.LineOrder)), ("§ORDERED", Json(Shape.Ordered)), ("§ORDERSTATUS", Json(Shape.OrderStatus)), ("§STATUS", Json(Shape.Status)),
        ("§ITEMSHIPMENT", Json(Shape.ItemShipment)), ("§ITEMLINE", Json(Shape.ItemLine)), ("§QUANTITY", Json(Shape.Quantity)), ("§ITEMKEY", Json(Shape.ItemKey)),
        ("§TRACKINGFIELD", Shape.Tracking is null ? "trackingNumber" : Json(Shape.Tracking)),
        ("§PLACED", Shape.Placed), ("§PARTLY", Shape.Partly), ("§SHIPPED", Shape.Shipped), ("§SENT", ShipmentPlan.Sent), ("§OTHER", UnshippedStatus ?? ""),
        ("§CARRIER", Carrier), ("§NUMBER", TrackingNumber), ("§PAGE", TrackingPage ?? ""), ("§RULE", ShipmentWords.RuleType),
    ];
}
