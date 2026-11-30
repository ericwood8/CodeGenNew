using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Tests.Shapes;

/// <summary> ShipmentTables: a shipment, its items, the order and its lines. </summary>
[TestClass]
public class ShipmentTests
{
    private static TableModel Order(int statusLength = 12) => Sample.Table("SalesOrder",
    [
        Sample.Column("SalesOrderId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Status", SqlDbType.VarChar, characters: statusLength, ordinal: 2),
    ], []);

    private static TableModel Line() => Sample.Table("SalesOrderLine",
    [
        Sample.Column("SalesOrderLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("SalesOrderId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Description", SqlDbType.VarChar, characters: 60, ordinal: 3),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 4),
    ], [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId")]);

    private static TableModel Shipment(bool extra = false) => Sample.Table("Shipment",
    [
        Sample.Column("ShipmentId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("SalesOrderId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Carrier", SqlDbType.VarChar, characters: 40, ordinal: 3),
        Sample.Column("TrackingNumber", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4),
        Sample.Column("ShippedOn", SqlDbType.DateTime, nullable: true, ordinal: 5),
        Sample.Column("Status", SqlDbType.VarChar, characters: 12, ordinal: 6),
        .. (extra ? [Sample.Column("Weight", SqlDbType.Int, ordinal: 7)] : Array.Empty<ColumnModel>()),
    ], [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId")]);

    private static TableModel Item() => Sample.Table("ShipmentItem",
    [
        Sample.Column("ShipmentItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ShipmentId", SqlDbType.Int, ordinal: 2),
        Sample.Column("SalesOrderLineId", SqlDbType.Int, ordinal: 3),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 4),
    ], [Sample.ForeignKey("ShipmentId", "Shipment", "ShipmentId"), Sample.ForeignKey("SalesOrderLineId", "SalesOrderLine", "SalesOrderLineId")]);

    private static DatabaseModel Database(TableModel? order = null, TableModel? shipment = null) =>
        new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [order ?? Order(), Line(), shipment ?? Shipment(), Item()] };

    private static ProjectSettings Project(string value = "Shipment", string urls = "") =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["ShipmentTables"] = value, ["CarrierTrackingUrls"] = urls, ["AccessMode"] = "Ef" });

    private static ShipmentShape Shape(DatabaseModel database, ProjectSettings project) =>
        ShipmentPlan.ForShipment(database.Tables.Single(t => t.TableName == "Shipment"), project, database)!;

    [TestMethod]
    public void The_items_the_lines_and_the_order_are_found_by_their_keys()
    {
        var database = Database();
        var project = Project();
        var shape = Shape(database, project);
        Assert.AreEqual("ShipmentItem", shape.Item.TableName);
        Assert.AreEqual("SalesOrderLine", shape.Line.TableName);
        Assert.AreEqual("SalesOrder", shape.OrderTable.TableName);
        Assert.AreEqual("Description", shape.Description!.Name);
        Assert.AreEqual("part-shipped", shape.Partly);
        Assert.HasCount(0, ShipmentPlan.Problems(database, project));
        Assert.HasCount(1, ShipmentPlan.Touching(shape.Line, project, database));
    }

    [TestMethod]
    public void A_table_the_shipping_cannot_fill_or_a_short_status_is_a_problem()
    {
        var filled = ShipmentPlan.Problems(Database(shipment: Shipment(extra: true)), Project());
        Assert.HasCount(1, filled);
        StringAssert.Contains(filled[0], "Shipment.Weight");
        var shortStatus = ShipmentPlan.Problems(Database(order: Order(statusLength: 10)), Project());
        Assert.HasCount(1, shortStatus);
        StringAssert.Contains(shortStatus[0], "part-shipped");
    }

    [TestMethod]
    public void A_carrier_page_needs_a_web_address_with_the_number()
    {
        var database = Database();
        Assert.HasCount(0, ShipmentPlan.Problems(database, Project(urls: "UPS=https://tracking.example.test/ups?n={number}")));
        Assert.HasCount(1, ShipmentPlan.Problems(database, Project(urls: "UPS=https://tracking.example.test/ups")));
        Assert.HasCount(1, ShipmentPlan.Problems(database, Project(urls: "UPS=javascript:alert({number})")));
    }

    [TestMethod]
    public void The_context_checks_every_save_and_the_routes_use_it()
    {
        var database = Database();
        var project = Project();
        var shape = Shape(database, project);
        string context = ShipmentWriter.Context([shape], "ShopContext", project);
        StringAssert.Contains(context, "public static class Shipping");
        StringAssert.Contains(context, "context.ChangeTracker.Clear();");
        StringAssert.Contains(context, "ShipmentRuleException(\"" + ShipmentWords.OverShipped + "\")");
        string routes = ShipmentWriter.MapLines(shape);
        foreach (string route in new[] { ShipmentPlan.OpenRoute, ShipmentPlan.ShipOpenRoute, ShipmentPlan.SlipRoute, ShipmentPlan.TrackingRoute })
            StringAssert.Contains(routes, route);
        Assert.IsTrue(RowShapePlan.Has(shape.Shipment, project));
    }

    [TestMethod]
    public void The_other_stacks_have_the_check_and_the_routes()
    {
        var database = Database();
        var project = Project();
        var python = PythonShipmentWriter.NamesFor(Shape(database, project), project)!;
        StringAssert.Contains(PythonShipmentWriter.Helpers(python), "@event.listens_for(Session, \"before_flush\")");
        StringAssert.Contains(PythonShipmentWriter.Routes(python), "/ship-open");
        var line = database.Tables.Single(t => t.TableName == "SalesOrderLine");
        var rust = RustShipmentWriter.NamesFor(line, project, database)!;
        Assert.AreEqual(RustShipmentWriter.Role.Line, rust.Role);
        StringAssert.Contains(RustShipmentWriter.Wrappers(rust, RustTable.Of(line, project)), "async fn delete_with_shipping");
    }

    [TestMethod]
    public void The_generated_tests_add_an_order_of_their_own_and_never_raise_a_shipped_quantity()
    {
        var database = Database();
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["ShipmentTables"] = "Shipment", ["AccessMode"] = "Ef", ["ApiTests"] = "true", ["RustTests"] = "true" });
        Assert.IsTrue(ShippingRuleTests.Applies(database, project));
        string tests = ShippingRuleTests.ClassText(database, project);
        StringAssert.Contains(tests, "public class ShippingRuleTests");
        StringAssert.Contains(tests, "line[\"parents\"]!.AsObject().Remove(\"salesOrderId\");");
        Assert.DoesNotContain("tracking_page", RustShipmentTests.File(database, project), "no carrier page is configured");
        Assert.IsTrue(ShipmentPlan.IsItemQuantity("ShipmentItem", "Quantity", project));
        Assert.IsFalse(ShipmentPlan.IsItemQuantity("SalesOrderLine", "Quantity", project));
    }
}
