using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Tests.DataTypes;

/// <summary> A text column the database numbers from a sequence (an order number) is left out of the insert by the entity, so the sequence fills it. </summary>
[TestClass]
public class SequencedTextColumnTests
{
    private static TableModel Order(string? numberDefault) => Sample.Table("SalesOrder",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("OrderNumber", SqlDbType.VarChar, characters: 20, defaultSql: numberDefault, ordinal: 2),
        Sample.Column("Note", SqlDbType.VarChar, characters: 20, ordinal: 3)
    ]);

    private static ProjectSettings Project() => ProjectSettings.FromValues([new("ProjectName", "Acme")]);

    [TestMethod]
    public void A_number_from_a_sequence_is_generated_by_the_database_and_has_no_empty_initializer()
    {
        string body = EntityCode.Of(Order("('W'+CONVERT([varchar](18),NEXT VALUE FOR [dbo].[SalesOrderNumber]))"), Project()).Body;
        Expect.Contains(body, "[DatabaseGenerated(DatabaseGeneratedOption.Identity)]\n    public required string OrderNumber { get; set => field = string.IsNullOrWhiteSpace(value) ? null! : value; } = null!;\n");
        Expect.Contains(body, "public required string Note { get; set; } = \"\";");
    }

    [TestMethod]
    public void Any_other_default_leaves_the_column_as_it_was()
    {
        string body = EntityCode.Of(Order("('N/A')"), Project()).Body.ReplaceLineEndings("\n");
        Expect.Contains(body, "public required string OrderNumber { get; set; } = \"\";");
        Expect.DoesNotContain(body, "DatabaseGenerated");
    }
}
