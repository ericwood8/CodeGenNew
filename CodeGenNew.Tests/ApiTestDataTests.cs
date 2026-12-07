using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Tests;

/// <summary> The values a generated API test sends must be ones a database that already holds rows takes. </summary>
[TestClass]
public sealed class ApiTestDataTests
{
    private static readonly ProjectSettings Project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop" });

    private static ColumnModel Id() => Sample.Column("LegId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ForeignKeyModel Link(string column, string parent) => new()
    {
        ConstraintName = "FK_Leg_" + column,
        ReferencingColumns = [column],
        ReferencedSchema = "dbo",
        ReferencedTable = parent,
        ReferencedColumns = [parent + "Id"],
        ReferencedDisplayColumns = ["Name"]
    };

    [TestMethod]
    public void A_number_in_a_unique_index_is_drawn_fresh()
    {
        var table = Sample.Table("Leg",
            [Id(), Sample.Column("TripId", SqlDbType.Int, ordinal: 2), Sample.Column("LegNo", SqlDbType.Int, ordinal: 3)],
            [Link("TripId", "Trip")], indexes: [new IndexModel("UQ_Leg", true, ["TripId", "LegNo"])]);

        var data = new ApiTestData(table, Project);

        Expect.Contains(data.Value(table.Columns[2])!, "ApiFixture.NewKey(");
        Assert.IsFalse(data.NeedsUnusedParent(table.Columns[1]));
    }

    [TestMethod]
    public void A_unique_index_of_links_only_takes_a_parent_no_row_points_at()
    {
        var table = Sample.Table("Leg", [Id(), Sample.Column("TripId", SqlDbType.Int, ordinal: 2)],
            [Link("TripId", "Trip")], indexes: [new IndexModel("UQ_Leg", true, ["TripId"])]);

        Assert.IsTrue(new ApiTestData(table, Project).NeedsUnusedParent(table.Columns[1]));
    }

    [TestMethod]
    [DataRow("([TotalAmount]=([NetAmount]+[TaxAmount]))", "2")]
    [DataRow("CHECK ((total_amount = ((net_amount - tax_amount) + net_amount)))", "1")]
    public void A_total_a_check_works_out_is_the_sum_of_its_parts(string definition, string expected)
    {
        bool snake = definition.Contains('_');
        var total = Sample.Column(snake ? "total_amount" : "TotalAmount", SqlDbType.Decimal, precision: 10, scale: 2, ordinal: 2);
        var table = Sample.Table("Leg",
            [Id(), total,
             Sample.Column(snake ? "net_amount" : "NetAmount", SqlDbType.Decimal, precision: 10, scale: 2, ordinal: 3),
             Sample.Column(snake ? "tax_amount" : "TaxAmount", SqlDbType.Decimal, precision: 10, scale: 2, ordinal: 4)],
            checks: [new CheckConstraintModel("CK_Leg", definition)]);

        Assert.AreEqual(expected, new ApiTestData(table, Project).Value(total));
    }

    [TestMethod]
    public void A_column_checked_for_JSON_holds_JSON()
    {
        var data = Sample.Column("DataJson", SqlDbType.NVarChar, characters: 200, ordinal: 2);
        var table = Sample.Table("Leg", [Id(), data], checks: [new CheckConstraintModel("CK_Leg", "(isjson([DataJson])=(1))")]);

        Assert.AreEqual("\"{}\"", new ApiTestData(table, Project).Value(data));
    }

    [TestMethod]
    [DataRow("([QuantityRejected]=(0) OR [RejectReason] IS NOT NULL)")]
    [DataRow("([OtherId] IS NULL AND [RejectReason] IS NOT NULL OR [OtherId] IS NOT NULL AND [RejectReason] IS NULL)")]
    public void A_value_a_check_asks_for_is_sent_though_the_column_may_be_null(string definition)
    {
        var reason = Sample.Column("RejectReason", SqlDbType.NVarChar, characters: 50, nullable: true, ordinal: 3);
        var other = Sample.Column("OtherId", SqlDbType.Int, nullable: true, ordinal: 4);
        var table = Sample.Table("Leg", [Id(), Sample.Column("QuantityRejected", SqlDbType.Int, ordinal: 2), reason, other],
            checks: [new CheckConstraintModel("CK_Leg", definition)]);

        // of two columns that cannot both be set, one is sent
        Assert.AreEqual(1, new ApiTestData(table, Project).AlsoSent.Count);
    }

    [TestMethod]
    public void The_second_of_two_links_that_must_differ_takes_another_row()
    {
        var table = Sample.Table("Leg",
            [Id(), Sample.Column("FromId", SqlDbType.Int, ordinal: 2), Sample.Column("ToId", SqlDbType.Int, ordinal: 3)],
            [Link("FromId", "Place"), Link("ToId", "Place")], checks: [new CheckConstraintModel("CK_Leg", "([FromId]<>[ToId])")]);

        var data = new ApiTestData(table, Project);

        Assert.IsTrue(data.NeedsOtherRow(table.Columns[2]));
        Assert.IsFalse(data.NeedsOtherRow(table.Columns[1]));
    }
}
