namespace CodeGenNew.Core.Tenant;

/// <summary> The subscription table: one row per tenant (the newest row counts) with the plan it is on and its status. <c>PeriodStart</c> is stamped when the row is made; <c>PeriodEnd</c> ends a trial. </summary>
public sealed record SubscriptionShape(TableModel Table, ColumnModel Key, ColumnModel Tenant, ColumnModel Plan, ColumnModel Status, ColumnModel? PeriodStart, ColumnModel? PeriodEnd, ColumnModel? Gateway,
    TableModel PlanTable, ColumnModel PlanKey, ColumnModel? PlanName, ColumnModel? PlanPrice, ColumnModel? PlanPeriod, StatusLookup? Lookup = null);
