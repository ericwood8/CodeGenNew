namespace CodeGenNew.Core.Api;

/// <summary> A self-referencing table the project lists in <c>TreeTables</c>: <c>Parent</c> is the nullable column that points at the table's own key; <c>MaxDepth</c> is 0 for no limit (a root is depth 1). </summary>
public sealed record TreeShape(TableModel Table, ColumnModel Key, ColumnModel Parent, int MaxDepth, ColumnModel? Text);
