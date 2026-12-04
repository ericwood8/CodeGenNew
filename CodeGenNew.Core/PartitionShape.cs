namespace CodeGenNew.Core;

/// <summary> One table a script splits into a partition for each month of <c>Date</c>. <c>Key</c> is the primary key the script extends with the date, <c>Indexes</c> the other indexes it recreates on the partition scheme and
/// <c>LooseUnique</c> the names of the unique indexes that lack the date (a database cannot enforce them across partitions, so the script makes them plain indexes). </summary>
public sealed record PartitionShape(TableModel Table, ColumnModel Date, IReadOnlyList<ColumnModel> Key, IReadOnlyList<IndexModel> Indexes, IReadOnlyList<string> LooseUnique)
{
    public string ProcedureName => PartitionPlan.ProcedureName(Table);
}
