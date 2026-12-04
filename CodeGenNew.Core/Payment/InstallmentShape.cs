namespace CodeGenNew.Core.Payment;

/// <summary> <c>InstallmentTables=Table:DocumentColumn:DocumentTable:TotalColumn[:SequenceColumn[:DueColumn[:AmountColumn]]]</c>: the installments of one document are numbered, fall due in the order of their numbers and may not add up to more than the document's total. </summary>
public sealed record InstallmentShape(TableModel Table, ColumnModel Key, ColumnModel Document, ColumnModel Sequence, ColumnModel Due, ColumnModel Amount, TableModel DocumentTable, ColumnModel DocumentKey, ColumnModel Total);
