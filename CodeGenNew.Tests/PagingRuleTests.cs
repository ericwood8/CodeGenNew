using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> A list whose rows all fit on one page has no Previous, Next, Page n of m or Rows per page; they come back when there are more rows than a page holds. </summary>
[TestClass]
public class PagingRuleTests
{
    private static TableModel Account() => Sample.Table("Account",
    [
        Sample.Column("AccountId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Title", SqlDbType.NVarChar, characters: 40, ordinal: 2)
    ]);

    private static ProjectSettings Project() =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Acme" });

    private static async Task<string> Render(string template)
    {
        var result = await Repo.Cache.RunAsync(Repo.Template(template), Account(), Project());
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    [TestMethod]
    public void The_controls_are_shown_only_for_more_rows_than_one_page_holds()
    {
        Assert.IsFalse(PagingRule.ShowsPaging(0, 20));
        Assert.IsFalse(PagingRule.ShowsPaging(19, 20));
        Assert.IsFalse(PagingRule.ShowsPaging(20, 20), "twenty rows on a page of twenty is one page");
        Assert.IsTrue(PagingRule.ShowsPaging(21, 20));
        Assert.IsTrue(PagingRule.ShowsPaging(15, 10), "a smaller page size brings the controls back");
    }

    [TestMethod]
    public async Task React_writes_the_bar_and_the_page_size_box_only_while_there_is_more_than_one_page()
    {
        string react = await Render("TSX_Page_v1.tt");

        int open = react.IndexOf("{totalPages > 1 && (", StringComparison.Ordinal);
        int bar = react.IndexOf("<PaginationBar", StringComparison.Ordinal);
        int size = react.IndexOf("Rows per page", StringComparison.Ordinal);
        int close = react.IndexOf("      )}", size, StringComparison.Ordinal);
        Assert.IsGreaterThan(-1, open);
        Assert.IsLessThan(bar, open);
        Assert.IsLessThan(close, size);
        Assert.AreEqual(1, react.Split("{totalPages > 1 && (").Length - 1);
    }

    [TestMethod]
    public async Task Angular_hides_the_paginator_and_Blazor_the_paging_row_and_the_page_size_box()
    {
        Expect.Contains(await Render("TS_Component_v1.tt"), "<mat-paginator *ngIf=\"totalCount > pageSize\"");

        string blazor = await Render("BLZ_Page_v1.tt");
        int open = blazor.IndexOf("@if (totalPages > 1)", StringComparison.Ordinal);
        Assert.IsGreaterThan(-1, open);
        Assert.IsLessThan(blazor.IndexOf("<div class=\"paging\">", StringComparison.Ordinal), open);
        Assert.IsGreaterThan(blazor.IndexOf("Rows per page", StringComparison.Ordinal), blazor.IndexOf("</label>", open, StringComparison.Ordinal) + 10);
    }

    [TestMethod]
    public async Task The_desktop_apps_hide_the_controls_and_keep_Nothing_found_for_an_empty_list()
    {
        foreach (string template in new[] { "WinUI3_MasterScreen_v1.tt", "UNO_MasterScreen_v1.tt" })
        {
            string page = await Render(template);
            Expect.Contains(page, "public bool ShowPaging => TotalPages > 1;");
            Expect.Contains(page, "public bool ShowBar => ShowPaging || (HasLoaded && TotalRows == 0);");
            Expect.Contains(page, "Visibility=\"{x:Bind ViewModel.ShowBar, Mode=OneWay}\"");
            Expect.Contains(page, "ShowPaging=\"{x:Bind ViewModel.ShowPaging, Mode=OneWay}\"");
            Expect.Contains(page, "TotalRows == 0 ? \"Nothing found.\"");
        }

        foreach (string template in new[] { "WinUI3_EssentialControls_v1.tt", "UNO_EssentialControls_v1.tt" })
        {
            string controls = await Render(template);
            Expect.Contains(controls, "public bool ShowPaging { get => (bool)GetValue(ShowPagingProperty);");
            Expect.Contains(controls, "<ComboBox x:Name=\"PageSizeBox\" Width=\"80\" AutomationProperties.Name=\"Rows per page\" SelectionChanged=\"OnPageSizeSelected\" Visibility=\"{x:Bind ShowPaging, Mode=OneWay}\" />");
        }
    }
}
