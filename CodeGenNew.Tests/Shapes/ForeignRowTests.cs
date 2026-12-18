using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.References;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Shapes;

/// <summary> A foreign key may only name a row the caller can see: which keys are checked, and the context's check. </summary>
[TestClass]
public class ForeignRowTests
{
    private static TableModel Tenant() => Sample.Table("Tenant",
    [
        Sample.Column("TenantId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Name", SqlDbType.VarChar, characters: 60, ordinal: 2),
    ], []);

    private static TableModel Section() => Sample.Table("Section",
    [
        Sample.Column("SectionId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("TenantId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Name", SqlDbType.VarChar, characters: 60, ordinal: 3),
    ], [Sample.ForeignKey("TenantId", "Tenant", "TenantId")]);

    private static TableModel Note() => Sample.Table("Note",
    [
        Sample.Column("NoteId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("EmployeeId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Title", SqlDbType.VarChar, characters: 60, ordinal: 3),
    ], []);

    private static TableModel Ticket() => Sample.Table("Ticket",
    [
        Sample.Column("TicketId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("TenantId", SqlDbType.Int, ordinal: 2),
        Sample.Column("SectionId", SqlDbType.Int, ordinal: 3),
        Sample.Column("NoteId", SqlDbType.Int, nullable: true, ordinal: 4),
    ], [Sample.ForeignKey("TenantId", "Tenant", "TenantId"), Sample.ForeignKey("SectionId", "Section", "SectionId"), Sample.ForeignKey("NoteId", "Note", "NoteId")]);

    private static DatabaseModel Database() => new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Tenant(), Section(), Note(), Ticket()] };

    private static ProjectSettings Project(bool auth = true) => ProjectSettings.FromValues(new Dictionary<string, string>
        { ["ProjectName"] = "Shop", ["ApiAuth"] = auth ? "true" : "false", ["TenantTable"] = "Tenant", ["OwnedTables"] = "Note", ["AccessMode"] = "Ef" });

    [TestMethod]
    public void Keys_to_tenant_and_owner_limited_parents_are_checked_and_the_tables_own_tenant_is_not()
    {
        var database = Database();
        var ticket = database.Tables.Single(t => t.TableName == "Ticket");
        var rows = ForeignRowPlan.For(ticket, Project(), database);
        CollectionAssert.AreEqual(new[] { "SectionId", "NoteId" }, rows.Select(r => r.Column.Name).ToArray());
        Assert.IsTrue(rows[0].TenantLimited && !rows[0].OwnerLimited);
        Assert.IsTrue(rows[1].OwnerLimited && !rows[1].TenantLimited);
        Assert.IsTrue(ForeignRowPlan.NeedsTenantCase(ticket, Project(), database));
        Assert.HasCount(0, ForeignRowPlan.For(ticket, Project(auth: false), database));
    }

    [TestMethod]
    public void A_membership_row_may_name_a_person_who_works_here_or_nowhere_yet()
    {
        var employee = Sample.Table("Employee",
        [
            Sample.Column("EmployeeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("Login", SqlDbType.VarChar, characters: 30, ordinal: 2),
            Sample.Column("PasswordHash", SqlDbType.VarChar, characters: 200, ordinal: 3),
            Sample.Column("IsAdministrator", SqlDbType.Bit, ordinal: 4),
        ], []);
        var membership = Sample.Table("EmployeeTenant",
        [
            Sample.Column("EmployeeTenantId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("EmployeeId", SqlDbType.Int, ordinal: 2),
            Sample.Column("TenantId", SqlDbType.Int, ordinal: 3),
        ], [Sample.ForeignKey("EmployeeId", "Employee", "EmployeeId"), Sample.ForeignKey("TenantId", "Tenant", "TenantId")]);
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Tenant(), employee, membership] };
        var project = ProjectSettings.FromValues(new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["ApiAuth"] = "true", ["AuthProvider"] = "Local", ["TenantTable"] = "Tenant", ["TenantMembership"] = "EmployeeTenant:EmployeeId:TenantId",
            ["UserTable"] = "Employee", ["UserNameColumn"] = "Login", ["PasswordHashColumn"] = "PasswordHash", ["AccessMode"] = "Ef",
        });
        var row = ForeignRowPlan.For(membership, project, database).Single();
        Assert.IsTrue(row.Joining);
        string statement = ForeignRowStatements.Tenant(row, project, DialectInfo.For(SqlDialect.Sqlite), ":id", ":scope")!;
        StringAssert.Contains(statement, "OR NOT EXISTS");
        StringAssert.Contains(statement, "p.\"IsAdministrator\" <> 1", "an administrator of no tenant is a platform administrator and is not taken on");
        StringAssert.Contains(ForeignRowContext.Members(database.Tables, project, database, tenancy: true), "m.TenantId == CurrentTenantId) || !Set<EmployeeTenant>()");
        StringAssert.Contains(ForeignRowContext.Members(database.Tables, project, database, tenancy: true), "&& p.IsAdministrator != true");
    }

    [TestMethod]
    public void The_context_checks_a_new_or_changed_key_and_the_statements_count_the_parent()
    {
        var database = Database();
        var project = Project();
        string members = ForeignRowContext.Members(database.Tables, project, database, tenancy: true);
        Assert.IsTrue(ForeignRowContext.Checks(members));
        StringAssert.Contains(members, "case Ticket _:");
        StringAssert.Contains(members, "public IReadOnlyCollection<int>? VisibleOwners");
        StringAssert.Contains(members, ForeignRowWords.Detail("ticket"));
        var rows = ForeignRowPlan.For(database.Tables.Single(t => t.TableName == "Ticket"), project, database);
        var di = DialectInfo.For(SqlDialect.Sqlite);
        StringAssert.Contains(ForeignRowStatements.Tenant(rows[0], project, di, ":id", ":scope")!, "p.\"TenantId\" = :scope");
        StringAssert.Contains(ForeignRowStatements.Owner(rows[1], project, di, ":id", ":scope")!, "p.\"EmployeeId\" = :scope");
        Assert.IsNull(ForeignRowStatements.Owner(rows[0], project, di, ":id", ":scope"));
    }
}
