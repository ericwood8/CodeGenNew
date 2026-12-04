namespace CodeGenNew.Core;

/// <summary> A child table that keeps what its parents looked like when the row was written. </summary>
public sealed record SnapshotShape(TableModel Table, ColumnModel Key, IReadOnlyList<SnapshotCopy> Copies, SnapshotTotal? Total)
{
    /// <summary> The columns of the row that the server owns (the copies and the total). </summary>
    public IEnumerable<ColumnModel> Owned => Copies.Select(c => c.Target).Concat(Total is null ? [] : [Total.Target]);
}
