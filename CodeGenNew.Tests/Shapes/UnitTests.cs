using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Traceability;
using CodeGenNew.Core.Units;

namespace CodeGenNew.Tests.Shapes;

/// <summary> UnitTables: the pack levels of an item, what a unit holds, one row for an item and a unit, one base unit and the conversion between units. </summary>
[TestClass]
public class UnitTests
{
    private static TableModel Item() => Sample.Table("Item",
    [
        Sample.Column("ItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 30, ordinal: 2),
        Sample.Column("IsDecimalAllowed", SqlDbType.Bit, ordinal: 3),
    ], []);

    private static TableModel UnitOfMeasure() => Sample.Table("UnitOfMeasure",
    [
        Sample.Column("UnitOfMeasureId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Code", SqlDbType.VarChar, characters: 10, ordinal: 2),
        Sample.Column("Name", SqlDbType.VarChar, characters: 60, ordinal: 3),
    ], []);

    private static TableModel ItemUnit() => Sample.Table("ItemUnit",
    [
        Sample.Column("ItemUnitId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column("UnitOfMeasureId", SqlDbType.Int, ordinal: 3),
        Sample.Column("BaseQuantity", SqlDbType.Decimal, ordinal: 4),
        Sample.Column("IsBase", SqlDbType.Bit, ordinal: 5),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")]);

    private static DatabaseModel Database() => new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Item(), UnitOfMeasure(), ItemUnit()] };

    private static ProjectSettings Project() => ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["UnitTables"] = "ItemUnit", ["AccessMode"] = "Ef" });

    private static UnitShape Shape()
    {
        var database = Database();
        return UnitPlan.For(database.Tables.Single(t => t.TableName == "ItemUnit"), Project(), database)!;
    }

    [TestMethod]
    public void The_pack_level_table_is_found_by_its_keys_and_columns()
    {
        var shape = Shape();
        Assert.AreEqual("ItemId", shape.Item.Name);
        Assert.AreEqual("UnitOfMeasureId", shape.Unit.Name);
        Assert.AreEqual("UnitOfMeasure", shape.UnitTable.TableName);
        Assert.AreEqual("Code", shape.UnitCode.Name);
        Assert.AreEqual("BaseQuantity", shape.Quantity.Name);
        Assert.AreEqual("IsBase", shape.Base!.Name);
        Assert.AreEqual("IsDecimalAllowed", shape.Fractions!.Name);
        Assert.HasCount(0, UnitPlan.Problems(Database(), Project()));
    }

