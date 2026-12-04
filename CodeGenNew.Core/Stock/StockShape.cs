namespace CodeGenNew.Core.Stock;

/// <summary> <c>StockTables=Table[:ItemColumn[:OnHandColumn[:ReservedColumn[:LedgerTable[:ReservationTable[:ReorderColumn]]]]]]</c>: a stock level table (a row for each item with what is on hand and what is reserved), the append-only ledger that explains it
/// and the table of holds. The quantities change only through the routes of the ledger table (receive, reserve, commit, release, expire, adjust); each of them moves the level with one guarded update, so two buyers never take the last item. </summary>
public sealed record StockShape(TableModel Level, ColumnModel Key, ColumnModel Item, ColumnModel OnHand, ColumnModel Reserved, ColumnModel? Reorder, TableModel ItemTable, ColumnModel ItemKey, StockLedgerShape Ledger, StockReservationShape Reservation,
    StockPlaceShape? Place = null)
{
    /// <summary> The C# type of the quantities (<c>int</c> or <c>long</c>). </summary>
    public string QuantityType => OnHand.CSharpBase();
}
