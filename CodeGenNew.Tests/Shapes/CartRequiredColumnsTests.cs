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
        var orderStatus = Sample.Table("OrderStatus", [Key("OrderStatusId"), Words("Name", 2)], []);
        var site = Sample.Table("Site", [Key("SiteId"), Words("Name", 2)], []);
        var unit = Sample.Table("UnitOfMeasure", [Key("UnitOfMeasureId"), Words("Code", 2)], []);
        var method = Sample.Table("ShipMethod", [Key("ShipMethodId"), Words("Code", 2)], []);
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2), Number("SiteId", 3), Words("Email", 4)], [Sample.ForeignKey("SiteId", "Site", "SiteId")]);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4), Words("Name", 5)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3), Number("SiteId", 4), Number("ShipMethodId", 5, nullable: true), Sample.Column("ConvertedOn", SqlDbType.DateTime, nullable: true, ordinal: 6)],
            [Sample.ForeignKey("CustomerId", "Customer", "CustomerId"), Sample.ForeignKey("SiteId", "Site", "SiteId"), Sample.ForeignKey("ShipMethodId", "ShipMethod", "ShipMethodId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5), Number("UnitOfMeasureId", 6, nullable: true)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("UnitOfMeasureId", "UnitOfMeasure", "UnitOfMeasureId")]);
        var order = Sample.Table("SalesOrder", [Key("SalesOrderId"), Number("CustomerId", 2), Number("SiteId", 3), Number("ShipMethodId", 4), Sample.Column("OrderStatusId", SqlDbType.Int, defaultSql: "((1))", ordinal: 5), Sample.Column("OrderNumber", SqlDbType.VarChar, characters: 20, nullable: true, ordinal: 6)],
            [Sample.ForeignKey("CustomerId", "Customer", "CustomerId"), Sample.ForeignKey("SiteId", "Site", "SiteId"), Sample.ForeignKey("ShipMethodId", "ShipMethod", "ShipMethodId"), Sample.ForeignKey("OrderStatusId", "OrderStatus", "OrderStatusId")]);
        var orderLine = Sample.Table("SalesOrderLine", [Key("SalesOrderLineId"), Number("SalesOrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5),
            Sample.Column("LineNumber", SqlDbType.SmallInt, ordinal: 6), Sample.Column("UnitOfMeasureId", SqlDbType.Int, defaultSql: "((2))", ordinal: 7)],
            [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [orderStatus, site, unit, method, buyer, item, cart, line, order, orderLine] };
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
        Expect.Contains(cs, "The cart has no Ship Method yet: set it before checking out.");
        Expect.Contains(cs, "ShipMethodId = cart.ShipMethodId.Value");
        Expect.Contains(cs, "SiteId = cart.SiteId");
        Expect.Contains(cs, "SetProperty(x => x.ConvertedOn, DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified))");   // the cart says when it was converted
        Expect.Contains(cs, "int lineNumber = 0;");
        Expect.Contains(cs, "LineNumber = (short)lineNumber");
        // the entity writes 0 for a whole-number column, so a default of the database is written by the cart (never 0, which is what the entity writes anyway)
        Assert.AreEqual("OrderStatusId", shape.Orders.Defaults.Single().Column.Name);
        Expect.Contains(cs, "OrderStatusId = 1");
        Expect.Contains(cs, "UnitOfMeasureId = 2");
    }

    [TestMethod]
    public void The_order_number_a_buyer_knows_is_answered_at_checkout()
    {
        var project = Project(("CartOrderTable", "SalesOrder"));
        Assert.AreEqual("OrderNumber", CartPlan.For(Shop(), project)!.Orders!.Number!.Name);
        Expect.Contains(CartWriter.File(Shop(), project, "ShopContext", []), "return Results.Ok(new { order = order.SalesOrderId, number = order.OrderNumber });");
    }

    [TestMethod]
    public void An_order_status_that_is_a_key_is_read_as_the_lookups_name_and_orders_are_listed_by_number()
    {
        var project = Project(("CartOrderTable", "SalesOrder"), ("OrderTrackEmail", "Email"));
        var orders = CartPlan.For(Shop(), project)!.Orders!;
        Assert.AreEqual("OrderStatus", orders.StatusLabel!.Lookup.TableName);
        Assert.AreEqual("Name", orders.StatusLabel.Text.Name);
        Assert.HasCount(0, OrderTrackPlan.Problems(Shop(), project));

        string cs = CartWriter.File(Shop(), project, "ShopContext", []);
        Expect.Contains(cs, "number = x.OrderNumber, placedOn");
        Expect.Contains(OrderTrackWriter.Code(OrderTrackPlan.For(Shop(), project)!, "ShopContext", project), "Status = context.Set<OrderStatus>().Where(l => l.OrderStatusId == x.OrderStatusId).Select(l => l.Name).FirstOrDefault()");
    }

    [TestMethod]
    public void The_python_and_rust_checkout_answer_the_order_number_too()
    {
        var project = Project(("CartOrderTable", "SalesOrder"));
        string py = PythonCartWriter.File(Shop(), project);
        Expect.Contains(py, "return {\"order\": key, \"number\": order.order_number}");
        Expect.Contains(py, "\"number\": row.order_number, \"placedOn\"");
        string rs = RustCartWriter.File(Shop(), project);
        Expect.Contains(rs, "Ok(Json(Ordered { order, number }))");
        Expect.Contains(rs, "OrderChoice { id, number, placed_on, total }");
    }

    [TestMethod]
    public void A_choice_the_order_needs_is_offered_on_the_cart_and_set_by_the_buyer()
    {
        var project = Project(("CartOrderTable", "SalesOrder"));
        var need = CartPlan.For(Shop(), project)!.Orders!.Needs.Single();
        Assert.AreEqual("ShipMethodId", need.Column.Name);
        Assert.AreEqual("ShipMethod", need.Lookup.TableName);
        Assert.AreEqual("Code", need.Text.Name);

        string cs = CartWriter.File(Shop(), project, "ShopContext", []);
        Expect.Contains(cs, "app.MapGet(\"/api/carts/{id}/needs\", NeedsAsync)");
        Expect.Contains(cs, "app.MapPut(\"/api/carts/{id}/needs\", SetNeedAsync)");
        Expect.Contains(cs, "new CartNeedView(\"shipMethodId\", \"Ship Method\", cart.ShipMethodId,");
        Expect.Contains(cs, "case \"shipMethodId\":");
        Assert.IsTrue(CartReactCode.Page(new CartScreenPlan(CartPlan.For(Shop(), project)!, "carts", "customers", "customer"), "api").Contains("setNeed(cart.id, need.field"));
    }

    [TestMethod]
    public void A_product_with_no_description_is_described_by_its_name_and_a_zero_line_is_answered()
    {
        var project = Project(("CartOrderTable", "SalesOrder"));
        Assert.AreEqual("Name", CartPlan.For(Shop(), project)!.DescriptionFallback!.Name);
        string cs = CartWriter.File(Shop(), project, "ShopContext", []);
        Expect.Contains(cs, "x.Description == null || x.Description == \"\" ? x.Name ?? \"\" : x.Description");
        Expect.Contains(cs, "if (asked <= 0)");
        Expect.Contains(PythonCartWriter.File(Shop(), project), "row.description or row.name or \"\"");
        Expect.Contains(RustCartWriter.File(Shop(), project), "COALESCE(NULLIF(");
    }

    [TestMethod]
    public void Every_front_end_offers_the_choice_the_order_needs()
    {
        var project = Project(("CartOrderTable", "SalesOrder"));
        var plan = CartScreens.For(Shop(), project)!;
        Assert.IsTrue(plan.HasNeeds);
        Expect.Contains(CartDesktopCode.Contract(plan, "Shop"), "Task<List<ShoppingNeed>> SetNeedAsync(int cart, string field, int? value);");
        Expect.Contains(CartDesktopCode.Page(plan, "Shop", ""), "_needs.Children.Add(box);");
        Expect.Contains(CartDesktopCode.UnoService(plan, "Shop", "Shop.Views"), "PutAsJsonAsync($\"{Url}/{cart}/needs\"");
        Expect.Contains(CartDesktopCode.WinUI3Service(Shop(), project, "Shop", "ShopContext", [], "Shop.ViewModels"), "public Task<List<ShoppingNeed>> SetNeedAsync(int id, string field, int? value)");
        Expect.Contains(CartBlazorCode.Page(plan, "Shop"), "ChooseNeedAsync(need, e.Value?.ToString())");
        Expect.Contains(CartAngularCode.Html(plan), "chooseNeed(need, $event)");
        Expect.Contains(CartAngularCode.Service(plan), "setNeed(cart: number, field: string, value: number | null)");
    }
}
