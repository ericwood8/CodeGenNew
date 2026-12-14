using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Tax;

/// <summary> FacetListControls with a category tree: the chips route and the category filter in the three APIs and the five front ends. </summary>
[TestClass]
public class CatalogExtrasTests
{
    private static DatabaseModel Shop()
    {
        var category = Sample.Table("Category", [Sample.Column("CategoryId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("Name", SqlDbType.VarChar, characters: 60, ordinal: 2), Sample.Column("ParentId", SqlDbType.Int, nullable: true, ordinal: 3)],
            [Sample.ForeignKey("ParentId", "Category", "CategoryId")]);
        var product = Sample.Table("Product",
        [
            Sample.Column("ProductId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("CatalogNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 120, ordinal: 3),
            Sample.Column("Manufacturer", SqlDbType.VarChar, characters: 60, ordinal: 4), Sample.Column("CategoryId", SqlDbType.Int, nullable: true, ordinal: 5),
        ], [Sample.ForeignKey("CategoryId", "Category", "CategoryId")]);
        var attributes = Sample.Table("ProductAttribute",
        [
            Sample.Column("ProductAttributeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3),
            Sample.Column("Value", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4),
        ], [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [category, product, attributes] };
    }

    private static ProjectSettings Project(bool controls = true) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ProductAttribute", ["TreeTables"] = "Category:ParentId", ["FacetListControls"] = controls ? "true" : "false", ["FacetCompare"] = "true", ["SuggestTables"] = "Product",
    });

    [TestMethod]
    public void The_category_tree_of_the_product_table_is_found_only_with_the_list_controls()
    {
        var database = Shop();
        var shape = CatalogPlan.ForProduct(database.Tables[1], Project(), database)!;
        Assert.AreEqual("Category", shape.Category?.Table.TableName);
        Assert.AreEqual("Name", shape.Category?.Name.Name);
        Assert.AreEqual("CategoryId", shape.Category?.ProductColumn.Name);
        Assert.IsTrue(CatalogListScreens.For(shape)!.Categories);
        Assert.IsNull(CatalogPlan.ForProduct(database.Tables[1], Project(false), database)!.Category);
        Assert.AreEqual(shape.Product.TableName, TableShapes.For(database.Tables[1], Project(), database).CatalogProduct!.Catalog.Product.TableName);
        Assert.IsNull(TableShapes.For(database.Tables[0], Project(), database).CatalogProduct, "only the product table has the catalog shape");
        Assert.IsNotNull(shape.Suggest);
    }

    [TestMethod]
    public void The_three_apis_answer_the_chips_and_filter_by_a_category()
    {
        var database = Shop();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[1], project, database)!;
        string csharp = CatalogWriter.Code(shape, "ShopContext");
        Assert.Contains("CategoriesAsync(ShopContext context, string? parent)", csharp);
        Assert.Contains("CategoriesCoreAsync(", csharp);
        Assert.Contains("CategoryKeysAsync(", csharp);
        Assert.Contains("string? category = null", csharp);
        Assert.Contains("List<int>? within = null", csharp);
        string map = CatalogWriter.MapLines(shape);
        Assert.Contains("/categories\"", map);
        Assert.Contains("[FromQuery(Name = \"category\")] string? category", map);
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!;
        string python = PythonCatalogWriter.Helper(names) + PythonCatalogWriter.Routes(names, "/api/products", "", "");
        Assert.Contains("def catalog_category_keys(", python);
        Assert.Contains("def catalog_categories(", python);
        Assert.Contains("catalog_matching(q, chosen, bounds, None, within)", python);
        string rust = RustCatalogWriter.Code(shape, RustTable.Of(database.Tables[1], project), project, DialectInfo.For(SqlDialect.Sqlite));
        Assert.Contains("async fn catalog_categories(", rust);
        Assert.Contains("async fn catalog_within(", rust);
        Assert.IsFalse(rust.Contains('§'), "every token is filled");
        Assert.Contains("catalog_categories", RustCatalogWriter.RouteLines("/api/products", "", false, true));
        var off = CatalogPlan.ForProduct(database.Tables[1], Project(false), database)!;
        Assert.IsFalse((CatalogWriter.Code(off, "ShopContext") + CatalogWriter.MapLines(off)).Contains("ategories"));
    }

    [TestMethod]
    public void The_web_boxes_show_the_chips_and_the_share_button_only_with_the_controls()
    {
        var database = Shop();
        var list = CatalogListScreens.For(CatalogPlan.ForProduct(database.Tables[1], Project(), database))!;
        string react = string.Join(" ", CatalogScreens.ReactApiLines("${apiUrl}", false, list).Concat(CatalogScreens.ReactHandlers("productApi", null, false, list)).Concat(CatalogScreens.ReactBox(false, list)));
        Assert.Contains("catalogCategories", react);
        Assert.Contains("chooseCategory", react);
        Assert.Contains("shareAddress", react);
        string angular = string.Join(" ", CatalogScreens.AngularServiceLines("apiUrl", false, list).Concat(CatalogScreens.AngularBox(false, list)).Concat(CatalogScreens.AngularHandlers(true, false, list)));
        Assert.Contains("chooseCategory(", angular);
        Assert.Contains("shareAddress()", angular);
        string blazor = string.Join(" ", CatalogScreens.CsClientLines("api/products", false, list).Concat(CatalogScreens.BlazorBox(false, list)).Concat(CatalogScreens.BlazorHandlers("Client", "int", false, false, list)));
        Assert.Contains("ChooseCategoryAsync", blazor);
        Assert.Contains("ShareAsync", blazor);
    }

    [TestMethod]
    public void The_desktop_lists_get_the_suggest_box_the_sort_the_chips_and_the_compare()
    {
        var database = Shop();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[1], project, database)!;
        var options = CatalogDesktopScreens.DesktopOptions(shape);
        Assert.IsTrue(options is { Compare: true, Suggest: true, List.Categories: true });
        string box = CatalogScreens.DesktopBox(options);
        StringAssert.Contains(box, "OnSuggestTextChanged");
        StringAssert.Contains(box, "OnSortClick");
        StringAssert.Contains(box, "OnCategoriesClick");
        StringAssert.Contains(box, "OnCompareClick");
        string handlers = CatalogScreens.DesktopHandlers(options);
        StringAssert.Contains(handlers, "ShowAllAsync");
        StringAssert.Contains(handlers, "ChooseCategoryAsync");
        StringAssert.Contains(handlers, "ViewModel.CompareAsync");
        string winui3 = CatalogScreens.WinUI3Members(shape, "_context", "ShopContext", "Product", options);
        StringAssert.Contains(winui3, "CompareCoreAsync(_context");
        StringAssert.Contains(winui3, "SuggestCoreAsync(_context");
        StringAssert.Contains(winui3, "CategoriesCoreAsync(_context");
        StringAssert.Contains(winui3, "CatalogSort, within)");
        string uno = CatalogScreens.UnoMembers("Product", "int", options);
        StringAssert.Contains(uno, "Client.CatalogCompareAsync(keys)");
        StringAssert.Contains(uno, "Client.SuggestAsync(typed)");
        StringAssert.Contains(uno, "Client.CatalogCategoriesAsync(parent)");
        StringAssert.Contains(box, "OnShareClick");
        StringAssert.Contains(handlers, "Clipboard.SetContent");
        StringAssert.Contains(handlers, "ViewModel.ShareText()");
        string state = uno;
        StringAssert.Contains(state, "public string ShareText()");
        StringAssert.Contains(state, "\"Page size: \" + PageSize");
        var none = new CatalogDesktopOptions(false, null, false);
        Assert.DoesNotContain("OnShareClick", CatalogScreens.DesktopBox(none));
        Assert.AreEqual(CatalogScreens.DesktopBox(), CatalogScreens.DesktopBox(none));
        Assert.AreEqual(CatalogScreens.UnoMembers("Product", "int"), CatalogScreens.UnoMembers("Product", "int", none));
    }
}
