using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> CartTable and SavedListTables: the shape of a cart, its pasted lines and what suggests it. </summary>
[TestClass]
public class CartTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 40, ordinal: ordinal);

    private static DatabaseModel Shop()
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var list = Sample.Table("SavedList", [Key("SavedListId"), Number("CustomerId", 2), Words("Name", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var listItem = Sample.Table("SavedListItem", [Key("SavedListItemId"), Number("SavedListId", 2), Number("ItemId", 3), Number("Quantity", 4)],
            [Sample.ForeignKey("SavedListId", "SavedList", "SavedListId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, cart, line, list, listItem] };
    }

    private static ProjectSettings Project(params (string Key, string Value)[] more)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef" };
        foreach (var (key, value) in more)
            values[key] = value;
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void The_cart_table_is_enough_when_the_columns_have_their_usual_names()
    {
        var database = Shop();
        var project = Project(("CartTable", "Cart"), ("SavedListTables", "SavedList"));
        var shape = CartPlan.For(database, project)!;
        Assert.AreEqual("CartItem", shape.Item.TableName);
        Assert.AreEqual("Customer", shape.BuyerTable.TableName);
        Assert.AreEqual("ItemNumber", shape.Number!.Name);
        Assert.IsNull(shape.Orders, "no order tables are named");
        Assert.AreEqual("SavedListItem", shape.Lists!.Item.TableName);
        Assert.HasCount(0, CartPlan.Problems(database, project));
        Assert.IsTrue(TableShapes.For(database.Tables[3], project, database).CartTable!.IsLine);
        Assert.IsNotNull(TableShapes.For(database.Tables[4], project, database).SavedList);
    }

    [TestMethod]
    [DataRow("Missing", "is not a table of the database")]
    [DataRow("Item", "is not a table of the database")]
    [DataRow("SavedList", "needs a text column Status")]
    public void A_setting_that_cannot_work_is_reported(string table, string expected)
    {
        var problems = CartPlan.Problems(Shop(), Project(("CartTable", table)));
        Assert.IsTrue(problems.Any(p => p.Contains(expected)), string.Join(" | ", problems));
    }

    [TestMethod]
    public void Saved_lists_without_a_cart_are_reported() =>
        Assert.IsTrue(CartPlan.Problems(Shop(), Project(("SavedListTables", "SavedList"))).Any(p => p.Contains("needs CartTable")));

    [TestMethod]
    public void A_pasted_line_splits_at_a_tab_a_comma_or_an_x()
    {
        var lines = CartPlan.Parse("A-1\t5\r\nB 2, 3\n\nC x 4\nNUT-x2 x4\njust words\n,7\nD, two");
        CollectionAssert.AreEqual(new[] { 1, 2, 4, 5, 6, 7, 8 }, lines.Select(l => l.Line).ToArray());
        CollectionAssert.AreEqual(new[] { "A-1", "B 2", "C", "NUT-x2", "just words", "", "D" }, lines.Select(l => l.Number).ToArray());
        CollectionAssert.AreEqual(new decimal?[] { 5, 3, 4, 4, null, null, null }, lines.Select(l => l.Quantity).ToArray());
    }

    [TestMethod]
    public void The_detector_suggests_the_cart_and_its_saved_lists()
    {
        var found = DatabaseShapeDetector.Of(Shop(), Project()).Select(d => d.Suggestion).ToList();
        Assert.IsTrue(found.Any(s => s.Setting == "CartTable"), string.Join(" | ", found.Select(s => s.Setting)));
        Assert.IsTrue(found.Any(s => s.Setting == "SavedListTables"), string.Join(" | ", found.Select(s => s.Setting)));
    }

    [TestMethod]
    public void The_angular_product_screen_with_the_bar_does_not_stop_change_detection()
    {
        var database = Shop();
        string wrapper = CartAngularCode.ProductScreen(CartScreens.For(database, Project(("CartTable", "Cart")))!, "ItemComponent", "item");
        Assert.Contains("changeDetection: ChangeDetectionStrategy.Default", wrapper, "under Angular 22 a component without it is OnPush, and the screen below would never show its rows");
    }

    [TestMethod]
    public void The_cart_brings_a_template_for_every_stack()
    {
        var names = Project(("CartTable", "Cart")).ImpliedPlanTemplates.ToList();
        foreach (string name in new[] { "API_Cart", "PY_Cart", "RS_Cart", "TSX_Cart", "TS_Cart", "BLZ_Cart", "WinUI3_Cart", "UNO_Cart" })
            CollectionAssert.Contains(names, name);
    }

    [TestMethod]
    public void A_cart_over_stock_per_location_takes_it_from_the_location_with_the_most()
    {
        var shop = Shop();
        var keys = new List<ForeignKeyModel> { Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("PlaceId", "Place", "PlaceId") };
        var place = Sample.Table("Place", [Key("PlaceId"), Words("Name", 2)], []);
        var level = Sample.Table("ItemPlaceStock", [Key("ItemPlaceStockId"), Number("ItemId", 2), Number("PlaceId", 3), Number("OnHand", 4), Number("Reserved", 5)], keys);
        var ledger = Sample.Table("PlaceStockLedger", [Key("PlaceStockLedgerId"), Number("ItemId", 2), Number("PlaceId", 3), Words("Kind", 4), Number("Quantity", 5), Sample.Column("OccurredOn", SqlDbType.DateTime, ordinal: 6)], keys);
        var holds = Sample.Table("PlaceStockReservation", [Key("PlaceStockReservationId"), Number("ItemId", 2), Number("PlaceId", 3), Number("Quantity", 4), Words("Status", 5),
            Sample.Column("CreatedOn", SqlDbType.DateTime, ordinal: 6), Sample.Column("ExpiresOn", SqlDbType.DateTime, ordinal: 7)], keys);
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [.. shop.Tables, place, level, ledger, holds] };
        var project = Project(("CartTable", "Cart"), ("StockLocationTables", "ItemPlaceStock:PlaceId"));
        var cart = CartPlan.For(database, project)!;
        Assert.AreEqual("ItemPlaceStock", cart.Stock!.Level.TableName);
        Assert.AreEqual("PlaceId", cart.Stock.Place!.Level.Name);
    }
}
