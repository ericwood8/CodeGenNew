using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Shapes;

/// <summary> A table named in NoDeleteTables: the API refuses a delete and the React screens have no Delete button. </summary>
[TestClass]
public class NoDeleteTableTests
{
    private const string Button = ">Delete</button>";

    private static TableModel Status() => Sample.Table("Carrier",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Code", SqlDbType.NVarChar, characters: 30, ordinal: 2),
        Sample.Column("Title", SqlDbType.NVarChar, characters: 60, ordinal: 3),
        Sample.Column("IsActive", SqlDbType.Bit, ordinal: 4),
        Sample.Column("SortOrder", SqlDbType.Int, ordinal: 5)
    ], dialect: SqlDialect.Sqlite);

    private static async Task<string> Render(string template, bool noDelete)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Acme", ["DatabaseProvider"] = "Sqlite", ["AccessMode"] = "Ef" };
        if (noDelete)
            values["NoDeleteTables"] = "Carrier";
        var result = await Repo.Cache.RunAsync(Repo.Template(template), Status(), ProjectSettings.FromValues(values));
        Assert.IsTrue(result.Success, template + ": " + string.Join(" | ", result.Errors));
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    [TestMethod]
    public async Task The_api_refuses_a_delete_only_for_a_listed_table()
    {
        Expect.Contains(await Render("API_Crud_v1.tt", noDelete: true), "statusCode: 405, type: \"/problems/delete-off\"");
        Expect.DoesNotContain(await Render("API_Crud_v1.tt", noDelete: false), "BeforeDeleteAsync");
    }

    [TestMethod]
    public async Task The_react_list_page_has_no_delete_code_for_a_listed_table()
    {
        string page = await Render("TSX_Page_v1.tt", noDelete: true);
        Expect.DoesNotContain(page, Button);
        Expect.DoesNotContain(page, ".delete(");
        Expect.DoesNotContain(page, "useOptimistic");
        Expect.Contains(await Render("TSX_Page_v1.tt", noDelete: false), Button);
    }

    [TestMethod]
    public async Task The_generated_api_test_expects_the_row_to_stay()
    {
        Expect.Contains(await Render("API_Test_v1.tt", noDelete: true), "rows of this table are never removed");
        Expect.Contains(await Render("API_Test_v1.tt", noDelete: false), "the removed row is gone");
    }
}
