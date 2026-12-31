using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Desktop;
using CodeGenNew.Core.Globals;

namespace CodeGenNew.Tests;

/// <summary> GlobalVariables: how they are written, which columns they stand for, what leaves the screens and what the WinUI3 context does with them. </summary>
[TestClass]
public class GlobalVariableTests
{
    private const string Variables = "CustomerId:CustomerId+Customer.CustomerId,UserId:CreatedById:Stamp,DefaultState:State:Default:TX,RegionId";

    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(new (string Key, string Value)[] { ("ProjectName", "Acme"), ("GlobalVariables", Variables) }
            .Concat(values).Select(v => new KeyValuePair<string, string>(v.Key, v.Value)));

    private static ColumnModel Int(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.Int, nullable: nullable, ordinal: ordinal);

    private static TableModel Order() => Sample.Table("SalesOrder",
    [
        Sample.Column("SalesOrderId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Name", SqlDbType.NVarChar, characters: 40, ordinal: 2),
        Int("CustomerId", 3),
        Int("CreatedById", 4, nullable: true),
        Sample.Column("State", SqlDbType.NVarChar, characters: 2, ordinal: 5)
    ],
    [
        Sample.ForeignKey("CustomerId", "Customer", "CustomerId", "Name"),
        Sample.ForeignKey("CreatedById", "Employee", "EmployeeId", "Name")
    ]);

    private static TableModel Customer() => Sample.Table("Customer",
    [
        Sample.Column("CustomerId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Name", SqlDbType.NVarChar, characters: 40, ordinal: 2)
    ]);

    private static DatabaseModel Database() => new()
    {
        DatabaseName = "Acme",
        SchemaName = "dbo",
        Dialect = SqlDialect.SqlServer,
        Tables = [Order(), Customer()]
    };

    private static async Task<(bool Success, string Text)> Context(ProjectSettings project)
    {
        var result = await Repo.Cache.RunAsync(Repo.Template("CS_DbContext_v1.tt"), Database(), project);
        return (result.Success, result.Success ? result.GeneratedText!.Replace("\r\n", "\n") : string.Join(" | ", result.Errors));
    }

    [TestMethod]
    public void The_setting_is_read_and_written_back()
    {
        var variables = Project().GlobalVariables;
        Assert.AreEqual(4, variables.Count);
        Assert.AreEqual(GlobalVariableKind.Scope, variables[0].Kind, "Scope is the kind of an item that names none");
        CollectionAssert.AreEqual(new[] { "CreatedById" }, variables[1].Columns.ToArray());
        Assert.AreEqual("TX", variables[2].Value);
        CollectionAssert.AreEqual(new[] { "RegionId" }, variables[3].Matches.ToArray(), "no column named: the columns called like the variable");
        CollectionAssert.AreEqual(variables.Select(v => v.ToString()).ToArray(),
            GlobalVariable.Format(variables).Split(',').Select(i => GlobalVariable.Parse(i).ToString()).ToArray());
    }

    [TestMethod]
    public void A_name_or_column_that_cannot_be_used_is_said()
    {
        var problems = GlobalVariable.Problems([new("1st", []), new("Problem", []), new("A", ["b.c.d"]), new("A", [], Value: "x,y")]);
        Assert.AreEqual(5, problems.Count, string.Join(" ", problems));
    }

    [TestMethod]
    public void A_tables_own_key_is_matched_only_when_named_with_its_table()
    {
        var customer = Customer();
        var key = customer.Columns[0];
        Assert.AreEqual("CustomerId", GlobalVariablePlan.Of(Project(), customer, key)?.Name, "Customer.CustomerId is named");
        Assert.IsNull(GlobalVariablePlan.Of(Project(("GlobalVariables", "CustomerId")), customer, key), "a column name alone leaves the key alone");
        Assert.IsNotNull(GlobalVariablePlan.Of(Project(("GlobalVariables", "CustomerId")), Order(), Order().Columns[2]));
    }

    [TestMethod]
    public void The_form_and_the_search_leave_out_what_the_app_fills_in_and_keep_a_default()
    {
        var form = FormModel.For(Order(), Project());
        CollectionAssert.AreEqual(new[] { "Name", "State" }, form.Columns.Select(c => c.Name).ToArray());
        Assert.AreEqual(0, form.Parents.Count, "no drop-down is read for a filled column");
        Assert.AreEqual(0, form.SearchKeys.Count);
        CollectionAssert.DoesNotContain(form.SearchFields.Select(f => f.Name).ToList(), "CustomerId");
        CollectionAssert.DoesNotContain(DesktopGridCode.SearchBoxes(form).Select(b => b.ParamName).ToList(), "customerId");
    }

    [TestMethod]
    public void Nothing_changes_for_a_project_with_another_app()
    {
        var project = Project(("Stacks", "Angular,WinUI3"));
        Assert.IsFalse(GlobalVariablePlan.IsEnabled(project));
        Assert.AreEqual(4, FormModel.For(Order(), project).Columns.Count);
    }

    [TestMethod]
    public void A_scope_variable_makes_the_access_mode_Ef()
    {
        Assert.AreEqual(DbAccessMode.LinqOverEf, Project().AccessModeFor(SqlDialect.SqlServer));
        Assert.AreEqual(DbAccessMode.SPsOrFunctions, Project(("GlobalVariables", "UserId:CreatedById:Stamp")).AccessModeFor(SqlDialect.SqlServer));
    }

