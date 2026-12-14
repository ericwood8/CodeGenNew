using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Tax;

/// <summary> ProductPage: <c>GET {id}/page</c> in the three APIs and the Details button, the page panel and the Recently Viewed strip in the three web front ends. </summary>
[TestClass]
public class CatalogPageTests
{
    private static DatabaseModel Shop()
    {
        var category = Sample.Table("Category", [Sample.Column("CategoryId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("Name", SqlDbType.VarChar, characters: 60, ordinal: 2), Sample.Column("ParentId", SqlDbType.Int, nullable: true, ordinal: 3)],
            [Sample.ForeignKey("ParentId", "Category", "CategoryId")]);
        var product = Sample.Table("Product",
        [
            Sample.Column("ProductId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("CatalogNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 120, ordinal: 3),
            Sample.Column("Manufacturer", SqlDbType.VarChar, characters: 60, ordinal: 4), Sample.Column("CategoryId", SqlDbType.Int, nullable: true, ordinal: 5), Sample.Column("Upc", SqlDbType.VarChar, nullable: true, characters: 14, ordinal: 6),
            Sample.Column("PictureUrl", SqlDbType.VarChar, nullable: true, characters: 200, ordinal: 7),
        ], [Sample.ForeignKey("CategoryId", "Category", "CategoryId")]);
        var attributes = Sample.Table("ProductAttribute",
        [
            Sample.Column("ProductAttributeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3),
            Sample.Column("Value", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4),
        ], [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [category, product, attributes] };
    }

    private static ProjectSettings Project(bool page = true, bool controls = false, bool compare = false) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ProductAttribute", ["TreeTables"] = "Category:ParentId", ["ProductPage"] = page ? "true" : "false",
        ["FacetListControls"] = controls ? "true" : "false", ["FacetCompare"] = compare ? "true" : "false",
    });

    [TestMethod]
    public void The_page_reads_the_upc_the_picture_and_the_category_tree_only_with_the_setting()
    {
        var database = Shop();
        var shape = CatalogPlan.ForProduct(database.Tables[1], Project(), database)!;
        Assert.AreEqual("Upc", shape.Page?.Upc?.Name);
        Assert.AreEqual("PictureUrl", shape.Page?.Picture?.Name);
        Assert.AreEqual("Category", shape.Page?.Trail?.Table.TableName);
        Assert.IsNull(shape.Category, "the chips and the category filter still need FacetListControls");
        Assert.IsNull(CatalogPlan.ForProduct(database.Tables[1], Project(false), database)!.Page);
    }

    [TestMethod]
    public void The_aspnet_api_answers_the_page_of_a_product()
    {
        var database = Shop();
        var shape = CatalogPlan.ForProduct(database.Tables[1], Project(), database)!;
        string csharp = CatalogWriter.Code(shape, "ShopContext");
        Assert.Contains("PageCoreAsync(ShopContext context, int id)", csharp);
        Assert.Contains("Results.NotFound()", csharp);
        Assert.Contains("PageStep", csharp);
        Assert.Contains("x.Upc", csharp);
        Assert.Contains("/{id}/page\"", CatalogWriter.MapLines(shape));
        var off = CatalogPlan.ForProduct(database.Tables[1], Project(false), database)!;
        Assert.IsFalse((CatalogWriter.Code(off, "ShopContext") + CatalogWriter.MapLines(off)).Contains("PageAsync"));
    }

    [TestMethod]
    public void The_python_and_rust_apis_answer_the_page_of_a_product()
    {
        var database = Shop();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[1], project, database)!;
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!;
        string python = PythonCatalogWriter.Routes(names, "/api/products", "", "");
        Assert.Contains("def catalog_page(", python);
        Assert.Contains("/api/products/{id}/page", python);
        Assert.Contains("raise ApiError(404", python);
        string rust = RustCatalogWriter.Code(shape, RustTable.Of(database.Tables[1], project), project, DialectInfo.For(SqlDialect.Sqlite));
        Assert.Contains("async fn catalog_page(", rust);
        Assert.IsFalse(rust.Contains('§'), "every token is filled");
        Assert.Contains("catalog_page", RustCatalogWriter.RouteLines("/api/products", "", false, false, true));
        var off = CatalogPlan.ForProduct(database.Tables[1], Project(false), database)!;
        Assert.IsFalse(RustCatalogWriter.Code(off, RustTable.Of(database.Tables[1], project), project, DialectInfo.For(SqlDialect.Sqlite)).Contains("catalog_page"));
        Assert.IsFalse(PythonCatalogWriter.Routes(PythonCatalogWriter.NamesFor(off, PythonTable.Of(database.Tables[1], project), project)!, "/api/products", "", "").Contains("catalog_page"));
    }

    [TestMethod]
    public void The_web_boxes_show_the_details_button_the_page_and_the_recently_viewed_strip()
    {
        var database = Shop();
        foreach (var (controls, compare) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            var project = Project(controls: controls, compare: compare);
            RatePlan.Remember(database, project);
            var list = CatalogScreens.Controls(database.Tables[1], project)!;
            Assert.IsTrue(list.Page);
            Assert.AreEqual(controls, list.Controls);
            string react = string.Join("\n", CatalogScreens.ReactApiLines("${apiUrl}", compare, list).Concat(CatalogScreens.ReactHandlers("productApi", null, compare, list)).Concat(CatalogScreens.ReactBox(compare, list)).Concat(CatalogScreens.ReactBoxTests("productApi", "ProductPage", false, null, compare, list)));
            StringAssert.Contains(react, "catalogPage");
            StringAssert.Contains(react, "openPage(item.id)");
            StringAssert.Contains(react, "aria-label=\"Product page\"");
            StringAssert.Contains(react, "Recently Viewed");
            Assert.IsFalse(string.Join("\n", CatalogScreens.ReactBox(compare, list)).Contains("aria-label=\"Recently Viewed\""), "the strip is not part of the Narrow by section");
            StringAssert.Contains(string.Join("\n", CatalogScreens.ReactRecentlyViewed(list)), "aria-label=\"Recently Viewed\"");
            string angular = string.Join("\n", CatalogScreens.AngularServiceLines("apiUrl", compare, list).Concat(CatalogScreens.AngularBox(compare, list)).Concat(CatalogScreens.AngularHandlers(true, compare, list))) + CatalogScreens.AngularBoxTest("productId", compare, list);
            StringAssert.Contains(angular, "openPage(item.id)");
            StringAssert.Contains(angular, "breadcrumb()");
            StringAssert.Contains(angular, "catalogPage(id");
            string blazor = string.Join("\n", CatalogScreens.CsClientLines("api/products", compare, list).Concat(CatalogScreens.BlazorBox(compare, list)).Concat(CatalogScreens.BlazorHandlers("Client", "int", false, compare, list))) + CatalogScreens.BlazorBoxTest("Row", compare, list);
            StringAssert.Contains(blazor, "OpenPageAsync(FacetKeys[index])");
            StringAssert.Contains(blazor, "CatalogPageAsync");
            Assert.AreEqual(1, blazor.Split("private List<string> FacetKeys").Length - 1, "the keys of the page are kept once");
            Assert.AreEqual(controls, react.Contains("shareAddress"));
        }
        var plain = Project(false);
        RatePlan.Remember(database, plain);
        Assert.IsNull(CatalogScreens.Controls(database.Tables[1], plain), "no list controls and no page: the box is the plain one");
        Assert.IsFalse(CatalogScreens.ReactBox(false, null).Any(l => l.Contains("openPage")));
    }

    [TestMethod]
    public async Task The_react_catalog_tests_render_the_page_inside_a_router()
    {
        var database = Shop();
        var project = Project();
        RatePlan.Remember(database, project);

        var result = await Repo.Cache.RunAsync(Repo.Template("TSX_Page_v1.tt"), database.Tables[1], project);
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        string text = result.GeneratedText!.ReplaceLineEndings("\n");

        int start = text.IndexOf("it('narrows the catalog by facets'", StringComparison.Ordinal);
        Assert.IsGreaterThan(-1, start);
        string test = text[start..text.IndexOf("\n  });", start, StringComparison.Ordinal)];
        Expect.Contains(test, "render(<MemoryRouter><ProductPage /></MemoryRouter>);");
        Expect.DoesNotContain(test, "render(<ProductPage />);");
    }

    [TestMethod]
    public async Task The_react_catalog_page_has_Add_New_on_the_row_of_the_Find_products_button()
    {
        var database = Shop();
        var project = Project();
        RatePlan.Remember(database, project);

        var result = await Repo.Cache.RunAsync(Repo.Template("TSX_Page_v1.tt"), database.Tables[1], project);
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        string text = result.GeneratedText!.ReplaceLineEndings("\n");

        Assert.AreEqual(1, text.Split("onClick={add}>Add New</button>").Length - 1, "one Add New button, not one in the heading as well");
        int section = text.IndexOf("<section aria-label=\"Narrow by\">", StringComparison.Ordinal);
        int add = text.IndexOf("onClick={add}>Add New</button>", StringComparison.Ordinal);
        int clear = text.IndexOf("onClick={clearFacets}>Clear filters</button>", StringComparison.Ordinal);
        Assert.IsGreaterThan(clear, add, "after Clear filters");
        Assert.IsLessThan(text.IndexOf("</section>", section, StringComparison.Ordinal), add, "inside the Narrow by section");

        int viewed = text.IndexOf("<section aria-label=\"Recently Viewed\">", StringComparison.Ordinal);
        Assert.IsGreaterThan(text.IndexOf("</section>", section, StringComparison.Ordinal), viewed, "Recently Viewed is outside the Narrow by section");
        Assert.IsGreaterThan(text.IndexOf("Rows per page", StringComparison.Ordinal), viewed, "Recently Viewed comes after the Rows per page box");

        var plain = await Repo.Cache.RunAsync(Repo.Template("TSX_Page_v1.tt"), database.Tables[0], project);
        Assert.IsTrue(plain.Success, string.Join(" | ", plain.Errors));
        string heading = plain.GeneratedText!.ReplaceLineEndings("\n");
        Assert.IsLessThan(heading.IndexOf("<div>", heading.IndexOf("<h1>", StringComparison.Ordinal), StringComparison.Ordinal), heading.IndexOf("Add New</button>", StringComparison.Ordinal), "a table with no catalog keeps Add New under its heading");
    }

    [TestMethod]
    public void The_own_screen_is_addressed_by_manufacturer_and_number_or_by_key()
    {
        var database = Shop();
        var project = Project();
        RatePlan.Remember(database, project);
        var plan = CatalogViewPlan.For(database.Tables[1], project)!;
        Assert.IsFalse(plan.ByNumber, "no ManufacturerNumberTables: the address holds the key");
        Assert.AreEqual("/product/p/7", plan.Address("a", "b", "7"));
        string react = CatalogViewReact.Page(plan, "productApi", "productApi", "api");
        StringAssert.Contains(react, "export function ProductViewPage()");
        StringAssert.Contains(react, "productApi.catalogPage(key)");
        StringAssert.Contains(react, "safeLink");
        StringAssert.Contains(react, "recentlyViewed:/product");
        Assert.IsFalse(react.Contains("AddToCartButton"), "no cart: no add to cart");
        var byNumber = plan with { MakerJson = "manufacturer", NumberJson = "catalogNumber", Cart = true };
        string withNumber = CatalogViewReact.Page(byNumber, "productApi", "productApi", "api");
        StringAssert.Contains(withNumber, "productApi.byNumber(number, manufacturer)");
        StringAssert.Contains(withNumber, "<AddToCartButton product={Number(answer.product.id)} />");
        Assert.AreEqual("/product/p/SWR/A-1", byNumber.Address("SWR", "A-1", "7"));
    }

    private static DatabaseModel ShopWithDocuments()
    {
        var database = Shop();
        var documents = Sample.Table("ProductDocument",
        [
            Sample.Column("ProductDocumentId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 120, ordinal: 3),
            Sample.Column("Kind", SqlDbType.VarChar, nullable: true, characters: 40, ordinal: 4), Sample.Column("Url", SqlDbType.VarChar, characters: 255, ordinal: 5),
        ], [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [.. database.Tables, documents] };
    }

    [TestMethod]
    public void The_documents_of_a_product_are_read_by_the_three_apis()
    {
        var database = ShopWithDocuments();
        var project = ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ProductAttribute", ["ProductPage"] = "true", ["ProductDocuments"] = "ProductDocument",
        });
        var shape = CatalogPlan.ForProduct(database.Tables[1], project, database)!;
        Assert.AreEqual("ProductDocument", shape.Page?.Documents?.Table.TableName);
        Assert.AreEqual("Kind", shape.Page?.Documents?.Kind?.Name);
        string csharp = CatalogWriter.Code(shape, "ShopContext");
        StringAssert.Contains(csharp, "PageDocument(");
        StringAssert.Contains(csharp, "documents");
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!;
        StringAssert.Contains(PythonCatalogWriter.Routes(names, "/api/products", "", ""), "documents = [");
        string rust = RustCatalogWriter.Code(shape, RustTable.Of(database.Tables[1], project), project, DialectInfo.For(SqlDialect.Sqlite));
        StringAssert.Contains(rust, "\"documents\": documents");
        Assert.IsFalse(rust.Contains('§'), "every token is filled");
        var none = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ProductAttribute", ["ProductPage"] = "true" });
        Assert.IsNull(CatalogPlan.ForProduct(database.Tables[1], none, database)!.Page?.Documents);
        Assert.IsEmpty(CatalogDocumentPlan.Problems(database, project));
    }

    [TestMethod]
    public void The_desktop_lists_get_a_details_button_that_shows_the_page_as_text()
    {
        var database = ShopWithDocuments();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[1], project, database)!;
        var options = CatalogDesktopScreens.DesktopOptions(shape);
        Assert.IsTrue(options.Page);
        StringAssert.Contains(CatalogScreens.DesktopBox(options), "OnPageClick");
        StringAssert.Contains(CatalogScreens.DesktopHandlers(options), "ViewModel.PageTextAsync");
        string winui3 = CatalogScreens.WinUI3Members(shape, "_context", "ShopContext", "Product", options);
        StringAssert.Contains(winui3, "PageCoreAsync(_context");
        StringAssert.Contains(winui3, "CatalogMatches");
        string uno = CatalogScreens.UnoMembers("Product", "int", options);
        StringAssert.Contains(uno, "Client.CatalogPageAsync(key)");
        StringAssert.Contains(uno, "CatalogMatches");
        var off = CatalogDesktopScreens.DesktopOptions(CatalogPlan.ForProduct(database.Tables[1], Project(false), database)!);
        Assert.IsFalse(off.Page);
    }

