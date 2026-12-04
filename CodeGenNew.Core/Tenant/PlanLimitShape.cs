namespace CodeGenNew.Core.Tenant;

/// <summary> The plan limit table: a row per plan and limit name, with the most the plan allows (NULL or no row means unlimited). </summary>
public sealed record PlanLimitShape(TableModel Table, ColumnModel Plan, ColumnModel Key, ColumnModel Value);