    [TestMethod]
    public async Task The_context_limits_the_rows_and_fills_new_ones()
    {
        var (success, cs) = await Context(Project());
        Assert.IsTrue(success, cs);
        Expect.Contains(cs, "modelBuilder.Entity<SalesOrder>().HasQueryFilter(e => (GlobalsOff || (GlobalCustomerId != null && e.CustomerId == GlobalCustomerId)));");
        Expect.Contains(cs, "modelBuilder.Entity<Customer>().HasQueryFilter(e => (GlobalsOff || (GlobalCustomerId != null && e.CustomerId == GlobalCustomerId)));");
        Expect.Contains(cs, "public int? GlobalCustomerId => GlobalValues.Get<int>(\"CustomerId\");");
        Expect.Contains(cs, "SavingChanges += StampGlobals;");
        Expect.Contains(cs, "(typeof(SalesOrder), \"CustomerId\", () => GlobalValues.Get<int>(\"CustomerId\")),");
        Expect.Contains(cs, "(typeof(SalesOrder), \"CreatedById\", () => GlobalValues.Get<int>(\"UserId\")),");
        Expect.Contains(cs, "public static string? RegionId => GlobalValues.Text(\"RegionId\");");
        Expect.DoesNotContain(cs, "\"State\"");
        Expect.DoesNotContain(cs, "(typeof(Customer), ");   // a table's own key limits the rows and is never written
        Expect.DoesNotContain(cs, "e.CreatedById ==");
    }

    [TestMethod]
    public async Task The_context_refuses_routines_with_a_scope_and_another_app()
    {
        var (routines, why) = await Context(Project(("AccessMode", "Routines")));
        Assert.IsFalse(routines);
        Expect.Contains(why, "needs AccessMode=Ef");
        var (other, stacks) = await Context(Project(("Stacks", "Angular,WinUI3")));
        Assert.IsFalse(other);
        Expect.Contains(stacks, "an API with React screens");
    }

    [TestMethod]
    public async Task The_dialog_holds_the_values_before_its_checks_and_starts_on_a_default()
    {
        var result = await Repo.Cache.RunAsync(Repo.Template("WinUI3_DetailScreen_v1.tt"), Order(), Project());
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        string cs = result.GeneratedText!.Replace("\r\n", "\n");
        Expect.Contains(cs, "GlobalValues.Apply(entity);");
        Expect.Contains(cs, "if (GlobalValues.Text(\"DefaultState\") is not null) State = GlobalValues.Text(\"DefaultState\");");
        Expect.DoesNotContain(cs, "CustomerIdBox");
        Expect.DoesNotContain(cs, "private int? _customerId;");
    }

    [TestMethod]
    public void The_config_file_keeps_what_was_typed_and_adds_what_is_new()
    {
        string first = GlobalVariablePlan.ConfigText(Project(), null);
        Expect.Contains(first, "CustomerId=");
        Expect.Contains(first, "DefaultState=TX");

        string typed = first.Replace("CustomerId=", "CustomerId=17").Replace("DefaultState=TX", "DefaultState=OK");
        Assert.AreEqual(typed, GlobalVariablePlan.ConfigText(Project(), typed));

        string added = GlobalVariablePlan.ConfigText(Project(("GlobalVariables", Variables + ",DivisionId")), typed);
        Assert.IsTrue(added.StartsWith(typed, StringComparison.Ordinal));
        Expect.Contains(added, "DivisionId=");
    }

    private static TableModel Line() => Sample.Table("SalesOrderLine",
    [
        Sample.Column("SalesOrderLineId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Int("SalesOrderId", 2),
        Sample.Column("Name", SqlDbType.NVarChar, characters: 40, ordinal: 3)
    ],
    [Sample.ForeignKey("SalesOrderId", "SalesOrder", "SalesOrderId", "Name")]);

    private static TableModel Catalog() => Sample.Table("Catalog",
    [
        Sample.Column("CatalogId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Int("CustomerId", 2, nullable: true)
    ]);

    [TestMethod]
    public void A_table_without_the_column_follows_its_required_parent_and_a_shared_column_reads_rows_with_no_value()
    {
        var project = Project(("Stacks", "Api,React"), ("GlobalVariables", "CustomerId:CustomerId+Catalog.CustomerId?"));
        TableModel order = Order(), line = Line(), catalog = Catalog();
        var scopes = GlobalVariablePlan.Scopes(project, [order, line, catalog, Customer()]);

        CollectionAssert.AreEqual(new[] { "Set<SalesOrder>().Any(ep => ep.SalesOrderId == e.SalesOrderId)" }, GlobalVariablePlan.ScopeConditions(project, scopes, line, "e", "").ToArray());
        Expect.Contains(GlobalVariablePlan.ScopeConditions(project, scopes, catalog, "e", "").Single(), "e.CustomerId == null || ");
        Expect.Contains(GlobalVariablePlan.ScopeConditions(project, scopes, line, "e", "_context.", spelled: true).Single(), "ep.CustomerId == _context.GlobalCustomerId");
    }

    [TestMethod]
    public void The_dashboard_of_an_api_reads_the_same_rows()
    {
        var database = new DatabaseModel { DatabaseName = "Acme", SchemaName = "dbo", Dialect = SqlDialect.SqlServer, Tables = [Order(), Line(), Customer()] };
        var sql = string.Join("\n", DashboardPlan.BuildFor(database, Project(("Stacks", "Api,React"))).Candidates.Select(w => w.Sql));

        Expect.Contains(sql, "{global:CustomerId:int}");
    }

    [TestMethod]
    public void A_react_screen_starts_a_new_row_on_a_default()
    {
        var project = Project(("Stacks", "Api,React"));
        Expect.Contains(GlobalVariableWriter.ReactNewRowLine(project, Order(), "SalesOrder")!, "...globalDefaults['salesOrder']");
        Assert.IsNull(GlobalVariableWriter.ReactNewRowLine(project, Customer(), "Customer"));
    }
}
