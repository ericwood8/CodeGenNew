using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> UnitLineTables naming the cart item table: a product is put in the cart in one of its units, in every API and every front end, and a cart with no units reads as before. </summary>
[TestClass]
public class CartUnitTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Int, nullable: nullable, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 40, ordinal: ordinal);

    private static DatabaseModel Shop(bool units = true)
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var unit = Sample.Table("UnitOfMeasure", [Key("UnitOfMeasureId"), Words("Code", 2)], []);
        var pack = Sample.Table("ItemUnit", [Key("ItemUnitId"), Number("ItemId", 2), Number("UnitOfMeasureId", 3), Sample.Column("BaseQuantity", SqlDbType.Decimal, ordinal: 4)],
            [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")]);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        // the unit columns of a line are what makes a table a unit line: without them the line has none
        var line = units
            ? Sample.Table("CartItem",
                [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("UnitOfMeasureId", 4, nullable: true), Sample.Column("UnitQuantity", SqlDbType.Decimal, nullable: true, ordinal: 5),
                 Number("Quantity", 6), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 7), Sample.Column("PackPrice", SqlDbType.Decimal, nullable: true, ordinal: 8)],
                [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")])
            : Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
                [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var order = Sample.Table("Orders", [Key("OrdersId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var orderLine = units
            ? Sample.Table("OrdersLine",
                [Key("OrdersLineId"), Number("OrdersId", 2), Number("ItemId", 3), Number("UnitOfMeasureId", 4, nullable: true), Sample.Column("UnitQuantity", SqlDbType.Decimal, nullable: true, ordinal: 5),
                 Number("Quantity", 6), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 7)],
                [Sample.ForeignKey("OrdersId", "Orders", "OrdersId"), Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")])
            : Sample.Table("OrdersLine", [Key("OrdersLineId"), Number("OrdersId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
                [Sample.ForeignKey("OrdersId", "Orders", "OrdersId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, unit, pack, cart, line, order, orderLine] };
    }

    private static ProjectSettings Project(bool units)
    {
        var values = new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["CartOrderTable"] = "Orders", ["CartOrderLineTable"] = "OrdersLine", ["CartAnonymous"] = "false",
        };
        if (units)
        {
            values["UnitTables"] = "ItemUnit";
            values["UnitLineTables"] = "CartItem,OrdersLine";
        }
        return ProjectSettings.FromValues(values);
    }

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_unit_of_a_cart_line_is_not_taken_for_the_product()
    {
        var database = Shop();
        var project = Project(true);
        var shape = CartPlan.For(database, project)!;
        Assert.AreEqual("Item", shape.Product.TableName);
        Assert.AreEqual("UnitOfMeasureId", shape.Units!.Unit.Name);
        Assert.AreEqual("UnitQuantity", shape.Units.Entered.Name);
        Assert.AreEqual("PackPrice", shape.Units.PerUnit!.Name);
        Assert.AreEqual("OrdersLine", shape.Orders!.Units!.Table.TableName);
        Assert.IsTrue(CartScreens.For(database, project)!.HasUnits);
    }

    [TestMethod]
    public void A_cart_with_no_units_has_none()
    {
        var shape = CartPlan.For(Shop(false), Project(false));
        Assert.IsNull(shape!.Units);
        Assert.IsNull(shape.Orders!.Units);
    }

    [TestMethod]
    public void The_aspnet_routes_take_the_unit_and_answer_it()
    {
        var database = Shop();
        string text = Flat(CartWriter.File(database, Project(true), "ShopContext", []));
        StringAssert.Contains(text, "public sealed record CartQuantity(decimal Quantity, string? Unit = null);");
        StringAssert.Contains(text, "string? Unit, decimal? UnitQuantity, decimal? PackPrice");
        StringAssert.Contains(text, "private static async Task<int?> UnitOfAsync(");
        StringAssert.Contains(text, "CartItemUnitLine.ApplyAsync(context, probe)");
        StringAssert.Contains(text, "body.Quantity, body.Unit)");
        StringAssert.Contains(text, "string? Unit)> Parse(string? text)");
        StringAssert.Contains(text, "This product is in two different units");
        StringAssert.Contains(text, "UnitQuantity = (decimal?)line.UnitQuantity");
    }

    [TestMethod]
    public void The_aspnet_routes_are_the_same_without_units()
    {
        string text = Flat(CartWriter.File(Shop(false), Project(false), "ShopContext", []));
        StringAssert.Contains(text, "public sealed record CartQuantity(decimal Quantity);");
        Assert.IsFalse(text.Contains("UnitOfAsync") || text.Contains("PackPrice") || text.Contains("UnitQuantity") || text.Contains("string? Unit"), "a cart with no units has no unit in its routes");
    }

    [TestMethod]
    public void The_python_routes_take_the_unit_and_answer_it()
    {
        string text = Flat(PythonCartWriter.File(Shop(), Project(true)));
        StringAssert.Contains(text, "    unit: str | None = None");
        StringAssert.Contains(text, "def unit_of(session: Session, product, code: str):");
        StringAssert.Contains(text, "apply_unit_line(session, probe)");
        StringAssert.Contains(text, "\"packPrice\"");
        StringAssert.Contains(text, "This product is in two different units");
        string plain = Flat(PythonCartWriter.File(Shop(false), Project(false)));
        Assert.IsFalse(plain.Contains("unit_of") || plain.Contains("packPrice"), "a cart with no units has no unit in its routes");
    }

    [TestMethod]
    public void The_rust_routes_take_the_unit_and_answer_it()
    {
        string text = Flat(RustCartWriter.File(Shop(), Project(true)));
        StringAssert.Contains(text, "unit: Option<&str>");
        StringAssert.Contains(text, "#[serde(rename = \"packPrice\")]");
        StringAssert.Contains(text, "put_product(&pool, &cart, product, body.quantity, body.unit.as_deref()");
        StringAssert.Contains(text, "This product is in two different units");
        string plain = Flat(RustCartWriter.File(Shop(false), Project(false)));
        Assert.IsFalse(plain.Contains("packPrice") || plain.Contains("unit_quantity"), "a cart with no units has no unit in its routes");
    }

    [TestMethod]
    public void The_product_row_button_adds_in_the_unit_the_bar_was_given()
    {
        foreach (bool units in new[] { true, false })
        {
            var plan = CartScreens.For(Shop(units), Project(units))!;
            var buttons = new Dictionary<string, string>
            {
                ["react"] = CartReactCode.Bar(plan, "api") + CartReactCode.Api(plan),
                ["angular"] = CartAngularCode.RowButtons(plan, "services") + CartAngularCode.Service(plan),
                ["blazor"] = CartBlazorCode.RowButton(plan, "Shop"),
                ["desktop"] = CartDesktopCode.Page(plan, "Shop", ""),
            };
            foreach (var (name, text) in buttons)
            {
                string flat = Flat(text);
                string expected = name switch { "react" => "rememberedUnit()", "angular" => "rememberedUnit()", "blazor" => "ShoppingCartClient.Unit.Trim()", _ => "ShoppingChoice.Unit.Trim()" };
                Assert.AreEqual(units, flat.Contains(expected), name + (units ? " does not pass the unit" : " passes a unit"));
            }
        }
    }

    [TestMethod]
    public void The_visitor_shop_puts_a_product_in_a_unit_only_for_a_cart_with_units()
    {
        foreach (bool units in new[] { true, false })
        {
            var plan = CartScreens.For(Shop(units), Project(units))!;
            var pages = new Dictionary<string, (string Text, string Expected)>
            {
                ["react"] = (CartVisitorCode.ReactPage(plan, "api") + CartVisitorCode.ReactTest(plan, "api") + CartReactCode.Api(plan), "units[product]?.trim()"),
                ["angular"] = (CartVisitorCode.AngularComponent(plan, "services") + CartAngularCode.Service(plan), "this.units[product]?.trim()"),
                ["blazor"] = (CartVisitorCode.BlazorPage(plan, "Shop") + CartBlazorCode.Client(plan, "Shop"), "SetAsync(int product, decimal quantity, string? unit = null)"),
            };
            foreach (var (name, (text, expected)) in pages)
            {
                string flat = Flat(text);
                Assert.IsFalse(flat.Contains('«') || flat.Contains('»'), name + " left a block marker");
                Assert.AreEqual(units, flat.Contains(expected) || (name == "react" && flat.Contains("units[product]?.trim() || undefined")), name + (units ? " has no unit in the shop" : " has a unit in the shop"));
            }
        }
    }

    [TestMethod]
    public void The_screens_have_a_unit_box_only_for_a_cart_with_units()
    {
        foreach (bool units in new[] { true, false })
        {
            var database = Shop(units);
            var project = Project(units);
            var plan = CartScreens.For(database, project)!;
            var texts = new Dictionary<string, string>
            {
                ["react"] = CartReactCode.Page(plan, "api"),
                ["angular"] = CartAngularCode.Component(plan, "services") + CartAngularCode.Html(plan),
                ["blazor"] = CartBlazorCode.Page(plan, "Shop"),
                ["desktop"] = CartDesktopCode.Page(plan, "Shop", ""),
                ["winui3"] = CartDesktopCode.WinUI3Service(database, project, "Shop", "ShopContext", [], "Shop.ViewModels"),
            };
            foreach (var (name, text) in texts)
            {
                string flat = Flat(text);
                Assert.IsFalse(flat.Contains('«') || flat.Contains('»'), name + " left a block marker");
                if (units)
                    StringAssert.Contains(flat, "nit", name);
                Assert.AreEqual(units, flat.Contains("unit.Trim()") || flat.Contains("unit.trim()") || flat.Contains("_unit.Text.Trim()") || flat.Contains("UnitOfAsync"), name + (units ? " has no unit" : " has a unit"));
            }
        }
    }
}
