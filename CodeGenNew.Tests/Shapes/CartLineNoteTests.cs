using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> CartItemNoteColumn: a buyer's note on a cart line in every API and front end, copied to the order line; off, the cart has no note route and no note field. </summary>
[TestClass]
public class CartLineNoteTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static ColumnModel Notes(int ordinal, bool nullable = true) => Sample.Column("Notes", SqlDbType.VarChar, characters: 200, nullable: nullable, ordinal: ordinal);

    private static DatabaseModel Shop(bool itemNote = true, bool orderNote = true, bool nullableNote = true)
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Description", SqlDbType.VarChar, characters: 40, ordinal: 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Sample.Column("Status", SqlDbType.VarChar, characters: 40, ordinal: 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var lineColumns = new List<ColumnModel> { Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5) };
        if (itemNote)
            lineColumns.Add(Notes(6, nullableNote));
        var line = Sample.Table("CartItem", lineColumns, [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var order = Sample.Table("ShopOrder", [Key("OrderId"), Number("CustomerId", 2)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var orderColumns = new List<ColumnModel> { Key("OrderLineId"), Number("OrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5) };
        if (orderNote)
            orderColumns.Add(Notes(6));
        var orderLine = Sample.Table("ShopOrderLine", orderColumns, [Sample.ForeignKey("OrderId", "ShopOrder", "OrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, cart, line, order, orderLine] };
    }

    private static ProjectSettings Project(bool on = true) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["CartOrderTable"] = "ShopOrder", ["CartOrderLineTable"] = "ShopOrderLine", ["CartItemNoteColumn"] = on ? "Notes" : "",
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_plan_finds_the_note_on_the_line_and_on_the_order_line()
    {
        var shape = CartPlan.For(Shop(), Project())!;
        Assert.AreEqual("Notes", shape.Note!.Name);
        Assert.AreEqual("Notes", shape.NoteOrder!.Name);
        Assert.IsNull(CartPlan.For(Shop(), Project(false))!.Note);
        Assert.IsNull(CartPlan.For(Shop(orderNote: false), Project())!.NoteOrder, "an order line with no such column is left alone");
    }

    [TestMethod]
    public void A_note_column_that_is_missing_or_not_nullable_is_refused()
    {
        Assert.IsNull(CartPlan.For(Shop(itemNote: false), Project()));
        StringAssert.Contains(string.Join(" ", CartPlan.Problems(Shop(itemNote: false), Project())), "CartItemNoteColumn");
        Assert.IsNull(CartPlan.For(Shop(nullableNote: false), Project()));
        StringAssert.Contains(string.Join(" ", CartPlan.Problems(Shop(nullableNote: false), Project())), "allows NULL");
    }

    [TestMethod]
    public void The_aspnet_cart_has_the_note_route_and_copies_the_note_to_the_order_line()
    {
        string text = Flat(CartWriter.File(Shop(), Project(), "ShopContext", []));
        StringAssert.Contains(text, $"/{CartWords.ProductsRoute}/{{product}}/{CartWords.NoteRoute}\", SetNoteAsync)");
        StringAssert.Contains(text, "public sealed record CartLineNote(string? Note);");
        StringAssert.Contains(text, "string? Note = null);");
        StringAssert.Contains(text, "Notes = line.Notes");
        string plain = Flat(CartWriter.File(Shop(), Project(false), "ShopContext", []));
        Assert.IsFalse(plain.Contains("SetNoteAsync") || plain.Contains("CartLineNote") || plain.Contains("CutNote"), "off, the cart has no note");
    }

    [TestMethod]
    public void The_python_cart_has_the_note_route_and_copies_the_note_to_the_order_line()
    {
        string text = Flat(PythonCartWriter.File(Shop(), Project()));
        StringAssert.Contains(text, "def set_note(");
        StringAssert.Contains(text, "class CartLineNote(BaseModel):");
        StringAssert.Contains(text, "\"note\": line.notes");
        string plain = Flat(PythonCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("set_note") || plain.Contains("CartLineNote") || plain.Contains("cut_note"), "off, the cart has no note");
    }

    [TestMethod]
    public void The_rust_cart_has_the_note_route_and_copies_the_note_to_the_order_line()
    {
        string text = Flat(RustCartWriter.File(Shop(), Project()));
        StringAssert.Contains(text, "put(set_note)");
        StringAssert.Contains(text, "struct CartLineNote");
        StringAssert.Contains(text, "fn cut_note(");
        StringAssert.Contains(text, "note: Option<String>,");
        string plain = Flat(RustCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("set_note") || plain.Contains("CartLineNote") || plain.Contains("cut_note") || plain.Contains("note: Option"), "off, the cart has no note");
    }

    [TestMethod]
    public void The_front_ends_edit_the_note_of_a_line_only_when_wanted()
    {
        var on = CartScreens.For(Shop(), Project())!;
        var off = CartScreens.For(Shop(), Project(false))!;
        Assert.IsTrue(on.HasNote);
        Assert.IsFalse(off.HasNote);
        StringAssert.Contains(CartReactCode.Api(on), "setNote:");
        StringAssert.Contains(CartReactCode.Page(on, "api"), CartScreens.NoteSave);
        StringAssert.Contains(CartAngularCode.Service(on), "setNote(");
        StringAssert.Contains(CartAngularCode.Html(on), CartScreens.NoteSave);
        StringAssert.Contains(CartBlazorCode.Client(on, "Shop"), "SetNoteAsync");
        StringAssert.Contains(CartBlazorCode.Page(on, "Shop"), CartScreens.NoteSave);
        StringAssert.Contains(CartDesktopCode.Contract(on, "Shop"), "SetNoteAsync");
        StringAssert.Contains(CartDesktopCode.Page(on, "Shop", ""), CartScreens.NoteSave);
        foreach (string text in new[] { CartReactCode.Api(off), CartReactCode.Page(off, "api"), CartAngularCode.Service(off), CartAngularCode.Html(off), CartBlazorCode.Client(off, "Shop"),
            CartBlazorCode.Page(off, "Shop"), CartDesktopCode.Contract(off, "Shop"), CartDesktopCode.Page(off, "Shop", "") })
            Assert.IsFalse(text.Contains("SetNote") || text.Contains("setNote") || text.Contains(CartScreens.NoteSave), "off, the cart screens have no note");
        foreach (string text in new[] { CartReactCode.Page(on, "api"), CartAngularCode.Html(on), CartBlazorCode.Page(on, "Shop"), CartDesktopCode.Page(on, "Shop", "") })
            Assert.IsFalse(text.Contains('§'), "every token is filled");
    }

    [TestMethod]
    public void Remove_all_and_the_count_are_in_every_api_only_when_wanted()
    {
        ProjectSettings Actions(bool on) => ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["CartOrderTable"] = "ShopOrder", ["CartOrderLineTable"] = "ShopOrderLine", ["CartLineActions"] = on ? "true" : "false",
        });
        string api = Flat(CartWriter.File(Shop(), Actions(true), "ShopContext", []));
        StringAssert.Contains(api, $"/{CartWords.ProductsRoute}\", RemoveAllAsync)");
        StringAssert.Contains(api, $"/{CartWords.CountRoute}\", CountAsync)");
        StringAssert.Contains(api, "public sealed record CartCount(int Lines, decimal Quantity);");
        string python = Flat(PythonCartWriter.File(Shop(), Actions(true)));
        StringAssert.Contains(python, "def remove_all(");
        StringAssert.Contains(python, "def count(");
        string rust = Flat(RustCartWriter.File(Shop(), Actions(true)));
        StringAssert.Contains(rust, "axum::routing::delete(remove_all)");
        StringAssert.Contains(rust, "get(count)");
        Assert.IsFalse(Flat(CartWriter.File(Shop(), Actions(false), "ShopContext", [])).Contains("RemoveAllAsync"), "off, the ASP.NET cart has neither route");
        Assert.IsFalse(Flat(PythonCartWriter.File(Shop(), Actions(false))).Contains("remove_all"), "off, the Python cart has neither route");
        string rustOff = Flat(RustCartWriter.File(Shop(), Actions(false)));
        Assert.IsFalse(rustOff.Contains("remove_all") || rustOff.Contains("CartCount"), "off, the Rust cart has neither route");
    }

    [TestMethod]
    public void The_winui3_service_writes_and_copies_the_note()
    {
        string text = CartDesktopCode.WinUI3Service(Shop(), Project(), "Shop", "ShopContext", [], "Shop.ViewModels");
        StringAssert.Contains(text, "SetNoteAsync(int cart, int product, string note)");
        StringAssert.Contains(text, "CutNote(");
        StringAssert.Contains(text, "Notes = line.Notes");
        string plain = CartDesktopCode.WinUI3Service(Shop(), Project(false), "Shop", "ShopContext", [], "Shop.ViewModels");
        Assert.IsFalse(plain.Contains("SetNoteAsync") || plain.Contains("CutNote"), "off, the service has no note");
    }
}
