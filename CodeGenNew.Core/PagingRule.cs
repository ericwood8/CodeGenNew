namespace CodeGenNew.Core;

/// <summary> When a list page shows its paging controls: Previous, Page n of m, Next and the Rows per page box. A list whose rows all fit on one page (the row count is not more than the page size)
/// has nothing to page through, so the controls are left out; they come back when a search or the data brings more rows than one page holds. Each front end writes the same rule in its own words. </summary>
public static class PagingRule
{
    public static bool ShowsPaging(int totalRows, int pageSize) => totalRows > pageSize;

    /// <summary> React and Blazor keep the number of pages the server counted: more than one means more rows than a page holds. </summary>
    public const string PagesCondition = "totalPages > 1";

    /// <summary> Angular keeps the row count and the page size beside each other. </summary>
    public const string RowsCondition = "totalCount > pageSize";

    /// <summary> The view model property of the desktop apps that says whether the controls are shown, and what it reads: the pages the last read counted. </summary>
    public const string DesktopProperty = "ShowPaging";

    public const string DesktopCondition = "TotalPages > 1";

    /// <summary> The desktop bar is left out when there is nothing to say; an empty list still shows its "Nothing found." label, without the controls. </summary>
    public const string DesktopBarProperty = "ShowBar";

    public const string DesktopBarCondition = "ShowPaging || (HasLoaded && TotalRows == 0)";
}
