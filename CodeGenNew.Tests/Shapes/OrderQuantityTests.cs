using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.OrderQuantity;

namespace CodeGenNew.Tests.Shapes;

/// <summary> OrderQuantityTables: a line's quantity follows the minimum and multiple of its product. </summary>
[TestClass]
public class OrderQuantityTests
{
    private static TableModel Item(bool rule = true) => Sample.Table("Item",
    [
        Sample.Column("ItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Description", SqlDbType.VarChar, characters: 60, ordinal: 2),
        Sample.Column(rule ? "MinimumOrderQuantity" : "Weight", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column(rule ? "OrderMultiple" : "Height", SqlDbType.Int, nullable: true, ordinal: 4),
    ], []);

    private static TableModel Line(string name = "SalesOrderLine", string quantity = "Quantity") => Sample.Table(name,
    [
        Sample.Column(name + "Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column(quantity, SqlDbType.Int, ordinal: 3),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId")]);

    private static DatabaseModel Database(TableModel? item = null, TableModel? line = null) => new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [item ?? Item(), line ?? Line()] };

    private static ProjectSettings Project(string setting = "SalesOrderLine") =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["OrderQuantityTables"] = setting, ["AccessMode"] = "Ef" });

    [TestMethod]
    public void The_line_table_is_enough_when_the_columns_have_their_usual_names()
    {
        var database = Database();
        var shape = OrderQuantityPlan.For(database.Tables[1], Project(), database)!;
        Assert.AreEqual("Quantity", shape.Quantity.Name);
        Assert.AreEqual("ItemId", shape.Link.Name);
        Assert.AreEqual("Item", shape.Product.TableName);
        Assert.AreEqual("MinimumOrderQuantity", shape.Minimum!.Name);
        Assert.AreEqual("OrderMultiple", shape.Multiple!.Name);
        Assert.HasCount(0, RowShapePlan.Problems(database, Project()));
        Assert.IsTrue(RowShapePlan.Has(database.Tables[1], Project()));
        Assert.IsNotNull(TableShapes.For(database.Tables[1], Project(), database).OrderQuantity);
        Assert.IsNotNull(TableShapes.For(database.Tables[0], Project(), database).OrderRuleProduct);
    }

    [TestMethod]
    [DataRow("Missing", "is not a table of the database")]
    [DataRow("SalesOrderLine:Missing", "needs a whole-number or decimal quantity column")]
    [DataRow("SalesOrderLine:Quantity:Missing", "needs a single-column foreign key")]
    public void A_setting_that_cannot_work_is_reported(string setting, string expected)
    {
        var problems = RowShapePlan.Problems(Database(), Project(setting));
        Assert.IsTrue(problems.Any(p => p.Contains(expected)), string.Join(" | ", problems));
    }

    [TestMethod]
    public void A_product_without_a_minimum_or_multiple_is_reported() =>
        Assert.IsTrue(RowShapePlan.Problems(Database(item: Item(rule: false)), Project()).Any(p => p.Contains("needs a single-column foreign key")));

    [TestMethod]
    public void The_api_judges_a_save_and_answers_the_rule()
    {
        var database = Database();
        var project = Project();
        OrderQuantityPlan.Remember(database, project);
        string code = RowShapeWriter.File(database, project, "ShopContext", []);
        Expect.Contains(code, "public sealed record OrderRule(");
        Expect.Contains(code, "await CheckOrderQuantityAsync(context, row, isNew)");
        Expect.Contains(code, "app.MapGet(\"/api/salesorderlines/order-rule\"");
    }

    [TestMethod]
    public void The_desktop_dialog_repeats_the_check_and_the_box_keeps_its_own_limits()
    {
        var database = Database();
        var project = Project();
        OrderQuantityPlan.Remember(database, project);
        var line = database.Tables[1];
        Expect.Contains(OrderQuantityDesktop.CheckLines(project, line, "_context"), "ErrorMessage = \"The quantity does not follow the order rule: \"");
        string box = OrderQuantityDesktop.Xaml(line, line.Columns[2], project, "<NumberBox Minimum=\"0\" SmallChange=\"1\" />\n");
        Expect.Contains(box, "SmallChange=\"{x:Bind ViewModel.OrderStep, Mode=OneWay}\"");
        Expect.Contains(box, "Minimum=\"0\"");
        Assert.AreEqual("x", OrderQuantityDesktop.Xaml(line, line.Columns[1], project, "x"), "another column is left alone");
    }

    [TestMethod]
    public void The_test_flags_bring_the_tests_of_the_rule()
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["OrderQuantityTables"] = "SalesOrderLine", ["PythonTests"] = "true", ["RustTests"] = "true" };
        var names = ProjectSettings.FromValues(values).ImpliedPlanTemplates.ToList();
        CollectionAssert.Contains(names, "PY_TestOrderQuantity");
        CollectionAssert.Contains(names, "RS_TestOrderQuantity");
        var plan = OrderQuantityTestPlan.For(Database(), Project())!;
        Assert.AreEqual("/api/items", plan.Product.Route);
        Assert.AreEqual("Min 10, multiples of 4", OrderQuantityTestPlan.Words(plan.Shape));
        CollectionAssert.AreEqual(new[] { 14, 8 }, OrderQuantityTestPlan.Refused(plan.Shape).ToArray());
    }

    [TestMethod]
    public void The_detector_suggests_an_order_line_whose_product_has_a_rule()
    {
        var found = DatabaseShapeDetector.Of(Database(), ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop" }));
        Assert.IsTrue(found.Any(d => d.Table == "SalesOrderLine" && d.Suggestion.Setting == "OrderQuantityTables"), string.Join(" | ", found.Select(d => d.Suggestion.Setting)));
    }

    private static DatabaseModel Priced()
    {
        var list = Sample.Table("PriceList",
        [
            Sample.Column("PriceListId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("CurrencyCode", SqlDbType.Char, characters: 3, ordinal: 2),
            Sample.Column("ValidFrom", SqlDbType.Date, ordinal: 3),
            Sample.Column("ValidTo", SqlDbType.Date, nullable: true, ordinal: 4),
        ], []);
        var price = Sample.Table("PriceListLine",
        [
            Sample.Column("PriceListLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("PriceListId", SqlDbType.Int, ordinal: 2),
            Sample.Column("ItemId", SqlDbType.Int, ordinal: 3),
            Sample.Column("MinQuantity", SqlDbType.Int, ordinal: 4),
            Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5),
            Sample.Column("OrderMultiple", SqlDbType.Int, nullable: true, ordinal: 6),
        ], [Sample.ForeignKey("PriceListId", "PriceList", "PriceListId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var order = Sample.Table("SalesOrder",
        [
            Sample.Column("SalesOrderId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("CurrencyCode", SqlDbType.Char, characters: 3, ordinal: 2),
        ], []);
        var line = Sample.Table("SalesOrderLine",
        [
            Sample.Column("SalesOrderLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("SalesOrderId", SqlDbType.Int, ordinal: 2),
            Sample.Column("ItemId", SqlDbType.Int, ordinal: 3),
            Sample.Column("Quantity", SqlDbType.Int, ordinal: 4),
        ], [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Item(rule: false), list, price, order, line] };
    }

    private static ProjectSettings PricedProject() => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["OrderQuantityTables"] = "SalesOrderLine", ["PriceListTables"] = "PriceListLine:PriceListId:ItemId:MinQuantity:UnitPrice:PriceList", ["AccessMode"] = "Ef"
    });

    [TestMethod]
    public void A_price_row_can_carry_the_rule_and_the_currency_comes_from_the_order()
    {
        var database = Priced();
        var project = PricedProject();
        CodeGenNew.Core.Price.PriceListPlan.Entries(project);
        var shape = OrderQuantityPlan.Resolve(OrderQuantityPlan.Entries(project)[0], database, project, out var problem)!;
        Assert.IsNull(problem, problem);
        Assert.IsNull(shape.Minimum, "the item has no rule columns here");
        Assert.AreEqual("OrderMultiple", shape.Prices!.Multiple!.Name);
        Assert.IsNull(shape.Prices.Minimum, "the quantity break of a price row is not a minimum order quantity");
        Assert.AreEqual("SalesOrderId", shape.Prices.Context.Name);
        Assert.AreEqual("document", shape.Prices.Query);
    }

    [TestMethod]
    public void A_copy_is_judged_in_the_api_and_the_desktop_list()
    {
        var database = Database();
        var project = Project();
        OrderQuantityPlan.Remember(database, project);
        Expect.Contains(RowShapeWriter.File(database, project, "ShopContext", []), "public static async Task<IResult?> CheckOrderCloneAsync(");
        Expect.Contains(OrderQuantityDesktop.CloneLines(project, database.Tables[1], "_context"), "return null;");
    }

    [TestMethod]
    public void The_react_test_row_holds_every_required_value_and_signs_in_only_where_writing_is_gated()
    {
        var line = Sample.Table("SalesOrderLine",
        [
            Sample.Column("SalesOrderLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
            Sample.Column("Quantity", SqlDbType.Int, ordinal: 3),
            Sample.Column("AddedOn", SqlDbType.DateTime2, ordinal: 4),
            Sample.Column("Note", SqlDbType.VarChar, characters: 40, ordinal: 5),
        ], [Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var database = Database(line: line);
        var project = Project();
        OrderQuantityPlan.Remember(database, project);

        string gated = string.Join("\n", OrderQuantityScreens.ReactBoxTests(line, project, "salesOrderLineApi", "SalesOrderLinePage", "Quantity", "Manager"));
        string open = string.Join("\n", OrderQuantityScreens.ReactBoxTests(line, project, "salesOrderLineApi", "SalesOrderLinePage", "Quantity"));

        Expect.Contains(gated, "salesOrderLineId: 1");
        Expect.Contains(gated, "itemId: 1");
        Expect.Contains(gated, "quantity: 500");
        Expect.Contains(gated, "addedOn:");
        Expect.Contains(gated, "note:");
        Expect.Contains(gated, "setSession({ token: 'abc', user: { name: 'Pat', role: 'Manager' } });");
        Expect.DoesNotContain(open, "setSession");
    }
}
