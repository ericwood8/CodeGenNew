namespace CodeGenNew.Core.Api;

/// <summary> A table whose rows are valid for a period (<c>EffectiveDatedTables=Price:ValidFrom:ValidTo:ItemId</c>: the first and the last day, then the columns that say what the row is a price of). <c>To</c> allows NULL for an open end.
/// <c>Groups</c> are those columns (default: the table's single-column foreign keys); rows of one group may not overlap. </summary>
public sealed record EffectiveShape(TableModel Table, ColumnModel Key, ColumnModel From, ColumnModel To, IReadOnlyList<ColumnModel> Groups);
