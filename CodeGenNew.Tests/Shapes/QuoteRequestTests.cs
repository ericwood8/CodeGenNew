using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Rate;

namespace CodeGenNew.Tests.Shapes;

/// <summary> QuoteRequestTable: the Request a Quote form of the product page posts to the collect route of an inbound table, the same in React, Angular and Blazor. </summary>
[TestClass]
public class QuoteRequestTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static DatabaseModel Shop()
    {
        var item = Sample.Table("Item", [Key("ItemId"), Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 40, ordinal: 2), Sample.Column("Description", SqlDbType.VarChar, characters: 80, ordinal: 3)], []);
        var attributes = Sample.Table("ItemAttribute", [Key("ItemAttributeId"), Sample.Column("ItemId", SqlDbType.Int, ordinal: 2), Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3), Sample.Column("Value", SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4)],
            [Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var requests = Sample.Table("QuoteRequest", [Key("QuoteRequestId"), Sample.Column("Body", SqlDbType.VarChar, characters: 4000, ordinal: 2), Sample.Column("ReceivedOn", SqlDbType.DateTime, ordinal: 3), Sample.Column("Processed", SqlDbType.Bit, ordinal: 4)], []);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [item, attributes, requests] };
    }

    private static ProjectSettings Project(bool form = true, bool page = true, bool client = true) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["ProductPage"] = page ? "true" : "false",
        ["InboundTables"] = "QuoteRequest", ["InboundClientTables"] = client ? "QuoteRequest" : "", ["QuoteRequestTable"] = form ? "QuoteRequest" : "", ["BlazorTests"] = "true",
    });

    private static CatalogViewPlan View(ProjectSettings project)
    {
        var database = Shop();
        RatePlan.Remember(database, project);
        return CatalogViewPlan.For(database.Tables[0], project)!;
    }

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_form_posts_to_the_collect_route_of_the_inbound_table()
    {
        Assert.AreEqual("/api/quoterequests/collect", QuoteRequestPlan.For(Project())!.Path);
        Assert.AreEqual("/api/quoterequests/collect", View(Project()).QuotePath);
        Assert.IsNull(QuoteRequestPlan.For(Project(form: false)));
        Assert.IsNull(View(Project(form: false)).QuotePath);
    }

    [TestMethod]
    public void A_table_that_cannot_take_the_post_is_a_problem_and_draws_no_form()
    {
        Assert.IsEmpty(QuoteRequestPlan.Problems(Project(), Shop()));
        Assert.Contains("InboundClientTables", QuoteRequestPlan.Problems(Project(client: false), Shop())[0]);
        Assert.Contains("needs ProductPage", QuoteRequestPlan.Problems(Project(page: false), Shop())[0]);
        Assert.Contains("not a table of the database", QuoteRequestPlan.Problems(ProjectSettings.FromValues(new Dictionary<string, string> { ["QuoteRequestTable"] = "Nope" }), Shop())[0]);
        Assert.IsNull(QuoteRequestPlan.For(Project(client: false)));
    }

    [TestMethod]
    public void The_product_page_of_every_front_end_holds_the_form_only_when_asked()
    {
        var on = View(Project());
        var off = View(Project(form: false));
        Assert.Contains("<RequestQuote key={String(answer.product.id)}", CatalogViewReact.Page(on, "itemApi", "itemApi", "api"));
        Assert.Contains("import { RequestQuote } from './RequestQuote';", CatalogViewReact.Page(on, "itemApi", "itemApi", "api"));
        Assert.Contains("name: 'Request a Quote'", CatalogViewReact.Test(on, "itemApi", "itemApi", "api"));
        Assert.Contains("<app-request-quote [product]=\"productText()\"", CatalogViewAngular.Component(on, "../../services"));
        Assert.Contains("RequestQuoteComponent", CatalogViewAngular.Component(on, "../../services"));
        Assert.Contains("<RequestQuote @key=\"QuoteKey\"", CatalogViewBlazor.Page(on, "Shop", false, []));
        Assert.Contains("Request a Quote", CatalogViewBlazor.Test(on, "Shop"));

        Assert.DoesNotContain("RequestQuote", CatalogViewReact.Page(off, "itemApi", "itemApi", "api"));
        Assert.DoesNotContain("RequestQuote", CatalogViewAngular.Component(off, "../../services"));
        Assert.DoesNotContain("RequestQuote", CatalogViewBlazor.Page(off, "Shop", false, []));
        Assert.DoesNotContain("Request a Quote", CatalogViewBlazor.Test(off, "Shop") + CatalogViewReact.Test(off, "itemApi", "itemApi", "api"));
    }

    private static ProjectSettings WithLinks(string terms, string privacy)
    {
        var values = new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ItemAttribute", ["FacetListControls"] = "true", ["ProductPage"] = "true",
            ["InboundTables"] = "QuoteRequest", ["InboundClientTables"] = "QuoteRequest", ["QuoteRequestTable"] = "QuoteRequest",
            ["QuoteRequestTermsUrl"] = terms, ["QuoteRequestPrivacyUrl"] = privacy,
        };
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void The_terms_and_privacy_links_sit_under_the_form_of_every_front_end_and_only_when_named()
    {
        var terms = QuoteRequestPlan.For(WithLinks("/terms", "https://example.test/privacy"))!.Terms!;
        string path = "/api/quoterequests/collect";
        foreach (string text in new[] { QuoteRequestScreens.ReactComponent("api", null, "", terms), QuoteRequestScreens.AngularComponent(path, null, "", terms), QuoteRequestScreens.BlazorComponent(path, null, "", terms) })
        {
            Assert.Contains("<a href=\"/terms\" target=\"_blank\" rel=\"noopener noreferrer\">Terms and Conditions</a>", text);
            Assert.Contains("<a href=\"https://example.test/privacy\" target=\"_blank\" rel=\"noopener noreferrer\">Privacy Policy</a>", text);
            Assert.Contains("By sending this request you accept the", text);
        }

        Assert.IsNull(QuoteRequestPlan.For(WithLinks("", ""))!.Terms);
        foreach (string text in new[] { QuoteRequestScreens.ReactComponent("api"), QuoteRequestScreens.AngularComponent(path), QuoteRequestScreens.BlazorComponent(path) })
            Assert.DoesNotContain("Terms and Conditions", text);

        string onlyPrivacy = new QuoteTerms("", "/privacy").Markup();
        Assert.Contains("Privacy Policy", onlyPrivacy);
        Assert.DoesNotContain("Terms and Conditions", onlyPrivacy);
    }

    [TestMethod]
    public void An_address_that_could_break_the_page_is_a_problem()
    {
        Assert.IsEmpty(QuoteRequestPlan.Problems(WithLinks("/terms", "https://example.test/privacy?a=1"), Shop()));
        foreach (string bad in new[] { "terms", "javascript:alert(1)", "/a b", "/a\"b", "/a@b", "/a{b}" })
            Assert.Contains("QuoteRequestTermsUrl", QuoteRequestPlan.Problems(WithLinks(bad, ""), Shop())[0], bad);
        Assert.Contains("QuoteRequestPrivacyUrl", QuoteRequestPlan.Problems(WithLinks("", "ftp://x"), Shop())[0]);
    }

    [TestMethod]
    public void The_three_forms_ask_the_same_questions_and_keep_the_same_rules()
    {
        string path = "/api/quoterequests/collect";
        string react = Flat(QuoteRequestScreens.ReactComponent("api") + QuoteRequestScreens.ReactApi(path));
        string angular = Flat(QuoteRequestScreens.AngularComponent(path));
        string blazor = Flat(QuoteRequestScreens.BlazorComponent(path));
        foreach (string text in new[] { react, angular, blazor })
        {
            Assert.Contains(QuoteRequestWords.NeedContact, text);
            Assert.Contains(QuoteRequestWords.BadQuantity, text);
            Assert.Contains(QuoteRequestWords.Send, text);
            Assert.Contains(QuoteRequestWords.EmailPattern, text);
            Assert.Contains(QuoteRequestWords.QuantityPattern, text);
            Assert.Contains("hidden aria-hidden=\"true\"", text);
            foreach (string field in QuoteRequestWords.Fields)
                Assert.Contains(field, text);
        }
        Assert.Contains("method: 'POST'", react);
        Assert.Contains(path, angular);
        Assert.Contains("PostAsJsonAsync(\"" + path + "\"", blazor);
    }

    [TestMethod]
    public void An_inbound_table_with_few_columns_still_has_the_search_its_list_and_tests_read()
    {
        var table = Shop().Tables[2];
        Assert.IsTrue(table.HasSearchApi(Project()));
        Assert.IsTrue(table.HasSearchApi(Project(form: false)));
    }

    [TestMethod]
    public void The_templates_are_in_the_plan_only_with_the_setting_and_the_product_page()
    {
        string[] names = ["TSX_QuoteRequest", "TS_QuoteRequest", "BLZ_QuoteRequest", "BLZ_QuoteRequestTest"];
        var on = Project().ImpliedPlanTemplates.ToList();
        foreach (string name in names)
            Assert.Contains(name, on);
        var off = Project(form: false).ImpliedPlanTemplates.ToList();
        var noPage = Project(page: false).ImpliedPlanTemplates.ToList();
        foreach (string name in names)
        {
            Assert.DoesNotContain(name, off);
            Assert.DoesNotContain(name, noPage);
        }
    }
}
