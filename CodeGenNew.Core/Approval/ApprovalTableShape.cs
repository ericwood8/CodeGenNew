namespace CodeGenNew.Core.Approval;

/// <summary> A table whose rows each need their own decision, and the side table that holds one row per request cycle. </summary>
public sealed record ApprovalTableShape(TableModel Table, ColumnModel Key, TableModel Side, ColumnModel SideKey, ColumnModel Link, ColumnModel Status, ColumnModel Reason, ColumnModel RequestedBy, ColumnModel RequestedOn,
    ColumnModel DecidedBy, ColumnModel DecidedOn, ColumnModel DecisionNote, ColumnModel Revision);
