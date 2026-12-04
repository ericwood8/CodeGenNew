using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> OrderTrackEmail: the shape of a tracked order, what the shape object says and what suggests the setting. </summary>
[TestClass]
public class OrderTrackTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 80, ordinal: ordinal);

    private static DatabaseModel Shop()
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2), Words("Email", 3)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var order = Sample.Table("SalesOrder", [Key("SalesOrderId"), Number("CustomerId", 2), Words("Status", 3), Sample.Column("Total", SqlDbType.Decimal, ordinal: 4)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var orderLine = Sample.Table("SalesOrderLine", [Key("SalesOrderLineId"), Number("SalesOrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, cart, line, order, orderLine] };
    }

    private static ProjectSettings Project(params (string Key, string Value)[] more)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["CartOrderTable"] = "SalesOrder", ["CartOrderLineTable"] = "SalesOrderLine" };
        foreach (var (key, value) in more)
            values[key] = value;
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void The_order_is_found_by_its_key_and_the_email_of_its_customer()
    {
        var database = Shop();
        var project = Project(("OrderTrackEmail", "Email"));
        var shape = OrderTrackPlan.For(database, project)!;
        Assert.AreEqual("SalesOrder", shape.Orders.Table.TableName);
        Assert.AreEqual("SalesOrderId", shape.Number.Name);
        Assert.IsTrue(shape.NumberIsInteger);
        Assert.AreEqual("Email", shape.Email.Name);
        Assert.IsNull(shape.Shipment, "no shipment tables are named");
        Assert.HasCount(0, OrderTrackPlan.Problems(database, project));
        Assert.AreEqual("SalesOrder", TableShapes.For(database.Tables[4], project, database).OrderTracked!.Track.Orders.Table.TableName);
        Assert.IsNull(TableShapes.For(database.Tables[0], project, database).OrderTracked, "the customer table is not the order table");
    }

    [TestMethod]
    [DataRow("Missing", "has no text column")]
    [DataRow("CustomerId", "has no text column")]
    [DataRow("Name", "")]
    public void A_missing_or_wrong_email_column_is_reported(string column, string expected)
    {
        var problems = OrderTrackPlan.Problems(Shop(), Project(("OrderTrackEmail", column)));
        if (expected.Length == 0)
            Assert.HasCount(0, problems);
        else
            Assert.IsTrue(problems.Any(p => p.Contains(expected)), string.Join(" | ", problems));
    }

    [TestMethod]
    public void The_number_column_must_be_a_whole_number_or_text()
    {
        var problems = OrderTrackPlan.Problems(Shop(), Project(("OrderTrackEmail", "Email"), ("OrderTrackNumber", "Total")));
        Assert.IsTrue(problems.Any(p => p.Contains("OrderTrackNumber")), string.Join(" | ", problems));
    }

    [TestMethod]
    public void The_number_alone_and_a_cartless_project_are_reported()
    {
        Assert.IsTrue(OrderTrackPlan.Problems(Shop(), Project(("OrderTrackNumber", "SalesOrderId"))).Any(p => p.Contains("needs OrderTrackEmail")));
        var noCart = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["OrderTrackEmail"] = "Email" });
        Assert.IsTrue(OrderTrackPlan.Problems(Shop(), noCart).Any(p => p.Contains("needs CartTable")));
    }

    [TestMethod]
    public void The_detector_suggests_the_email_column_of_the_customer_table()
    {
        var found = DatabaseShapeDetector.Of(Shop(), Project()).Where(d => d.Suggestion.Setting == "OrderTrackEmail").ToList();
        Assert.HasCount(1, found);
        Assert.AreEqual("Customer", found[0].Table);
        Assert.AreEqual("Email", found[0].Suggestion.Item);
        Assert.IsTrue(found[0].Suggestion.Fits);
        Assert.IsFalse(DatabaseShapeDetector.Of(Shop(), Project(("OrderTrackEmail", "Email"))).Any(d => d.Suggestion.Setting == "OrderTrackEmail"), "a named setting is not suggested again");
    }
}
