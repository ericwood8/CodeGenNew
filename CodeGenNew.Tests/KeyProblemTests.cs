using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> The sentence the templates give for a table with no single usable primary key. </summary>
[TestClass]
public class KeyProblemTests
{
    private static TableModel Table(params string[] keys) =>
        Sample.Table("Thing", keys.Select((k, i) => Sample.Column(k, SqlDbType.Int, primaryKey: true, ordinal: i + 1)).ToList(), []);

    [TestMethod]
    public void It_names_the_template_the_table_and_what_the_key_is()
    {
        var none = Table();
        Assert.AreEqual("TSX_Page needs a table with a single int, uniqueidentifier or text primary key (the routes take the id as {id:int}, {id:guid} or {id}), but [dbo].[Thing] has none.",
            KeyProblem.Text("TSX_Page", none, null, KeyProblem.Reader.Routes));
        var two = Table("A", "B");
        Assert.AreEqual("WinUI3_MasterScreen needs a table with a single int, uniqueidentifier or text primary key (CS_Repo's GenericRepo<T, TKey> takes it as the id), but [dbo].[Thing] has a composite primary key.",
            KeyProblem.Text("WinUI3_MasterScreen", two, null, KeyProblem.Reader.Repository));
        var one = Table("A");
        StringAssert.EndsWith(KeyProblem.Text("WinUI3_SingleRowScreen", one, one.PrimaryKeyColumns[0]), "has a int primary key.");
    }
}
