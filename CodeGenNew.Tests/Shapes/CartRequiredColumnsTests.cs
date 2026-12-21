using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> CartTable on tables that have more than the cart needs: a unit label on the line, columns that cannot be NULL and come from the customer (cart) or from the cart (order), and a line number. </summary>
[TestClass]
public class CartRequiredColumnsTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Int, nullable: nullable, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 40, ordinal: ordinal);

    private static DatabaseModel Shop()
    {
        var site = Sample.Table("Site", [Key("SiteId"), Words("Name", 2)], []);
        var unit = Sample.Table("UnitOfMeasure", [Key("UnitOfMeasureId"), Words("Code", 2)], []);
        var method = Sample.Table("ShipMethod", [Key("ShipMethodId"), Words("Code", 2)], []);
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2), Number("SiteId", 3)], [Sample.ForeignKey("SiteId", "Site", "SiteId")]);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3), Number("SiteId", 4), Number("ShipMethodId", 5, nullable: true), Sample.Column("ConvertedOn", SqlDbType.DateTime, nullable: true, ordinal: 6)],
            [Sample.ForeignKey("CustomerId", "Customer", "CustomerId"), Sample.ForeignKey("SiteId", "Site", "SiteId"), Sample.ForeignKey("ShipMethodId", "ShipMethod", "ShipMethodId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5), Number("UnitOfMeasureId", 6, nullable: true)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")]);
        var order = Sample.Table("SalesOrder", [Key("SalesOrderId"), Number("CustomerId", 2), Number("SiteId", 3), Number("ShipMethodId", 4), Sample.Column("OrderStatusId", SqlDbType.Int, defaultSql: "((1))", ordinal: 5)],
            [Sample.ForeignKey("CustomerId", "Customer", "CustomerId"), Sample.ForeignKey("SiteId", "Site", "SiteId"), Sample.ForeignKey("ShipMethodId", "ShipMethod", "ShipMethodId")]);
        var orderLine = Sample.Table("SalesOrderLine", [Key("SalesOrderLineId"), Number("SalesOrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5),
            Sample.Column("LineNumber", SqlDbType.SmallInt, ordinal: 6), Sample.Column("UnitOfMeasureId", SqlDbType.Int, defaultSql: "((2))", ordinal: 7)],
            [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [site, unit, method, buyer, item, cart, line, order, orderLine] };
    }

    private static ProjectSettings Project(params (string Key, string Value)[] more)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart" };
        foreach (var (key, value) in more)
            values[key] = value;
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void A_nullable_unit_key_on_the_line_is_a_label_and_not_a_second_product()
    {
        var shape = CartPlan.For(Shop(), Project())!;
        Assert.AreEqual("ItemId", shape.ItemProduct.Name);
        Assert.HasCount(0, CartPlan.Problems(Shop(), Project()));
    }

    [TestMethod]
    public void A_cart_column_that_cannot_be_null_is_taken_from_the_customer_when_the_cart_is_opened()
    {
        var shape = CartPlan.For(Shop(), Project())!;
        Assert.HasCount(1, shape.FromBuyer);
        Assert.AreEqual("SiteId", shape.FromBuyer[0].Target.Name);
        Assert.AreEqual("SiteId", shape.FromBuyer[0].Source.Name);
        string cs = CartWriter.File(Shop(), Project(), "ShopContext", []);
        Expect.Contains(cs, "var customerRow = await context.Set<Customer>().AsNoTracking().FirstAsync(x => x.CustomerId == buyer);");
        Expect.Contains(cs, "SiteId = customerRow.SiteId");
    }

    // the shop of a visitor: the cart's buyer and session key are optional and the site is named by a host
    private static DatabaseModel Visitor(bool hostColumn)
    {
        var site = Sample.Table("Site", hostColumn ? [Key("SiteId"), Words("Name", 2), Words("HostName", 3)] : [Key("SiteId"), Words("Name", 2)], []);
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2), Number("SiteId", 3)], [Sample.ForeignKey("SiteId", "Site", "SiteId")]);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2, nullable: true), Words("Status", 3), Number("SiteId", 4), Sample.Column("SessionKey", SqlDbType.VarChar, characters: 64, nullable: true, ordinal: 5)],
            [Sample.ForeignKey("CustomerId", "Customer", "CustomerId"), Sample.ForeignKey("SiteId", "Site", "SiteId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [site, buyer, item, cart, line] };
    }

    [TestMethod]
    public void A_visitors_cart_takes_a_column_that_cannot_be_null_from_the_site_that_names_the_host()
    {
        var project = Project(("CartAnonymous", "true"));
        var shape = CartPlan.For(Visitor(hostColumn: true), project)!;
        Assert.HasCount(1, shape.FromHost);
        Assert.AreEqual("HostName", shape.FromHost[0].Host.Name);
        string cs = CartWriter.File(Visitor(hostColumn: true), project, "ShopContext", []);
        Expect.Contains(cs, "OpenGuestAsync(ShopContext context, HttpContext http");
        Expect.Contains(cs, "string host0 = http.Request.Host.Host;");
        Expect.Contains(cs, "Where(x => x.HostName == host0)");
        Expect.Contains(cs, "SiteId = site0.Value");
        Expect.Contains(cs, "OrderBy(x => x.SiteId)");   // the first site answers a host nobody names
    }

    [TestMethod]
    public void A_visitors_cart_has_nothing_to_take_the_column_from_without_a_host_column()
    {
        var problems = CartPlan.Problems(Visitor(hostColumn: false), Project(("CartAnonymous", "true")));
        Assert.HasCount(1, problems);
        Expect.Contains(problems[0], "HostName");
    }

    [TestMethod]
    public void An_order_takes_the_carts_values_and_numbers_its_lines()
    {
        var project = Project(("CartOrderTable", "SalesOrder"));
        var shape = CartPlan.For(Shop(), project);
        Assert.IsNotNull(shape, string.Join(" | ", CartPlan.Problems(Shop(), project)));
        CollectionAssert.AreEquivalent(new[] { "SiteId", "ShipMethodId" }, shape!.Orders!.FromCart.Select(c => c.Target.Name).ToList());
        Assert.AreEqual("LineNumber", shape.Orders.LineNumber!.Name);
        Assert.HasCount(0, CartPlan.Problems(Shop(), project));

        string cs = CartWriter.File(Shop(), project, "ShopContext", []);
        Expect.Contains(cs, "if (cart.ShipMethodId is null)");
        Expect.Contains(cs, "The cart has no Ship Method Id yet: set it before checking out.");
        Expect.Contains(cs, "ShipMethodId = cart.ShipMethodId.Value");
        Expect.Contains(cs, "SiteId = cart.SiteId");
        Expect.Contains(cs, "SetProperty(x => x.ConvertedOn, DateTime.Now)");   // the cart says when it was converted
        Expect.Contains(cs, "int lineNumber = 0;");
        Expect.Contains(cs, "LineNumber = (short)lineNumber");
        // the entity writes 0 for a whole-number column, so a default of the database is written by the cart (never 0, which is what the entity writes anyway)
        Assert.AreEqual("OrderStatusId", shape.Orders.Defaults.Single().Column.Name);
        Expect.Contains(cs, "OrderStatusId = 1");
        Expect.Contains(cs, "UnitOfMeasureId = 2");
    }
}
