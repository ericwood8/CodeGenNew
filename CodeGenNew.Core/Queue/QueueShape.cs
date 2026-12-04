using CodeGenNew.Core.Api;

namespace CodeGenNew.Core.Queue;

/// <summary> A work-queue table and the columns the routes use. <c>LastError</c> and <c>ClaimedBy</c> are optional; the others must exist. </summary>
public sealed record QueueShape(TableModel Table, ColumnModel Key, ColumnModel Status, ColumnModel Retry, ColumnModel Created, ColumnModel Claimed, ColumnModel Processed, ColumnModel? ClaimedBy, ColumnModel? LastError)
{
    /// <summary> The columns a producer supplies when it puts a row in the queue: those that cannot be NULL, without the ones the queue itself sets (status, retries, the stamps, the worker, the error) and a key the database numbers. </summary>
    public IReadOnlyList<ColumnModel> Payload => ApiSampleValues.BodyColumns(Table).Where(c => !IsManaged(c) && !(c.IsPrimaryKey && c.IsIdentity)).ToList();

    private bool IsManaged(ColumnModel c) => new[] { Status, Retry, Created, Claimed, Processed, ClaimedBy, LastError }.Any(m => m is not null && m.Name.EqualsIgnoreCase(c.Name));
}
