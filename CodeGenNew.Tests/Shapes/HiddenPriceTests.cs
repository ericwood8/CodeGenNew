using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;
using CodeGenNew.Core.Price;

namespace CodeGenNew.Tests.Shapes;

/// <summary> Prices hidden until sign-in and priced by customer group (HiddenPriceText, PriceViewRoles, PriceGroupColumn): the plan, who reads the price tables, and what is refused. </summary>
[TestClass]
public class HiddenPriceTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    private static DatabaseModel Database() => new() { DatabaseName = "Acme", SchemaName = "main", Dialect = SqlDialect.Sqlite, Tables =
    [
        Sample.Table("PriceLine", [Sample.Column("PriceLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1)]),
        Sample.Table("Customer",
        [
            Sample.Column("CustomerId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("CustomerGroup", SqlDbType.NVarChar, characters: 20, nullable: true, ordinal: 2)
        ])
    ] };

    private static readonly (string, string) Lists = ("PriceListTables", "PriceLine:PriceListId:ItemId:MinQuantity:Price:PriceList:CurrencyCode:ValidFrom:ValidTo:CustomerGroup");

    [TestMethod]
    public void The_settings_give_the_text_the_roles_and_the_group()
    {
        var access = PriceAccessPlan.For(Database(), Project(Lists, ("ApiAuth", "true"), ("AuthProvider", "Local"), ("HiddenPriceText", "Call for price"), ("PriceViewRoles", "Pricing"), ("PriceGroupColumn", "Customer.CustomerGroup")))!;

        Assert.AreEqual("Call for price", access.HiddenText);
        CollectionAssert.AreEqual(new[] { "Administrator", "Pricing" }, access.Roles.ToArray());
        Assert.AreEqual("CustomerGroup", access.Group!.Column.Name);
        Assert.IsNull(PriceAccessPlan.For(Database(), Project(Lists)), "neither setting");
    }

    [TestMethod]
    public void The_price_tables_are_read_by_the_price_roles_unless_they_have_roles_of_their_own()
    {
        var project = Project(Lists, ("ApiAuth", "true"), ("AuthProvider", "Local"), ("HiddenPriceText", "Call"), ("PriceViewRoles", "Pricing"), ("TableReadRoles", "PriceList:Billing"));

        CollectionAssert.AreEqual(new[] { "Administrator", "Pricing" }, WriteRolePlan.ReadFor(project, "PriceLine").ToArray());
        CollectionAssert.AreEqual(new[] { "Administrator", "Billing" }, WriteRolePlan.ReadFor(project, "PriceList").ToArray());
        Assert.IsEmpty(WriteRolePlan.ReadFor(project, "Customer"));
    }

    [TestMethod]
    [DataRow("HiddenPriceText=Call", "needs ApiAuth")]
    [DataRow("PriceViewRoles=Pricing", "PriceViewRoles needs HiddenPriceText")]
    [DataRow("PriceGroupColumn=Customer.Nothing", "must be Table.Column")]
    public void A_setting_that_cannot_be_served_says_why(string setting, string why)
    {
        string[] parts = setting.Split('=');

        Assert.Contains(why, string.Join(" ", PriceAccessPlan.Problems(Database(), Project(Lists, (parts[0], parts[1])))));
    }

    private static DatabaseModel Shop() => new() { DatabaseName = "Acme", SchemaName = "main", Dialect = SqlDialect.Sqlite, Tables =
    [
        Sample.Table("Product", [Sample.Column("ProductId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("ListPrice", SqlDbType.Decimal, nullable: true, ordinal: 2)])
    ] };

    private static ProjectSettings Priced(params (string Key, string Value)[] more) =>
        Project([("ApiAuth", "true"), ("AuthProvider", "Local"), ("HiddenPriceText", "Call"), ("PriceViewRoles", "Pricing"), ("PriceColumns", "Product.ListPrice"), .. more]);

    [TestMethod]
    public void A_table_with_a_price_column_is_changed_by_price_roles_only()
    {
        CollectionAssert.AreEqual(new[] { "Administrator", "Pricing" }, WriteRolePlan.For(Priced(), "Product").ToArray());
        CollectionAssert.AreEqual(new[] { "Administrator" }, WriteRolePlan.For(Priced(("WriteRoles", "Manager")), "Product").ToArray(), "a write role that sees no price is not widened");
        Assert.IsEmpty(WriteRolePlan.For(Priced(), "Customer"));
    }

    [TestMethod]
    public void The_routes_name_the_column_as_the_filters_compare_it()
    {
        var route = Assert.ContainsSingle(PriceColumnPlan.Routes(Shop(), Priced()));

        Assert.AreEqual("products", route.Segment);
        CollectionAssert.AreEqual(new[] { "listprice" }, route.Names.ToArray());
        Assert.AreEqual("listprice", PriceColumnPlan.Plain("list_price"));
    }

    [TestMethod]
    public void A_price_column_that_cannot_be_served_says_why()
    {
        string Why(params (string, string)[] values) => string.Join(" ", PriceColumnPlan.Problems(Shop(), Project(values)));

        Assert.Contains("needs HiddenPriceText and PriceViewRoles", Why(("PriceColumns", "Product.ListPrice")));
        Assert.Contains("must be Table.Column", Why(("PriceColumns", "Product.Nothing")));
        Assert.Contains("is a key", string.Join(" ", PriceColumnPlan.Problems(Shop(), Priced(("PriceColumns", "Product.ProductId")))));
        Assert.Contains("TableWriteRoles lets Manager", string.Join(" ", PriceColumnPlan.Problems(Shop(), Priced(("TableWriteRoles", "Product:Manager")))));
    }

    [TestMethod]
    public void The_group_needs_price_lists_that_name_theirs()
    {
        string problems = string.Join(" ", PriceAccessPlan.Problems(Database(), Project(("PriceGroupColumn", "Customer.CustomerGroup"))));

        Assert.Contains("names the customer group column", problems);
    }

    [TestMethod]
    public void A_buyer_of_a_tenant_is_looked_for_in_the_signed_in_tenant()
    {
        var buyers = Database().Tables.Single(t => t.TableName == "Customer");
        var user = Sample.Table("Employee", [Sample.Column("EmployeeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("Login", SqlDbType.NVarChar, characters: 20, ordinal: 2),
            Sample.Column("CustomerId", SqlDbType.Int, nullable: true, ordinal: 3)]);
        var access = new PriceAccess("Call", ["Administrator"], null, new CartPerson(user, user.Columns[1], user.Columns[2])) { InTenant = new PriceBuyerRows(buyers, buyers.Columns[0], buyers.Columns[1]) };

        Assert.Contains("x.Login == name && context.Set<Customer>().Any(b => b.CustomerId == x.CustomerId)", PriceAccessCode.Members(access, "AppContext"));
    }

    [TestMethod]
    public void The_csharp_asks_for_the_buyer_only_when_a_role_is_needed()
    {
        var roles = new PriceAccess("Call \"us\"", ["Administrator"], null, null);

        string members = PriceAccessCode.Members(roles, "AppContext");

        Assert.Contains("private static bool SeesPrices(HttpContext http) => http.User.Identity?.IsAuthenticated == true && RoleGate.Allows(http.User, [\"Administrator\"]);", members);
        Assert.Contains("detail: \"Call \\\"us\\\"\"", members);
        Assert.AreEqual("SeesPrices(http)", PriceAccessCode.Sees(roles));
    }
}
