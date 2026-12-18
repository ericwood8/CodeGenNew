using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.References;

namespace CodeGenNew.Tests.Shapes;

/// <summary> A one-to-one extension listed in EditableChildren: one section of the base row's form in every front end, saved as one object by the three APIs. </summary>
[TestClass]
public class ExtensionScreenTests
{
    private static ColumnModel[] ProfileColumns() =>
    [
        Sample.Column("CustomerId", SqlDbType.Int, primaryKey: true, ordinal: 1),
        Sample.Column("TenantId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Language", SqlDbType.VarChar, characters: 10, ordinal: 3),
        Sample.Column("MarketingOptIn", SqlDbType.Bit, ordinal: 4),
    ];

    private static List<ForeignKeyModel> ProfileKeys() => [Sample.ForeignKey("CustomerId", "Customer", "CustomerId", "Name"), Sample.ForeignKey("TenantId", "Tenant", "TenantId", "Name")];

    private static ChildForeignKeyModel Link() => new()
    {
        ConstraintName = "FK_CustomerProfile_Customer",
        ReferencingSchema = "dbo",
        ReferencingTable = "CustomerProfile",
        ReferencingColumns = ["CustomerId"],
        ReferencedColumns = ["CustomerId"],
        ReferencingPrimaryKeyColumns = ["CustomerId"],
        ReferencingTableColumns = [.. ProfileColumns()],
        ReferencingTableForeignKeys = ProfileKeys(),
    };

    private static TableModel Customer(SqlDialect dialect = SqlDialect.SqlServer) => Sample.Table("Customer",
    [
        Sample.Column("CustomerId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Name", SqlDbType.VarChar, characters: 100, ordinal: 2),
    ], childForeignKeys: [Link()], dialect: dialect);

    private static TableModel Profile() => Sample.Table("CustomerProfile", [.. ProfileColumns()], ProfileKeys());

