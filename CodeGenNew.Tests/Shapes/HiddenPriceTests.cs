using System.Data;
using CodeGenNew.Core;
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
        var access = PriceAccessPlan.For(Database(), Project(Lists, ("ApiAuth", "true"), ("HiddenPriceText", "Call for price"), ("PriceViewRoles", "Pricing"), ("PriceGroupColumn", "Customer.CustomerGroup")))!;

        Assert.AreEqual("Call for price", access.HiddenText);
        CollectionAssert.AreEqual(new[] { "Administrator", "Pricing" }, access.Roles.ToArray());
        Assert.AreEqual("CustomerGroup", access.Group!.Column.Name);
        Assert.IsNull(PriceAccessPlan.For(Database(), Project(Lists)), "neither setting");
    }

    [TestMethod]
    public void The_price_tables_are_read_by_the_price_roles_unless_they_have_roles_of_their_own()
    {
        var project = Project(Lists, ("ApiAuth", "true"), ("HiddenPriceText", "Call"), ("PriceViewRoles", "Pricing"), ("TableReadRoles", "PriceList:Billing"));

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

    [TestMethod]
    public void The_group_needs_price_lists_that_name_theirs()
    {
        string problems = string.Join(" ", PriceAccessPlan.Problems(Database(), Project(("PriceGroupColumn", "Customer.CustomerGroup"))));

        Assert.Contains("names the customer group column", problems);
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
