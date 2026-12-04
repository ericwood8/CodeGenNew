namespace CodeGenNew.Core.Payment;

/// <summary> <c>PaymentTermsTables=Table:DocumentColumn:DocumentTable:DocumentDateColumn[:TermsColumn[:DueColumn[:TermsTable[:DaysColumn]]]]</c>: a row that names payment terms and has no due date gets the date of the document plus the days to pay;
/// a due date before the date of the document is refused. </summary>
public sealed record DueDateShape(TableModel Table, ColumnModel Key, ColumnModel Document, ColumnModel Terms, ColumnModel Due, ColumnModel DocumentDate, TableModel DocumentTable, ColumnModel DocumentKey, TableModel TermsTable, ColumnModel TermsKey, ColumnModel Days, ColumnModel? EarlyPercent = null, ColumnModel? EarlyDays = null, ColumnModel? LatePercent = null, ColumnModel? Total = null)
{
    /// <summary> Whether the payable amount can be worked out: the document has a total and the terms have a discount or a penalty. </summary>
    public bool CanPay => Total is not null && (EarlyPercent is not null && EarlyDays is not null || LatePercent is not null);
}
