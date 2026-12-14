using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Rust;

namespace CodeGenNew.Tests.Shapes;

/// <summary> QuoteRequestTable naming a quote table: a request becomes a quote with the status requested and no customer, the route checks the body and the bot check answer, and a quote with no customer cannot be accepted. </summary>
[TestClass]
public class QuoteIntakeTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Int(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Int, nullable: nullable, ordinal: ordinal);

    private static ColumnModel Text(string name, int length, int ordinal, bool nullable = true) => Sample.Column(name, SqlDbType.VarChar, nullable: nullable, characters: length, ordinal: ordinal);

    private static DatabaseModel Shop(bool optionalCustomer = true, bool email = true, bool extraRequired = false, bool withDefaults = false)
    {
        var customer = Sample.Table("Customer", [Key("CustomerId"), Text("CustomerName", 60, 2, false)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Text("ItemNumber", 40, 2, false), Text("Description", 80, 3, false)], []);
        var attributes = Sample.Table("ItemAttribute", [Key("ItemAttributeId"), Int("ItemId", 2), Text("Name", 40, 3, false), Text("Value", 80, 4)], [Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var order = Sample.Table("SalesOrder", [Key("SalesOrderId"), Int("CustomerId", 2)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var orderLine = Sample.Table("SalesOrderLine", [Key("SalesOrderLineId"), Int("SalesOrderId", 2), Int("ItemId", 3), Int("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var columns = new List<ColumnModel> { Key("SalesQuoteId"), Int("CustomerId", 2, optionalCustomer), Int("RevisionNo", 3), Text("Status", 12, 4, false), Text("ContactName", 80, 6), Text("Company", 80, 7), Text("Notes", 500, 8) };
        if (email)
            columns.Add(Text("ContactEmail", 120, 5));
        if (extraRequired)
            columns.Add(Text("Region", 20, 9, false));
        if (withDefaults)
        {
            columns.Add(Sample.Column("CurrencyCode", SqlDbType.Char, nullable: false, characters: 3, ordinal: 10, defaultSql: "('USD')"));
            columns.Add(Sample.Column("QuotedOn", SqlDbType.Date, nullable: false, ordinal: 11, defaultSql: "(getdate())"));
        }
        var quote = Sample.Table("SalesQuote", columns, [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("SalesQuoteLine", [Key("SalesQuoteLineId"), Int("SalesQuoteId", 2), Int("ItemId", 3), Int("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("SalesQuoteId", "SalesQuote", "SalesQuoteId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [customer, item, order, orderLine, quote, line, attributes] };
    }

    private static ProjectSettings Project(string bot = "", bool page = true, bool named = true, bool catalog = true) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["ProductPage"] = page ? "true" : "false", ["FacetTables"] = catalog ? "ItemAttribute" : "", ["FacetListControls"] = "true", ["QuoteTables"] = "SalesQuote:SalesQuoteLine:SalesOrder:SalesOrderLine", ["QuoteRequestTable"] = named ? "SalesQuote" : "",
        ["QuoteRequestBotCheck"] = bot, ["QuoteRequestBotSiteKey"] = bot.Length > 0 ? "site-key" : "",
    });

    private static QuoteIntakeShape Intake(string bot = "")
    {
        var database = Shop();
        return QuoteIntakePlan.For(database, Project(bot))!;
    }

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void A_required_column_with_a_database_default_gets_that_default_in_the_saved_request()
    {
        var database = Shop(withDefaults: true);
        string text = Flat(QuoteIntakeWriter.Save(QuoteIntakePlan.For(database, Project())!, "http", "body"));
        Assert.Contains("CurrencyCode = \"USD\"", text, "a context insert sends every property, so the default is set here");
        Assert.Contains("QuotedOn = DateTime.Today", text);
        Assert.DoesNotContain("CurrencyCode", Flat(QuoteIntakeWriter.Save(Intake(), "http", "body")), "a table with no such column is as before");
    }

    [TestMethod]
    public void A_seller_quote_may_have_no_customer_and_a_request_has_none()
    {
        var database = Shop();
        var quote = Core.Quoting.QuotePlan.ForQuote(database.Tables[4], Project(), database)!;
        Assert.IsTrue(quote.PartyOptional);
        var required = Shop(optionalCustomer: false);
        Assert.IsFalse(Core.Quoting.QuotePlan.ForQuote(required.Tables[4], Project(), required)!.PartyOptional);
        Assert.Contains("= \"requested\"", Flat(Core.Quoting.QuoteIntakeWriter.Save(Intake(), "http", "body")), "a request is saved with the status requested");
    }

    [TestMethod]
    public void The_plan_finds_the_columns_of_the_request_and_says_what_is_missing()
    {
        var intake = Intake();
        Assert.AreEqual("ContactEmail", intake.Email.Name);
        Assert.AreEqual("ContactName", intake.Name!.Name);
        Assert.AreEqual("Notes", intake.Note!.Name);
        Assert.IsNull(intake.Phone);
        Assert.IsEmpty(QuoteIntakePlan.Problems(Shop(), Project()));
        Assert.Contains("must allow NULL", QuoteIntakePlan.Problems(Shop(optionalCustomer: false), Project())[0]);
        Assert.Contains("needs a text column for the email", QuoteIntakePlan.Problems(Shop(email: false), Project())[0]);
        Assert.Contains("Region", QuoteIntakePlan.Problems(Shop(extraRequired: true), Project())[0]);
        Assert.Contains("not one of turnstile, recaptcha, hcaptcha", QuoteIntakePlan.Problems(Shop(), Project("captcha"))[0]);
        Assert.IsEmpty(QuoteIntakePlan.Problems(Shop(), Project(named: false)));
    }

    [TestMethod]
    public void The_form_posts_to_the_quote_route_and_knows_its_bot_check()
    {
        var plain = QuoteRequestPlan.For(Project())!;
        Assert.IsTrue(plain.Intake);
        Assert.AreEqual("/api/quote-request", plain.Path);
        Assert.IsNull(plain.Bot);
        var guarded = QuoteRequestPlan.For(Project("recaptcha"))!;
        Assert.AreEqual("g-recaptcha-response", guarded.Bot!.Field);
        Assert.AreEqual("site-key", guarded.SiteKey);
        Assert.Contains("QuoteRequestBotSiteKey", QuoteRequestPlan.Problems(ProjectSettings.FromValues(new Dictionary<string, string> { ["ProductPage"] = "true", ["QuoteTables"] = "SalesQuote:SalesQuoteLine:SalesOrder:SalesOrderLine", ["QuoteRequestTable"] = "SalesQuote", ["QuoteRequestBotCheck"] = "turnstile" }), null)[0]);
    }

    [TestMethod]
    public void The_quote_table_is_a_shape_and_the_detector_suggests_the_setting()
    {
        var database = Shop();
        var shape = TableShapes.For(database.Tables[4], Project(), database).QuoteIntake;
        Assert.IsNotNull(shape);
        Assert.AreEqual("ContactEmail", shape!.Email.Name);
        Assert.IsNull(TableShapes.For(database.Tables[5], Project(), database).QuoteIntake, "the line table is not the quote table");
        Assert.IsNull(TableShapes.For(database.Tables[4], Project(named: false), database).QuoteIntake);

        var found = DatabaseShapeDetector.Of(database, Project(named: false)).Where(d => d.Suggestion.Setting == "QuoteRequestTable").ToList();
        Assert.AreEqual(1, found.Count);
        Assert.AreEqual("SalesQuote", found[0].Suggestion.Item);
        Assert.IsTrue(found[0].Suggestion.Fits);
        var strict = Shop(optionalCustomer: false);
        var notFitting = DatabaseShapeDetector.Of(strict, Project(named: false)).Single(d => d.Suggestion.Setting == "QuoteRequestTable");
        Assert.IsFalse(notFitting.Suggestion.Fits);
        Assert.Contains("must allow NULL", notFitting.Suggestion.Note);
        Assert.IsFalse(DatabaseShapeDetector.Of(database, Project()).Any(d => d.Suggestion.Setting == "QuoteRequestTable"), "a named setting is not suggested again");
    }

    [TestMethod]
    public void The_templates_are_in_the_plan_only_for_a_quote_table()
    {
        var on = Project("turnstile").ImpliedPlanTemplates.ToList();
        foreach (string name in new[] { "API_QuoteIntake", "PY_QuoteIntake", "RS_QuoteIntake", "WinUI3_QuoteRequest", "UNO_QuoteRequest", "TSX_QuoteRequest" })
            Assert.Contains(name, on);
        var inbound = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProductPage"] = "true", ["InboundTables"] = "Hit", ["InboundClientTables"] = "Hit", ["QuoteRequestTable"] = "Hit" }).ImpliedPlanTemplates.ToList();
        Assert.DoesNotContain("API_QuoteIntake", inbound);
        Assert.Contains("TSX_QuoteRequest", inbound);
    }

    [TestMethod]
    public void The_csharp_route_checks_the_body_and_writes_a_requested_quote_with_a_line()
    {
        string text = Flat(QuoteIntakeWriter.File(Intake("turnstile"), Project("turnstile"), "ShopContext", []));
        Assert.Contains("app.MapPost(\"/api/quote-request\", SendAsync)", text);
        Assert.Contains("if (!string.IsNullOrEmpty(body.Website))", text);
        Assert.Contains("Status = \"requested\"", text);
        Assert.Contains("ContactEmail = email", text);
        Assert.Contains("context.Set<SalesQuoteLine>().Add", text);
        Assert.IsTrue(Intake().ProductLine);
        var other = QuoteIntakePlan.For(Shop(), Project(catalog: false))!;
        Assert.IsFalse(other.ProductLine);
        string without = Flat(QuoteIntakeWriter.File(other, Project(catalog: false), "ShopContext", []));
        Assert.DoesNotContain("SalesQuoteLine", without);
        Assert.Contains("int? product = null;", without);
        Assert.Contains(QuoteRequestWords.EmailPattern, text);
        Assert.Contains("CheckBotAsync(configuration, http, body.BotToken)", text);
        Assert.Contains("https://challenges.cloudflare.com/turnstile/v0/siteverify", text);
        Assert.Contains("QUOTE_BOT_URL", text);
        Assert.Contains("configuration[\"QUOTE_BOT_SECRET\"]", text);
        string plain = Flat(QuoteIntakeWriter.File(Intake(), Project(), "ShopContext", []));
        Assert.DoesNotContain("CheckBotAsync", plain);
    }

    [TestMethod]
    public void The_python_and_rust_routes_do_the_same_and_ask_the_service_only_with_a_check()
    {
        var shop = Shop();
        string python = Flat(PythonQuoteIntake.File(Intake("hcaptcha"), Project("hcaptcha")));
        Assert.Contains("@router.post(\"/api/quote-request\", status_code=202", python);
        Assert.Contains("check_bot(request, body.botToken)", python);
        Assert.Contains("https://api.hcaptcha.com/siteverify", python);
        Assert.Contains("if body.website:", python);
        Assert.DoesNotContain("check_bot", Flat(PythonQuoteIntake.File(Intake(), Project())));
        string rust = Flat(RustQuoteIntake.File(Intake("turnstile"), shop, Project("turnstile")));
        Assert.Contains("post(send_quote_request)", rust);
        Assert.Contains("check_bot(body.bot_token.as_deref()).await?;", rust);
        Assert.Contains("RETURNING CAST(", rust);
        Assert.DoesNotContain("reqwest", Flat(RustQuoteIntake.File(Intake(), shop, Project())));
    }

    [TestMethod]
    public void A_quote_with_no_customer_is_refused_when_it_is_accepted_in_every_stack()
    {
        var database = Shop();
        var project = Project();
        var quote = Core.Quoting.QuotePlan.ForQuote(database.Tables[4], project, database)!;
        Assert.Contains("head.Party is null", Flat(QuoteWriter.Context([quote], "ShopContext")));
        var required = Shop(optionalCustomer: false);
        var strict = Core.Quoting.QuotePlan.ForQuote(required.Tables[4], project, required)!;
        Assert.DoesNotContain("head.Party is null", Flat(QuoteWriter.Context([strict], "ShopContext")));
    }

    [TestMethod]
    public void The_forms_carry_the_bot_check_only_when_asked()
    {
        var bot = BotWidgets.Of("turnstile")!;
        string react = Flat(QuoteRequestScreens.ReactComponent("api", bot, "site-key"));
        Assert.Contains("showBotCheck(boxRef.current)", react);
        Assert.Contains("cf-turnstile-response", react);
        Assert.Contains("site-key", react);
        Assert.Contains(", botToken: token", react);
        string angular = Flat(QuoteRequestScreens.AngularComponent("/api/quote-request", bot, "site-key"));
        Assert.Contains("ElementRef", angular);
        Assert.Contains("class=\"cf-turnstile\"", angular);
        Assert.Contains(", botToken: token", angular);
        string blazor = Flat(QuoteRequestScreens.BlazorComponent("/api/quote-request", bot, "site-key"));
        Assert.Contains("@inject IJSRuntime JS", blazor);
        Assert.Contains("[\"botToken\"] = token", blazor);
        foreach (string plain in new[] { QuoteRequestScreens.ReactComponent("api"), QuoteRequestScreens.AngularComponent("/api/quote-request"), QuoteRequestScreens.BlazorComponent("/api/quote-request") })
        {
            Assert.DoesNotContain("botToken", plain);
            Assert.DoesNotContain("showBotCheck", plain);
        }
    }

    [TestMethod]
    public void The_link_page_and_the_open_form_are_in_every_front_end()
    {
        Assert.Contains("startOpen", QuoteRequestScreens.ReactComponent("api"));
        Assert.Contains("<RequestQuote product={product} productKey={params.get('key') ?? ''} startOpen />", Flat(QuoteRequestScreens.ReactPage()));
        Assert.Contains("[startOpen]=\"true\"", QuoteRequestScreens.AngularPage());
        Assert.Contains("StartOpen=\"true\"", QuoteRequestScreens.BlazorPageText("Shop"));
        Assert.Contains("[SupplyParameterFromQuery(Name = \"product\")]", QuoteRequestScreens.BlazorPageText("Shop"));
    }

    [TestMethod]
    public void The_desktop_apps_get_the_button_where_they_can_send_it()
    {
        var database = Shop();
        Assert.IsNotNull(QuoteRequestDesktop.For(database, Project(), "WinUI3"));
        Assert.IsNotNull(QuoteRequestDesktop.For(database, Project(), "Uno"));
        Assert.IsNotNull(QuoteRequestDesktop.For(database, Project("turnstile"), "WinUI3"));
        Assert.IsNull(QuoteRequestDesktop.For(database, Project("turnstile"), "Uno"));
        Assert.IsNull(QuoteRequestDesktop.For(database, Project(named: false), "Uno"));
        var plan = QuoteRequestDesktop.For(database, Project(), "WinUI3")!;
        string service = Flat(QuoteRequestDesktop.Service(plan, "Shop.Views", "ShopContext", ""));
        Assert.Contains("Status = \"requested\"", service);
        Assert.Contains("return \"" + QuoteRequestWords.NeedContact + "\";", service);
        Assert.DoesNotContain("CheckBotAsync", service);
        Assert.Contains("PostAsJsonAsync(\"/api/quote-request\"", QuoteRequestDesktop.Client(QuoteRequestDesktop.For(database, Project(), "Uno")!, "Shop.Services", ""));
        Assert.Contains("QuoteRequestDialog.ShowAsync(XamlRoot, new QuoteRequestService(_context)", QuoteRequestDesktop.Controls("new QuoteRequestService(_context)"));
    }
}
