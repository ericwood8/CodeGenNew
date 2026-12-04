namespace CodeGenNew.Core.Shipping;

/// <summary> <c>ShipmentTables=Shipment:ShipmentItem[:Quantity[:OrderedQuantity]]</c>: a shipment of an order, its items that each ship a quantity of one order line, and the order whose status follows from them.
/// The quantity on all the shipments of a line that were not returned never exceeds the quantity ordered. </summary>
public sealed record ShipmentShape(
    TableModel Shipment, ColumnModel Key, ColumnModel Order, ColumnModel Status, ColumnModel? Carrier, ColumnModel? Tracking, ColumnModel? ShippedOn,
    TableModel Item, ColumnModel ItemKey, ColumnModel ItemShipment, ColumnModel ItemLine, ColumnModel Quantity,
    TableModel Line, ColumnModel LineKey, ColumnModel LineOrder, ColumnModel Ordered, ColumnModel? Description,
    TableModel OrderTable, ColumnModel OrderKey, ColumnModel OrderStatus,
    string Placed, string Partly, string Shipped);
