using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Tests.Shapes;

/// <summary> Checks between two columns say a sentence before the database refuses; SortedTables gives a row its place in a group. </summary>
[TestClass]
public class RowRuleAndSortedTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    private static TableModel Message(string check) => Sample.Table("Message",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("CustomerUserId", SqlDbType.Int, nullable: true, ordinal: 2),
        Sample.Column("SalesPersonId", SqlDbType.Int, nullable: true, ordinal: 3)
    ], checks: [new CheckConstraintModel("CK_Message_Author", check)]);

    [TestMethod]
    [DataRow("((CustomerUserId IS NOT NULL AND SalesPersonId IS NULL) OR (CustomerUserId IS NULL AND SalesPersonId IS NOT NULL))")]
    [DataRow("(([CustomerUserId] IS NULL AND [SalesPersonId] IS NOT NULL) OR ([CustomerUserId] IS NOT NULL AND [SalesPersonId] IS NULL))")]
    public void Exactly_one_of_two_optional_columns_is_a_rule(string check)
    {
        var rule = RowRules.For(Message(check)).Single();

        Assert.AreEqual(RowRuleKind.ExactlyOne, rule.Kind);
        StringAssert.Contains(rule.Message, "either");
    }

    [TestMethod]
    public void Two_columns_that_must_differ_are_a_rule()
    {
        var rule = RowRules.For(Message("([SalesPersonId]<>[CustomerUserId])")).Single();

        Assert.AreEqual(RowRuleKind.Different, rule.Kind);
        StringAssert.Contains(rule.Message, "must be different");
    }

    [TestMethod]
    public void An_expiry_month_and_year_must_not_be_in_the_past()
    {
        var card = Sample.Table("Card",
        [
            Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("ExpiryMonth", SqlDbType.TinyInt, ordinal: 2),
            Sample.Column("ExpiryYear", SqlDbType.SmallInt, ordinal: 3)
        ]);

        var rule = RowRules.For(card).Single();

        Assert.AreEqual(RowRuleKind.NotPastMonth, rule.Kind);
        Assert.AreEqual("ExpiryMonth", rule.First.Name);
        StringAssert.Contains(rule.Message, "must not be in the past");
    }

    [TestMethod]
    public void Another_check_is_not_a_row_rule()
    {
        Assert.AreEqual(0, RowRules.For(Message("([SalesPersonId]>(0))")).Count);
    }

    private static TableModel Value() => Sample.Table("Value",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ProductId", SqlDbType.Int, ordinal: 2),
        Sample.Column("SortOrder", SqlDbType.Int, ordinal: 3)
    ]);

    [TestMethod]
    public void A_listed_table_has_a_sorted_shape()
    {
        var shape = SortedRowPlan.For(Value(), Project(("SortedTables", "Value:SortOrder:ProductId")));

        Assert.IsNotNull(shape);
        Assert.AreEqual("SortOrder", shape.Sort.Name);
        Assert.AreEqual("ProductId", shape.Groups.Single().Name);
        Assert.IsNull(SortedRowPlan.For(Value(), Project()));
    }

    [TestMethod]
    public void A_hidden_entry_keeps_the_column_off_the_form()
    {
        var project = Project(("SortedTables", "Value:SortOrder:ProductId:hidden"));
        var table = Value();

        Assert.IsTrue(SortedRowPlan.IsHiddenColumn(table, project, table.Columns.Single(c => c.Name == "SortOrder")));
        Assert.IsFalse(SortedRowPlan.IsHiddenColumn(table, project, table.Columns.Single(c => c.Name == "ProductId")));
    }

    [TestMethod]
    public void A_table_without_a_group_column_is_a_problem()
    {
        StringAssert.Contains(SortedRowPlan.Problem(Value(), Project(("SortedTables", "Value")))!, "group column");
    }
}

/// <summary> An asset table with a required parent is made by the form first and given its file after. </summary>
[TestClass]
public class AssetWithParentTests
{
    private static TableModel Image() => Sample.Table("ProductImage",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ProductId", SqlDbType.Int, ordinal: 2),
        Sample.Column("StorageKey", SqlDbType.VarChar, characters: 100, ordinal: 3),
        Sample.Column("FileName", SqlDbType.NVarChar, characters: 260, ordinal: 4),
        Sample.Column("MimeType", SqlDbType.VarChar, characters: 100, nullable: true, ordinal: 5),
        Sample.Column("SizeBytes", SqlDbType.BigInt, ordinal: 6)
    ]);

    private static ProjectSettings Project(string stacks) =>
        ProjectSettings.FromValues([new("ProjectName", "Acme"), new("AssetTables", "ProductImage"), new("Stacks", stacks)]);

    [TestMethod]
    public void A_required_parent_means_the_form_makes_the_row_in_an_api_and_react_project()
    {
        var shape = CodeGenNew.Core.Content.AssetPlan.For(Image(), Project("Api,React"));

        Assert.IsNotNull(shape);
        Assert.IsFalse(shape.CreatesRows);
    }

    [TestMethod]
    public void Another_stack_still_refuses_it()
    {
        StringAssert.Contains(CodeGenNew.Core.Content.AssetPlan.Problem(Image(), Project("Api,React,Angular"))!, "ProductId");
    }
}
