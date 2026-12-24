namespace CodeGenNew.Core.Web;

/// <summary> The link of a React grid row: the first value shown that is not blank opens the row, as its Edit button does. A yes or no column is never the link. </summary>
public static class RowLink
{
    public const string ClassName = "row-link";

    /// <summary> The two functions a page declares before it draws the grid: which column of a row is the link, and the cell drawn as the link or as it is. </summary>
    /// <param name="rows"> The list the grid maps over. </param>
    /// <param name="columns"> The columns that may hold the link, in grid order, as (name, property). </param>
    /// <param name="open"> The page's function that opens a row. </param>
    /// <param name="choosesColumns"> Whether the page has <c>show(name)</c>, so a column that is not shown is passed over. </param>
    /// <param name="gated"> Whether only a person who can write gets the link. </param>
    public static string React(string rows, IReadOnlyList<(string Name, string Property)> columns, string open, bool choosesColumns, bool gated)
    {
        string values = string.Join(", ", columns.Select(c => $"['{c.Name}', row.{c.Property}]"));
        string shown = choosesColumns ? "show(column) && " : "";
        string allowed = gated ? "canWrite && " : "";
        string parts = choosesColumns ? "[column, value]" : "[, value]";   // a name nothing reads fails the strict build
        return "  // the first value of a row that is not blank opens the row\n"
            + $"  const linkedColumn = (row: (typeof {rows})[number]) => ([{values}] as [string, unknown][]).find(({parts}) => {shown}value != null && value !== '')?.[0];\n"
            + $"  const linked = (row: (typeof {rows})[number], column: string, content: import('react').ReactNode) =>\n"
            + $"    {allowed}linkedColumn(row) === column ? <button type=\"button\" className=\"{ClassName}\" onClick={{() => {open}(row)}}>{{content}}</button> : content;\n";
    }

    /// <summary> The content of a linkable cell, from what the cell would hold. </summary>
    public static string Cell(string variable, string column, string content)
    {
        string inner = content.StartsWith('{') && content.EndsWith('}') ? content[1..^1] : content.StartsWith('<') ? content : $"<>{content}</>";
        return $"{{linked({variable}, '{column}', {inner})}}";
    }
}
