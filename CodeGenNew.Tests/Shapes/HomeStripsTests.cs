using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Shapes;

/// <summary> HomeStrips: named strips of the home page, each from a yes or no column of the product or from the popular lines, in the three APIs and the three web front ends. </summary>
[TestClass]
public class HomeStripsTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static DatabaseModel Shop()
    {
        var product = Sample.Table("Product", [Key("ProductId"), Sample.Column("CatalogNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 80, ordinal: 3),
            Sample.Column("IsFeatured", SqlDbType.Bit, ordinal: 4), Sample.Column("IsBestSeller", SqlDbType.Bit, ordinal: 5)], []);
        var attributes = Sample.Table("ProductAttribute", [Key("ProductAttributeId"), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3), Sample.Column("Value", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4)],
            [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        var lines = Sample.Table("ProductOrderLine", [Key("ProductOrderLineId"), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Sample.Column("Quantity", SqlDbType.Int, ordinal: 3)], [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [product, attributes, lines] };
    }

    private static ProjectSettings Project(string strips = "Best Sellers:IsBestSeller,Most Popular:PopularFrom") => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ProductAttribute", ["StorefrontHome"] = "true", ["FeaturedColumn"] = "IsFeatured", ["PopularFrom"] = "ProductOrderLine", ["HomeStrips"] = strips,
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    private static CatalogShape Shape(ProjectSettings project, DatabaseModel? database = null)
    {
        database ??= Shop();
        return CatalogPlan.ForProduct(database.Tables[0], project, database)!;
    }

    [TestMethod]
    public void The_plan_reads_each_strip_from_a_column_or_the_popular_lines_and_skips_what_it_cannot_read()
    {
        var named = Shape(Project()).Home!.Named!;
        Assert.AreEqual(2, named.Count);
        Assert.AreEqual("Best Sellers", named[0].Heading);
        Assert.AreEqual("IsBestSeller", named[0].Flag!.Name);
        Assert.IsNull(named[1].Flag, "the popular lines");
        Assert.AreEqual(1, Shape(Project("Best Sellers:IsBestSeller,Nothing:Missing")).Home!.Named!.Count);
        Assert.IsFalse(Shape(Project("")).Home!.HasNamed);
    }

    [TestMethod]
    public void A_source_that_is_not_a_column_or_the_popular_lines_is_a_problem()
    {
        var database = Shop();
        StringAssert.Contains(string.Join(" ", CatalogHomePlan.Problems(database, Project("Best Sellers:Missing"))), "HomeStrips");
        StringAssert.Contains(string.Join(" ", CatalogHomePlan.Problems(database, Project("Best Sellers"))), "HomeStrips");
        Assert.IsFalse(string.Join(" ", CatalogHomePlan.Problems(database, Project())).Contains("HomeStrips"));
        var without = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["HomeStrips"] = "A:IsBestSeller" });
        StringAssert.Contains(string.Join(" ", CatalogHomePlan.Problems(database, without)), "HomeStrips");
    }

    [TestMethod]
    public void The_three_apis_answer_the_named_strips_in_order_only_when_wanted()
    {
        var database = Shop();
        var project = Project();
        var shape = Shape(project);
        string csharp = Flat(CatalogHomeWriter.Code(shape, "ShopContext"));
        Assert.Contains("public sealed record HomeStrip(string Name, List<HomeTile> Products);", csharp);
        Assert.Contains("strips.Add(new HomeStrip(\"Best Sellers\", await shown(await HomeTiles(context.Set<Product>().AsNoTracking().Where(x => x.IsBestSeller == true)", csharp);
        Assert.Contains("strips.Add(new HomeStrip(\"Most Popular\", await shown((await FeaturedCoreAsync(context)).Popular)));", csharp);
        Assert.Contains("Results.Ok(new { products, popular, categories, strips })", csharp);
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[0], project), project)!;
        string python = Flat(PythonCatalogHome.Routes(names));
        Assert.Contains("strips = []", python);
        Assert.Contains("\"name\": \"Best Sellers\", \"products\": [tile(row) for row in session.execute(", python);
        Assert.Contains("\"name\": \"Most Popular\", \"products\": list(popular)", python);
        Assert.Contains("\"strips\": strips", python);
        string rust = Flat(RustCatalogHome.Code(shape, RustTable.Of(database.Tables[0], project), project, DialectInfo.For(SqlDialect.Sqlite)));
        Assert.Contains("\"name\": \"Best Sellers\", \"products\": tiles", rust);
        Assert.Contains("\"name\": \"Most Popular\", \"products\": popular.clone()", rust);
        Assert.Contains("\"strips\": strips", rust);
        var plain = Shape(Project(""));
        var plainNames = PythonCatalogWriter.NamesFor(plain, PythonTable.Of(database.Tables[0], Project("")), Project(""))!;
        string off = Flat(CatalogHomeWriter.Code(plain, "ShopContext") + PythonCatalogHome.Routes(plainNames) + RustCatalogHome.Code(plain, RustTable.Of(database.Tables[0], Project("")), Project(""), DialectInfo.For(SqlDialect.Sqlite)));
        Assert.IsFalse(off.Contains("StripsCore") || off.Contains("HomeStrip") || off.Contains("strips = ") || off.Contains("\"strips\""), "without HomeStrips the answer is as before");
    }

    [TestMethod]
    public void The_three_web_front_ends_draw_each_named_strip_in_place_of_the_two_fixed_ones()
    {
        var database = Shop();
        var on = new CatalogHomeView(database.Tables[0], "products", Shape(Project()).Home!, null);
        var off = new CatalogHomeView(database.Tables[0], "products", Shape(Project("")).Home!, null);
        string react = Flat(CatalogHomeReact.Home(on, "productApi", "productApi", "../api"));
        Assert.Contains("answer.strips.map((strip) =>", react);
        Assert.Contains("strips: { name: string; products:", react);
        Assert.IsFalse(react.Contains(CatalogHomeView.FeaturedLabel) || react.Contains(CatalogHomeView.PopularLabel), "the fixed headings give way");
        string angular = Flat(CatalogHomeAngular.Home(on, "../services"));
        Assert.Contains("*ngFor=\"let strip of answer.strips\"", angular);
        Assert.IsFalse(angular.Contains(CatalogHomeView.FeaturedLabel), "the fixed headings give way");
        string blazor = Flat(CatalogHomeBlazor.Home(on, "Shop", false, []));
        Assert.Contains("@foreach (var strip in Named)", blazor);
        Assert.Contains("answer.GetProperty(\"strips\")", blazor);
        Assert.Contains("'Best Sellers'", CatalogHomeReact.HomeTest(on, "productApi", "productApi", "../api"));
        string plain = Flat(CatalogHomeReact.Home(off, "productApi", "productApi", "../api") + CatalogHomeAngular.Home(off, "../services") + CatalogHomeBlazor.Home(off, "Shop", false, []));
        Assert.IsFalse(plain.Contains("answer.strips") || plain.Contains("Named"), "without HomeStrips the pages are as before");
    }
}
