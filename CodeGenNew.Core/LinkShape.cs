namespace CodeGenNew.Core;

/// <summary> A table the project lists in <c>PolymorphicLinks</c>: <c>TypeColumn</c> holds the name of a table in <c>Targets</c> and <c>IdColumn</c> the key of a row of it. <c>RemoveWithTarget</c> is true when deleting a
/// target row removes its links; false (the default) refuses the delete while a link exists. </summary>
public sealed record LinkShape(TableModel Table, ColumnModel Key, ColumnModel TypeColumn, ColumnModel IdColumn, IReadOnlyList<LinkTarget> Targets, bool RemoveWithTarget);
