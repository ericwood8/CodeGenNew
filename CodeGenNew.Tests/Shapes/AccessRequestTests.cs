using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> AccessRequestTables and CreditApplicationAsset: a person asks for access without signing in, an administrator approves or refuses, and anyone downloads the credit application. </summary>
[TestClass]
public class AccessRequestTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Int, nullable: nullable, ordinal: ordinal);

    private static ColumnModel Text(string name, int ordinal, int length, bool nullable = false) => Sample.Column(name, SqlDbType.VarChar, characters: length, nullable: nullable, ordinal: ordinal);

    private static ForeignKeyModel Fk(string column, string table) => Sample.ForeignKey(column, table, column);

    private static DatabaseModel Shop(int statusLength = 12, bool userNeedsValue = false, bool withReset = true, bool withAsset = true)
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Text("Name", 2, 40), Text("Email", 3, 80, nullable: true)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Text("ItemNumber", 2, 40), Text("Description", 3, 40), Sample.Column("Price", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Text("Status", 3, 40)], [Fk("CustomerId", "Customer")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)], [Fk("CartId", "Cart"), Fk("ItemId", "Item")]);
        var order = Sample.Table("ShopOrder", [Key("OrderId"), Number("CustomerId", 2)], [Fk("CustomerId", "Customer")]);
        var orderLine = Sample.Table("ShopOrderLine", [Key("OrderLineId"), Number("OrderId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)], [Fk("OrderId", "ShopOrder"), Fk("ItemId", "Item")]);
        var userColumns = new List<ColumnModel> { Key("EmployeeId"), Text("UserName", 2, 120), Text("PasswordHash", 3, 200), Number("CustomerId", 4, nullable: true) };
        if (userNeedsValue)
            userColumns.Add(Text("Department", 5, 20));
        var user = Sample.Table("Employee", userColumns, [Fk("CustomerId", "Customer")]);
        var applicant = Sample.Table("Applicant", [Key("ApplicantId"), Text("Name", 2, 60), Text("Email", 3, 120), Text("Company", 4, 40, nullable: true), Text("Phone", 5, 30), Text("Status", 6, statusLength)], []);
        var tables = new List<TableModel> { buyer, item, cart, line, order, orderLine, user, applicant };
        if (withReset)
            tables.Add(Sample.Table("PasswordReset", [Key("PasswordResetId"), Number("EmployeeId", 2), Text("TokenHash", 3, 64), Sample.Column("ExpiresOn", SqlDbType.DateTime, ordinal: 4), Sample.Column("UsedOn", SqlDbType.DateTime, nullable: true, ordinal: 5)], [Fk("EmployeeId", "Employee")]));
        if (withAsset)
            tables.Add(Sample.Table("ShopAsset", [Key("ShopAssetId"), Text("StorageKey", 2, 200), Text("FileName", 3, 200), Text("MimeType", 4, 100), Number("Size", 5)], []));
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = tables };
    }

    private static ProjectSettings Project(bool request = true, bool credit = true, string? requestSetting = null)
    {
        var values = new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["ApiAuth"] = "true", ["AuthProvider"] = "Local", ["UserTable"] = "Employee",
            ["CartTable"] = "Cart", ["CartOrderTable"] = "ShopOrder", ["CartOrderLineTable"] = "ShopOrderLine", ["CartUserBuyerColumn"] = "CustomerId", ["TokenTables"] = "PasswordReset", ["AssetTables"] = "ShopAsset",
        };
        if (request)
            values["AccessRequestTables"] = requestSetting ?? "Applicant";
        if (credit)
            values["CreditApplicationAsset"] = "ShopAsset:3";
        return ProjectSettings.FromValues(values);
    }

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_plan_finds_the_columns_the_boxes_and_the_password_token_table()
    {
        var shape = AccessRequestPlan.For(Shop(), Project())!;
        Assert.AreEqual("Applicant", shape.Table.TableName);
        Assert.AreEqual("Status", shape.Status.Name);
        CollectionAssert.AreEqual(new[] { "name", "email", "company", "phone" }, shape.Boxes.Select(b => b.Json).ToArray());
        CollectionAssert.AreEqual(new[] { true, true, false, true }, shape.Boxes.Select(b => b.Required).ToArray());
        Assert.AreEqual("CustomerId", shape.UserBuyer!.Name);
        Assert.AreEqual("PasswordReset", shape.Link!.Token.Table.TableName);
        Assert.AreEqual("Name", shape.BuyerName!.Name);
        Assert.AreEqual("Email", shape.BuyerEmail!.Name);
        Assert.AreEqual("3", shape.Credit!.KeyText);
        Assert.AreEqual(0, AccessRequestPlan.Problems(Shop(), Project()).Count);
    }

    [TestMethod]
    public void Nothing_is_written_for_a_project_that_names_neither_setting()
    {
        var project = Project(false, false);
        Assert.IsNull(AccessRequestPlan.For(Shop(), project));
        Assert.IsNull(AccessRequestPlan.CreditFor(Shop(), project));
        Assert.AreEqual(0, AccessRequestPlan.Problems(Shop(), project).Count);
        StringAssert.Contains(string.Join(" ", AccessRequestPlan.Problems(Shop(), Project(true, false, "Nothing"))), "not a table");
    }

    [TestMethod]
    public void A_project_without_a_password_token_table_still_has_the_request_and_gives_no_token()
    {
        var shape = AccessRequestPlan.For(Shop(withReset: false), Project())!;
        Assert.IsNull(shape.Link);
        string text = Flat(AccessRequestWriter.Code(shape, "ShopContext", Project()));
        Assert.IsFalse(text.Contains("RandomNumberGenerator"), "no token without a token table");
        StringAssert.Contains(text, "null));");
    }

    [TestMethod]
    public void Settings_that_do_not_fit_are_refused_with_a_sentence()
    {
        StringAssert.Contains(string.Join(" ", AccessRequestPlan.Problems(Shop(statusLength: 5), Project())), "at least 8 characters");
        StringAssert.Contains(string.Join(" ", AccessRequestPlan.Problems(Shop(userNeedsValue: true), Project())), "Department");
        StringAssert.Contains(string.Join(" ", AccessRequestPlan.Problems(Shop(), Project(true, false, "Employee"))), "table of its own");
        StringAssert.Contains(string.Join(" ", AccessRequestPlan.Problems(Shop(withAsset: false), Project())), "not a table");
        Assert.IsNull(AccessRequestPlan.For(Shop(statusLength: 5), Project()));
        var noCredit = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CreditApplicationAsset"] = "ShopAsset" });
        StringAssert.Contains(string.Join(" ", AccessRequestPlan.Problems(Shop(), noCredit)), "CartTable");
    }

    [TestMethod]
    public void The_aspnet_cart_has_the_public_request_route_the_administrators_routes_and_the_download()
    {
        string text = Flat(CartWriter.File(Shop(), Project(), "ShopContext", []));
        StringAssert.Contains(text, $"app.MapPost(\"{AccessRequestWords.Path}\", RequestAccessAsync).AllowAnonymous().AddEndpointFilter(LimitRequestAsync);");
        StringAssert.Contains(text, $"\"{AccessRequestWords.Path}/{{id}}/{AccessRequestWords.ApproveRoute}\"");
        StringAssert.Contains(text, $"\"{AccessRequestWords.Path}/{{id}}/{AccessRequestWords.RefuseRoute}\"");
        StringAssert.Contains(text, "RequireWriteRoles([AuthNames.AdminRole])");
        StringAssert.Contains(text, $"app.MapGet(\"{AccessRequestWords.CreditPath}\", (ShopContext context, HttpContext http) => ShopAssetShape.DownloadAsync(context, http, 3)).AllowAnonymous();");
        StringAssert.Contains(text, "public sealed record AccessRequestDecision(");
        StringAssert.Contains(text, $"PasswordHash = \"{AccessRequestWords.NoPassword}\"");
        string plain = Flat(CartWriter.File(Shop(), Project(false, false), "ShopContext", []));
        Assert.IsFalse(plain.Contains("RequestAccessAsync") || plain.Contains("AccessRequestDecision") || plain.Contains("credit-application"), "off, the cart has neither");
    }

    [TestMethod]
    public void The_python_cart_has_the_public_request_route_the_administrators_routes_and_the_download()
    {
        string text = Flat(PythonCartWriter.File(Shop(), Project()));
        StringAssert.Contains(text, $"@apply_router.post(\"{AccessRequestWords.Path}\", status_code=201, dependencies=[Depends(limit_apply)])");
        StringAssert.Contains(text, $"@router.post(\"{AccessRequestWords.Path}/{{id}}/approve\", dependencies=[Depends(require_roles((ADMIN_ROLE,), True))])");
        StringAssert.Contains(text, $"@router.post(\"{AccessRequestWords.Path}/{{id}}/refuse\"");
        StringAssert.Contains(text, $"@apply_router.get(\"{AccessRequestWords.CreditPath}\")");
        StringAssert.Contains(text, "from app.routes.asset_files import SPECS, send_file");
        string plain = Flat(PythonCartWriter.File(Shop(), Project(false, false)));
        Assert.IsFalse(plain.Contains("request_access") || plain.Contains("credit_application"), "off, the cart has neither");
    }

    [TestMethod]
    public void The_rust_cart_has_the_public_request_route_the_administrators_routes_and_the_download()
    {
        string text = Flat(RustCartWriter.File(Shop(), Project()));
        StringAssert.Contains(text, $".route(\"{AccessRequestWords.Path}\", post(request_access).route_layer(axum::middleware::from_fn(limit_apply)))");
        StringAssert.Contains(text, $".route(\"{AccessRequestWords.Path}/{{id}}/approve\", post(approve_request)");
        StringAssert.Contains(text, $".route(\"{AccessRequestWords.CreditPath}\", get(credit_application))");
        StringAssert.Contains(text, "crate::routes::asset_files::download_shop_asset(State(pool), Path(3))");
        StringAssert.Contains(text, "pub fn apply_router()");
        string plain = Flat(RustCartWriter.File(Shop(), Project(false, false)));
        Assert.IsFalse(plain.Contains("request_access") || plain.Contains("credit_application"), "off, the cart has neither");
    }

    [TestMethod]
    public void The_pages_have_a_box_for_each_text_column_and_the_link_to_the_credit_application()
    {
        var shape = AccessRequestPlan.For(Shop(), Project())!;
        string react = Flat(AccessRequestScreens.ReactPage(shape, "api"));
        StringAssert.Contains(react, "<label>Company <input value={values['company'] ?? ''}");
        StringAssert.Contains(react, AccessRequestScreens.CreditLink);
        string angular = Flat(AccessRequestScreens.AngularComponent(shape));
        StringAssert.Contains(angular, "[(ngModel)]=\"values['phone']\"");
        StringAssert.Contains(angular, $"href=\"{AccessRequestWords.CreditPath}\"");
        string blazor = Flat(AccessRequestScreens.BlazorPageText("Shop", shape));
        StringAssert.Contains(blazor, "@bind=\"Box3\"");
        StringAssert.Contains(blazor, "Client.CreditUrl");
        var plain = AccessRequestPlan.For(Shop(), Project(true, false))!;
        Assert.IsFalse(Flat(AccessRequestScreens.ReactPage(plain, "api")).Contains(AccessRequestScreens.CreditLink), "no credit application, no link");
    }
}
