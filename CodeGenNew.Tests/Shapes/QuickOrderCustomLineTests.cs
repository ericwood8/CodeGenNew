using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> QuickOrderCustomLines: a pasted number that names no product is kept as a custom line, in every API; off, the answer is the reason only. </summary>
[TestClass]
public class QuickOrderCustomLineTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Int, nullable: nullable, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.VarChar, nullable: nullable, characters: 40, ordinal: ordinal);

    private static DatabaseModel Shop(bool nullableProduct = true, bool customName = true, bool orderLineProductNullable = true, bool orderLineCustomName = true)
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var order = Sample.Table("Purchase", [Key("PurchaseId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var orderLineColumns = new List<ColumnModel>
        {
            Key("PurchaseLineId"), Number("PurchaseId", 2), Number("ItemId", 3, orderLineProductNullable), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5),
        };
        if (orderLineCustomName)
        {
            orderLineColumns.Add(Words("CustomName", 6, true));
            orderLineColumns.Add(Words("CustomNote", 7, true));
        }
        var orderLine = Sample.Table("PurchaseLine", orderLineColumns, [Sample.ForeignKey("PurchaseId", "Purchase", "PurchaseId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var lineColumns = new List<ColumnModel>
        {
            Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3, nullableProduct), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5),
        };
        if (customName)
        {
            lineColumns.Add(Words("CustomName", 6, true));
            lineColumns.Add(Words("CustomManufacturer", 7, true));
            lineColumns.Add(Words("CustomNote", 8, true));
            lineColumns.Add(Words("CustomImage", 9, true));
        }
        var line = Sample.Table("CartItem", lineColumns, [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, order, orderLine, cart, line] };
    }

    private static ProjectSettings Project(bool custom) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["CartOrderTable"] = "Purchase", ["CartOrderLineTable"] = "PurchaseLine",
        ["QuickOrderCustomLines"] = custom ? "true" : "false",
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_setting_is_off_unless_named()
    {
        Assert.IsFalse(Project(false).QuickOrderCustomLines);
        Assert.IsTrue(Project(true).QuickOrderCustomLines);
    }

    [TestMethod]
    public void The_plan_finds_the_custom_columns_of_the_cart_line_and_the_order_line()
    {
        var shape = CartPlan.For(Shop(), Project(true))!;
        Assert.AreEqual("CustomName", shape.Custom!.Name.Name);
        Assert.AreEqual("CustomManufacturer", shape.Custom.Maker!.Name);
        Assert.AreEqual("CustomImage", shape.Custom.Image!.Name);
        Assert.AreEqual("CustomName", shape.CustomOrder!.Name.Name);
        Assert.IsNull(shape.CustomOrder.Maker);
        Assert.IsNull(CartPlan.For(Shop(), Project(false))!.Custom);
    }

    [TestMethod]
    public void The_plan_refuses_a_cart_line_whose_product_cannot_be_empty()
    {
        var problems = CartPlan.Problems(Shop(nullableProduct: false), Project(true));
        Assert.IsTrue(problems.Any(p => p.Contains("must allow NULL")), string.Join("; ", problems));
        Assert.AreEqual(0, CartPlan.Problems(Shop(nullableProduct: false), Project(false)).Count);
    }

    [TestMethod]
    public void The_plan_needs_a_custom_name_on_the_cart_line_and_on_the_order_line()
    {
        Assert.IsTrue(CartPlan.Problems(Shop(customName: false), Project(true)).Any(p => p.Contains("CustomName")));
        Assert.IsTrue(CartPlan.Problems(Shop(orderLineProductNullable: false), Project(true)).Any(p => p.Contains("must allow NULL")));
        Assert.IsTrue(CartPlan.Problems(Shop(orderLineCustomName: false), Project(true)).Any(p => p.Contains("CustomName")));
    }

    [TestMethod]
    public void The_aspnet_cart_keeps_a_custom_line_and_sends_it_to_the_order()
    {
        string text = Flat(CartWriter.File(Shop(), Project(true), "ShopContext", []));
        StringAssert.Contains(text, "CartCustomLine? Custom = null");
        StringAssert.Contains(text, "public sealed record CartCustomBody(");
        StringAssert.Contains(text, "SetCustomAsync");
        StringAssert.Contains(text, $"/{CartWords.CustomRoute}/{{line}}");
        StringAssert.Contains(text, "await PutCustomAsync(context, cart, named, unmatched);");
        StringAssert.Contains(text, "named.Add((line, text, number, asked));");
        StringAssert.Contains(text, $"\"{CartWords.CustomMaker}\"");
        StringAssert.Contains(text, $"\"{CartWords.NeedsPrice} \"");
        string plain = Flat(CartWriter.File(Shop(), Project(false), "ShopContext", []));
        Assert.IsFalse(plain.Contains("CartCustom") || plain.Contains("PutCustomAsync"), "off, the cart has no custom lines");
    }

    [TestMethod]
    public void The_python_cart_keeps_a_custom_line_and_sends_it_to_the_order()
    {
        string text = Flat(PythonCartWriter.File(Shop(), Project(true)));
        StringAssert.Contains(text, "def put_custom(");
        StringAssert.Contains(text, "put_custom(session, cart, named, unmatched)");
        StringAssert.Contains(text, $"/{CartWords.CustomRoute}/{{line}}");
        StringAssert.Contains(text, "\"custom\": {\"line\":");
        StringAssert.Contains(text, CartWords.NeedsPrice);
        string plain = Flat(PythonCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("\"custom\"") || plain.Contains("put_custom"), "off, the cart has no custom lines");
    }

    [TestMethod]
    public void The_rust_cart_keeps_a_custom_line_and_sends_it_to_the_order()
    {
        string text = Flat(RustCartWriter.File(Shop(), Project(true)));
        StringAssert.Contains(text, "async fn put_custom(");
        StringAssert.Contains(text, "put_custom(pool, cart, &named, &mut unmatched");
        StringAssert.Contains(text, "custom: Option<CartCustomLine>,");
        StringAssert.Contains(text, "product: Option<i64>,");
        StringAssert.Contains(text, $"/{CartWords.CustomRoute}/{{line}}");
        StringAssert.Contains(text, CartWords.NeedsPrice);
        string plain = Flat(RustCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("CartCustomLine") || plain.Contains("put_custom"), "off, the cart has no custom lines");
        StringAssert.Contains(plain, "product: i64,");
    }
}
