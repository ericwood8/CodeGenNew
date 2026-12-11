namespace CodeGenNew.Core;

/// <summary> The part of today's date a whole-number column holds. </summary>
public enum DatePart { Month, Year, Quarter }

/// <summary> A whole-number column named for a month, a year or a quarter (<c>MonthNumber</c>, <c>Year</c>, <c>Quarter</c>) starts a new row of an add form at today's value in every stack.
/// A fiscal year can start in another month, so it is left blank; so is a key, a foreign key and a column the database fills. </summary>
public static class DatePartDefault
{
    private static readonly Dictionary<string, DatePart> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Month"] = DatePart.Month, ["MonthNumber"] = DatePart.Month, ["MonthNo"] = DatePart.Month, ["MonthNum"] = DatePart.Month,
        ["Year"] = DatePart.Year, ["YearNumber"] = DatePart.Year, ["CalendarYear"] = DatePart.Year,
        ["Quarter"] = DatePart.Quarter, ["QuarterNumber"] = DatePart.Quarter, ["QuarterNo"] = DatePart.Quarter, ["CalendarQuarter"] = DatePart.Quarter,
    };

    public static DatePart? Of(TableModel table, ColumnModel column) =>
        column.IsIntegerColumn && !column.IsPrimaryKey && !column.IsIdentity && !column.IsComputed
        && !table.ForeignKeyByColumn.ContainsKey(column.Name)
        && Names.TryGetValue(column.Name.Replace("_", ""), out var part) ? part : null;

    /// <summary> The columns of the table that start at a part of today's date, with that part. </summary>
    public static IEnumerable<(ColumnModel Column, DatePart Part)> Columns(TableModel table) =>
        table.Columns.Select(c => (Column: c, Part: Of(table, c))).Where(x => x.Part is not null).Select(x => (x.Column, x.Part!.Value));

    public static string TypeScript(DatePart part) => part switch
    {
        DatePart.Month => "new Date().getMonth() + 1",
        DatePart.Year => "new Date().getFullYear()",
        _ => "Math.floor(new Date().getMonth() / 3) + 1",
    };

    /// <summary> The C# value, cast to the column's own type when it is narrower than <c>int</c> (a <c>tinyint</c> quarter is a <c>byte</c>). </summary>
    public static string CSharp(DatePart part, ColumnModel column)
    {
        string value = part switch
        {
            DatePart.Month => "DateTime.Today.Month",
            DatePart.Year => "DateTime.Today.Year",
            _ => "(DateTime.Today.Month + 2) / 3",
        };
        string type = column.CSharpBase();
        return type == "int" ? value : $"({type})({value})";
    }
}
