using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> CartSaveForLater, CartLineActions and QuickOrderExcel in the front ends: Save for Later, Remove All, the count, the sort, the notice with View Cart and the template and upload controls; off, none of them. </summary>
[TestClass]
public class CartControlsTests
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
        var list = Sample.Table("SavedList", [Key("SavedListId"), Number("CustomerId", 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var listItem = Sample.Table("SavedListItem", [Key("SavedListItemId"), Number("SavedListId", 2), Number("ItemId", 3), Number("Quantity", 4)],
            [Sample.ForeignKey("SavedListId", "SavedList", "SavedListId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, cart, line, list, listItem] };
    }

    private static ProjectSettings Project(bool on, bool lists = true) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["SavedListTables"] = lists ? "SavedList:SavedListItem" : "",
        ["CartLineActions"] = on ? "true" : "false", ["CartSaveForLater"] = on ? "true" : "false", ["QuickOrderExcel"] = on ? "true" : "false", ["QuickOrderPage"] = "true",
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void Save_for_later_needs_the_saved_lists()
    {
        Assert.IsNull(CartPlan.For(Shop(), Project(true, lists: false)));
        StringAssert.Contains(string.Join(" ", CartPlan.Problems(Shop(), Project(true, lists: false))), "SavedListTables");
        Assert.IsNotNull(CartPlan.For(Shop(), Project(true)));
    }

    [TestMethod]
    public void The_apis_save_a_line_for_later_in_one_transaction()
    {
        string api = Flat(CartWriter.File(Shop(), Project(true), "ShopContext", []));
        StringAssert.Contains(api, $"/{CartWords.SaveRoute}\", SaveForLaterAsync)");
        StringAssert.Contains(api, "BeginTransactionAsync");
        StringAssert.Contains(api, $"\"{CartWords.SavedListName}\"");
        StringAssert.Contains(Flat(PythonCartWriter.File(Shop(), Project(true))), "def save_for_later(");
        string rust = Flat(RustCartWriter.File(Shop(), Project(true)));
        StringAssert.Contains(rust, "post(save_for_later)");
        StringAssert.Contains(rust, "transaction.commit()");
        Assert.IsFalse(Flat(CartWriter.File(Shop(), Project(false), "ShopContext", [])).Contains("SaveForLaterAsync"), "off, the ASP.NET cart has no route");
        Assert.IsFalse(Flat(PythonCartWriter.File(Shop(), Project(false))).Contains("save_for_later"), "off, the Python cart has no route");
        Assert.IsFalse(Flat(RustCartWriter.File(Shop(), Project(false))).Contains("save_for_later"), "off, the Rust cart has no route");
    }

    [TestMethod]
    public void The_front_ends_have_the_controls_only_when_wanted()
    {
        var on = CartScreens.For(Shop(), Project(true))!;
        var off = CartScreens.For(Shop(), Project(false))!;
        Assert.IsTrue(on.HasActions && on.HasSave && on.HasExcel);
        Assert.IsFalse(off.HasActions || off.HasSave || off.HasExcel);
        string[] wantedWords = [CartScreens.RemoveAll, CartScreens.SaveLater, CartScreens.SortProduct];
        foreach (string text in new[] { CartReactCode.Page(on, "api"), CartAngularCode.Html(on), CartBlazorCode.Page(on, "Shop"), CartDesktopCode.Page(on, "Shop", "") })
        {
            foreach (string word in wantedWords)
                StringAssert.Contains(text, word);
            Assert.IsFalse(text.Contains('§'), "every token is filled");
        }
        StringAssert.Contains(CartReactCode.Api(on), "removeAll:");
        StringAssert.Contains(CartReactCode.Api(on), "saveForLater:");
        StringAssert.Contains(CartAngularCode.Service(on), "saveForLater(");
        StringAssert.Contains(CartBlazorCode.Client(on, "Shop"), "SaveForLaterAsync");
        StringAssert.Contains(CartDesktopCode.Contract(on, "Shop"), "SaveForLaterAsync");
        StringAssert.Contains(CartDesktopCode.Contract(on, "Shop"), "public static void Seen(ShoppingCart cart)");
        StringAssert.Contains(CartDesktopCode.Page(on, "Shop", ""), "public static void WatchCart(NavigationViewItem item)");
        StringAssert.Contains(CartDesktopCode.Page(on, "Shop", ""), "ShoppingChoice.Seen(cart);");
        Assert.IsFalse(CartDesktopCode.Contract(off, "Shop").Contains("LinesChanged") || CartDesktopCode.Page(off, "Shop", "").Contains("WatchCart"), "off, no count in the menu");
        StringAssert.Contains(CartReactCode.Bar(on, "api"), CartScreens.QuickViewCart);
        StringAssert.Contains(CartAngularCode.RowButtons(on, "../services"), CartScreens.QuickViewCart);
        foreach (string text in new[] { CartReactCode.Api(off), CartReactCode.Page(off, "api"), CartReactCode.Bar(off, "api"), CartAngularCode.Service(off), CartAngularCode.Html(off), CartAngularCode.RowButtons(off, "../services"),
            CartBlazorCode.Client(off, "Shop"), CartBlazorCode.Page(off, "Shop"), CartDesktopCode.Contract(off, "Shop"), CartDesktopCode.Page(off, "Shop", "") })
            Assert.IsFalse(text.Contains(CartScreens.RemoveAll) || text.Contains(CartScreens.SaveLater) || text.Contains("removeAll") || text.Contains("RemoveAll") || text.Contains(CartScreens.QuickViewCart), "off, no control");
    }

    [TestMethod]
    public void The_quick_order_pages_download_the_template_and_upload_a_file_only_with_excel()
    {
        var on = CartScreens.For(Shop(), Project(true))!;
        var off = CartScreens.For(Shop(), Project(false))!;
        string[] pages = [CartQuickReact.Page(on, "api"), CartQuickAngular.Component(on, "../../services"), CartQuickBlazor.Page(on, "Shop")];
        foreach (string page in pages)
        {
            StringAssert.Contains(page, CartScreens.QuickTemplate);
            StringAssert.Contains(page, CartScreens.QuickUpload);
            StringAssert.Contains(page, ".xlsx");
            Assert.IsFalse(page.Contains('§'), "every token is filled");
        }
        StringAssert.Contains(CartQuickBlazor.Page(on, "Shop"), $"OpenReadStream({on.UploadBytes})");
        foreach (string page in new[] { CartQuickReact.Page(off, "api"), CartQuickAngular.Component(off, "../../services"), CartQuickBlazor.Page(off, "Shop") })
            Assert.IsFalse(page.Contains(CartScreens.QuickTemplate) || page.Contains(CartScreens.QuickUpload), "off, no controls");
    }

    [TestMethod]
    public void The_blazor_cart_keeps_the_chosen_customer_in_the_browser_for_a_reload()
    {
        var plan = CartScreens.For(Shop(), Project(false))!;
        string client = CartBlazorCode.Client(plan, "Shop");
        StringAssert.Contains(client, "class ShoppingCustomerStore");
        StringAssert.Contains(client, "\"cartCustomer\"");
        StringAssert.Contains(CartBlazorCode.Page(plan, "Shop"), "ShoppingCustomerStore.ReadAsync(Js)");
        StringAssert.Contains(CartBlazorCode.Page(plan, "Shop"), "ShoppingCustomerStore.ChooseAsync(Js,");
        string bar = CartBlazorCode.Bar(plan, "Shop");
        StringAssert.Contains(bar, "ShoppingCustomerStore.ReadAsync(Js)");
        StringAssert.Contains(bar, "ShoppingCustomerStore.ChooseAsync(Js,");
        Assert.IsFalse(bar.Contains("Chosen = int.TryParse"), "the bar stores the choice through the store");
        string quick = CartQuickBlazor.Page(plan, "Shop");
        StringAssert.Contains(quick, "ShoppingCustomerStore.ReadAsync(Js)");
        StringAssert.Contains(quick, "ShoppingCustomerStore.ChooseAsync(Js,");
    }

    [TestMethod]
    public void The_header_has_the_cart_link_with_its_count_only_with_the_line_actions()
    {
        var on = CartScreens.For(Shop(), Project(true))!;
        var off = CartScreens.For(Shop(), Project(false))!;
        foreach (string text in new[] { CartReactCode.Badge(on, "api"), CartAngularCode.Badge(on, "../../services"), CartBlazorCode.Badge(on, "Shop") })
        {
            StringAssert.Contains(text, CartScreens.Path);
            StringAssert.Contains(text, CartScreens.HeaderCart);
            StringAssert.Contains(text, CartScreens.CountKey);
            Assert.IsFalse(text.Contains('§'), "every token is filled");
        }
        StringAssert.Contains(CartReactCode.Api(on), "rememberCartCount(");
        StringAssert.Contains(CartReactCode.Api(on), "request as send");
        string service = CartAngularCode.Service(on);
        StringAssert.Contains(service, "this.seen(");
        StringAssert.Contains(service, ", tap } from 'rxjs'");
        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(service, @"Observable<Cart(Result)?> \{ return this\.http"), "every answer with a cart tells the header");
        StringAssert.Contains(CartBlazorCode.Client(on, "Shop"), "Counted(answer);");
        foreach (string text in new[] { CartReactCode.Api(off), CartAngularCode.Service(off), CartBlazorCode.Client(off, "Shop") })
            Assert.IsFalse(text.Contains(CartScreens.CountKey) || text.Contains("seen(") || text.Contains("Counted("), "off, no count for the header");

        var withCart = Project(true);
        CartScreens.Remember(Shop(), withCart);
        Assert.IsTrue(CartScreens.HasHeader(withCart));
        var withoutActions = Project(false);
        CartScreens.Remember(Shop(), withoutActions);
        Assert.IsFalse(CartScreens.HasHeader(withoutActions));
        Assert.IsTrue(CartScreens.HasHeader(Project(true)), "the shell is written with no database, so the settings decide");
        Assert.IsFalse(CartScreens.HasHeader(Project(false)));
    }

    [TestMethod]
    public void A_visitor_is_asked_to_log_in_to_proceed_with_the_actions()
    {
        var plan = CartScreens.For(Shop(), Project(true))! with { HasVisitors = true };
        StringAssert.Contains(CartVisitorCode.ReactPage(plan, "api"), CartScreens.LogInToProceed);
        Assert.IsFalse(CartVisitorCode.ReactPage(plan with { HasActions = false }, "api").Contains(CartScreens.LogInToProceed));
    }
}