    [TestMethod]
    public void The_details_flyout_has_a_quantity_box_and_add_to_cart_only_where_the_screen_has_a_cart()
    {
        var shape = CatalogPlan.ForProduct(ShopWithDocuments().Tables[1], Project(), ShopWithDocuments())!;
        var plain = CatalogDesktopScreens.DesktopOptions(shape);
        string without = CatalogScreens.DesktopHandlers(plain with { Cart = true });
        Assert.IsFalse(without.Contains("AddProductAsync"), "no cart service, no controls");
        var winui3 = CatalogScreens.DesktopHandlers(plain with { Cart = true, CartService = "new ShoppingCartService(_context)" });
        StringAssert.Contains(winui3, "ShoppingRows.AddProductAsync(XamlRoot, new ShoppingCartService(_context), System.Convert.ToInt32(picked))");
        StringAssert.Contains(winui3, CodeGenNew.Core.Cart.CartScreens.Add);
        StringAssert.Contains(winui3, CatalogDesktopScreens.PickFirst);
        StringAssert.Contains(winui3, "PageTextAsync(chosenKey, typed())");
        StringAssert.Contains(winui3, "quantity.ValueChanged += async");
        StringAssert.Contains(winui3, "PageTextAsync(picked, typed())");
        Assert.IsFalse(CatalogScreens.DesktopHandlers(plain).Contains("typed()"), "the price follows a quantity box only where the screen has a cart");
        StringAssert.Contains(CatalogScreens.DesktopHandlers(plain with { Cart = true, CartService = "_api.ShoppingCart" }), "AddProductAsync(XamlRoot, _api.ShoppingCart,");
        Assert.IsFalse(CatalogScreens.DesktopHandlers(plain with { CartService = "_api.ShoppingCart" }).Contains("AddProductAsync"), "a product table with no add to cart button gets none");
    }
}