    [TestMethod]
    public void A_missing_table_or_a_table_without_a_unit_is_a_problem()
    {
        var missing = UnitPlan.Problems(Database(), ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["UnitTables"] = "Nothing,Item" }));
        Assert.HasCount(2, missing);
        StringAssert.Contains(missing[0], "UnitTables");
        StringAssert.Contains(missing[1], "UnitTables");
    }

    [TestMethod]
    public void The_table_is_suggested_when_it_is_not_listed_yet()
    {
        var suggestions = DatabaseShapeDetector.Of(Database(), ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop" }));
        Assert.IsTrue(suggestions.Any(s => s.Suggestion.Setting == "UnitTables" && s.Suggestion.Item == "ItemUnit" && s.Suggestion.Fits), "UnitTables is suggested for ItemUnit");
    }

    [TestMethod]
    public void The_rules_and_the_conversion_are_written_once_and_the_route_uses_them()
    {
        var shape = Shape();
        string context = TraceWriter.Context([], [], [], [], "ShopContext", [shape]);
        StringAssert.Contains(context, "public static class ItemUnitUnits");
        StringAssert.Contains(context, UnitWords.QuantityType);
        StringAssert.Contains(context, UnitWords.BaseQuantityType);
        StringAssert.Contains(context, UnitWords.TakenType);
        StringAssert.Contains(context, UnitWords.BaseTakenType);
        StringAssert.Contains(context, UnitWords.FractionType);
        StringAssert.Contains(context, "ChangeTracker.Entries<ItemUnit>");
        StringAssert.Contains(UnitWriter.MapLines(shape, "ShopContext"), UnitPlan.ConvertRoute);
        StringAssert.Contains(UnitWriter.Code(shape, "ShopContext"), "ItemUnitUnits.ConvertAsync");
    }

    private static TableModel OrderLine() => Sample.Table("OrderLine",
    [
        Sample.Column("OrderLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column("UnitOfMeasureId", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column("UnitQuantity", SqlDbType.Decimal, nullable: true, ordinal: 4),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 5),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")]);

    private static ProjectSettings LineProject() => ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["UnitTables"] = "ItemUnit", ["UnitLineTables"] = "OrderLine", ["AccessMode"] = "Ef" });

    private static DatabaseModel LineDatabase() => new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Item(), UnitOfMeasure(), ItemUnit(), OrderLine()] };

    [TestMethod]
    public void A_line_with_a_unit_and_the_quantity_in_it_stores_the_quantity_of_the_base_unit()
    {
        var database = LineDatabase();
        var project = LineProject();
        var line = UnitPlan.ForLine(database.Tables.Single(t => t.TableName == "OrderLine"), project, database)!;
        Assert.AreEqual("UnitQuantity", line.Entered.Name);
        Assert.AreEqual("Quantity", line.Quantity.Name);
        Assert.HasCount(0, UnitPlan.Problems(database, project));
        string context = TraceWriter.Context([], [], [], [], "ShopContext", [Shape()], [line]);
        StringAssert.Contains(context, "public static class OrderLineUnitLine");
        StringAssert.Contains(context, "OrderLineUnitLine.ApplyAsync");
        StringAssert.Contains(UnitWriter.LineSaveLines(line), "OrderLineUnitLine.ApplyAsync(context, row)");
        var python = PythonUnitWriter.LineFor(line, project)!;
        StringAssert.Contains(PythonUnitWriter.LineHelpers(python), "def apply_unit_line");
        var rust = RustUnitWriter.LineFor(line, project, CodeGenNew.Core.Sql.DialectInfo.For(SqlDialect.Sqlite))!;
        StringAssert.Contains(RustUnitWriter.LineCode(rust), "async fn apply_unit_line");
    }

    private static TableModel Chained(string name, string parent, string parentKey) => Sample.Table(name,
    [
        Sample.Column(name + "Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column(parentKey, SqlDbType.Int, ordinal: 2),
        Sample.Column("UnitOfMeasureId", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column("UnitQuantity", SqlDbType.Decimal, nullable: true, ordinal: 4),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 5),
    ], [Sample.ForeignKey(parentKey, parent, parent + "Id"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")]);

    [TestMethod]
    public void A_line_without_a_key_to_the_item_reaches_it_through_the_lines_it_points_at()
    {
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Item(), UnitOfMeasure(), ItemUnit(), OrderLine(), Chained("ShipLine", "OrderLine", "OrderLineId"), Chained("ShipPack", "ShipLine", "ShipLineId")] };
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["UnitTables"] = "ItemUnit", ["UnitLineTables"] = "OrderLine,ShipLine,ShipPack", ["AccessMode"] = "Ef" });
        Assert.HasCount(0, UnitPlan.Problems(database, project));
        var ship = UnitPlan.ForLine(database.Tables.Single(t => t.TableName == "ShipLine"), project, database)!;
        var pack = UnitPlan.ForLine(database.Tables.Single(t => t.TableName == "ShipPack"), project, database)!;
        Assert.AreEqual(1, ship.Via!.Count);
        Assert.AreEqual(2, pack.Via!.Count);
        Assert.IsNull(UnitPlan.ForLine(database.Tables.Single(t => t.TableName == "OrderLine"), project, database)!.Via);
        StringAssert.Contains(UnitWriter.Line(pack, "ShopContext"), "key2.Value");
        StringAssert.Contains(PythonUnitWriter.LineHelpers(PythonUnitWriter.LineFor(pack, project)!), "item_key");
        StringAssert.Contains(RustUnitWriter.LineCode(RustUnitWriter.LineFor(pack, project, CodeGenNew.Core.Sql.DialectInfo.For(SqlDialect.Sqlite))!), "item_key");
    }

    [TestMethod]
    public void The_order_rule_is_shown_on_the_quantity_in_the_unit_of_a_line_that_has_one()
    {
        var item = Sample.Table("Item",
        [
            Sample.Column("ItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 30, ordinal: 2),
            Sample.Column("IsDecimalAllowed", SqlDbType.Bit, ordinal: 3),
            Sample.Column("OrderMultiple", SqlDbType.Int, nullable: true, ordinal: 4),
        ], []);
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [item, UnitOfMeasure(), ItemUnit(), OrderLine()] };
        var project = ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["UnitTables"] = "ItemUnit", ["UnitLineTables"] = "OrderLine", ["OrderQuantityTables"] = "OrderLine:Quantity:ItemId:MinimumOrderQuantity:OrderMultiple", ["AccessMode"] = "Ef",
        });
        RatePlan.Remember(database, project);
        CodeGenNew.Core.OrderQuantity.OrderQuantityPlan.Remember(database, project);
        var line = database.Tables.Single(t => t.TableName == "OrderLine");
        Assert.IsTrue(CodeGenNew.Core.OrderQuantity.OrderQuantityScreens.IsQuantity(line, line.FindColumn("UnitQuantity")!, project));
        Assert.IsFalse(CodeGenNew.Core.OrderQuantity.OrderQuantityScreens.IsQuantity(line, line.FindColumn("Quantity")!, project));
    }

    [TestMethod]
    public void A_line_table_without_a_unit_key_or_the_quantity_in_the_unit_is_a_problem()
    {
        var database = LineDatabase();
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["UnitTables"] = "ItemUnit", ["UnitLineTables"] = "Item" });
        var problems = UnitPlan.Problems(database, project);
        Assert.HasCount(1, problems);
        StringAssert.Contains(problems[0], "UnitLineTables");
    }

    [TestMethod]
    public void The_python_and_rust_stacks_have_the_check_and_the_route()
    {
        var project = Project();
        var shape = Shape();
        var python = PythonUnitWriter.For(shape, project)!;
        StringAssert.Contains(PythonUnitWriter.Helpers(python), "def check_unit");
        StringAssert.Contains(PythonUnitWriter.Routes(python, "", ""), "def convert_units");
        var rust = RustUnitWriter.For(shape, project, CodeGenNew.Core.Sql.DialectInfo.For(SqlDialect.Sqlite))!;
        string code = RustUnitWriter.Code(rust);
        StringAssert.Contains(code, "async fn check_unit");
        StringAssert.Contains(code, "async fn convert_units");
    }

    [TestMethod]
    public void Every_screen_has_the_convert_units_box_on_the_pack_level_list()
    {
        var database = Database();
        var project = Project();
        RatePlan.Remember(database, project);
        var box = TraceScreens.Of(database.Tables.Single(t => t.TableName == "ItemUnit"), project)!;
        Assert.IsNull(TraceScreens.Of(database.Tables.Single(t => t.TableName == "UnitOfMeasure"), project));
        foreach (var lines in new[] { TraceScreens.ReactBox(box), TraceScreens.AngularBox(box), TraceScreens.BlazorBox(box) })
            StringAssert.Contains(string.Join("\n", lines), TraceScreens.ConvertCaption);
        StringAssert.Contains(string.Join("\n", TraceScreens.ReactApiLines(box)), "/convert?item=");
        StringAssert.Contains(string.Join("\n", TraceScreens.CsClientLines(box, "/api/itemunits")), "ConvertUnitsAsync");
        StringAssert.Contains(TraceScreens.WinUI3Members(box, "_context"), "ItemUnitUnits.ConvertAsync(_context");
        StringAssert.Contains(TraceScreens.DesktopHandlers(box), "OnTraceConvertClick");
    }
}
