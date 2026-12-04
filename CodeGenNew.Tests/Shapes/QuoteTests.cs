using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Rust;

namespace CodeGenNew.Tests.Shapes;

/// <summary> QuoteTables (the seller side: a quote to a customer) and RfqTables (the buyer side: a request for quotation, the quotations of its suppliers and the purchase order the chosen one becomes). </summary>
[TestClass]
public class QuoteTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Int, nullable: nullable, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal, int length = 40, bool nullable = false) => Sample.Column(name, SqlDbType.VarChar, nullable: nullable, characters: length, ordinal: ordinal);

    private static ColumnModel Money(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Decimal, nullable: nullable, ordinal: ordinal);

    private static ColumnModel Day(string name, int ordinal) => Sample.Column(name, SqlDbType.Date, nullable: true, ordinal: ordinal);

    private static DatabaseModel Shop(bool revision = true)
    {
        var customer = Sample.Table("Customer", [Key("CustomerId"), Words("CustomerName", 2)], []);
        var party = Sample.Table("Party", [Key("PartyId"), Words("LegalName", 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("ItemDescription", 3)], []);
        var salesOrder = Sample.Table("SalesOrder", [Key("SalesOrderId"), Number("CustomerId", 2), Words("Status", 3, 12), Words("CurrencyCode", 4, 3), Money("Total", 5)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var salesLine = Sample.Table("SalesOrderLine", [Key("SalesOrderLineId"), Number("SalesOrderId", 2), Number("ItemId", 3), Words("ItemNumber", 4), Words("ItemDescription", 5), Money("UnitPrice", 6), Number("Quantity", 7)],
            [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var purchase = Sample.Table("PurchaseOrder", [Key("PurchaseOrderId"), Number("SupplierPartyId", 2), Words("Status", 3, 12), Money("Total", 4)], [Sample.ForeignKey("SupplierPartyId", "Party", "PartyId")]);
        var purchaseLine = Sample.Table("PurchaseOrderLine", [Key("PurchaseOrderLineId"), Number("PurchaseOrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Money("UnitPrice", 5)],
            [Sample.ForeignKey("PurchaseOrderId", "PurchaseOrder", "PurchaseOrderId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var quote = Sample.Table("SalesQuote",
            [Key("SalesQuoteId"), Number("CustomerId", 2), Number("PreviousSalesQuoteId", 3, nullable: true), .. revision ? [Number("RevisionNo", 4)] : Array.Empty<ColumnModel>(), Words("Status", 5, 12), Words("CurrencyCode", 6, 3),
                Day("ValidUntil", 7), Day("AcceptedOn", 8), Number("SalesOrderId", 9, nullable: true)],
            [Sample.ForeignKey("CustomerId", "Customer", "CustomerId"), Sample.ForeignKey("PreviousSalesQuoteId", "SalesQuote", "SalesQuoteId"), Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId")]);
        var quoteLine = Sample.Table("SalesQuoteLine", [Key("SalesQuoteLineId"), Number("SalesQuoteId", 2), Number("ItemId", 3), Number("Quantity", 4), Money("UnitPrice", 5)],
            [Sample.ForeignKey("SalesQuoteId", "SalesQuote", "SalesQuoteId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var request = Sample.Table("RequestForQuotation", [Key("RequestForQuotationId"), Words("Title", 2, 120), Words("Status", 3, 10)], []);
        var requestLine = Sample.Table("RequestForQuotationLine", [Key("RequestForQuotationLineId"), Number("RequestForQuotationId", 2), Number("ItemId", 3), Number("Quantity", 4)],
            [Sample.ForeignKey("RequestForQuotationId", "RequestForQuotation", "RequestForQuotationId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        var quotation = Sample.Table("Quotation",
            [Key("QuotationId"), Number("RequestForQuotationId", 2), Number("SupplierPartyId", 3), Number("RevisionNo", 4), Words("Status", 5, 12), Day("ValidUntil", 6), Day("AcceptedOn", 7), Number("PurchaseOrderId", 8, nullable: true)],
            [Sample.ForeignKey("RequestForQuotationId", "RequestForQuotation", "RequestForQuotationId"), Sample.ForeignKey("SupplierPartyId", "Party", "PartyId"), Sample.ForeignKey("PurchaseOrderId", "PurchaseOrder", "PurchaseOrderId")]);
        var quotationLine = Sample.Table("QuotationLine", [Key("QuotationLineId"), Number("QuotationId", 2), Number("RequestForQuotationLineId", 3), Money("UnitPrice", 4)],
            [Sample.ForeignKey("QuotationId", "Quotation", "QuotationId"), Sample.ForeignKey("RequestForQuotationLineId", "RequestForQuotationLine", "RequestForQuotationLineId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [customer, party, item, salesOrder, salesLine, purchase, purchaseLine, quote, quoteLine, request, requestLine, quotation, quotationLine] };
    }

    private const string Seller = "SalesQuote:SalesQuoteLine:SalesOrder:SalesOrderLine";
    private const string Buyer = "RequestForQuotation:RequestForQuotationLine:Quotation:QuotationLine:PurchaseOrder:PurchaseOrderLine";

    private static ProjectSettings Project(string quote = Seller, string rfq = Buyer) =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["QuoteTables"] = quote, ["RfqTables"] = rfq });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_seller_side_is_a_quote_to_a_customer_that_becomes_a_sales_order()
    {
        var database = Shop();
        var project = Project();
        var shape = QuotePlan.ForQuote(database.Tables.Single(t => t.TableName == "SalesQuote"), project, database)!;
        Assert.IsFalse(shape.Buyer);
        Assert.AreEqual("CustomerId", shape.Party.Name);
        Assert.AreEqual("PreviousSalesQuoteId", shape.Previous!.Name);
        Assert.AreEqual("SalesOrderId", shape.OrderLink!.Name);
        Assert.AreEqual("ItemId", shape.LineItem!.Name);
        Assert.AreEqual("SalesOrder", shape.Order.Table.TableName);
        CollectionAssert.AreEquivalent(new[] { "ItemNumber", "ItemDescription" }, shape.Order.Copies.Select(c => c.Target.Name).ToArray());
        Assert.IsNull(shape.Request);
    }

    [TestMethod]
    public void The_buyer_side_is_a_request_for_quotation_and_the_quotations_that_price_its_lines()
    {
        var database = Shop();
        var project = Project();
        var shape = QuotePlan.ForQuote(database.Tables.Single(t => t.TableName == "Quotation"), project, database)!;
        Assert.IsTrue(shape.Buyer);
        Assert.AreEqual("SupplierPartyId", shape.Party.Name);
        Assert.AreEqual("RequestForQuotationLineId", shape.LineRequest!.Name);
        Assert.AreEqual("RequestForQuotation", shape.Request!.Table.TableName);
        Assert.AreEqual("PurchaseOrder", shape.Order.Table.TableName);
        Assert.AreEqual("Quotation", QuotePlan.ForRequest(database.Tables.Single(t => t.TableName == "RequestForQuotation"), project, database)!.Quote.Table.TableName);
        Assert.AreEqual("Quotation", QuotePlan.ForLine(database.Tables.Single(t => t.TableName == "QuotationLine"), project, database)!.Quote.Table.TableName);
        Assert.HasCount(0, QuotePlan.Problems(database, project));
    }

    [TestMethod]
    public void The_tables_know_which_part_they_play()
    {
        var database = Shop();
        var project = Project();
        TableShapes Of(string name) => TableShapes.For(database.Tables.Single(t => t.TableName == name), project, database);
        RatePlan.Remember(database, project);
        Assert.IsNotNull(Of("SalesQuote").Quote);
        Assert.IsNotNull(Of("Quotation").Quote);
        Assert.IsNotNull(Of("SalesQuoteLine").QuoteLine);
        Assert.IsNotNull(Of("RequestForQuotation").Rfq);
        Assert.IsNull(Of("Item").Quote);
        Assert.IsNull(Of("SalesOrder").Quote);
    }

    [TestMethod]
    public void A_table_the_rules_cannot_use_is_a_problem_that_names_its_setting()
    {
        var database = Shop(revision: false);
        var problems = QuotePlan.Problems(database, Project(rfq: ""));
        Assert.HasCount(1, problems);
        StringAssert.StartsWith(problems[0], "QuoteTables: SalesQuote");
        StringAssert.Contains(problems[0], "RevisionNo");
        var missing = QuotePlan.Problems(Shop(), Project(quote: "SalesQuote:SalesQuoteLine:Nowhere:NowhereLine", rfq: ""));
        Assert.HasCount(1, missing);
        StringAssert.Contains(missing[0], "must all be tables of the database");
    }

    [TestMethod]
    public void The_detector_suggests_each_side()
    {
        var found = DatabaseShapeDetector.Of(Shop(), Project("", "")).Select(d => d.Suggestion).ToList();
        var seller = found.FirstOrDefault(s => s.Setting == "QuoteTables");
        var buyer = found.FirstOrDefault(s => s.Setting == "RfqTables");
        Assert.IsNotNull(seller, string.Join(" | ", found.Select(s => s.Setting)));
        Assert.AreEqual(Seller, seller.Item);
        Assert.IsTrue(seller.Fits, seller.Note);
        Assert.IsNotNull(buyer, string.Join(" | ", found.Select(s => s.Setting)));
        Assert.AreEqual(Buyer, buyer.Item);
        Assert.IsTrue(buyer.Fits, buyer.Note);
        Assert.IsFalse(found.Any(s => s.Setting == "QuoteTables" && s.Item.StartsWith("Quotation")), "a quotation of a request is not a quote of the seller side");
    }

    [TestMethod]
    public void The_aspnet_context_refuses_a_frozen_quote_and_the_routes_act_on_it()
    {
        var database = Shop();
        var project = Project();
        string context = Flat(QuoteWriter.Context(QuotePlan.All(database, project), "ShopContext"));
        StringAssert.Contains(context, "public sealed class QuoteRuleException(string message)");
        StringAssert.Contains(context, "await SalesQuoteQuoting.CheckAsync(context, cancellationToken);");
        StringAssert.Contains(context, "await QuotationQuoting.CheckAsync(context, cancellationToken);");
        StringAssert.Contains(context, "public static async Task<Accepted?> AcceptAsync(ShopContext context, int id");
        StringAssert.Contains(context, "public static async Task<Revised?> ReviseAsync(ShopContext context, int id");
        StringAssert.Contains(context, "public static async Task<object?> CompareAsync(ShopContext context, int id");
        StringAssert.Contains(context, QuoteWords.NotOpen);
        var seller = QuotePlan.ForQuote(database.Tables.Single(t => t.TableName == "SalesQuote"), project, database)!;
        string maps = QuoteWriter.MapLines(seller);
        StringAssert.Contains(maps, "§R/{id}/accept");
        StringAssert.Contains(maps, "§R/{id}/revise");
        StringAssert.Contains(maps, "§R/expire-due");
        var buyer = QuotePlan.ForQuote(database.Tables.Single(t => t.TableName == "Quotation"), project, database)!;
        StringAssert.Contains(QuoteWriter.CompareMapLine(buyer), "§R/{id}/compare");
    }

    [TestMethod]
    public void The_python_and_rust_routes_have_the_same_rules()
    {
        var database = Shop();
        var project = Project();
        RatePlan.Remember(database, project);
        var quote = PythonQuoteWriter.NamesFor(database.Tables.Single(t => t.TableName == "SalesQuote"), project)!;
        string helpers = Flat(PythonQuoteWriter.Helpers(quote));
        StringAssert.Contains(helpers, "@event.listens_for(Session, \"before_flush\")");
        StringAssert.Contains(helpers, QuoteWords.Frozen);
        string routes = Flat(PythonQuoteWriter.Routes(quote, "", "", ""));
        StringAssert.Contains(routes, "def accept_quote(");
        StringAssert.Contains(routes, "def revise_quote(");
        StringAssert.Contains(routes, "def expire_quotes(");
        var request = PythonQuoteWriter.NamesFor(database.Tables.Single(t => t.TableName == "RequestForQuotation"), project)!;
        StringAssert.Contains(Flat(PythonQuoteWriter.Compare(request, "", "")), "def compare_quotations(");

        var rustQuote = RustQuoteWriter.NamesFor(database.Tables.Single(t => t.TableName == "SalesQuote"), project)!;
        string rust = Flat(RustQuoteWriter.Code(rustQuote));
        StringAssert.Contains(rust, "async fn accept_quote(");
        StringAssert.Contains(rust, "async fn revise_quote(");
        StringAssert.Contains(rust, "async fn expire_quotes(");
        StringAssert.Contains(rust, "async fn check_quote(");
        var rustLine = RustQuoteWriter.NamesFor(database.Tables.Single(t => t.TableName == "SalesQuoteLine"), project)!;
        StringAssert.Contains(Flat(RustQuoteWriter.Code(rustLine)), "async fn check_quote_line(");
        var rustRequest = RustQuoteWriter.NamesFor(database.Tables.Single(t => t.TableName == "RequestForQuotation"), project)!;
        StringAssert.Contains(Flat(RustQuoteWriter.Code(rustRequest)), "async fn compare_quotations(");
        Assert.IsNull(RustQuoteWriter.NamesFor(database.Tables.Single(t => t.TableName == "Item"), project));
    }

    [TestMethod]
    public void Every_front_end_has_the_quote_bar_and_the_compare_box_and_nothing_else_has()
    {
        var database = Shop();
        var project = Project();
        RatePlan.Remember(database, project);
        var quote = QuoteScreens.Of(database.Tables.Single(t => t.TableName == "SalesQuote"), project)!;
        var request = QuoteScreens.Of(database.Tables.Single(t => t.TableName == "RequestForQuotation"), project)!;
        Assert.IsFalse(quote.IsRequest);
        Assert.IsTrue(request.IsRequest);
        Assert.IsNull(QuoteScreens.Of(database.Tables.Single(t => t.TableName == "SalesQuoteLine"), project));
        string Joined(IEnumerable<string> lines) => Flat(string.Join("\n", lines));
        StringAssert.Contains(Joined(QuoteScreens.ReactBox(quote)), "acceptQuote");
        StringAssert.Contains(Joined(QuoteScreens.ReactApiLines(quote)), "quoteRevise");
        StringAssert.Contains(Joined(QuoteScreens.ReactBox(request)), "compareQuotations");
        StringAssert.Contains(Joined(QuoteScreens.AngularHandlers(quote, "service")), "this.service.quoteAccept(id)");
        StringAssert.Contains(Joined(QuoteScreens.AngularServiceLines(request, "apiUrl")), "quoteCompare");
        StringAssert.Contains(Joined(QuoteScreens.CsClientLines(quote, "/api/salesquotes")), "QuoteExpireAsync");
        StringAssert.Contains(Joined(QuoteScreens.BlazorBox(request)), "CompareQuotationsAsync");
        StringAssert.Contains(Flat(QuoteScreens.DesktopBox(quote)), "OnAcceptQuoteClick");
        StringAssert.Contains(QuoteScreens.DesktopHandlers(request), "CompareQuotationsAsync");
        StringAssert.Contains(Flat(QuoteScreens.WinUI3Members(quote, "_context")), "SalesQuoteQuoting.AcceptAsync(_context, id)");
        StringAssert.Contains(Flat(QuoteScreens.WinUI3Members(request, "_context")), "QuotationQuoting.CompareAsync(_context, id)");
        StringAssert.Contains(Flat(QuoteScreens.UnoMembers(quote)), "Client.QuoteReviseAsync(id)");
        Assert.IsFalse(Flat(QuoteScreens.WinUI3Members(quote, "_context")).Contains('§'), "a token was left in the WinUI3 members");
        Assert.IsFalse(Flat(QuoteScreens.UnoMembers(request)).Contains('§'), "a token was left in the Uno members");
    }

    [TestMethod]
    public void A_project_without_the_settings_has_no_quote_anywhere()
    {
        var database = Shop();
        var project = Project("", "");
        RatePlan.Remember(database, project);
        Assert.IsTrue(database.Tables.All(t => QuoteScreens.Of(t, project) is null));
        Assert.HasCount(0, QuotePlan.All(database, project));
        Assert.IsTrue(database.Tables.All(t => PythonQuoteWriter.NamesFor(t, project) is null && RustQuoteWriter.NamesFor(t, project) is null));
    }
}
