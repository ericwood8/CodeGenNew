using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Tests.DataTypes;

/// <summary> A person may leave a database numbered column blank on a new row. </summary>
[TestClass]
public class SequencedFormTests
{
    private static TableModel Order() => Sample.Table("SalesOrder",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("OrderNumber", SqlDbType.VarChar, characters: 20, defaultSql: "('W'+CONVERT([varchar](18),NEXT VALUE FOR [dbo].[SalesOrderNumber]))", ordinal: 2)
    ]);

    private static ProjectSettings Project(string stacks = "Api,React") => ProjectSettings.FromValues([new("ProjectName", "Acme"), new("Stacks", stacks)]);

    [TestMethod]
    [DataRow("Api,React", false)]
    [DataRow("Python,React", true)]
    public void The_form_requires_the_number_only_where_the_api_cannot_leave_it_out(string stacks, bool required)
    {
        var table = Order();
        var form = FormModel.For(table, Project(stacks));

        Assert.AreEqual(required, form.IsRequired(table.Columns[1]));
    }

    [TestMethod]
    public void A_blank_from_a_form_reaches_the_database_as_none_given() =>
        Expect.Contains(EntityCode.Of(Order(), Project()).Body, "set => field = string.IsNullOrWhiteSpace(value) ? null! : value;");

    [TestMethod]
    public async Task The_validator_asks_for_the_number_of_a_stored_row_only()
    {
        var result = await Repo.Cache.RunAsync(Repo.Template("CS_Validator_v1.tt"), Order(), Project());

        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        Expect.Contains(result.GeneratedText!, "RuleFor(x => x.OrderNumber).NotEmpty().When(x => x.Id != 0)");
    }

    [TestMethod]
    public void The_box_of_an_uploaded_file_is_one_line_even_when_it_is_plain_text()
    {
        var table = Sample.Table("Slide",
        [
            Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("ImageUrl", SqlDbType.NVarChar, characters: 500, ordinal: 2)
        ]);
        var project = ProjectSettings.FromValues([new("ProjectName", "Acme"), new("PlainTextColumns", "Slide.ImageUrl"), new("UploadUrlColumns", "Slide.ImageUrl")]);

        Assert.IsFalse(FormModel.For(table, project).IsMultilineBox(table.Columns[1]));
    }
}
