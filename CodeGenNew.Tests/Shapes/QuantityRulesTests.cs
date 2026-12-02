using CodeGenNew.Core;
using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Tests.Shapes;

/// <summary> Counts of stock and of shipped items are never negative, and a shipment item ships at least one. </summary>
[TestClass]
public class QuantityRulesTests
{
    [TestMethod]
    [DataRow("Quantity", true)]
    [DataRow("QtyReserved", true)]
    [DataRow("StockOnHand", true)]
    [DataRow("OnHand", true)]
    [DataRow("quantity_on_hand", true)]
    [DataRow("InventoryCount", true)]
    [DataRow("QuantityChange", false)]
    [DataRow("StockAdjustment", false)]
    [DataRow("Price", false)]
    [DataRow("Description", false)]
    public void A_column_that_counts_stock_or_items_is_never_negative(string name, bool expected)
    {
        Assert.AreEqual(expected, NumericClassifier.IsQuantityName(name));
        Assert.AreEqual(expected, ProjectSettings.None.IsNonNegative("Any", name));
    }

    [TestMethod]
    public void An_on_hand_whole_number_is_a_count_from_zero()
    {
        var column = Sample.Column("QtyOnHand", System.Data.SqlDbType.Int);
        Assert.AreEqual(0L, ProjectSettings.None.RangeFor(column)!.Value.Min);
    }

    [TestMethod]
    public void The_stock_ledger_keeps_signed_quantities()
    {
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["StockTables"] = "StockLevel:ItemId:OnHand:Reserved:StockLedger:StockReservation" });
        Assert.IsFalse(project.IsNonNegative("StockLedger", "Quantity"));
        Assert.IsTrue(project.IsNonNegative("OrderLine", "Quantity"));
    }

    [TestMethod]
    public void A_shipment_item_that_ships_nothing_has_its_own_refusal()
    {
        StringAssert.Contains(ShipmentWords.ZeroShipped, "at least one");
    }
}
