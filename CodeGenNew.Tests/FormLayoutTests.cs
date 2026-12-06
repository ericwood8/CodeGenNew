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

        var lines = FormLayout.Lines(form, form.Columns);

        CollectionAssert.AreEqual(new[] { "StorageTempMinC+StorageTempMaxC", "SpeedMin+SpeedMax", "MinFico+MaxFico" }, lines.Select(l => string.Join("+", l.Select(c => c.Name))).ToArray());
    }

    private static TableModel Box(params string[] names) => Sample.Table("Box",
        new[] { Sample.Column("BoxId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1) }
            .Concat(names.Select((n, i) => Sample.Column(n, SqlDbType.Decimal, nullable: true, precision: 7, scale: 2, ordinal: i + 2))).ToList());

    private static string LineNames(TableModel table)
    {
        var form = FormModel.For(table, Project());
        return string.Join(" | ", FormLayout.Lines(form, form.Columns).Select(l => string.Join(",", l.Select(c => c.Name))));
    }

    [TestMethod]
    [DataRow("LengthCm,WidthCm,HeightCm", "LengthCm,WidthCm,HeightCm")]
    [DataRow("LengthIn,WidthIn,HeightIn", "LengthIn,WidthIn,HeightIn")]
    [DataRow("LengthInches,WidthInches,HeightInches", "LengthInches,WidthInches,HeightInches")]
    [DataRow("HeightMm,LengthMm,WidthMm,DepthMm", "LengthMm,WidthMm,HeightMm,DepthMm")]
    [DataRow("PackageLengthFt,PackageWidthFt", "PackageLengthFt,PackageWidthFt")]
    [DataRow("Length,Width,Height", "Length,Width,Height")]
    public void The_sides_of_a_box_share_a_line_in_the_order_length_width_height_depth_whatever_the_unit(string columns, string expected) =>
        Assert.AreEqual(expected, LineNames(Box(columns.Split(','))));

    [TestMethod]
    public void Sides_in_different_units_or_with_different_words_around_them_do_not_share_a_line()
    {
        Assert.AreEqual("", LineNames(Box("LengthCm", "WidthIn")));
        Assert.AreEqual("", LineNames(Box("PackageLengthCm", "ShippingWidthCm")));
        Assert.AreEqual("", LineNames(Box("LengthCm")));
        Assert.AreEqual("", LineNames(Box("Lengthy", "Widthy")), "the word must stand alone in the name");
    }

    [TestMethod]
    public void Two_boxes_in_one_table_make_two_lines_and_the_rest_of_the_form_keeps_its_order()
    {
        var table = Box("LengthCm", "Note", "WidthCm", "HeightCm", "PackageLengthIn", "PackageWidthIn");
        var form = FormModel.For(table, Project());

        var lines = FormLayout.Lines(form, form.Columns);

        Assert.AreEqual("LengthCm,WidthCm,HeightCm | PackageLengthIn,PackageWidthIn", LineNames(table));
        Assert.AreEqual("LengthCm,WidthCm,HeightCm,Note,PackageLengthIn,PackageWidthIn", Names(FormLayout.Together(form.Columns, lines)));
    }

    [TestMethod]
    public void The_desktop_puts_the_sides_of_a_box_on_one_line_too()
    {
        var form = FormModel.For(Box("LengthCm", "WidthCm", "HeightCm"), Project());

        var lines = FormLayout.For(form, form.Columns).Select(l => Names(l.Columns)).ToList();

        CollectionAssert.Contains(lines, "LengthCm,WidthCm,HeightCm");
    }

    [TestMethod]
    public void Columns_whose_other_words_differ_or_that_are_not_numbers_or_dates_are_not_paired()
    {
        var form = FormModel.For(Cargo(), Project());

        var paired = FormLayout.Lines(form, form.Columns).SelectMany(l => l.Select(c => c.Name)).ToList();

        CollectionAssert.DoesNotContain(paired, "MinimumMargin");
        CollectionAssert.DoesNotContain(paired, "MaximumDiscount");
        CollectionAssert.DoesNotContain(paired, "FirstName");
        CollectionAssert.DoesNotContain(paired, "LastName");
    }

    [TestMethod]
    public void A_pair_is_written_as_two_neighbours_low_first_and_the_other_columns_keep_their_order()
    {
        var form = FormModel.For(Cargo(), Project());

        var together = FormLayout.Together(form.Columns, FormLayout.Lines(form, form.Columns));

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
