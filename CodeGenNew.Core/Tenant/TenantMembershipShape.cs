namespace CodeGenNew.Core.Tenant;

/// <summary> The membership table: which people belong to which tenant, optionally with a role per tenant. </summary>
public sealed record TenantMembershipShape(TableModel Table, ColumnModel User, ColumnModel Tenant, ColumnModel? Role);
