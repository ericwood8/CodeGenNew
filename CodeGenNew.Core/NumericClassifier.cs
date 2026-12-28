using System.Data;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core;

/// <summary> What an integer column's NAME says about the values it holds, so a generated form can offer a number box with
/// sensible limits instead of a free text box. Only whole-number columns are classified, and only by a deliberately narrow
/// list of names: a wrong guess (a BirthYear column limited to 2000-2100) rejects real data, while a missed one only
/// leaves the column with the plain limits of its SQL type. </summary>
public enum NumericKind { None, Year, Month, DayOfMonth, Quarter, WeekNumber, Percentage, Count, Sequence }

/// <summary> An inclusive range of whole numbers. </summary>
public readonly record struct NumericRange(long Min, long Max);

public static class NumericClassifier
{
    private static readonly (NumericKind Kind, string[] Exact, string[] Suffixes)[] Rules =
    [
        (NumericKind.Year, ["Year", "Yr", "FiscalYear", "FiscalYr", "TaxYear", "CalendarYear", "BudgetYear", "PeriodYear", "ReportYear"], []),
        (NumericKind.Month, ["Month", "Mth", "MonthNumber", "MonthNum", "MonthNo", "FiscalMonth", "PeriodMonth"], []),
        (NumericKind.DayOfMonth, ["Day", "DayOfMonth"], []),
        (NumericKind.Quarter, ["Quarter", "Qtr", "QuarterNumber", "FiscalQuarter"], []),
        (NumericKind.WeekNumber, ["Week", "WeekNumber", "WeekNo", "WeekOfYear"], []),
        (NumericKind.Percentage, ["Percent", "Percentage", "Pct"], ["Percent", "Percentage", "Pct"]),
        (NumericKind.Count, ["Quantity", "Qty", "Count", "OnHand", "Stock", "Reserved", "Inventory", "Backordered"], ["Count", "Qty", "Quantity", "OnHand", "Reserved", "Stock", "Inventory"]),
        (NumericKind.Sequence, ["SortOrder", "Sequence", "SeqNo", "DisplayOrder"], ["SortOrder", "Sequence", "DisplayOrder"])
    ];

    /// <summary> The kind a column NAME suggests (None when it matches nothing); the caller only asks about integer columns. </summary>
    public static NumericKind Classify(string columnName)
    {
        string name = columnName.Replace("_", "");
        foreach (var (kind, exact, suffixes) in Rules)
        {
            if (exact.Contains(name, StringComparer.OrdinalIgnoreCase))
                return kind;
            if (suffixes.Any(s => name.Length > s.Length && name.EndsWithIgnoreCase(s)))
                return kind;
        }
        return NumericKind.None;
    }

    private static readonly string[] CurrencyWords = ["amount", "amt", "fee", "charge", "surcharge", "upcharge", "discount", "price", "total", "average", "avg", "tax", "cost", "rate",
        "balance", "salary", "wage", "payment", "msrp"];
    // a name that also says what the number counts or measures is not money (TotalHours, DiscountPercent, QuantityUmRatio)
    private static readonly string[] NotMoneyWords = ["percent", "percentage", "pct", "qty", "quantity", "hours", "hrs", "count", "units", "weight", "days", "pages", "ratio", "um"];

    /// <summary> Whether a decimal or floating-point column's NAME says it holds money: one of its words is a Fee, Balance, Amount, Surcharge, Upcharge, Discount, Price, Total, Average, Tax, Cost or Rate
    /// (or a Charge, Salary, Wage, Payment, MSRP), in the singular or plural, and no word says it is a percentage, a quantity, an hour count, a ratio or a unit. A column of the money / smallmoney SQL
    /// types is currency regardless of its name. </summary>
    public static bool IsCurrencyName(string columnName) => HasWord(columnName, CurrencyWords) && !IsNotMoneyName(columnName);

    /// <summary> Whether a column's name also says what the number counts or measures (a percentage, a quantity, an hour count, a ratio, a unit), so it is not money whatever else its name says. </summary>
    public static bool IsNotMoneyName(string columnName) => HasWord(columnName, NotMoneyWords)
        || columnName.Replace("_", "").EndsWith("TaxRate", StringComparison.OrdinalIgnoreCase);   // 0.0825 of a price, not 8 cents

    /// <summary> The size a money column is given in a database with no money type: 19 digits and 4 places (SQL Server's money), or 10 and 4 (its smallmoney). </summary>
    public static bool IsMoneySize(int precision, int scale) => scale == 4 && precision is 19 or 10;

