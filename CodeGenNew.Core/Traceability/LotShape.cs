namespace CodeGenNew.Core.Traceability;

/// <summary> <c>LotTables=Lot[:SerialNumber]</c> resolved: the lot table (item, number, manufacture and best-before dates), every ledger table that names a lot, and the optional serial table. </summary>
public sealed record LotShape(TableModel Lot, ColumnModel Key, ColumnModel Item, ColumnModel Number, ColumnModel? Made, ColumnModel? BestBefore, TableModel ItemTable, ColumnModel ItemKey,
    IReadOnlyList<LotLedger> Ledgers, LotSerial? Serial);
