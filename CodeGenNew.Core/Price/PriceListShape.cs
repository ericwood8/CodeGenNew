namespace CodeGenNew.Core.Price;

/// <summary> A price row of a price list (<c>PriceListTables=PriceListItem:PriceListId:ItemId:MinQuantity:Price:PriceList</c>): <c>List</c> names the price list, <c>Item</c> what is priced, <c>MinQuantity</c> the quantity the
/// price starts at and <c>Price</c> the price. <c>ListTable</c> holds the lists: <c>Currency</c>, the first day <c>ValidFrom</c>, the last day <c>ValidTo</c> (NULL: open) and the optional <c>Group</c> of customers (used only when the entry names it). </summary>
public sealed record PriceListShape(TableModel Table, ColumnModel Key, ColumnModel List, ColumnModel Item, ColumnModel MinQuantity, ColumnModel Price, TableModel ListTable, ColumnModel ListKey, ColumnModel Currency,
    ColumnModel ValidFrom, ColumnModel ValidTo, ColumnModel? Group, ColumnModel? Owner = null, ColumnModel? ListOwner = null)
{
    /// <summary> Whether the price rows are limited to an owner (<c>OwnedTables</c>, on the table or through its list) or a tenant. </summary>
    public bool IsLimited { get; init; }
}
