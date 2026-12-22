using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> QuickOrderPage: the web front ends get a quick order page; off, their cart files are as they were. </summary>
[TestClass]
public class QuickOrderPageTests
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

    private static CartScreenPlan Plan(bool page, bool choices = false) => CartScreens.For(Shop(), ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["QuickOrderPage"] = page ? "true" : "false", ["QuickOrderChoices"] = choices ? "true" : "false",
    }))!;

    [TestMethod]
    public void The_plan_says_whether_the_page_is_wanted()
    {
        Assert.IsTrue(Plan(true).HasQuickPage);
        Assert.IsFalse(Plan(false).HasQuickPage);
        Assert.IsTrue(Plan(true).HasChoiceTypes, "the page shows candidates");
        Assert.IsTrue(Plan(false, choices: true).HasChoiceTypes);
        Assert.IsFalse(Plan(false).HasChoiceTypes);
    }

    [TestMethod]
    public void The_react_page_keeps_a_list_and_sends_it_once()
    {
        string page = CartQuickReact.Page(Plan(true), "api");
        StringAssert.Contains(page, "export function QuickOrderPage()");
        StringAssert.Contains(page, "shoppingCartApi.quickOrder(cart!.id");
        StringAssert.Contains(page, CartScreens.QuickAddToCart);
        StringAssert.Contains(page, CartScreens.QuickCall);
        Assert.IsFalse(page.Contains('§'), "every token is filled");
        Assert.IsFalse(CartQuickReact.Test(Plan(true), "api").Contains('§'));
    }

    [TestMethod]
    public void The_angular_and_blazor_pages_are_filled()
    {
        var plan = Plan(true);
        Assert.IsFalse(CartQuickAngular.Component(plan, "../../services").Contains('§'));
        Assert.IsFalse(CartQuickAngular.Spec(plan, "../../services").Contains('§'));
        Assert.IsFalse(CartQuickBlazor.Page(plan, "Shop").Contains('§'));
        Assert.IsFalse(CartQuickBlazor.Test(plan, "Shop").Contains('§'));
        StringAssert.Contains(CartQuickBlazor.Page(plan, "Shop"), "@page \"/quick-order-entry\"");
    }

    [TestMethod]
    public void The_cart_files_carry_no_choice_types_unless_wanted()
    {
        var off = Plan(false);
        Assert.IsFalse(CartReactCode.Api(off).Contains("interface CartChoice "));
        Assert.IsFalse(CartAngularCode.Service(off).Contains("interface CartChoice "));
        Assert.IsFalse(CartBlazorCode.Client(off, "Shop").Contains("record ShoppingChoice("));
        var on = Plan(true);
        StringAssert.Contains(CartReactCode.Api(on), "choices?: CartChoice[]");
        StringAssert.Contains(CartAngularCode.Service(on), "choices?: CartChoice[]");
        StringAssert.Contains(CartBlazorCode.Client(on, "Shop"), "List<ShoppingChoice>? Choices = null");
    }

    [TestMethod]
    public void The_desktop_cart_has_the_quick_order_dialog_only_when_wanted()
    {
        string off = CartDesktopCode.Page(Plan(false), "Shop", "") + CartDesktopCode.Contract(Plan(false), "Shop");
        Assert.IsFalse(off.Contains("QuickOrderPanel") || off.Contains("ShoppingCandidate") || off.Contains("Choices = null"), "off, the desktop cart is as it was");
        var plan = Plan(true);
        string page = CartDesktopCode.Page(plan, "Shop", "");
        StringAssert.Contains(page, "public sealed class QuickOrderPanel : UserControl");
        StringAssert.Contains(page, CartScreens.QuickAddToCart);
        StringAssert.Contains(page, CartScreens.QuickSelect);
        StringAssert.Contains(page, CartScreens.QuickCall);
        StringAssert.Contains(CartDesktopCode.Contract(plan, "Shop"), "List<ShoppingCandidate>? Choices = null");
        Assert.IsFalse(page.Contains('§'), "every token is filled");
        Assert.IsFalse(CartDesktopCode.UnoService(plan, "Shop", "Shop.Views").Contains('§'));
    }

    [TestMethod]
    public void The_desktop_service_lists_the_candidates_of_a_held_line_when_choices_are_wanted()
    {
        string Service(bool choices) => CartDesktopCode.WinUI3Service(Shop(), ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["QuickOrderChoices"] = choices ? "true" : "false",
        }), "Shop", "ShopContext", [], "Shop.ViewModels");
        string on = Service(true), off = Service(false);
        StringAssert.Contains(on, "HeldAsync(found)");
        StringAssert.Contains(on, $".Take({CartWords.ChoiceLimit})");
        Assert.IsFalse(off.Contains("HeldAsync") || off.Contains("ShoppingCandidate"), "off, the service is as it was");
    }
}
