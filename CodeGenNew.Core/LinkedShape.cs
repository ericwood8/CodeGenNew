namespace CodeGenNew.Core;

/// <summary> A table that some link table may name: one entry for each link table that lists it. </summary>
public sealed record LinkedShape(TableModel Table, ColumnModel Key, IReadOnlyList<LinkShape> Links);
