using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Desktop;
using static CodeGenNew.Tests.Sample;

namespace CodeGenNew.Tests;

[TestClass]
public class RequiredParentScreensTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Shop")).Append(new("EnumTables", "none")));

    private static TableModel Lookup(string name) => Table(name,
    [
        Column(name + "Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Column("Description", SqlDbType.VarChar, characters: 50, ordinal: 2)
    ], lookup: true, rowCount: 2);

    private static TableModel Customer() => Table("Customer",
    [
        Column("CustomerId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Column("CustomerName", SqlDbType.VarChar, characters: 50, ordinal: 2),
        Column("CustomerStatusId", SqlDbType.Int, ordinal: 3),
        Column("RegionId", SqlDbType.Int, nullable: true, ordinal: 4),
        Column("TenantId", SqlDbType.Int, ordinal: 5)
    ],
    [ForeignKey("CustomerStatusId", "CustomerStatus", "CustomerStatusId"), ForeignKey("RegionId", "Region", "RegionId"), ForeignKey("TenantId", "Tenant", "TenantId")]);

    private static TableModel Inventory() => Table("ItemInventory",
    [
        Column("ItemInventoryId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Column("WarehouseId", SqlDbType.Int, ordinal: 2),
        Column("Quantity", SqlDbType.Int, ordinal: 3)
    ],
    [ForeignKey("WarehouseId", "Warehouse", "WarehouseId")]);

    private static TableModel Warehouse() => Table("Warehouse",
    [
        Column("WarehouseId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Column("WarehouseName", SqlDbType.VarChar, characters: 50, ordinal: 2),
        Column("SiteId", SqlDbType.Int, ordinal: 3),
        Column("Address", SqlDbType.VarChar, characters: 80, ordinal: 4)
    ],
    [ForeignKey("SiteId", "Site", "SiteId")]);

    private static DatabaseModel Database(params TableModel[] tables) => new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [.. tables] };

    [TestMethod]
    public void A_required_parent_of_a_listed_screen_gets_a_screen_and_a_search_after_the_listed_ones()
    {
        var database = Database(Customer(), Lookup("CustomerStatus"), Lookup("Region"), Lookup("Tenant"));
        var project = Project(("Screens", "Customer"), ("TenantTable", "Tenant"));
        RequiredParentScreens.Remember(database, project);

        CollectionAssert.AreEqual(new[] { "CustomerStatus" }, RequiredParentScreens.Names(database, project));
        CollectionAssert.AreEqual(new[] { "Customer", "CustomerStatus" }, database.ScreenTables(project, "React").Select(t => t.TableName).ToArray());
        Assert.IsTrue(database.Tables.Single(t => t.TableName == "CustomerStatus").HasSearchApi(project));
        Assert.IsFalse(database.Tables.Single(t => t.TableName == "Region").HasSearchApi(project), "an optional key needs no screen");
        Assert.IsFalse(database.Tables.Single(t => t.TableName == "Tenant").HasSearchApi(project), "the API writes the tenant from the sign-in");
    }

    [TestMethod]
    public void The_rule_follows_the_keys_of_an_added_table()
    {
        var database = Database(Inventory(), Warehouse(), Lookup("Site"));
        var project = Project(("Screens", "ItemInventory"));

        CollectionAssert.AreEqual(new[] { "Site", "Warehouse" }, RequiredParentScreens.Names(database, project));
    }

    [TestMethod]
    public void With_no_screen_list_a_required_lookup_parent_gets_a_screen_too()
    {
        var database = Database(Customer(), Lookup("CustomerStatus"), Lookup("Region"));
        var project = Project();
        RequiredParentScreens.Remember(database, project);

        var screens = database.ScreenTables(project, "React").Select(t => t.TableName).ToList();
        CollectionAssert.Contains(screens, "CustomerStatus");
        CollectionAssert.DoesNotContain(screens, "Region");
    }

    [TestMethod]
    public void RequiredParentScreens_false_keeps_the_screen_list_as_it_is()
    {
        var database = Database(Customer(), Lookup("CustomerStatus"));
        var project = Project(("Screens", "Customer"), ("RequiredParentScreens", "false"));
        RequiredParentScreens.Remember(database, project);

        Assert.AreEqual(0, RequiredParentScreens.Names(database, project).Count);
        CollectionAssert.AreEqual(new[] { "Customer" }, database.ScreenTables(project, "React").Select(t => t.TableName).ToArray());
        Assert.IsFalse(database.Tables.Single(t => t.TableName == "CustomerStatus").HasSearchApi(project));
    }
}

[TestClass]
public class DatePartDefaultTests
{
    private static TableModel Summary() => Table("CustomerMonthlySummary",
    [
        Column("CustomerMonthlySummaryId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Column("MonthNumber", SqlDbType.Int, ordinal: 2),
        Column("Year", SqlDbType.Int, ordinal: 3),
        Column("Quarter", SqlDbType.TinyInt, nullable: true, ordinal: 4),
        Column("FiscalYear", SqlDbType.Int, nullable: true, ordinal: 5),
        Column("Month", SqlDbType.VarChar, characters: 10, nullable: true, ordinal: 6)
    ]);

    [TestMethod]
    public void Month_year_and_quarter_columns_start_at_today()
    {
        var table = Summary();
        DatePart? Part(string name) => DatePartDefault.Of(table, table.Columns.Single(c => c.Name == name));

        Assert.AreEqual(DatePart.Month, Part("MonthNumber"));
        Assert.AreEqual(DatePart.Year, Part("Year"));
        Assert.AreEqual(DatePart.Quarter, Part("Quarter"));
        Assert.IsNull(Part("FiscalYear"), "a fiscal year can start in another month");
        Assert.IsNull(Part("Month"), "only a whole number");
        Assert.AreEqual("(byte)((DateTime.Today.Month + 2) / 3)", DatePartDefault.CSharp(DatePart.Quarter, table.Columns.Single(c => c.Name == "Quarter")));
    }

    [TestMethod]
    public void A_new_web_row_and_a_new_desktop_row_carry_the_values()
    {
        var table = Summary();
        var form = FormModel.For(table, ProjectSettings.FromValues([new("ProjectName", "Shop")]));

        CollectionAssert.Contains(form.NewRowTypeScript.ToList(), "monthNumber: new Date().getMonth() + 1");
        CollectionAssert.Contains(form.NewRowTypeScript.ToList(), "year: new Date().getFullYear()");
        CollectionAssert.Contains(form.NewRowTypeScript.ToList(), "quarter: Math.floor(new Date().getMonth() / 3) + 1");
        Assert.IsFalse(form.NewRowTypeScript.Any(m => m.StartsWith("fiscalYear")));

        string desktop = DesktopFormCode.NewRowLines(form, table.Columns).Replace("\r\n", "\n");
        StringAssert.Contains(desktop, "        else\n        {\n            MonthNumber = DateTime.Today.Month;\n");
        StringAssert.Contains(desktop, "Quarter = (byte)((DateTime.Today.Month + 2) / 3);");
    }
}

[TestClass]
public class RequiredListHelpTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Shop")).Append(new("EnumTables", "none")));

    private static TableModel Customer() => Table("Customer",
    [
        Column("CustomerId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Column("CustomerName", SqlDbType.VarChar, characters: 50, ordinal: 2),
        Column("CustomerStatusId", SqlDbType.Int, ordinal: 3),
        Column("RegionId", SqlDbType.Int, nullable: true, ordinal: 4)
    ],
    [ForeignKey("CustomerStatusId", "CustomerStatus", "CustomerStatusId", "Description"), ForeignKey("RegionId", "Region", "RegionId", "Name")]);

    [TestMethod]
    public void Only_a_required_drop_down_gets_help_and_the_sentence_names_the_parent_screen()
    {
        var project = Project(("Screens", "Customer,CustomerStatus"));
        var table = Customer();
        var form = FormModel.For(table, project);

        Assert.IsTrue(RequiredListHelp.Applies(form, table.Columns.Single(c => c.Name == "CustomerStatusId")));
        Assert.IsFalse(RequiredListHelp.Applies(form, table.Columns.Single(c => c.Name == "RegionId")), "an optional key can stay blank");
        Assert.AreEqual("No Customer Status exists yet: add one on the Customer Status screen first.", RequiredListHelp.EmptyText("CustomerStatus", project));
        Assert.AreEqual("/customer-status", RequiredListHelp.WebRoute("CustomerStatus"));
        Assert.IsTrue(RequiredListHelp.RereadsList(form, "CustomerStatus", project));
        Assert.IsFalse(RequiredListHelp.RereadsList(form, "Region", project));
        Assert.AreEqual("rereadCustomerStatuses", RequiredListHelp.AngularRereadMethod("customerStatuses"));
    }

    [TestMethod]
    public void A_parent_with_no_screen_gets_no_link_and_says_a_row_is_needed()
    {
        var project = Project(("Screens", "Customer"), ("RequiredParentScreens", "false"));
        var form = FormModel.For(Customer(), project);

        Assert.IsFalse(RequiredListHelp.HasScreen("CustomerStatus", project));
        Assert.IsFalse(RequiredListHelp.RereadsList(form, "CustomerStatus", project));
        Assert.IsTrue(RequiredListHelp.TellsEmpty(form, "CustomerStatus"));
        StringAssert.EndsWith(RequiredListHelp.EmptyText("CustomerStatus", project), "one must be added before this can be saved.");
    }
}
