namespace CodeGenNew.Core.Api;

/// <summary> A table with one default row per group (<c>DefaultRowTables=CustomerAddress:IsDefault:CustomerId+AddressType</c>): <c>Flag</c> is the yes/no column that marks the default, <c>Groups</c> the columns that make a group. </summary>
public sealed record DefaultRowShape(TableModel Table, ColumnModel Key, ColumnModel Flag, IReadOnlyList<ColumnModel> Groups);
