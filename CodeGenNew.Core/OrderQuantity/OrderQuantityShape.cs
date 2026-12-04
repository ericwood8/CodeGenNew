namespace CodeGenNew.Core.OrderQuantity;

/// <summary> A line table whose quantity follows the order rule of its product: <c>Link</c> is the line's key to the product, and the product holds a smallest quantity, a multiple, or both.
/// <c>Tenant</c> and <c>ProductTenant</c> are set when the line and the product are both tenant-owned (the rule is then read within the line's tenant). <c>Prices</c> is set when price rows carry a rule too.
/// With <c>ProductOwner</c>, the product table's owner column, <c>GET order-rule</c> answers only for products the caller may see; a save judges every product. </summary>
public sealed record OrderQuantityShape(TableModel Line, ColumnModel Key, ColumnModel Quantity, ColumnModel Link, TableModel Product, ColumnModel ProductKey, ColumnModel? Minimum, ColumnModel? Multiple,
    ColumnModel? Tenant = null, ColumnModel? ProductTenant = null, OrderPriceSource? Prices = null, ColumnModel? ProductOwner = null, ColumnModel? Entered = null)
{
    /// <summary> The quantity box the rule is shown on: the quantity in the unit when the line names units (<c>UnitLineTables</c>), else the quantity. </summary>
    public ColumnModel Shown => Entered ?? Quantity;
}
