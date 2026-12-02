using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Packing;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;

namespace CodeGenNew.Tests.Shapes;

/// <summary> PackingTables: units that hold units and goods, the roll-up, the hazardous-goods rule and the check against what a shipment ships. </summary>
[TestClass]
public class PackingTests
{
    private static TableModel Order() => Sample.Table("SalesOrder",
    [
        Sample.Column("SalesOrderId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Status", SqlDbType.VarChar, characters: 12, ordinal: 2),
    ], []);

    private static TableModel Line() => Sample.Table("SalesOrderLine",
    [
        Sample.Column("SalesOrderLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("SalesOrderId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Description", SqlDbType.VarChar, characters: 60, ordinal: 3),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 4),
    ], [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId")]);

    private static TableModel Shipment() => Sample.Table("Shipment",
    [
        Sample.Column("ShipmentId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("SalesOrderId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Carrier", SqlDbType.VarChar, characters: 40, nullable: true, ordinal: 3),
        Sample.Column("Status", SqlDbType.VarChar, characters: 12, ordinal: 4),
    ], [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId")]);

    private static TableModel ShipmentItem() => Sample.Table("ShipmentItem",
    [
        Sample.Column("ShipmentItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ShipmentId", SqlDbType.Int, ordinal: 2),
        Sample.Column("SalesOrderLineId", SqlDbType.Int, ordinal: 3),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 4),
    ], [Sample.ForeignKey("ShipmentId", "Shipment", "ShipmentId"), Sample.ForeignKey("SalesOrderLineId", "SalesOrderLine", "SalesOrderLineId")]);

    private static TableModel Unit(bool flag = true) => Sample.Table("HandlingUnit",
    [
        Sample.Column("HandlingUnitId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ShipmentId", SqlDbType.Int, nullable: true, ordinal: 2),
        Sample.Column("ParentHandlingUnitId", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column("Code", SqlDbType.VarChar, characters: 30, ordinal: 4),
        Sample.Column("LengthCm", SqlDbType.Decimal, nullable: true, ordinal: 5),
        Sample.Column("WidthCm", SqlDbType.Decimal, nullable: true, ordinal: 6),
        Sample.Column("HeightCm", SqlDbType.Decimal, nullable: true, ordinal: 7),
        Sample.Column("WeightKg", SqlDbType.Decimal, nullable: true, ordinal: 8),
        Sample.Column("SealNumber", SqlDbType.VarChar, nullable: true, characters: 30, ordinal: 9),
        .. (flag ? [Sample.Column("AllowsHazardous", SqlDbType.Bit, ordinal: 10)] : Array.Empty<ColumnModel>()),
    ], [Sample.ForeignKey("ShipmentId", "Shipment", "ShipmentId"), Sample.ForeignKey("ParentHandlingUnitId", "HandlingUnit", "HandlingUnitId")]);

    private static TableModel Content() => Sample.Table("HandlingUnitItem",
    [
        Sample.Column("HandlingUnitItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("HandlingUnitId", SqlDbType.Int, ordinal: 2),
        Sample.Column("ShipmentItemId", SqlDbType.Int, ordinal: 3),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 4),
        Sample.Column("IsHazardous", SqlDbType.Bit, ordinal: 5),
        Sample.Column("StorageTempMinC", SqlDbType.Decimal, nullable: true, ordinal: 6),
        Sample.Column("StorageTempMaxC", SqlDbType.Decimal, nullable: true, ordinal: 7),
    ], [Sample.ForeignKey("HandlingUnitId", "HandlingUnit", "HandlingUnitId"), Sample.ForeignKey("ShipmentItemId", "ShipmentItem", "ShipmentItemId")]);

    private static DatabaseModel Database(bool flag = true) =>
        new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Order(), Line(), Shipment(), ShipmentItem(), Unit(flag), Content()] };

    private static ProjectSettings Project(string packing = "HandlingUnit", string tree = "HandlingUnit:ParentHandlingUnitId") =>
        ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["ShipmentTables"] = "Shipment:ShipmentItem", ["TreeTables"] = tree, ["PackingTables"] = packing, ["AccessMode"] = "Ef"
        });

    private static PackingShape Shape(DatabaseModel database, ProjectSettings project) =>
        PackingPlan.ForUnit(database.Tables.Single(t => t.TableName == "HandlingUnit"), project, database)!;

    [TestMethod]
    public void The_unit_its_contents_the_measures_and_the_shipment_are_found_by_name_and_key()
    {
        var database = Database();
        var project = Project();
        var shape = Shape(database, project);
        Assert.AreEqual("HandlingUnitItem", shape.Content.TableName);
        Assert.AreEqual("ParentHandlingUnitId", shape.Parent.Name);
        Assert.AreEqual("WeightKg", shape.Weight!.Name);
        Assert.IsTrue(shape.HasVolume);
        Assert.AreEqual(1_000_000m, shape.DimensionDivisor);
        Assert.AreEqual("ShipmentItem", shape.Shipped!.Shape.Item.TableName);
        Assert.AreEqual("ShipmentId", shape.Shipment!.Name);
        Assert.IsFalse(shape.Forbids, "AllowsHazardous says what the unit allows");
        Assert.AreEqual("IsHazardous", shape.Hazardous!.Name);
        Assert.HasCount(0, PackingPlan.Problems(database, project));
        Assert.HasCount(1, PackingPlan.Touching(shape.Content, project, database));
    }

    [TestMethod]
    public void A_unit_table_that_is_not_a_tree_or_a_content_table_without_a_quantity_is_a_problem()
    {
        var notTree = PackingPlan.Problems(Database(), Project(tree: "Category"));
        Assert.HasCount(1, notTree);
        StringAssert.Contains(notTree[0], "TreeTables");
        var missing = PackingPlan.Problems(Database(), Project(packing: "Pallet"));
        Assert.HasCount(1, missing);
        StringAssert.Contains(missing[0], "must be tables of the database");
    }

    [TestMethod]
    public void Every_save_runs_the_rules_and_the_routes_use_them()
    {
        var database = Database();
        var project = Project();
        var shape = Shape(database, project);
        string context = PackingWriter.Context([shape], "ShopContext");
        StringAssert.Contains(context, "public static class HandlingUnitPacking");
        StringAssert.Contains(context, "public static class Packing");
        StringAssert.Contains(context, "context.ChangeTracker.Clear();");
        StringAssert.Contains(context, "PackingRuleException");
        StringAssert.Contains(context, PackingWords.HazardType);
        StringAssert.Contains(context, PackingWords.OverType);
        string routes = PackingWriter.MapLines(shape, "ShopContext");
        foreach (string route in new[] { PackingPlan.RollupRoute, PackingPlan.ListRoute, PackingPlan.CheckRoute })
            StringAssert.Contains(routes, route);
        Assert.IsTrue(RowShapePlan.Has(shape.Unit, project));
        Assert.IsTrue(RowShapePlan.Has(shape.Content, project));
        Assert.IsTrue(RowShapeWriter.HasSaveCheck(shape.Content, project));
    }

    [TestMethod]
    public void Without_a_hazard_flag_the_hazard_rule_is_not_written()
    {
        var database = Database(flag: false);
        var project = Project();
        var shape = Shape(database, project);
        Assert.IsNull(shape.Flag);
        string context = PackingWriter.Context([shape], "ShopContext");
        Assert.DoesNotContain("ForbidsAsync", context);
        Assert.DoesNotContain(PackingWords.HazardInside, context.Replace("PackingWords", ""), "no unit to mark, so nothing to check");
    }

    [TestMethod]
    public void The_python_and_rust_stacks_have_the_checks_and_the_routes()
    {
        var database = Database();
        var project = Project();
        var shape = Shape(database, project);
        var python = PythonPackingWriter.NamesFor(shape, project)!;
        StringAssert.Contains(PythonPackingWriter.UnitHelpers(python), "def check_packing_unit");
        StringAssert.Contains(PythonPackingWriter.Routes(python, "", ""), "/rollup");
        StringAssert.Contains(PythonPackingWriter.ContentHelpers(python), PackingWords.OverType);
        var dialect = CodeGenNew.Core.Sql.DialectInfo.For(SqlDialect.Sqlite);
        var rust = RustPackingWriter.NamesFor(shape, project, dialect)!;
        StringAssert.Contains(RustPackingWriter.UnitCode(rust), "async fn packing_rollup");
        StringAssert.Contains(RustPackingWriter.RouteLines(rust, "/api/handlingunits", ""), PackingPlan.CheckRoute);
        StringAssert.Contains(RustPackingWriter.ContentCode(rust), "async fn check_packing_content");
    }

    [TestMethod]
    public void Every_screen_has_the_bar_and_it_asks_for_the_check_only_when_contents_point_at_shipment_items()
    {
        var database = Database();
        var project = Project();
        var shape = Shape(database, project);
        CodeGenNew.Core.Rate.RatePlan.Remember(database, project);
        Assert.IsTrue(PackingScreens.HasBox(shape.Unit, project));
        Assert.IsFalse(PackingScreens.HasBox(shape.Content, project));
        foreach (var lines in new[] { PackingScreens.ReactBox(shape), PackingScreens.AngularBox(shape), PackingScreens.BlazorBox(shape) })
            StringAssert.Contains(string.Join("\n", lines), PackingScreens.CheckCaption);
        StringAssert.Contains(string.Join("\n", PackingScreens.ReactApiLines(shape)), PackingPlan.CheckRoute);
        StringAssert.Contains(string.Join("\n", PackingScreens.CsClientLines(shape, "/api/handlingunits")), "PackingRollupText");
        StringAssert.Contains(PackingScreens.WinUI3Members(shape, "_context"), "HandlingUnitPacking.RollupAsync(_context, id)");
        StringAssert.Contains(PackingScreens.DesktopBox(shape), "OnPackCheckClick");
    }

    [TestMethod]
    public void The_generated_tests_never_raise_a_packed_quantity()
    {
        var project = Project();
        Assert.IsTrue(PackingPlan.IsContentQuantity("HandlingUnitItem", "Quantity", project));
        Assert.IsFalse(PackingPlan.IsContentQuantity("SalesOrderLine", "Quantity", project));
    }
}