    private static bool HasWord(string columnName, string[] list)
    {
        var words = ScreenNames.Words(columnName).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLowerInvariant());
        return words.Any(word => list.Contains(word) || (word.EndsWith("es") && list.Contains(word[..^2])) || (word.EndsWith('s') && list.Contains(word[..^1])));
    }

    private static readonly string[] QuantityWords = ["qty", "quantity", "stock", "inventory", "reserved", "backordered"];

    // a quantity that is a change, a difference or a running balance can be negative
    private static readonly string[] SignedWords = ["change", "delta", "adjustment", "adjust", "variance", "diff", "difference", "net", "balance", "ledger"];

    /// <summary> Whether a column's NAME says it counts items or stock (Quantity, Qty, StockOnHand, QtyReserved, Inventory), which can never be negative; a name that also says it is a change or a balance is not. </summary>
    public static bool IsQuantityName(string columnName) =>
        (HasWord(columnName, QuantityWords) || columnName.Replace("_", "").Contains("OnHand", StringComparison.OrdinalIgnoreCase)) && !HasWord(columnName, SignedWords);

    /// <summary> The decimal places a decimal column keeps in a number box: its scale, between 0 and 8 (2 when unknown). </summary>
    public static int DecimalPlaces(ColumnModel column) => Math.Clamp(column.Scale ?? 2, 0, 8);

    /// <summary> The C# keyword for a numeric column's value (<c>int</c>, <c>long</c>, <c>decimal</c> ...); <c>int</c> for anything else. </summary>
    public static string NumericCSharpType(ColumnModel column) =>
        column.IsInt32Column ? "int" : column.IsBigIntColumn ? "long" : column.IsSmallIntColumn ? "short" : column.IsTinyIntColumn ? "byte"
        : column.IsMoneyColumn || column.IsDecimalColumn ? "decimal" : column.IsFloatColumn ? "double" : column.IsRealColumn ? "float" : "int";

    /// <summary> How many decimal places a currency column is shown with: the column's own scale for a decimal, two for money / smallmoney
    /// (whose four stored places are never what people read). </summary>
    public static int CurrencyDigits(ColumnModel column) =>
        column.IsDecimalColumn && column.SqlTypeDeclaration != "numeric" ? Math.Clamp(column.Scale ?? 2, 0, 8) : 2;   // a bare PostgreSQL numeric has no scale to follow

    /// <summary> The largest number a decimal column can hold (decimal(5,2) holds 999.99), or null for a column that is not a decimal with a precision. </summary>
    public static double? DecimalTypeLimit(ColumnModel column) =>
        column.IsDecimalColumn && column.Precision is { } precision && column.Scale is { } scale
            ? Math.Round(Math.Pow(10, precision - scale) - Math.Pow(10, -scale), scale)
            : null;

    /// <summary> <see cref="DecimalTypeLimit"/> when a double holds it exactly (15 digits), else null: a wider column is beyond anything typed. </summary>
    public static double? TypeLimitToCheck(ColumnModel column) => column.Precision is <= 15 ? DecimalTypeLimit(column) : null;

    /// <summary> The limits a number box puts on a decimal / float / real column that is not money: what the column's precision and scale can hold
    /// (decimal(5,2) holds -999.99 to 999.99), or +/-10^15 for a floating-point type; a percentage (by name) is 0 to 100 within that. </summary>
    public static (double Min, double Max) DecimalRange(ColumnModel column)
    {
        double max = DecimalTypeLimit(column) ?? 1e15;
        double min = -max;
        if (column.IsPercentage)
        {
            min = 0;
            max = Math.Min(max, 100);
        }
        // a CHECK constraint of the database narrows it (CHECK (price > 0): strict bounds are taken as inclusive, the database still refuses the edge)
        if (column.Check is { } check)
        {
            double lo = check.Min is { } cm ? Math.Max(min, cm) : min, hi = check.Max is { } cx ? Math.Min(max, cx) : max;
            if (lo <= hi)
                (min, max) = (lo, hi);
        }
        return (min, max);
    }

    /// <summary> The limits of a SQL integer type. bigint stops at 2^53 - 1, the largest whole number a number box (a double) holds exactly. </summary>
    public static NumericRange TypeRange(SqlDbType type) => type switch
    {
        SqlDbType.TinyInt => new(0, 255),
        SqlDbType.SmallInt => new(short.MinValue, short.MaxValue),
        SqlDbType.Int => new(int.MinValue, int.MaxValue),
        _ => new(-9007199254740991, 9007199254740991)
    };
}
