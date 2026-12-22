using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Rate;

namespace CodeGenNew.Tests.Shapes;

/// <summary> HomeCarousel, HighlightedPicks and HomeQuickOrder: the carousel of the strips, the Highlighted Picks strip of the cart and the product page, and the quick order panel of the home page, in React, Angular and Blazor. </summary>
[TestClass]
public class HomeExtrasTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static DatabaseModel Shop()
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Description", SqlDbType.VarChar, characters: 80, ordinal: 3),
            Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4), Sample.Column("IsFeatured", SqlDbType.Bit, ordinal: 5), Sample.Column("Upc", SqlDbType.VarChar, nullable: true, characters: 14, ordinal: 6)], []);
        var attributes = Sample.Table("ItemAttribute", [Key("ItemAttributeId"), Number("ItemId", 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3), Sample.Column("Value", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4)],
            [Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Sample.Column("Status", SqlDbType.VarChar, characters: 40, ordinal: 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var order = Sample.Table("ShopOrder", [Key("OrderId"), Number("CustomerId", 2)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var orderLine = Sample.Table("ShopOrderLine", [Key("OrderLineId"), Number("OrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("OrderId", "ShopOrder", "OrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, attributes, cart, line, order, orderLine] };
    }

    private static ProjectSettings Project(bool carousel = true, bool picks = true, bool panel = true) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["ProductPage"] = "true", ["StorefrontHome"] = "true", ["FeaturedColumn"] = "IsFeatured",
        ["CartTable"] = "Cart", ["CartOrderTable"] = "ShopOrder", ["CartOrderLineTable"] = "ShopOrderLine", ["QuickOrderPage"] = "true",
        ["HomeCarousel"] = carousel ? "true" : "false", ["HighlightedPicks"] = picks ? "true" : "false", ["HomeQuickOrder"] = panel ? "true" : "false",
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    private static CatalogHomeView View(ProjectSettings project, DatabaseModel? database = null)
    {
        database ??= Shop();
        RatePlan.Remember(database, project);
        var shape = CatalogPlan.ForProduct(database.Tables[1], project, database)!;
        return new CatalogHomeView(database.Tables[1], "items", shape.Home!, CatalogViewPlan.For(database.Tables[1], project));
    }

    private static DatabaseModel ShopWithLead()
    {
        var database = Shop();
        database.Tables[1].Columns.Add(Sample.Column("LeadTimeDays", SqlDbType.Int, nullable: true, ordinal: 7));
        return database;
    }

    private static DatabaseModel ShopWithMaker()
    {
        var database = ShopWithLead();
        database.Tables[1].Columns.Add(Sample.Column("Manufacturer", SqlDbType.VarChar, nullable: true, characters: 40, ordinal: 8));
        return database;
    }

    private static ProjectSettings Strips(bool strips = true, bool availability = true, bool carousel = false) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["ProductPage"] = "true", ["StorefrontHome"] = "true", ["FeaturedColumn"] = "IsFeatured",
        ["CartTable"] = "Cart", ["CartOrderTable"] = "ShopOrder", ["CartOrderLineTable"] = "ShopOrderLine", ["QuickOrderPage"] = "true", ["HomeQuickOrder"] = "true",
        ["HomeStrips"] = "Best Sellers:IsFeatured", ["HighlightedPicks"] = "true", ["PageStrips"] = strips ? "true" : "false", ["AvailabilityBadges"] = availability ? "true" : "false", ["HomeCarousel"] = carousel ? "true" : "false",
    });

    [TestMethod]
    public void The_named_strips_reach_the_cart_page_and_the_product_page_only_when_wanted()
    {
        var on = View(Strips(), ShopWithLead());
        Assert.IsTrue(on.PageStrips && on.View!.PageStrips);
        Assert.IsTrue(CartScreens.For(ShopWithLead(), Strips())!.HasPageStrips);
        var off = View(Strips(false), ShopWithLead());
        Assert.IsFalse(off.PageStrips || off.View!.PageStrips);
        Assert.IsFalse(CartScreens.For(ShopWithLead(), Strips(false))!.HasPageStrips);

        string react = Flat(CatalogHomeExtrasReact.Strips(on, "itemApi", "itemApi", "api"));
        Assert.Contains("itemApi.catalogFeatured().then((answer) => setStrips(answer.strips))", react);
        Assert.Contains("<ul className=\"strip\">{strip.products.map(tile)}</ul>", react);
        Assert.Contains("{tile.availability && <span> ({tile.availability})</span>}", react);
        Assert.Contains("<PageStrips />", CartReactCode.Page(CartScreens.For(ShopWithLead(), Strips())!, "api"));
        Assert.Contains("<PageStrips />", CatalogViewReact.Page(on.View!, "itemApi", "itemApi", "api"));
        var moving = View(Strips(carousel: true), ShopWithLead());
        Assert.Contains("<StripCarousel label={strip.name} tiles={strip.products} render={tile} />", CatalogHomeExtrasReact.Strips(moving, "itemApi", "itemApi", "api"));

        string angular = Flat(CatalogHomeExtrasAngular.Strips(on, "../../services"));
        Assert.Contains("export class PageStripsComponent implements OnInit", angular);
        Assert.Contains("*ngFor=\"let tile of strip.products\"", angular);
        Assert.Contains("PageStripsComponent", CartAngularCode.Component(CartScreens.For(ShopWithLead(), Strips())!, "../../services"));
        Assert.Contains("<app-page-strips></app-page-strips>", CartAngularCode.Html(CartScreens.For(ShopWithLead(), Strips())!));
        Assert.Contains("<app-page-strips></app-page-strips>", CatalogViewAngular.Component(on.View!, "../../services"));
        Assert.Contains("shown(strip.name, strip.products)", CatalogHomeExtrasAngular.Strips(moving, "../../services"));

        string blazor = Flat(CatalogHomeExtrasBlazor.Strips(on, "Shop"));
        Assert.Contains("@foreach (var strip in strips.Where(s => s.Tiles.Count > 0))", blazor);
        Assert.Contains("answer.GetProperty(\"strips\")", blazor);
        Assert.Contains("<PageStrips />", CartBlazorCode.Page(CartScreens.For(ShopWithLead(), Strips())!, "Shop"));
        Assert.Contains("<PageStrips />", Flat(CatalogViewBlazor.Page(on.View!, "Shop", false, [])));
        Assert.Contains("Move(strip, 1)", CatalogHomeExtrasBlazor.Strips(moving, "Shop"));

        var stripsPlan = CartScreens.For(ShopWithLead(), Strips())!;
        var noStripsPlan = CartScreens.For(ShopWithLead(), Strips(false))!;
        Assert.Contains("<PageStrips />", CartQuickReact.Page(stripsPlan, "api"));
        Assert.Contains("<app-page-strips></app-page-strips>", CartQuickAngular.Component(stripsPlan, "../../services"));
        Assert.Contains("imports: [CommonModule, FormsModule, RouterLink, PageStripsComponent]", CartQuickAngular.Component(stripsPlan, "../../services"));
        string quickBlazor = Flat(CartQuickBlazor.Page(stripsPlan, "Shop"));
        Assert.Contains("<PageStrips />", quickBlazor);
        Assert.Contains("@using Shop.Components", quickBlazor);
        Assert.IsFalse((CartQuickReact.Page(noStripsPlan, "api") + CartQuickAngular.Component(noStripsPlan, "../../services") + CartQuickBlazor.Page(noStripsPlan, "Shop")).Contains("PageStrips"), "off, the quick order page is as before");
        var listBase = ShopWithLead();
        var withStrips = Strips();
        RatePlan.Remember(listBase, withStrips);
        Assert.IsTrue(CatalogScreens.ListStrips(listBase.Tables[1], withStrips));
        var withoutStrips = Strips(false);
        RatePlan.Remember(listBase, withoutStrips);
        Assert.IsFalse(CatalogScreens.ListStrips(listBase.Tables[1], withoutStrips));
        string desktop = Flat(CartDesktopCode.Page(stripsPlan, "Shop", ""));
        Assert.Contains("public ShoppingCartPage(IShoppingCart service, IStorefrontHome home)", desktop);
        Assert.Contains("private async Task ShowStripsAsync()", desktop);
        Assert.Contains("AddOneAsync(tile.Product)", desktop);
        Assert.IsFalse(Flat(CartDesktopCode.Page(noStripsPlan, "Shop", "")).Contains("IStorefrontHome"), "off, the desktop cart is as before");

        string plain = Flat(CartReactCode.Page(CartScreens.For(ShopWithLead(), Strips(false))!, "api") + CatalogViewReact.Page(off.View!, "itemApi", "itemApi", "api")
            + CartAngularCode.Html(CartScreens.For(ShopWithLead(), Strips(false))!) + CartBlazorCode.Page(CartScreens.For(ShopWithLead(), Strips(false))!, "Shop") + CatalogViewBlazor.Page(off.View!, "Shop", false, []));
        Assert.IsFalse(plain.Contains("PageStrips") || plain.Contains("page-strips"), "off, the pages are as before");
    }

    [TestMethod]
    public void The_desktop_cart_has_the_highlighted_picks_and_the_carousel_only_when_wanted()
    {
        var plan = CartScreens.For(ShopWithLead(), Strips(carousel: true))!;
        Assert.IsTrue(plan.HasPicks && plan.HasCarousel);
        string contract = Flat(CartDesktopCode.Contract(plan, "Shop"));
        Assert.Contains("public record ShoppingPick(int Product, string Number, string Description, string? Availability);", contract);
        Assert.Contains("Task<List<ShoppingPick>> PicksAsync();", contract);
        string page = Flat(CartDesktopCode.Page(plan, "Shop", "using Shop.Services;"));
        Assert.Contains("private async Task ShowPicksAsync()", page);
        Assert.Contains("_pickStart = Math.Max(0, _pickStart - 4);", page);
        Assert.Contains("_pickList.Skip(_pickStart).Take(4)", page);
        Assert.Contains("\"Highlighted Picks\"", page);
        string uno = Flat(CartDesktopCode.UnoService(plan, "Shop", "Shop.ViewModels"));
        Assert.Contains("http.GetAsync(\"/api/items/featured\")", uno);
        Assert.Contains("new ShoppingPick(t.GetProperty(\"id\").GetInt32()", uno);
        string winui = Flat(CartDesktopCode.WinUI3Service(ShopWithLead(), Strips(carousel: true), "Shop", "ShopContext", [], "Shop.ViewModels"));
        Assert.Contains("public Task<List<ShoppingPick>> PicksAsync() => InTurn(async () =>", winui);
        Assert.Contains(".Where(x => x.IsFeatured)", winui);
        Assert.Contains("AvailabilityText(x.Available, x.Lead, x.Minimum)", winui);

        string still = Flat(CartDesktopCode.Page(CartScreens.For(ShopWithLead(), Strips(carousel: false))!, "Shop", "using Shop.Services;"));
        Assert.Contains("var shown = _pickList;", still);
        Assert.IsFalse(still.Contains("_pickStart"), "without the carousel every pick is listed");

        var offPlan = CartScreens.For(ShopWithLead(), Project(false, false, false))!;
        string plain = Flat(CartDesktopCode.Contract(offPlan, "Shop") + CartDesktopCode.Page(offPlan, "Shop", "using Shop.Services;") + CartDesktopCode.UnoService(offPlan, "Shop", "Shop.ViewModels")
            + CartDesktopCode.WinUI3Service(ShopWithLead(), Project(false, false, false), "Shop", "ShopContext", [], "Shop.ViewModels"));
        Assert.IsFalse(plain.Contains("ShoppingPick") || plain.Contains("PicksAsync") || plain.Contains("_pickList"), "off, the desktop cart is as before");
    }

    [TestMethod]
    public void The_desktop_apps_have_a_home_page_with_strips_add_buttons_the_carousel_and_the_panel()
    {
        var plan = CatalogHomeDesktop.For(ShopWithMaker(), Strips(carousel: true), "WinUI3")!;
        Assert.IsTrue(plan.HasCart && plan.HasPanel);
        string page = Flat(CatalogHomeDesktop.Page(plan, "Shop", ""));
        Assert.Contains("public StorefrontHomePage(IStorefrontHome home, IShoppingCart cart)", page);
        Assert.Contains("strip.Tiles.Skip(start).Take(4)", page);
        Assert.Contains("private StackPanel PanelView()", page);
        Assert.Contains("new QuickOrderPanel(_cart, cart, _ => { })", page);
        string reads = Flat(CatalogHomeDesktop.Reads(plan, "Shop", "ShopContext", ["Shop.Data"]));
        Assert.Contains("public static class StorefrontHomeReads", reads);
        Assert.Contains("StripsCoreAsync(ShopContext context)", reads);
        Assert.Contains("AvailabilityByKeyAsync", reads);
        Assert.Contains("ManufacturersCoreAsync(ShopContext context", reads);
        Assert.Contains("MakerTilesAsync(ShopContext context", reads);
        Assert.IsTrue(plan.HasMakers && !plan.HasMenu, "the sample has no category tree");
        string makers = Flat(CatalogHomeDesktop.MakersPage(plan, "Shop", ""));
        Assert.Contains("public sealed class StorefrontMakersPage : UserControl", makers);
        Assert.Contains("MakerProductsAsync(name)", makers);
        Assert.Contains("MakersAsync(string? q, string? letter)", CatalogHomeDesktop.Contract(plan, "Shop"));
        Assert.Contains("StorefrontHomeReads.StripsCoreAsync(context)", CatalogHomeDesktop.Service(plan, "Shop", "ShopContext"));
        Assert.Contains("t.Availability", CatalogHomeDesktop.Service(plan, "Shop", "ShopContext"));
        string client = Flat(CatalogHomeDesktop.Client(plan, "Shop"));
        Assert.Contains("GetAsync(\"/api/items/featured\")", client);
        Assert.Contains("answer.GetProperty(\"strips\")", client);

        Assert.IsTrue(plan.HasDetails);
        string tileRow = Flat(CatalogHomeDesktop.TileRow(plan, "Shop", ""));
        Assert.Contains("parts.Add(Act(\"Details\"", tileRow);
        Assert.Contains("ShoppingRows.AddProductAsync(root, cart, tile.Product)", tileRow);
        Assert.Contains("StorefrontTileRow.Of(tile, XamlRoot, _home, _cart)", page);
        Assert.Contains("DetailsAsync(int product)", Flat(CatalogHomeDesktop.Contract(plan, "Shop")));
        Assert.Contains("PageCoreAsync(ShopContext context", reads);
        Assert.Contains("view.Attributes.Select(a => new StorefrontAttribute", CatalogHomeDesktop.Service(plan, "Shop", "ShopContext"));
        Assert.Contains("/api/items/", client);
        Assert.Contains("/page", client);
        var fixedStrips = CatalogHomeDesktop.For(ShopWithLead(), Project(carousel: false, picks: false, panel: false), "Uno")!;
        Assert.IsFalse(fixedStrips.HasPanel);
        string plain = Flat(CatalogHomeDesktop.Page(fixedStrips, "Shop", "") + CatalogHomeDesktop.Service(fixedStrips, "Shop", "ShopContext") + CatalogHomeDesktop.Client(fixedStrips, "Shop"));
        Assert.Contains("FeaturedCoreAsync(context)", plain);
        Assert.Contains("answer.GetProperty(\"popular\")", plain);
        Assert.IsFalse(plain.Contains("PanelView") || plain.Contains("_starts"), "without the panel and the carousel the page is plain");

        var off = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute" });
        Assert.IsNull(CatalogHomeDesktop.For(ShopWithLead(), off, "WinUI3"));
    }

    [TestMethod]
    public void The_quick_order_panel_says_what_is_in_stock_only_with_availability()
    {
        var on = View(Strips(), ShopWithLead());
        Assert.IsTrue(on.Availability);
        string react = Flat(CatalogHomeExtrasReact.Panel(on, "itemApi", "itemApi", "api"));
        Assert.Contains("itemApi.catalogNarrow(row.number, [], 1, [])", react);
        Assert.Contains("answers[row.number.toLowerCase()]", react);
        Assert.Contains("catalogNarrow", CatalogHomeExtrasReact.PanelTest(on, "itemApi", "itemApi", "api"));
        string angular = Flat(CatalogHomeExtrasAngular.Panel(on, "../../services"));
        Assert.Contains("this.service.catalogNarrow(row.number, [], 1)", angular);
        Assert.Contains("this.look();", angular);
        Assert.Contains("HttpTestingController", CatalogHomeExtrasAngular.PanelSpec(on));
        string blazor = Flat(CatalogHomeExtrasBlazor.Panel("Shop", on));
        Assert.Contains("Client.CatalogNarrowAsync(row.Number, [], 1)", blazor);
        Assert.Contains("private async Task AddLine()", blazor);
        Assert.Contains("Says_whether_the_product_of_a_line_is_in_stock", CatalogHomeExtrasBlazor.PanelTest("Shop", on));

        var off = View(Strips(availability: false), ShopWithLead());
        Assert.IsFalse(off.Availability);
        string plain = Flat(CatalogHomeExtrasReact.Panel(off, "itemApi", "itemApi", "api") + CatalogHomeExtrasAngular.Panel(off, "../../services") + CatalogHomeExtrasBlazor.Panel("Shop", off) + CatalogHomeExtrasReact.Panel() + CatalogHomeExtrasAngular.Panel() + CatalogHomeExtrasBlazor.Panel("Shop"));
        Assert.IsFalse(plain.Contains("catalogNarrow") || plain.Contains("CatalogNarrowAsync"), "without availability the panel is as before");
        Assert.Contains("import { useState } from 'react';", CatalogHomeExtrasReact.Panel(off, "itemApi", "itemApi", "api"), "an import nothing reads fails the strict build");
        Assert.Contains("import { useEffect, useState } from 'react';", CatalogHomeExtrasReact.Panel(on, "itemApi", "itemApi", "api"));
    }

    [TestMethod]
    public void The_plan_carries_each_extra_only_when_wanted()
    {
        var on = View(Project());
        Assert.IsTrue(on.Carousel && on.Picks && on.QuickPanel);
        var off = View(Project(false, false, false));
        Assert.IsFalse(off.Carousel || off.Picks || off.QuickPanel);
        Assert.IsFalse(View(Project(picks: true)).Home.Picks == false);
        Assert.IsTrue(CartScreens.For(Shop(), Project())!.HasPicks);
        Assert.IsTrue(CartScreens.For(Shop(), Project())!.HasPanel);
        Assert.IsFalse(CartScreens.For(Shop(), Project(false, false, false))!.HasPicks);
        Assert.IsTrue(View(Project()).View!.Picks);
        Assert.IsFalse(View(Project(picks: false)).View!.Picks);
    }

    [TestMethod]
    public void React_shows_a_few_tiles_at_a_time_and_has_the_picks_and_the_panel()
    {
        var on = View(Project());
        string home = Flat(CatalogHomeReact.Home(on, "itemApi", "itemApi", "../api"));
        Assert.Contains("<StripCarousel label=\"Featured Products\" tiles={answer.products} render={tile} />", home);
        Assert.Contains("<QuickOrderPanel />", home);
        Assert.Contains("export function StripCarousel<T>(", CatalogHomeExtrasReact.Carousel());
        Assert.Contains("Math.max(0, start - size)", CatalogHomeExtrasReact.Carousel());
        string picks = Flat(CatalogHomeExtrasReact.Picks(on, "itemApi", "itemApi", "../api"));
        Assert.Contains("export function HighlightedPicks()", picks);
        Assert.Contains("itemApi.catalogFeatured().then((answer) => setTiles(answer.products))", picks);
        Assert.Contains("<StripCarousel label=\"Highlighted Picks\" tiles={tiles} render={tile} />", picks);
        Assert.Contains("localStorage.setItem(storeKey", CatalogHomeExtrasReact.Panel());
        Assert.Contains("'quickOrderRows'", CatalogHomeExtrasReact.Panel());
        Assert.Contains("to=\"/quick-order-entry\"", CatalogHomeExtrasReact.Panel());
        var plan = CartScreens.For(Shop(), Project())!;
        Assert.Contains("<HighlightedPicks />", CartReactCode.Page(plan, "api"));
        Assert.Contains("import { HighlightedPicks } from './HighlightedPicks';", CartReactCode.Page(plan, "api"));
        Assert.Contains("<HighlightedPicks />", CatalogViewReact.Page(on.View!, "itemApi", "itemApi", "api"));
        var off = View(Project(false, false, false));
        string plain = Flat(CatalogHomeReact.Home(off, "itemApi", "itemApi", "../api") + CartReactCode.Page(CartScreens.For(Shop(), Project(false, false, false))!, "api") + CatalogViewReact.Page(off.View!, "itemApi", "itemApi", "api"));
        Assert.IsFalse(plain.Contains("StripCarousel") || plain.Contains("HighlightedPicks") || plain.Contains("QuickOrderPanel"), "off, the pages are as before");
    }

    [TestMethod]
    public void Angular_shows_a_few_tiles_at_a_time_and_has_the_picks_and_the_panel()
    {
        var on = View(Project());
        string home = Flat(CatalogHomeAngular.Home(on, "../../services"));
        Assert.Contains("*ngFor=\"let tile of shown('Featured Products', answer.products)\"", home);
        Assert.Contains("move('Featured Products', answer.products, 1)", home);
        Assert.Contains("hasMore(", home);
        Assert.Contains("<app-quick-order-panel></app-quick-order-panel>", home);
        Assert.Contains("imports: [CommonModule, QuickOrderPanelComponent]", home);
        string picks = Flat(CatalogHomeExtrasAngular.Picks(on, "../../services"));
        Assert.Contains("export class HighlightedPicksComponent implements OnInit", picks);
        Assert.Contains("shown('Highlighted Picks', tiles)", picks);
        string panel = Flat(CatalogHomeExtrasAngular.Panel());
        Assert.Contains("routerLink=\"/quick-order-entry\"", panel);
        Assert.Contains("const storeKey = 'quickOrderRows';", panel);
        var plan = CartScreens.For(Shop(), Project())!;
        Assert.Contains("HighlightedPicksComponent", CartAngularCode.Component(plan, "../../services"));
        Assert.Contains("<app-highlighted-picks></app-highlighted-picks>", CartAngularCode.Html(plan));
        string view = Flat(CatalogViewAngular.Component(on.View!, "../../services"));
        Assert.Contains("HighlightedPicksComponent", view);
        Assert.Contains("<app-highlighted-picks></app-highlighted-picks>", view);
        var off = View(Project(false, false, false));
        string plain = Flat(CatalogHomeAngular.Home(off, "../../services") + CartAngularCode.Component(CartScreens.For(Shop(), Project(false, false, false))!, "../../services") + CartAngularCode.Html(CartScreens.For(Shop(), Project(false, false, false))!)
            + CatalogViewAngular.Component(off.View!, "../../services"));
        Assert.IsFalse(plain.Contains("highlighted-picks") || plain.Contains("HighlightedPicks") || plain.Contains("QuickOrderPanel") || plain.Contains("hasMore"), "off, the pages are as before");
    }

    [TestMethod]
    public void Blazor_shows_a_few_tiles_at_a_time_and_has_the_picks_and_the_panel()
    {
        var on = View(Project());
        string home = Flat(CatalogHomeBlazor.Home(on, "Shop", false, []));
        Assert.Contains("@foreach (var tile in Shown(\"Featured Products\", Products))", home);
        Assert.Contains("private bool HasMore(string key, int count)", home);
        Assert.Contains("<QuickOrderPanel />", home);
        Assert.Contains("@using Shop.Components", home);
        string picks = Flat(CatalogHomeExtrasBlazor.Picks(on, "Shop"));
        Assert.Contains("@foreach (var tile in Shown())", picks);
        Assert.Contains("CatalogFeaturedAsync()", picks);
        string panel = Flat(CatalogHomeExtrasBlazor.Panel("Shop"));
        Assert.Contains("QuickOrderPage.Add(number.Trim(), quantity);", panel);
        Assert.Contains("href=\"/quick-order-entry\"", panel);
        var plan = CartScreens.For(Shop(), Project())!;
        Assert.Contains("<HighlightedPicks />", CartBlazorCode.Page(plan, "Shop"));
        Assert.Contains("public static void Add(string number, string quantity)", CartQuickBlazor.Page(plan, "Shop"));
        Assert.Contains("<HighlightedPicks />", Flat(CatalogViewBlazor.Page(on.View!, "Shop", false, [])));
        var offPlan = CartScreens.For(Shop(), Project(false, false, false))!;
        var off = View(Project(false, false, false));
        string plain = Flat(CatalogHomeBlazor.Home(off, "Shop", false, []) + CartBlazorCode.Page(offPlan, "Shop") + CartQuickBlazor.Page(offPlan, "Shop") + CatalogViewBlazor.Page(off.View!, "Shop", false, []));
        Assert.IsFalse(plain.Contains("HighlightedPicks") || plain.Contains("QuickOrderPanel") || plain.Contains("HasMore") || plain.Contains("Pending()"), "off, the pages are as before");
    }
}
