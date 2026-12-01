using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> The width a dashboard widget takes: a short list keeps one column, a long label or many numbers take more, a recent list is never narrower than two, and nothing passes the maximum. </summary>
[TestClass]
public class DashboardPanelSizeTests
{
    private static (int, int) Field(string label, string value) => (label.Length, value.Length);

    [TestMethod]
    public void A_short_bar_list_keeps_one_column()
    {
        Assert.AreEqual(1, DashboardPanelSize.Span("topBy", [Field("Acme", "$10.00"), Field("Zed", "$5.00")]));
    }

    [TestMethod]
    public void A_long_label_widens_a_bar_list()
    {
        Assert.AreEqual(2, DashboardPanelSize.Span("topBy", [Field("HUGHES MANUFACTURING SERV", "$61,316.42")]));
        Assert.AreEqual(2, DashboardPanelSize.Span("breakdown", [Field(new string('x', 60), "12")]), "a label past the cap widens the panel only as far as the cap");
    }

    [TestMethod]
    public void A_card_with_several_numbers_takes_the_columns_they_need()
    {
        Assert.AreEqual(1, DashboardPanelSize.Span("count", [Field("Customers", "51")]));
        Assert.AreEqual(3, DashboardPanelSize.Span("money", [Field("Total", "$1,330,112.27"), Field("Average", "$44,337.08"), Field("Largest", "$141,098.80")]));
    }

    [TestMethod]
    public void A_recent_list_is_never_narrower_than_two_columns_and_never_wider_than_the_maximum()
    {
        Assert.AreEqual(2, DashboardPanelSize.Span("recent", []));
        Assert.AreEqual(2, DashboardPanelSize.Span("recent", [Field("INV-1", "09/10/2026")]));
        Assert.AreEqual(DashboardPanelSize.MaxSpan, DashboardPanelSize.Span("recent", [Field(new string('x', 200), new string('y', 200))]));
    }

    [TestMethod]
    public void A_widget_without_fields_takes_its_own_width()
    {
        Assert.AreEqual(1, DashboardPanelSize.Span("trend", []));
    }

    [TestMethod]
    public void The_label_column_grows_with_the_label_between_two_limits()
    {
        Assert.AreEqual(DashboardPanelSize.DesktopLabelMin, DashboardPanelSize.LabelPixels(3));
        Assert.AreEqual(DashboardPanelSize.DesktopLabelMax, DashboardPanelSize.LabelPixels(500));
        Assert.IsGreaterThan(DashboardPanelSize.LabelPixels(14), DashboardPanelSize.LabelPixels(25));
    }

    [TestMethod]
    public void Every_stack_writes_the_same_numbers_from_the_same_constants()
    {
        string typeScript = DashboardPanelSize.TypeScript(2);
        string csharp = DashboardPanelSize.CSharp("internal", "");
        foreach (string text in new[] { typeScript, csharp })
        {
            Assert.Contains(DashboardPanelSize.ColumnChars.ToString(), text);
            Assert.Contains(DashboardPanelSize.MaxSpan.ToString(), text);
            Assert.Contains(DashboardPanelSize.LabelCap.ToString(), text);
            Assert.Contains(DashboardPanelSize.BarChars.ToString(), text);
            Assert.Contains((2 * DashboardPanelSize.Gap).ToString(), text);
        }
        Assert.Contains("internal static class DashboardPanelSize", csharp);
        Assert.Contains("export function panelSpan", typeScript);
        Assert.Contains("dash-span-", typeScript);
    }

    [TestMethod]
    public void The_style_sheet_spans_two_columns_from_a_medium_window_and_three_from_a_wide_one()
    {
        string css = DashboardWire.Css("", true, n => ".dash-span-" + n);

        Assert.Contains("@media (min-width: 720px) { .dash-span-2, .dash-span-3 { grid-column: span 2; } }", css);
        Assert.Contains(".dash-bars { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: fit-content(" + DashboardPanelSize.LabelCap + "ch) 1fr auto;", css, "the label column fits the longest label, up to the cap");
        Assert.Contains("@media (min-width: 1040px) { .dash-span-3 { grid-column: span 3; } }", css);
    }
}
