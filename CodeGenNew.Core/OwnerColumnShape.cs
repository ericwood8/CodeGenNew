namespace CodeGenNew.Core;

/// <summary> The table is owned through a column of its own (<c>OwnedTables</c>). </summary>
public sealed record OwnerColumnShape(ColumnModel Column);
