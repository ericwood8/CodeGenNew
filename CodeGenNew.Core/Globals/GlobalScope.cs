namespace CodeGenNew.Core.Globals;

/// <summary> One condition on the rows of a table: a column that holds a variable's value (<paramref name="Shared"/>: a row with no value is read too), or a required foreign key
/// (<paramref name="Column"/>) to a <paramref name="Parent"/> that is limited itself. </summary>
public sealed record GlobalScope(ColumnModel Column, GlobalVariable? Variable, bool Shared, TableModel? Parent, ColumnModel? ParentKey);
