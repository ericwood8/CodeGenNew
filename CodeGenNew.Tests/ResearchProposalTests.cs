using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Generation;
using static CodeGenNew.Tests.Sample;

namespace CodeGenNew.Tests;

/// <summary> The display column a drop-down shows, the columns a grid starts with, and the stacks Generate All writes the essentials of without being asked. </summary>
[TestClass]
public class ResearchProposalTests
{
    private static ColumnModel Ranked(ColumnModel c, int? rank) => new()
    {
        Name = c.Name, QuotedName = c.QuotedName, SqlType = c.SqlType, SqlTypeDeclaration = c.SqlTypeDeclaration, IsNullable = c.IsNullable, IsPrimaryKey = c.IsPrimaryKey, IsIdentity = c.IsIdentity,
        MaxLength = c.MaxLength, OrdinalPosition = c.OrdinalPosition, DisplayRank = rank
    };

    [TestMethod]
    public void A_name_comes_before_a_number_whatever_the_column_order()
    {
        var number = Ranked(Column("AccountNumber", SqlDbType.VarChar, characters: 20, ordinal: 2), 10);
        var name = Ranked(Column("CustomerName", SqlDbType.VarChar, characters: 60, ordinal: 3), 3);
        var chosen = new List<ColumnModel> { Column("CustomerId", SqlDbType.Int, primaryKey: true, ordinal: 1), number, name }.SelectDisplayColumns([]);

        CollectionAssert.AreEqual(new[] { "CustomerName", "AccountNumber" }, chosen.Select(c => c.Name).ToArray());
    }

    [TestMethod]
    public void The_column_that_names_a_row_starts_in_the_grid_even_when_it_is_long()
    {
        var description = Column("ItemDescription", SqlDbType.VarChar, characters: 255, ordinal: 3);
        var columns = new List<ColumnModel>
        {
            Column("ItemNumber", SqlDbType.VarChar, characters: 50, ordinal: 2), description,
            Column("Upc", SqlDbType.VarChar, characters: 20, ordinal: 4), Column("ListPrice", SqlDbType.Decimal, precision: 10, scale: 2, ordinal: 5)
        };

        CollectionAssert.DoesNotContain(GridColumns.For(columns).Select(c => c.Name).ToList(), "ItemDescription", "a 255-character text is multi-line");
        CollectionAssert.AreEqual(new[] { "ItemNumber", "ItemDescription", "Upc", "ListPrice" }, GridColumns.For(columns, display: description).Select(c => c.Name).ToArray());
    }

    [TestMethod]
    public void A_stack_folder_without_its_project_file_needs_the_essentials()
    {
        using var folder = new TempFolder();
        var project = ProjectSettings.FromValues([new("ProjectName", "Shop"), new("OutputReact", "frontend")]);
        folder.File("Shop.Api/Shop.Api.csproj", "<Project />");
        folder.File("frontend/src/pages/CustomerPage.tsx", "// a table's page, but no package.json");

        CollectionAssert.AreEqual(new[] { "React", "Python" }, ProjectFolders.WithoutProject(folder.Path, project, ["Api", "React", "Python"]));
    }
}

[TestClass]
public class ColumnDefaultTests
{
    private static ColumnDefault? Of(SqlDbType type, string? sql, SqlDialect dialect = SqlDialect.SqlServer, bool nullable = false) =>
        ColumnDefault.Of(Column("Value", type, nullable: nullable, characters: 20, precision: 10, scale: 2, defaultSql: sql), dialect);

    [TestMethod]
    public void Plain_numbers_texts_and_now_are_read_from_each_database()
    {
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Number, "1"), Of(SqlDbType.Int, "((1))"));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Text, "draft"), Of(SqlDbType.VarChar, "('draft')"));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Text, "it's"), Of(SqlDbType.NVarChar, "(N'it''s')"));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Today, ""), Of(SqlDbType.DateTime, "(getdate())"));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Today, ""), Of(SqlDbType.Date, "(CONVERT([date],getdate()))"));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Text, "draft"), Of(SqlDbType.VarChar, "'draft'::character varying", SqlDialect.PostgreSql));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Number, "0"), Of(SqlDbType.Decimal, "'0'::numeric", SqlDialect.PostgreSql));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Today, ""), Of(SqlDbType.DateTime, "now()", SqlDialect.PostgreSql));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Text, "en"), Of(SqlDbType.VarChar, "en", SqlDialect.MySql));
        Assert.AreEqual(new ColumnDefault(ColumnDefaultKind.Today, ""), Of(SqlDbType.DateTime, "CURRENT_TIMESTAMP", SqlDialect.MySql));
    }

    [TestMethod]
    public void An_expression_or_a_new_id_is_not_a_default_a_form_can_show()
    {
        Assert.IsNull(Of(SqlDbType.UniqueIdentifier, "(newid())"));
        Assert.IsNull(Of(SqlDbType.Int, "(NEXT VALUE FOR [dbo].[Seq])"));
        Assert.IsNull(Of(SqlDbType.DateTime, "(dateadd(day,(30),getdate()))"));
        Assert.IsNull(Of(SqlDbType.VarChar, "(suser_sname())"));
        Assert.IsNull(Of(SqlDbType.Int, null));
    }

    [TestMethod]
    public void The_value_is_written_for_each_language()
    {
        var money = Column("Price", SqlDbType.Decimal, precision: 10, scale: 2, defaultSql: "((2.5))");
        var declared = ColumnDefault.Of(money, SqlDialect.SqlServer)!;
        Assert.AreEqual("2.5", declared.TypeScript);
        Assert.AreEqual("2.5m", declared.CSharp(money));
        Assert.AreEqual("'draft'", Of(SqlDbType.VarChar, "('draft')")!.TypeScript);
        Assert.AreEqual(FormModel.TodayTypeScript, Of(SqlDbType.DateTime, "(getdate())")!.TypeScript);
    }
}
