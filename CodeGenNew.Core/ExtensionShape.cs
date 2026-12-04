namespace CodeGenNew.Core;

/// <summary> A table that adds columns to one row of another table: its one-column primary key is also its foreign key to that table (a customer's profile beside the customer). </summary>
public sealed record ExtensionShape(TableModel Table, ColumnModel Key, ForeignKeyModel Base);
