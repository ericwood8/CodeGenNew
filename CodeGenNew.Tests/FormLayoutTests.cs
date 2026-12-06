using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> Fields that belong together share a line: a minimum and a maximum, wherever the word stands in the name. </summary>
[TestClass]
public class FormLayoutTests
{
    private static ProjectSettings Project() =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Acme" });

    private static TableModel Cargo() => Sample.Table("Cargo",
    [
        Sample.Column("CargoId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Label", SqlDbType.NVarChar, characters: 40, ordinal: 2),
        Sample.Column("StorageTempMinC", SqlDbType.Decimal, nullable: true, precision: 5, scale: 1, ordinal: 3),
        Sample.Column("Note", SqlDbType.NVarChar, characters: 40, nullable: true, ordinal: 4),
        Sample.Column("StorageTempMaxC", SqlDbType.Decimal, nullable: true, precision: 5, scale: 1, ordinal: 5),
        Sample.Column("SpeedMax", SqlDbType.Int, nullable: true, ordinal: 6),
        Sample.Column("SpeedMin", SqlDbType.Int, nullable: true, ordinal: 7),
        Sample.Column("MinFico", SqlDbType.Int, nullable: true, ordinal: 8),
        Sample.Column("MaxFico", SqlDbType.Int, nullable: true, ordinal: 9),
        Sample.Column("MinimumMargin", SqlDbType.Decimal, nullable: true, precision: 9, scale: 2, ordinal: 10),
        Sample.Column("MaximumDiscount", SqlDbType.Decimal, nullable: true, precision: 9, scale: 2, ordinal: 11),
        Sample.Column("FirstName", SqlDbType.NVarChar, characters: 40, nullable: true, ordinal: 12),
        Sample.Column("LastName", SqlDbType.NVarChar, characters: 40, nullable: true, ordinal: 13)
    ]);

    private static string Names(IEnumerable<ColumnModel> columns) => string.Join(",", columns.Select(c => c.Name));

    [TestMethod]
    public void A_minimum_and_a_maximum_pair_up_wherever_the_word_stands_in_the_name()
    {
        var form = FormModel.For(Cargo(), Project());

        var pairs = FormLayout.Pairs(form, form.Columns);

        CollectionAssert.AreEqual(new[] { "StorageTempMinC+StorageTempMaxC", "SpeedMin+SpeedMax", "MinFico+MaxFico" },
            pairs.Select(p => p.Low.Name + "+" + p.High.Name).ToArray());
    }

    [TestMethod]
    public void Columns_whose_other_words_differ_or_that_are_not_numbers_or_dates_are_not_paired()
    {
        var form = FormModel.For(Cargo(), Project());

        var paired = FormLayout.Pairs(form, form.Columns).SelectMany(p => new[] { p.Low.Name, p.High.Name }).ToList();

        CollectionAssert.DoesNotContain(paired, "MinimumMargin");
        CollectionAssert.DoesNotContain(paired, "MaximumDiscount");
        CollectionAssert.DoesNotContain(paired, "FirstName");
        CollectionAssert.DoesNotContain(paired, "LastName");
    }

    [TestMethod]
    public void A_pair_is_written_as_two_neighbours_low_first_and_the_other_columns_keep_their_order()
    {
        var form = FormModel.For(Cargo(), Project());

        var together = FormLayout.Together(form.Columns, FormLayout.Pairs(form, form.Columns));

        Assert.AreEqual("Label,StorageTempMinC,StorageTempMaxC,Note,SpeedMin,SpeedMax,MinFico,MaxFico,MinimumMargin,MaximumDiscount,FirstName,LastName", Names(together));
    }

    [TestMethod]
    public void The_desktop_lines_put_the_same_pairs_on_one_line()
    {
        var form = FormModel.For(Cargo(), Project());

        var lines = FormLayout.For(form, form.Columns).Select(l => Names(l.Columns)).ToList();

        CollectionAssert.Contains(lines, "StorageTempMinC,StorageTempMaxC");
        CollectionAssert.Contains(lines, "SpeedMin,SpeedMax");
        CollectionAssert.Contains(lines, "MinFico,MaxFico");
        CollectionAssert.Contains(lines, "MinimumMargin");
    }

    [TestMethod]
    public async Task Each_web_front_end_wraps_a_pair_in_a_line_and_styles_it()
    {
        var table = Sample.Table("Cargo",
        [
            Sample.Column("CargoId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("Label", SqlDbType.NVarChar, characters: 40, ordinal: 2),
            Sample.Column("StorageTempMinC", SqlDbType.Decimal, nullable: true, precision: 5, scale: 1, ordinal: 3),
            Sample.Column("StorageTempMaxC", SqlDbType.Decimal, nullable: true, precision: 5, scale: 1, ordinal: 4)
        ]);

        async Task<string> Render(string template)
        {
            var result = await Repo.Cache.RunAsync(Repo.Template(template), table, Project());
            Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
            return result.GeneratedText!.ReplaceLineEndings("\n");
        }

        string react = await Render("TSX_Page_v1.tt");
        int line = react.IndexOf("<div className=\"field-line\">", StringComparison.Ordinal);
        Assert.IsGreaterThan(-1, line);
        Assert.IsLessThan(react.IndexOf("htmlFor=\"cargoStorageTempMaxC\"", StringComparison.Ordinal), react.IndexOf("htmlFor=\"cargoStorageTempMinC\"", StringComparison.Ordinal));
        Assert.AreEqual(1, react.Split("<div className=\"field-line\">").Length - 1);

        string angular = await Render("TS_Component_v1.tt");
        Expect.Contains(angular, "<div class=\"field-line\">");

        string blazor = await Render("BLZ_Page_v1.tt");
        Expect.Contains(blazor, "<div class=\"field-line\">");

        foreach (string template in new[] { "TSX_EssentialStyles_v1.tt", "TS_EssentialStyles_v1.tt", "BLZ_EssentialLayout_v1.tt" })
        {
            var result = await Repo.Cache.RunAsync(Repo.Template(template), Project());
            Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
            Expect.Contains(result.GeneratedText!, FormLayout.LineCss);
        }
    }
}
