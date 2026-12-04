using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Suggest;

namespace CodeGenNew.Tests.Shapes;

/// <summary> SuggestTables: the product table's suggest route answers products, categories and manufacturers; named nothing, no route. </summary>
[TestClass]
public class SuggestTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static DatabaseModel Shop()
    {
        var category = Sample.Table("Category", [Key("CategoryId"), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("ParentId", SqlDbType.Int, nullable: true, ordinal: 3)],
            [Sample.ForeignKey("ParentId", "Category", "CategoryId")]);
        var product = Sample.Table("Product", [Key("ProductId"), Sample.Column("Name", SqlDbType.VarChar, characters: 80, ordinal: 2), Sample.Column("CatalogNumber", SqlDbType.VarChar, characters: 40, ordinal: 3),
            Sample.Column("Manufacturer", SqlDbType.VarChar, characters: 40, nullable: true, ordinal: 4), Sample.Column("PictureUrl", SqlDbType.VarChar, characters: 200, nullable: true, ordinal: 5), Sample.Column("CategoryId", SqlDbType.Int, ordinal: 6)],
            [Sample.ForeignKey("CategoryId", "Category", "CategoryId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [category, product] };
    }

    private static ProjectSettings Project(string suggest = "Product") => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["TreeTables"] = "Category:ParentId", ["SuggestTables"] = suggest,
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_plan_finds_the_text_the_category_the_manufacturer_and_the_picture()
    {
        var shape = SuggestPlan.For(Shop().Tables[1], Project(), Shop());
        Assert.IsNotNull(shape);
        Assert.AreEqual("Name", shape.Title.Name);
        Assert.AreEqual("CatalogNumber", shape.Code?.Name);
        Assert.AreEqual("PictureUrl", shape.Picture?.Name);
        Assert.AreEqual("Manufacturer", shape.Maker?.Name);
        Assert.AreEqual("Category", shape.Category?.TableName);
        Assert.AreEqual("Name", shape.CategoryName?.Name);
    }

    [TestMethod]
    public void A_setting_that_cannot_be_served_is_a_problem()
    {
        StringAssert.Contains(string.Join(" ", SuggestPlan.Problems(Shop(), Project("Nothing"))), "not a table");
        StringAssert.Contains(string.Join(" ", SuggestPlan.Problems(Shop(), Project("Product:Nothing"))), "not a table");
        StringAssert.Contains(string.Join(" ", SuggestPlan.Problems(Shop(), Project("Product::ProductId"))), "not a text column");
        Assert.AreEqual(0, SuggestPlan.Problems(Shop(), Project()).Count);
        Assert.AreEqual(0, SuggestPlan.Problems(Shop(), Project("")).Count);
    }

    [TestMethod]
    public void The_three_apis_have_a_suggest_route_that_matches_lowered_text()
    {
        var database = Shop();
        var project = Project();
        var shape = SuggestPlan.For(database.Tables[1], project, database)!;
        string api = Flat(SuggestWriter.Code(shape, "ShopContext"));
        StringAssert.Contains(SuggestWriter.MapLines(), "/suggest\"");
        StringAssert.Contains(api, "ToLower().Contains(text)");
        StringAssert.Contains(api, $"Math.Clamp(limit ?? {SuggestWords.DefaultLimit}, 1, {SuggestWords.MaxLimit})");
        StringAssert.Contains(api, "SuggestCategory");
                string python = Flat(PythonSuggestWriter.Routes(PythonSuggestWriter.NamesFor(shape, PythonTable.Of(database.Tables[1], project), project)!, "/api/products", "", ""));
        StringAssert.Contains(python, "/suggest\"");
        StringAssert.Contains(python, ".contains(text, autoescape=True)");
        StringAssert.Contains(python, "\"manufacturers\"");
        string rust = Flat(RustSuggestWriter.Code(shape, RustTable.Of(database.Tables[1], project), project, DialectInfo.For(SqlDialect.Sqlite)));
        StringAssert.Contains(rust, "async fn suggest(");
        StringAssert.Contains(rust, "LOWER(");
        StringAssert.Contains(rust, "SELECT DISTINCT");
        Assert.IsFalse((api + python + rust).Contains('§'), "every token is filled");
    }

    [TestMethod]
    public void A_project_without_the_setting_has_no_route()
    {
        var database = Shop();
        Assert.IsNull(SuggestPlan.For(database.Tables[1], Project(""), database));
        Assert.IsFalse(SuggestPlan.IsProduct("Product", Project("")));
    }

    [TestMethod]
    public void The_react_box_offers_the_matches_and_opens_a_product()
    {
        string text = string.Join("\n", SuggestScreens.ReactApiLines().Concat(SuggestScreens.ReactHandlers("productApi", "gone")).Concat(SuggestScreens.ReactBox()).Concat(SuggestScreens.ReactBoxTests("productApi", "ProductPage", false, "productId")));
        StringAssert.Contains(text, "/suggest?");
        StringAssert.Contains(text, $"{SuggestScreens.DebounceMilliseconds}");
        StringAssert.Contains(text, SuggestScreens.InputLabel);
        StringAssert.Contains(text, "chooseSuggested");
        Assert.IsFalse(text.Contains('§'));
    }

    [TestMethod]
    public void The_angular_and_blazor_boxes_offer_the_matches()
    {
        string angular = string.Join("\n", SuggestScreens.AngularServiceLines("apiUrl").Concat(SuggestScreens.AngularBox()).Concat(SuggestScreens.AngularHandlers())) + SuggestScreens.AngularBoxTest();
        StringAssert.Contains(angular, "suggest(term: string)");
        StringAssert.Contains(angular, "typeSuggest($event)");
        StringAssert.Contains(angular, "this.edit(row)");
        string blazor = string.Join("\n", SuggestScreens.CsClientLines("api/products").Concat(SuggestScreens.BlazorBox()).Concat(SuggestScreens.BlazorHandlers("Client", "int", false, "gone"))) + SuggestScreens.BlazorBoxTest();
        StringAssert.Contains(blazor, "SuggestAsync(string term)");
        StringAssert.Contains(blazor, "Task.Delay(");
        StringAssert.Contains(blazor, "Edit(await Client.GetAsync(");
        StringAssert.Contains(string.Join("\n", SuggestScreens.BlazorHandlers("Client", "int", true, "gone")), "await Edit(");
        Assert.IsFalse((angular + blazor).Contains('§'));
    }
}
