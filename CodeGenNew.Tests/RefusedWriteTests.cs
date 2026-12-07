using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests;

[TestClass]
public sealed class RefusedWriteTests
{
    [TestMethod]
    [DataRow("SqlServer", "ForeignKeyViolation when database.Message.Contains(CheckMessageMark, StringComparison.Ordinal) => Constraint.Check,")]
    [DataRow("PostgreSql", "CheckViolation => Constraint.Check,")]
    [DataRow("MySql", "CheckViolation or MariaDbCheckViolation => Constraint.Check,")]
    [DataRow("Sqlite", "CheckConstraint => Constraint.Check,")]
    public async Task A_broken_CHECK_is_not_answered_as_a_missing_row(string dialect, string arm)
    {
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["DatabaseProvider"] = dialect });
        var result = await Repo.Cache.RunAsync(Repo.Template("API_EssentialProgram_v1.tt"), project);
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        Expect.Contains(result.GeneratedText!, arm);
        Expect.Contains(result.GeneratedText!, ProblemTypes.RuleBroken);
    }

    [TestMethod]
    public void A_clone_makes_up_no_value_for_a_column_limited_to_listed_values()
    {
        var scheme = Sample.Column("SchemeCode", SqlDbType.VarChar, characters: 20, ordinal: 2, inUniqueIndex: true, choices: ["sku", "gtin"]);
        var table = Sample.Table("ItemIdentifier",
        [
            Sample.Column("ItemIdentifierId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            scheme,
            Sample.Column("Value", SqlDbType.VarChar, characters: 3, ordinal: 3, inUniqueIndex: true)
        ]);

        CollectionAssert.AreEqual(new[] { "Value" }, CloneShape.SuggestedColumns(table).Select(c => c.Name).ToArray());
    }
}
