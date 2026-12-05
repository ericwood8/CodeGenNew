using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Tax;

/// <summary> AvailabilityBadges: the sentence on every row of the catalog's narrow route, from the stock or a lead time column, in the three APIs. </summary>
[TestClass]
public class CatalogAvailabilityTests
{
    private static DatabaseModel Shop(bool lead = true)
    {
        var columns = new List<ColumnModel>
        {
            Sample.Column("ProductId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("CatalogNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 80, ordinal: 3),
        };
        if (lead)
            columns.Add(Sample.Column("LeadTimeDays", SqlDbType.Int, nullable: true, ordinal: 4));
        var product = Sample.Table("Product", columns, []);
        var attributes = Sample.Table("ProductAttribute",
        [
            Sample.Column("ProductAttributeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3),
            Sample.Column("Value", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4),
        ], [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [product, attributes] };
    }

    private static ProjectSettings Project(bool on = true, bool controls = true) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ProductAttribute", ["FacetListControls"] = controls ? "true" : "false", ["AvailabilityBadges"] = on ? "true" : "false",
    });

    [TestMethod]
    public void The_sentence_is_in_stock_the_lead_time_or_a_call_and_never_a_quantity()
    {
        Assert.AreEqual("In stock", CatalogAvailability.Text(3, 9));
        Assert.AreEqual("5 days lead time", CatalogAvailability.Text(0, 5));
        Assert.AreEqual("1 day lead time", CatalogAvailability.Text(null, 1));
        Assert.AreEqual("Call for Availability", CatalogAvailability.Text(0, null));
        Assert.AreEqual("Call for Availability", CatalogAvailability.Text(null, 0));
        Assert.AreEqual("In stock", CatalogAvailability.Text(0.5m, null));
    }

    [TestMethod]
    public void The_order_minimum_must_be_covered_and_the_quantity_is_told_only_when_wanted()
    {
        Assert.AreEqual("In stock", CatalogAvailability.Text(10, null, 10));
        Assert.AreEqual("Call for Availability", CatalogAvailability.Text(9, null, 10));
        Assert.AreEqual("3 days lead time", CatalogAvailability.Text(9, 3, 10));
        Assert.AreEqual("In stock", CatalogAvailability.Text(2, null, 0));
        Assert.AreEqual("12 in stock", CatalogAvailability.Text(12, 5, null, quantity: true));
        Assert.AreEqual("12.5 in stock", CatalogAvailability.Text(12.5m, null, null, quantity: true));
        Assert.AreEqual("5 days lead time", CatalogAvailability.Text(0, 5, null, quantity: true));
        string csharp = CatalogAvailability.CSharp(true), python = CatalogAvailability.Python(true), rust = CatalogAvailability.Rust(true);
        Assert.Contains("\" in stock\"", csharp);
        Assert.Contains("\" in stock\"", python);
        Assert.Contains("minimum.map_or(true, |m| a >= m)", rust);
        Assert.Contains("in stock", rust);
        Assert.IsFalse((CatalogAvailability.CSharp() + CatalogAvailability.Python() + CatalogAvailability.Rust()).Contains(" in stock\""), "no quantity unless wanted");
    }

    [TestMethod]
    public void A_lead_time_column_alone_is_enough_and_with_neither_source_the_setting_is_a_problem()
    {
        var database = Shop();
        var shape = CatalogPlan.ForProduct(database.Tables[0], Project(), database)!;
        Assert.IsTrue(shape.Availability);
        Assert.AreEqual("LeadTimeDays", shape.Lead!.Name);
        Assert.IsNull(shape.Stock);
        var none = Shop(lead: false);
        Assert.IsNull(CatalogPlan.ForProduct(none.Tables[0], Project(), none));
        StringAssert.Contains(string.Join(" ", CatalogPlan.Problems(none, Project())), "AvailabilityBadges");
        StringAssert.Contains(string.Join(" ", CatalogPlan.Problems(database, Project(controls: false))), "FacetListControls");
        Assert.IsFalse(CatalogPlan.ForProduct(database.Tables[0], Project(on: false), database)!.Availability);
    }

