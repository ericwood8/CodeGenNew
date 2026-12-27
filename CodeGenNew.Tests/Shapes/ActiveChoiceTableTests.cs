using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Shapes;

/// <summary> A table named in ActiveChoiceTables: the React drop-downs that point at it offer only its active rows and the one the form holds. </summary>
[TestClass]
public class ActiveChoiceTableTests
{
    private const string Import = "import { activeChoices } from '../components/activeChoices';";

    private static TableModel Order() => Sample.Table("Shipping",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Title", SqlDbType.NVarChar, characters: 60, ordinal: 2),
        Sample.Column("CarrierId", SqlDbType.Int, ordinal: 3)
    ], [Sample.ForeignKey("CarrierId", "Carrier", "CarrierId", "Name")], dialect: SqlDialect.Sqlite);

    private static async Task<string> Render(bool listed)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Acme", ["DatabaseProvider"] = "Sqlite" };
        if (listed)
            values["ActiveChoiceTables"] = "Carrier";
        var result = await Repo.Cache.RunAsync(Repo.Template("TSX_Page_v1.tt"), Order(), ProjectSettings.FromValues(values));
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    [TestMethod]
    public async Task The_drop_down_of_a_listed_table_offers_the_active_rows_and_the_one_held()
    {
        string page = await Render(listed: true);
        Expect.Contains(page, Import);
        Expect.Contains(page, "{activeChoices(carriers, (p) => p.id === selectedRow.carrierId).map((p) => (");
        Expect.DoesNotContain(await Render(listed: false), "activeChoices");
    }

    [TestMethod]
    public void The_api_checks_a_column_that_points_at_a_listed_table_with_an_is_active_column()
    {
        var carrier = Sample.Table("Carrier",
        [
            Sample.Column("CarrierId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("Title", SqlDbType.NVarChar, characters: 40, ordinal: 2),
            Sample.Column("IsActive", SqlDbType.Bit, ordinal: 3)
        ], dialect: SqlDialect.Sqlite);
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [carrier, Order()] };
        var listed = ProjectSettings.FromValues(new Dictionary<string, string> { ["ActiveChoiceTables"] = "Carrier" });

        var choices = ActiveChoiceWriter.Choices(database, listed);
        Assert.AreEqual(1, choices.Count);
        string code = ActiveChoiceWriter.CSharp(choices);
        Expect.Contains(code, "(typeof(Shipping), \"CarrierId\", \"carrier\", (db, key, stop) => db.Set<Carrier>().AsNoTracking().AnyAsync(r => r.CarrierId == (int)key && r.IsActive == false, stop)),");
        Expect.Contains(code, "\"/problems/inactive-choice\"");
        Assert.AreEqual(0, ActiveChoiceWriter.Choices(database, ProjectSettings.FromValues(new Dictionary<string, string>())).Count);
    }
}
