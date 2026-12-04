using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> QuickOrderExcel: the template to fill in and the upload that reads it like the paste box, in every API; off, the cart has neither. </summary>
[TestClass]
public class QuickOrderExcelTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static DatabaseModel Shop()
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Description", SqlDbType.VarChar, characters: 40, ordinal: 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Sample.Column("Status", SqlDbType.VarChar, characters: 40, ordinal: 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, cart, line] };
    }

    private static ProjectSettings Project(bool excel, string? bytes = null)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["QuickOrderExcel"] = excel ? "true" : "false" };
        if (bytes is not null)
            values["QuickOrderUploadBytes"] = bytes;
        return ProjectSettings.FromValues(values);
    }

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_limit_is_fifty_megabytes_unless_named()
    {
        Assert.AreEqual(50 * 1024 * 1024, Project(true).QuickOrderUploadBytes);
        Assert.AreEqual(1000, Project(true, "1000").QuickOrderUploadBytes);
        Assert.IsFalse(Project(false).QuickOrderExcel);
    }

    [TestMethod]
    public void The_aspnet_cart_has_the_template_and_the_upload()
    {
        string text = Flat(CartWriter.File(Shop(), Project(true, "1000"), "ShopContext", []));
        StringAssert.Contains(text, $"/{CartWords.TemplateRoute}\", TemplateAsync)");
        StringAssert.Contains(text, $"/{CartWords.QuickRoute}/{CartWords.UploadRoute}\", UploadAsync)");
        StringAssert.Contains(text, "new RequestSizeLimitAttribute(1000 + 65536L)");
        StringAssert.Contains(text, "file.Length > 1000");
        StringAssert.Contains(text, "return await FillFromPasteAsync(context, http, cart, body.Text);");
        string plain = Flat(CartWriter.File(Shop(), Project(false), "ShopContext", []));
        Assert.IsFalse(plain.Contains("UploadAsync") || plain.Contains("FillFromPasteAsync") || plain.Contains("ClosedXML"), "off, the cart has no upload");
    }

    [TestMethod]
    public void The_python_cart_has_the_template_and_the_upload()
    {
        string text = Flat(PythonCartWriter.File(Shop(), Project(true, "1000")));
        StringAssert.Contains(text, "def quick_order_template(");
        StringAssert.Contains(text, "def quick_order_upload(");
        StringAssert.Contains(text, "file.file.read(1000 + 1)");
        StringAssert.Contains(text, "return fill_from_paste(session, cart, body.text)");
        string plain = Flat(PythonCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("quick_order_upload") || plain.Contains("openpyxl") || plain.Contains("fill_from_paste"), "off, the cart has no upload");
    }

    [TestMethod]
    public void The_rust_cart_has_the_template_and_the_upload()
    {
        string text = Flat(RustCartWriter.File(Shop(), Project(true, "1000")));
        StringAssert.Contains(text, "async fn quick_order_template()");
        StringAssert.Contains(text, "async fn quick_order_upload(");
        StringAssert.Contains(text, "DefaultBodyLimit::max(1000 + 65536)");
        StringAssert.Contains(text, "bytes.len() > 1000");
        string plain = Flat(RustCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("quick_order_upload") || plain.Contains("calamine") || plain.Contains("Multipart"), "off, the cart has no upload");
    }
}
