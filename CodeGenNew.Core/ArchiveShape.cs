using CodeGenNew.Core.Queue;

namespace CodeGenNew.Core;

/// <summary> One table a script keeps small: the rows older than <c>Days</c> (by <c>Age</c>) move to the archive table, or are deleted. A work queue only gives up its finished rows. <c>Archive</c> is the table the database
/// already has (null: the script creates it). <c>Copied</c> are the source columns the archive has, in the source's order. </summary>
public sealed record ArchiveShape(TableModel Table, int Days, bool Delete, ColumnModel Age, QueueShape? Queue, TableModel? Archive, IReadOnlyList<ColumnModel> Copied, ColumnModel? ArchivedOn)
{
    public string ArchiveName => ArchivePlan.ArchiveName(Table.TableName);
}
