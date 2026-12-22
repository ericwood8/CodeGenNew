using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> CartTable on a cart whose status is a key to a lookup table (CartStatusId and CartStatus with a Code), not a text Status. </summary>
[TestClass]
public class CartStatusKeyTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 40, ordinal: ordinal);

    private static DatabaseModel Shop(bool keyed = true)
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var status = Sample.Table("CartStatus", [Key("CartStatusId"), Words("Code", 2), Words("Name", 3)], []);
        var cart = keyed
            ? Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Number("CartStatusId", 3)],
                [Sample.ForeignKey("CustomerId", "Customer", "CustomerId"), Sample.ForeignKey("CartStatusId", "CartStatus", "CartStatusId")])
            : Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, status, cart, line] };
    }

    private static ProjectSettings Project(params (string Key, string Value)[] more)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart" };
        foreach (var (key, value) in more)
            values[key] = value;
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void A_status_key_to_a_lookup_with_a_code_is_the_carts_status()
    {
        var database = Shop();
        var shape = CartPlan.For(database, Project())!;
        Assert.AreEqual("CartStatusId", shape.Status.Name);
        Assert.AreEqual("CartStatus", shape.StatusKey!.Lookup.TableName);
        Assert.AreEqual("Code", shape.StatusKey.Code.Name);
        Assert.AreEqual("CartStatusId", shape.StatusKey.Key.Name);
        Assert.HasCount(0, CartPlan.Problems(database, Project()));
        Assert.IsNull(CartPlan.For(Shop(keyed: false), Project())!.StatusKey, "a text status stays a text status");
    }

    [TestMethod]
    public void Every_stack_reads_a_status_key()
    {
        Assert.HasCount(0, CartPlan.Problems(Shop(), Project(("Stacks", "Api,Python,Rust,WinUI3,Uno,React,Angular,Blazor"))));
    }

    [TestMethod]
    public void The_winui3_service_reads_the_status_words_from_the_lookup()
    {
        string cs = CartDesktopCode.WinUI3Service(Shop(), Project(), "Shop", "ShopContext", [], "Shop.ViewModels");
        Expect.Contains(cs, "private Dictionary<int, string> StatusWords => _statusWords ??= _context.Set<CartStatus>()");
        Expect.Contains(cs, "x.CartStatusId == StatusId(\"open\")");
        Expect.Contains(cs, "StatusWord(cart.CartStatusId)");
        Expect.DoesNotContain(cs, "== \"open\"");
    }

    [TestMethod]
    public void The_routes_compare_and_set_the_keys_of_the_status_words()
    {
        string cs = CartWriter.File(Shop(), Project(), "ShopContext", []);
        Expect.Contains(cs, "public static class CartStatuses");
        Expect.Contains(cs, "CartStatuses.Services = app.Services;");
        Expect.Contains(cs, "context.Set<CartStatus>().AsNoTracking().Select(x => new { Id = x.CartStatusId, Code = x.Code }).ToList()");
        Expect.Contains(cs, "x.CartStatusId == CartStatuses.Id(\"open\")");
        Expect.Contains(cs, "private static bool IsOpen(Cart cart) => cart.CartStatusId == CartStatuses.Id(\"open\");");
        Expect.Contains(cs, "CartStatuses.Word(cart.CartStatusId)");
        Expect.DoesNotContain(cs, "== \"open\"");
        Expect.DoesNotContain(cs, "Status = \"open\"");
    }

    [TestMethod]
    public void A_text_status_is_written_as_it_was()
    {
        string cs = CartWriter.File(Shop(keyed: false), Project(), "ShopContext", []);
        Expect.Contains(cs, "x.Status == \"open\"");
        Expect.Contains(cs, "string.Equals(cart.Status?.Trim(), \"open\", StringComparison.OrdinalIgnoreCase)");
        Expect.DoesNotContain(cs, "CartStatuses");
    }

    [TestMethod]
    public void The_python_routes_read_the_status_words_from_the_lookup()
    {
        string py = PythonCartWriter.File(Shop(), Project());
        Expect.Contains(py, "def status_id(session: Session, word: str) -> int:");
        Expect.Contains(py, "status_word(session, cart.cart_status_id) != \"open\"");
        Expect.Contains(py, "Cart.cart_status_id == status_id(session, \"open\")");
        Expect.DoesNotContain(py, "== \"open\")");
    }

    [TestMethod]
    public void The_rust_routes_read_the_status_words_from_the_lookup()
    {
        string rs = RustCartWriter.File(Shop(), Project());
        Expect.Contains(rs, "async fn status_id(pool: &Pool, word: &str) -> ApiResult<i64>");
        Expect.Contains(rs, "WHERE LOWER(TRIM(");
        Expect.Contains(rs, "= (SELECT ");
        Expect.DoesNotContain(rs, "' WHERE");
    }
}
