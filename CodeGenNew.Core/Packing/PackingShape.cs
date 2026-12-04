namespace CodeGenNew.Core.Packing;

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
