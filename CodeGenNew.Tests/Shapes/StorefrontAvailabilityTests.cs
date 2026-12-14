using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Shapes;

/// <summary> AvailabilityBadges beyond the product list: the home strips, the cart and quick order lines, the order minimum, the quantity and the switch of a branch. </summary>
[TestClass]
public class StorefrontAvailabilityTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static DatabaseModel Shop(bool minimum = true)
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 2)], []);
        var itemColumns = new List<ColumnModel>
        {
            Key("ItemId"), Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Description", SqlDbType.VarChar, characters: 80, ordinal: 3),
            Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4), Sample.Column("LeadTimeDays", SqlDbType.Int, nullable: true, ordinal: 5), Sample.Column("IsFeatured", SqlDbType.Bit, ordinal: 6),
        };
        if (minimum)
            itemColumns.Add(Sample.Column("MinimumOrderQuantity", SqlDbType.Decimal, nullable: true, ordinal: 7));
        var item = Sample.Table("Item", itemColumns, []);
        var attributes = Sample.Table("ItemAttribute", [Key("ItemAttributeId"), Number("ItemId", 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3), Sample.Column("Value", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4)],
            [Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Sample.Column("Status", SqlDbType.VarChar, characters: 40, ordinal: 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var order = Sample.Table("ShopOrder", [Key("OrderId"), Number("CustomerId", 2)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var orderLine = Sample.Table("ShopOrderLine", [Key("OrderLineId"), Number("OrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("OrderId", "ShopOrder", "OrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var tenant = Sample.Table("Branch", [Key("BranchId"), Sample.Column("Slug", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 80, ordinal: 3), Sample.Column("ShowAvailability", SqlDbType.Bit, ordinal: 4)], []);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, attributes, cart, line, order, orderLine, tenant] };
    }

    private static ProjectSettings Project(bool on = true, bool quantity = false, bool branch = false) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["StorefrontHome"] = "true", ["FeaturedColumn"] = "IsFeatured",
        ["CartTable"] = "Cart", ["CartOrderTable"] = "ShopOrder", ["CartOrderLineTable"] = "ShopOrderLine", ["AvailabilityBadges"] = on ? "true" : "false", ["AvailabilityShowQuantity"] = quantity ? "true" : "false",
        ["TenantTable"] = branch ? "Branch" : "", ["TenantHostColumn"] = branch ? "Slug" : "", ["AvailabilityBranchColumn"] = branch ? "ShowAvailability" : "",
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    private static CatalogShape Shape(ProjectSettings project, DatabaseModel? database = null)
    {
        database ??= Shop();
        return CatalogPlan.ForProduct(database.Tables[1], project, database)!;
    }

    [TestMethod]
    public void The_generated_catalog_tests_of_the_three_apis_check_the_lead_time_and_the_call_only_with_the_badges()
    {
        var database = Shop();
        ProjectSettings With(bool badges) => ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["AvailabilityBadges"] = badges ? "true" : "false",
            ["ApiTests"] = "true", ["PythonTests"] = "true", ["RustTests"] = "true",
        });
        var on = With(true);
        Assert.AreEqual("leadTimeDays", CatalogTestPlan.For(database, on)!.LeadJson);
        foreach (string text in new[] { CatalogApiTests.ClassText(database, on), PythonCatalogTests.File(database, on), RustCatalogTests.File(database, on) })
        {
            Assert.Contains("leadTimeDays", text);
            Assert.Contains(CatalogAvailability.Lead(3), text);
            Assert.Contains(CatalogAvailability.Lead(1), text);
            Assert.Contains(CatalogAvailability.Call, text);
            Assert.DoesNotContain("§", text);
        }
        var plan = CatalogTestPlan.For(database, on)!;
        Assert.IsNull(plan.StockRoute, "the shop has no stock table, so no case receives stock");
        Assert.AreEqual(CatalogAvailability.InStock, plan.StockSentence);
        Assert.AreEqual("10 in stock", CatalogTestPlan.For(database, ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["AvailabilityBadges"] = "true", ["AvailabilityShowQuantity"] = "true" }))!.StockSentence);
        Assert.AreEqual("minimumOrderQuantity", plan.MinimumJson);
        CollectionAssert.AreEqual(new[] { ("leadTimeDays", 5), ("minimumOrderQuantity", 1) }, plan.StockedExtras.ToArray());
        CollectionAssert.AreEqual(new[] { ("minimumOrderQuantity", CatalogTestPlan.StockMinimum), ("leadTimeDays", 0) }, plan.ShortExtras.ToArray());
        foreach (string text in new[] { CatalogApiTests.ClassText(database, on), PythonCatalogTests.File(database, on), RustCatalogTests.File(database, on) })
            Assert.DoesNotContain("/receive", text);
        var off = With(false);
        Assert.IsNull(CatalogTestPlan.For(database, off)!.LeadJson);
        foreach (string text in new[] { CatalogApiTests.ClassText(database, off), PythonCatalogTests.File(database, off), RustCatalogTests.File(database, off) })
            Assert.DoesNotContain("lead time", text);
    }

    [TestMethod]
    public void The_three_apis_give_each_home_tile_its_sentence_only_when_wanted()
    {
        var database = Shop();
        var project = Project();
        var shape = Shape(project);
        Assert.IsTrue(shape.Home!.Availability);
        string csharp = Flat(CatalogHomeWriter.Code(shape, "ShopContext"));
        Assert.Contains("string? Picture, string? Availability = null);", csharp);
        Assert.Contains("featured = await WithAvailabilityAsync(context, featured);", csharp);
        Assert.Contains("popular = await WithAvailabilityAsync(context, popular);", csharp);
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!;
        string python = Flat(PythonCatalogWriter.Helper(names) + PythonCatalogHome.Routes(names));
        Assert.Contains("def catalog_availability(session, keys):", python);
        Assert.Contains("tile[\"availability\"] = named.get(tile[\"id\"])", python);
        var di = DialectInfo.For(SqlDialect.Sqlite);
        string rust = Flat(RustCatalogHome.Code(shape, RustTable.Of(database.Tables[1], project), project, di));
        Assert.Contains("\"availability\": availability_text(Some(row.5), row.6, row.7)", rust);
        Assert.Contains("f64, Option<i64>, Option<f64>", rust);
        var off = Shape(Project(on: false));
        Assert.IsFalse(off.Home!.Availability);
        var offNames = PythonCatalogWriter.NamesFor(off, PythonTable.Of(database.Tables[1], Project(on: false)), Project(on: false))!;
        string offText = Flat(CatalogHomeWriter.Code(off, "ShopContext") + PythonCatalogHome.Routes(offNames) + RustCatalogHome.Code(off, RustTable.Of(database.Tables[1], project), Project(on: false), di));
        Assert.IsFalse(offText.Contains("vailability"), "off, the strips are as before");
    }

    [TestMethod]
    public void The_three_web_front_ends_draw_the_sentence_after_each_home_tile_only_when_wanted()
    {
        var database = Shop();
        var on = new CatalogHomeView(database.Tables[1], "items", Shape(Project()).Home!, null);
        var off = new CatalogHomeView(database.Tables[1], "items", Shape(Project(on: false)).Home!, null);
        string react = Flat(CatalogHomeReact.Home(on, "itemApi", "itemApi", "../api"));
        Assert.Contains("availability?: string | null", react);
        Assert.Contains("{tile.availability && <span> ({tile.availability})</span>}", react);
        string angular = Flat(CatalogHomeAngular.Home(on, "../services"));
        Assert.Contains("availability?: string | null", angular);
        Assert.Contains("<span *ngIf=\"tile.availability\"> ({{ tile.availability }})</span>", angular);
        string blazor = Flat(CatalogHomeBlazor.Home(on, "Shop", false, []));
        Assert.Contains("string? Availability = null", blazor);
        Assert.Contains("(@tile.Availability)", blazor);
        string offText = Flat(CatalogHomeReact.Home(off, "itemApi", "itemApi", "../api") + CatalogHomeAngular.Home(off, "../services") + CatalogHomeBlazor.Home(off, "Shop", false, []));
        Assert.IsFalse(offText.Contains("vailability"), "off, the tiles are as before");
    }

    [TestMethod]
    public void The_cart_lines_say_what_is_available_in_the_words_of_the_catalog_in_the_three_apis()
    {
        var database = Shop();
        Assert.IsTrue(CartPlan.For(database, Project())!.Availability);
        Assert.IsFalse(CartPlan.For(database, Project(on: false))!.Availability);
        string csharp = Flat(CartWriter.File(database, Project(), "ShopContext", []));
        Assert.Contains("string? Availability = null);", csharp);
        Assert.Contains("var sentences = await ItemShape.AvailabilityByKeyAsync(context, productIds);", csharp);
        Assert.Contains("Availability: sentences.GetValueOrDefault(line.ItemId)", csharp);
        string python = Flat(PythonCartWriter.File(database, Project()));
        Assert.Contains("import catalog_availability", python);
        Assert.Contains("sentences = catalog_availability(session, ids)", python);
        Assert.Contains("\"availability\": sentences.get(line.item_id)", python);
        string rust = Flat(RustCartWriter.File(database, Project()));
        Assert.Contains("catalog_availability(pool, &lines.iter().filter_map(|line| Some(line.product)).collect::<Vec<i64>>()).await?", rust);
        Assert.Contains("availability: Option<String>,", rust);
        string offText = Flat(CartWriter.File(database, Project(on: false), "ShopContext", []) + PythonCartWriter.File(database, Project(on: false)) + RustCartWriter.File(database, Project(on: false)));
        Assert.IsFalse(offText.Contains("vailability"), "off, the lines are as before");
    }

    [TestMethod]
    public void The_cart_and_quick_order_lines_of_every_front_end_show_the_sentence_in_place_of_the_quantity()
    {
        var database = Shop();
        var on = CartScreens.For(database, Project())!;
        var off = CartScreens.For(database, Project(on: false))!;
        Assert.IsTrue(on.HasAvailability);
        Assert.Contains("{line.availability ?? ''}", CartReactCode.Page(on, "api"));
        Assert.Contains("availability?: string | null", CartReactCode.Api(on));
        Assert.Contains("{{ line.availability }}", CartAngularCode.Html(on));
        Assert.Contains("@line.Availability", CartBlazorCode.Page(on, "Shop"));
        Assert.Contains("string? Availability = null", CartBlazorCode.Client(on, "Shop"));
        Assert.Contains("line.availability ?? '", CartQuickReact.Page(on, "api"));
        Assert.Contains("line.availability ?? '", CartQuickAngular.Component(on, "../services"));
        Assert.Contains("line.Availability ?? \"", CartQuickBlazor.Page(on, "Shop"));
        Assert.Contains("line.Availability is { } says", CartDesktopCode.Page(on, "Shop", ""));
        Assert.Contains("string? Availability = null", CartDesktopCode.Contract(on, "Shop"));
        foreach (string text in new[] { CartReactCode.Page(off, "api"), CartReactCode.Api(off), CartAngularCode.Html(off), CartBlazorCode.Page(off, "Shop"), CartBlazorCode.Client(off, "Shop"), CartQuickReact.Page(off, "api"),
            CartQuickAngular.Component(off, "../services"), CartQuickBlazor.Page(off, "Shop"), CartDesktopCode.Page(off, "Shop", ""), CartDesktopCode.Contract(off, "Shop") })
            Assert.IsFalse(text.Contains("vailability"), "off, no front end has the field");
        string service = Flat(CartDesktopCode.WinUI3Service(database, Project(), "Shop", "ShopContext", [], "Shop.ViewModels"));
        Assert.Contains("AvailabilityText(r.Available, r.Lead, r.Minimum)", service);
        Assert.Contains("public static string AvailabilityText(", service);
        Assert.IsFalse(Flat(CartDesktopCode.WinUI3Service(database, Project(on: false), "Shop", "ShopContext", [], "Shop.ViewModels")).Contains("AvailabilityText"), "off, the desktop cart has no rule");
    }

    [TestMethod]
    public void The_order_minimum_is_read_from_the_product_and_given_to_the_rule_in_every_api()
    {
        var database = Shop();
        var project = Project();
        var shape = Shape(project);
        Assert.AreEqual("MinimumOrderQuantity", shape.Minimum!.Name);
        Assert.IsNull(Shape(project, Shop(minimum: false)).Minimum);
        Assert.Contains("Minimum = (decimal?)x.MinimumOrderQuantity", CatalogAvailability.CSharpColumns(shape));
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!;
        string python = Flat(PythonCatalogWriter.Helper(names) + PythonCatalogWriter.Routes(names, "/api/items", "", ""));
        Assert.Contains("row.minimum_order_quantity", python);
        string rust = Flat(RustCatalogWriter.Code(shape, RustTable.Of(database.Tables[1], project), project, DialectInfo.For(SqlDialect.Sqlite)));
        Assert.Contains("\"MinimumOrderQuantity\"", rust);
        Assert.Contains("minimum.map_or(true, |m| a >= m)", rust);
    }

    [TestMethod]
    public void The_quantity_is_told_in_every_api_and_cart_only_with_the_setting()
    {
        var database = Shop();
        var project = Project(quantity: true);
        var shape = Shape(project);
        Assert.IsTrue(shape.ShowQuantity);
        Assert.IsFalse(Shape(Project()).ShowQuantity);
        Assert.Contains("\" in stock\"", Flat(CatalogWriter.Code(shape, "ShopContext")));
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!;
        Assert.Contains("\" in stock\"", PythonCatalogWriter.Helper(names));
        Assert.Contains("{} in stock", Flat(RustCatalogWriter.Code(shape, RustTable.Of(database.Tables[1], project), project, DialectInfo.For(SqlDialect.Sqlite))));
        Assert.Contains("\" in stock\"", Flat(CartDesktopCode.WinUI3Service(database, project, "Shop", "ShopContext", [], "Shop.ViewModels")));
        Assert.IsFalse(Flat(CatalogWriter.Code(Shape(Project()), "ShopContext")).Contains(" in stock\""), "off, the answer holds no quantity");
        Assert.IsFalse(ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AvailabilityShowQuantity"] = "true" }).AvailabilityShowQuantity, "the quantity needs the badges");
    }

    [TestMethod]
    public void A_branch_switch_hides_the_sentence_of_a_branch_that_has_it_off_in_the_three_apis()
    {
        var database = Shop();
        var project = Project(branch: true);
        var shape = Shape(project);
        Assert.AreEqual("ShowAvailability", shape.Branch!.Switch.Name);
        Assert.IsNull(Shape(Project()).Branch);
        string csharp = Flat(CatalogWriter.Code(shape, "ShopContext") + CatalogHomeWriter.Code(shape, "ShopContext"));
        Assert.Contains("public static async Task<bool> AvailabilityOnAsync(ShopContext context, HttpContext http)", csharp);
        Assert.Contains("if (!await AvailabilityOnAsync(context, http))", csharp);
        Assert.Contains("FeaturedAsync(ShopContext context, HttpContext http)", csharp);
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!;
        string python = Flat(PythonCatalogWriter.Helper(names) + PythonCatalogWriter.Routes(names, "/api/items", "", "") + PythonCatalogHome.Routes(names));
        Assert.Contains("shows = availability_on(request.url.hostname)", python);
        Assert.Contains("def catalog_narrow(request: Request, q:", python);
        Assert.Contains("return shown is None or bool(shown)", Flat(PythonTenantWriter.File(database, project)), "SQLite answers 0, which is not False");
        Assert.Contains("if availability_on(request.url.hostname) else {}", python);
        var di = DialectInfo.For(SqlDialect.Sqlite);
        string rust = Flat(RustCatalogWriter.Code(shape, RustTable.Of(database.Tables[1], project), project, di) + RustCatalogHome.Code(shape, RustTable.Of(database.Tables[1], project), project, di));
        Assert.Contains("crate::tenancy::availability_on(&pool, &headers).await?", rust);
        Assert.Contains("if shows { Some(availability_text(", rust);
        string plain = Flat(CatalogWriter.Code(Shape(Project()), "ShopContext") + PythonCatalogWriter.Helper(PythonCatalogWriter.NamesFor(Shape(Project()), PythonTable.Of(database.Tables[1], Project()), Project())!));
        Assert.IsFalse(plain.Contains("AvailabilityOnAsync") || plain.Contains("availability_on"), "no switch, no check");
    }

    [TestMethod]
    public void The_cart_lines_of_a_branch_with_the_switch_off_carry_no_sentence_in_the_three_apis()
    {
        var database = Shop();
        var project = Project(branch: true);
        string csharp = Flat(CartWriter.File(database, project, "ShopContext", []));
        Assert.Contains("ViewAsync(ShopContext context, HttpContext http, Cart cart)", csharp);
        Assert.Contains("await ItemShape.AvailabilityOnAsync(context, http) ? await ItemShape.AvailabilityByKeyAsync(context, productIds) : new()", csharp);
        Assert.DoesNotContain("ViewAsync(context, cart)", csharp);
        string python = Flat(PythonCartWriter.File(database, project));
        Assert.Contains("from app.routes.tenancy import availability_on", python);
        Assert.Contains("router = APIRouter(dependencies=[Depends(remember_host)])", python);
        Assert.Contains("sentences = catalog_availability(session, ids) if availability_on(host_of_request.get()) else {}", python);
        string rust = Flat(RustCartWriter.File(database, project));
        Assert.Contains("crate::tenancy::availability_on(pool, &headers).await?", rust);
        Assert.Contains(".route_layer(middleware::from_fn(remember_headers))", rust);
        Assert.Contains("static HEADERS: axum::http::HeaderMap;", rust);
        string plain = Flat(CartWriter.File(database, Project(), "ShopContext", []) + PythonCartWriter.File(database, Project()) + RustCartWriter.File(database, Project()));
        Assert.IsFalse(plain.Contains("AvailabilityOnAsync") || plain.Contains("availability_on") || plain.Contains("remember_"), "no switch, no check");
    }

    [TestMethod]
    public void A_branch_switch_that_the_tenant_table_cannot_hold_is_a_problem()
    {
        var database = Shop();
        var broken = ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["AvailabilityBadges"] = "true", ["AvailabilityBranchColumn"] = "ShowAvailability",
        });
        Assert.IsNull(CatalogPlan.ForProduct(database.Tables[1], broken, database));
        StringAssert.Contains(string.Join(" ", CatalogPlan.Problems(database, broken)), "AvailabilityBranchColumn");
    }
}
