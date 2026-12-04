namespace CodeGenNew.Core.Payment;

/// <summary> <c>LedgerTables=Table:DocumentColumn:DocumentTable:TotalColumn[:KindColumn[:StatusColumn[:AmountColumn[:GatewayIdColumn[:IdempotencyKeyColumn]]]]]</c>: an append-only payment transaction ledger.
/// A row is recorded with <c>POST record</c> and never changed or deleted (the table is also a log table, so it has the read-only, filter-first screens); a refund is a new negative row; the gateway id and the
/// idempotency key are each stored once; <c>GET paid</c> answers what a document has been paid, worked out from the rows. </summary>
public sealed record LedgerShape(TableModel Table, ColumnModel Key, ColumnModel Document, ColumnModel Kind, ColumnModel Status, ColumnModel Amount, ColumnModel GatewayId, ColumnModel IdempotencyKey, TableModel DocumentTable, ColumnModel DocumentKey, ColumnModel Total);