    private static ProjectSettings Project(bool tenants = false, bool listed = true)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop" };
        if (listed)
            values["EditableChildren"] = "Customer.CustomerProfile";
        if (tenants)
        {
            values["ApiAuth"] = "true";
            values["AuthProvider"] = "Local";
            values["TenantTable"] = "Tenant";
        }
        return ProjectSettings.FromValues(values);
    }

    private static async Task<string> Run(string template, TableModel table, ProjectSettings project)
    {
        var result = await Repo.Cache.RunAsync(Repo.Template(template), table, project);
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    [TestMethod]
    public void The_extension_is_one_editable_section_with_a_singular_heading_and_no_tenant_box()
    {
        var grid = ChildGrid.For(Customer(), Project(tenants: true)).Single();
        Assert.IsTrue(grid.IsExtension && grid.IsEditable && grid.UsesCards);
        Assert.AreEqual("Customer Profile", grid.Title);
        Assert.AreEqual("customerProfile", grid.JsonName);
        CollectionAssert.AreEqual(new[] { "Language", "MarketingOptIn" }, grid.EditColumns.Select(c => c.Name).ToArray());

        var unlisted = ChildGrid.For(Customer(), Project(listed: false)).Single();
        Assert.IsFalse(unlisted.IsExtension || unlisted.IsEditable);
    }

    [TestMethod]
    public async Task The_React_form_adds_one_section_and_sends_an_object_or_null_once_it_has_read_the_row()
    {
        string page = await Run("TSX_DetailMasterPage_v1.tt", Customer(), Project());
        Expect.Contains(page, "...(customerProfileRead ? { customerProfile: customerProfileRows[0] ?? null } : {})");
        Expect.Contains(page, "{customerProfileRows.length === 0 && <button type=\"button\" onClick={addCustomerProfile}>Add Customer Profile</button>}");
        Expect.Contains(page, "it('adds and removes the customer profile section in the form'");
    }

    [TestMethod]
    public async Task The_Angular_form_does_the_same()
    {
        string component = await Run("TS_DetailMasterComponent_v1.tt", Customer(), Project());
        Expect.Contains(component, "if (this.customerProfileRead) (row as unknown as Record<string, unknown>)['customerProfile'] = this.customerProfileRows[0] ?? null;");
        Expect.Contains(component, "*ngIf=\"customerProfileRows.length === 0\"");
    }

    [TestMethod]
    public async Task The_Blazor_form_does_the_same()
    {
        string page = await Run("BLZ_Page_v1.tt", Customer(), Project());
        Expect.Contains(page, "var children = new Dictionary<string, object?>();");
        Expect.Contains(page, "children[\"customerProfile\"] =");
        Expect.Contains(page, "private bool ");
    }

    [TestMethod]
    public async Task The_WinUI3_dialog_matches_the_stored_row_by_being_there_and_hides_Add_while_there_is_one()
    {
        string dialog = await Run("WinUI3_DetailMasterScreen_v1.tt", Customer(), Project());
        Expect.Contains(dialog, "FirstOrDefaultAsync();");
        Expect.Contains(dialog, "_add.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;");
        Expect.Contains(dialog, "Read = true;");
    }

    [TestMethod]
    public async Task The_ASP_NET_API_stamps_the_tenant_of_a_tenant_owned_extension()
    {
        Expect.Contains(await Run("API_Crud_v1.tt", Customer(), Project(tenants: true)), "new ExtensionRow<int, CustomerProfile>(\"customerProfile\", c => c.CustomerId, c => c.TenantId),");
        Expect.Contains(await CrudApiTests.Essential(("EditableChildren", "Customer.CustomerProfile"), ("ApiAuth", "true"), ("AuthProvider", "Local"), ("TenantTable", "Tenant")),
            "public sealed class ExtensionRow<TKey, TChild>(string name, Expression<Func<TChild, TKey>> key, Expression<Func<TChild, int>>? tenantOf = null) : ChildRows<TKey>");
    }

    [TestMethod]
    public async Task The_Python_and_Rust_routes_save_the_object_with_the_row()
    {
        var project = Project();
        RatePlan.Remember(new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Customer(), Profile()] }, project);
        Assert.HasCount(1, ExtensionSave.Of(Customer(), project, RatePlan.Remembered(project)));

        string python = await Run("PY_Routes_v1.tt", Customer(), project);
        Expect.Contains(python, "class CustomerWrite(CustomerSchema):");
        Expect.Contains(python, "customer_profile: dict[str, Any] | None = Field(None, alias=\"customerProfile\")");
        Expect.Contains(python, "save_children(session, row.customer_id, body)");
        Expect.Contains(python, "save_children(session, id, body)");

        string rust = await Run("RS_Routes_v1.tt", Customer(SqlDialect.Sqlite), project);
        Expect.Contains(rust, "async fn save_children(");
        Expect.Contains(rust, "repo::insert_in(&mut tx, &row)");
        Expect.Contains(rust, "repo::update_in(&mut tx, id, &row)");
        Expect.Contains(rust, "tx.commit().await?;");
    }

    private static ChildForeignKeyModel Contacts() => new()
    {
        ConstraintName = "FK_CustomerContact_Customer",
        ReferencingSchema = "dbo",
        ReferencingTable = "CustomerContact",
        ReferencingColumns = ["CustomerId"],
        ReferencedColumns = ["CustomerId"],
        ReferencingPrimaryKeyColumns = ["CustomerContactId"],
        ReferencingTableColumns = [.. ContactColumns()],
        ReferencingTableForeignKeys = [Sample.ForeignKey("CustomerId", "Customer", "CustomerId", "Name")],
    };

    private static ColumnModel[] ContactColumns() =>
    [
        Sample.Column("CustomerContactId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("CustomerId", SqlDbType.Int, ordinal: 2),
        Sample.Column("FullName", SqlDbType.VarChar, characters: 80, ordinal: 3),
    ];

    private static (TableModel Parent, ProjectSettings Project) WithContacts(params (string Name, string Value)[] more)
    {
        var parent = Sample.Table("Customer", [Sample.Column("CustomerId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1), Sample.Column("Name", SqlDbType.VarChar, characters: 100, ordinal: 2)],
            childForeignKeys: [Contacts()], dialect: SqlDialect.Sqlite);
        var contact = Sample.Table("CustomerContact", [.. ContactColumns()], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId", "Name")], dialect: SqlDialect.Sqlite);
        var values = more.ToDictionary(m => m.Name, m => m.Value);
        values["ProjectName"] = "Shop";
        values["EditableChildren"] = "Customer.CustomerContact";
        var project = ProjectSettings.FromValues(values);
        RatePlan.Remember(new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [parent, contact] }, project);
        return (parent, project);
    }

    [TestMethod]
    public async Task The_Python_and_Rust_routes_save_a_child_list_with_the_row()
    {
        var (parent, project) = WithContacts();

        string python = await Run("PY_Routes_v1.tt", parent, project);
        Expect.Contains(python, "customer_contacts: list[dict[str, Any]] | None = Field(None, alias=\"customerContacts\")");
        Expect.Contains(python, "is not one of this row's customerContacts.");
        Expect.Contains(python, "session.delete(row)");
        Expect.Contains(python, "save_children(session, id, body)");

        string rust = await Run("RS_Routes_v1.tt", parent, project);
        Expect.Contains(rust, "customer_contacts: Option<Vec<serde_json::Map<String, serde_json::Value>>>,");
        Expect.Contains(rust, "crate::repos::customer_contact::delete_in(tx, old.customer_contact_id).await?;");
        Expect.Contains(rust, "save_children(&mut tx, id, children).await?;");
        Expect.DoesNotContain(rust, "fn present<");
    }

    [TestMethod]
    public async Task A_child_with_a_rule_of_its_own_is_refused_by_the_Python_and_Rust_generators()
    {
        var (parent, project) = WithContacts(("SoftDeleteTables", "CustomerContact:FullName"), ("ApiAuth", "true"), ("AuthProvider", "Local"), ("GuardedColumns", "CustomerContact.FullName; Administrator"));
        var save = ChildListSave.Of(parent, project, RatePlan.Remembered(project)).Single();
        Assert.Contains("the Python and Rust APIs do not save such a list", save.Problem ?? "");

        foreach (string template in new[] { "PY_Routes_v1.tt", "RS_Routes_v1.tt" })
        {
            var result = await Repo.Cache.RunAsync(Repo.Template(template), parent, project);
            Assert.Contains("do not save such a list", string.Join(" | ", result.Errors));
        }
    }
}