    [TestMethod]
    public void The_three_apis_add_the_sentence_to_every_row_only_when_wanted()
    {
        var database = Shop();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[0], project, database)!;
        string csharp = CatalogWriter.Code(shape, "ShopContext");
        Assert.Contains("string? Availability = null", csharp);
        Assert.Contains("AvailabilityText(r.Available, r.Lead, r.Minimum)", csharp);
        var names = PythonCatalogWriter.NamesFor(shape, PythonTable.Of(database.Tables[0], project), project)!;
        string python = PythonCatalogWriter.Helper(names) + PythonCatalogWriter.Routes(names, "/api/products", "", "");
        Assert.Contains("def availability_text(", python);
        Assert.Contains("\"availability\": availability_text(None, row.lead_time_days, None)", python);
        string rust = RustCatalogWriter.Code(shape, RustTable.Of(database.Tables[0], project), project, DialectInfo.For(SqlDialect.Sqlite));
        Assert.Contains("fn availability_text(", rust);
        Assert.Contains("availability_text(Some(available), lead, minimum)", rust);
        Assert.IsFalse((csharp + python + rust).Contains('§'), "every token is filled");
        var off = CatalogPlan.ForProduct(database.Tables[0], Project(on: false), database)!;
        var offNames = PythonCatalogWriter.NamesFor(off, PythonTable.Of(database.Tables[0], project), project)!;
        string offText = CatalogWriter.Code(off, "ShopContext") + PythonCatalogWriter.Helper(offNames) + PythonCatalogWriter.Routes(offNames, "/api/products", "", "")
            + RustCatalogWriter.Code(off, RustTable.Of(database.Tables[0], project), project, DialectInfo.For(SqlDialect.Sqlite));
        Assert.IsFalse(offText.Contains("vailability"), "off, the rows are as before");
    }

    [TestMethod]
    public void The_lists_draw_the_sentence_after_the_label_only_when_wanted()
    {
        var database = Shop();
        var shape = CatalogPlan.ForProduct(database.Tables[0], Project(), database)!;
        var on = CatalogListScreens.For(shape)!;
        var off = CatalogListScreens.For(CatalogPlan.ForProduct(database.Tables[0], Project(on: false), database))!;
        Assert.IsTrue(on.Availability);
        string react = string.Join("\n", CatalogScreens.ReactBox(false, on).Concat(CatalogScreens.ReactApiLines("${apiUrl}", false, on)).Concat(CatalogScreens.ReactHandlers("productApi", null, false, on)));
        Assert.Contains("{item.availability && <span> ({item.availability})</span>}</li>", react);
        Assert.Contains("availability?: string | null", react);
        string angular = string.Join("\n", CatalogScreens.AngularBox(false, on).Concat(CatalogScreens.AngularServiceLines("apiUrl", false, on)).Concat(CatalogScreens.AngularHandlers(true, false, on)));
        Assert.Contains("<span *ngIf=\"item.availability\"> ({{ item.availability }})</span></li>", angular);
        Assert.Contains("availability?: string | null", angular);
        Assert.Contains("TryGetProperty(\"availability\"", string.Join("\n", CatalogScreens.BlazorHandlers("Client", "int", false, false, on)));
        var options = CatalogDesktopScreens.DesktopOptions(shape);
        Assert.IsTrue(options.List!.Availability);
        Assert.Contains("TryGetProperty(\"availability\"", CatalogScreens.UnoMembers("Product", "int", options));
        Assert.Contains("i.Availability", CatalogScreens.WinUI3Members(shape, "_context", "ShopContext", "Product", options));
        string offText = string.Join("\n", CatalogScreens.ReactBox(false, off).Concat(CatalogScreens.AngularBox(false, off)).Concat(CatalogScreens.BlazorHandlers("Client", "int", false, false, off)));
        Assert.IsFalse(offText.Contains("vailability"), "off, the lists are as before");
    }
}
