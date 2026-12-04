namespace CodeGenNew.Core.Tenant;

/// <summary> A table whose rows belong to one tenant: <c>Column</c> is its NOT NULL whole-number tenant column. </summary>
public sealed record TenantOwnedShape(TableModel Table, ColumnModel Column)
{
    /// <summary> The name of the tenant table the tenant column points at. </summary>
    public string TenantTable => Table.ForeignKeys.First(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(Column.Name)).ReferencedTable;
}
