using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> A time column gets a time box on every screen, not only a place in the API. </summary>
[TestClass]
public class TimeColumnTests
{
    private static TableModel StoreTable() => Sample.Table("Store", [
        Sample.Column("StoreId", System.Data.SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Code", System.Data.SqlDbType.VarChar, characters: 10, ordinal: 2),
        Sample.Column("OpensAt", System.Data.SqlDbType.Time, ordinal: 3)]);

    [TestMethod]
    [DataRow("TSX_Page_v1.tt", "type=\"time\"")]
    [DataRow("TS_Component_v1.tt", "type=\"time\"")]
    [DataRow("BLZ_Page_v1.tt", "type=\"time\"")]
    [DataRow("WinUI3_DetailScreen_v1.tt", "<TimePicker Header=\"Opens At\"")]
    [DataRow("UNO_DetailScreen_v1.tt", "<TimePicker Header=\"Opens At\"")]
    public async Task The_form_of_a_table_with_a_time_column_has_a_time_box(string template, string box)
    {
        var result = await Repo.Cache.RunAsync(Repo.Template(template), StoreTable(), ProjectSettings.FromValues([new("ProjectName", "Acme")]));

        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        Expect.Contains(result.GeneratedText!, box);
    }
}
