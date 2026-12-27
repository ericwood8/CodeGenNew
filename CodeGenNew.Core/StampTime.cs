namespace CodeGenNew.Core;

/// <summary> "Now" for a column the generated code fills. A creation or change date (<see cref="ColumnModel.IsAuditDateColumn"/>) is UTC in every stack, so the two always compare;
/// any other date keeps the local time of the machine that writes it. </summary>
public static class StampTime
{
    public static string CSharp(ColumnModel c)
    {
        bool utc = c.IsAuditDateColumn;
        return c.CSharpBase() switch
        {
            "DateTimeOffset" => utc ? "DateTimeOffset.UtcNow" : "DateTimeOffset.Now",
            "DateOnly" => $"DateOnly.FromDateTime({(utc ? "DateTime.UtcNow" : "DateTime.Now")})",
            // no Kind, the way a date column stores and answers it
            _ => utc ? "DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)" : "DateTime.Now"
        };
    }

    public static string Python(ColumnModel c)
    {
        if (!c.IsAuditDateColumn)
            return c.IsDateOnlyColumn ? "date.today()" : "datetime.now()";
        return c.IsDateOnlyColumn ? "datetime.now(timezone.utc).date()" : "datetime.now(timezone.utc).replace(tzinfo=None)";
    }

    /// <summary> The PostgreSQL expression: <c>now()</c> is an instant, so only a column without a time zone needs converting. </summary>
    public static string Postgres(ColumnModel c) => c.IsDateTimeOffsetColumn ? "now()" : "(now() AT TIME ZONE 'utc')";
}
