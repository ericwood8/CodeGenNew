namespace CodeGenNew.Core.Traceability;

/// <summary> <c>IdentifierTables=ItemIdentifier</c> resolved: the table of identifiers (a scheme and a value) each of which names an item. </summary>
public sealed record IdentifierShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Scheme, ColumnModel Value);
