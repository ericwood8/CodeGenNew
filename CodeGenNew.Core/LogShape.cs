namespace CodeGenNew.Core;

/// <summary> A table the application only reads: an insert-only ledger (errors, sessions, data changes) shown newest first with a date range, no Add, Edit, Clone or Delete and no write routes. </summary>
public sealed record LogShape(TableModel Table, ColumnModel Timestamp)
{
    /// <summary> The query parameters of the date range: the first and the last day (inclusive) of the rows to list. </summary>
    public const string FromParameter = "from";
    public const string ToParameter = "to";
}
