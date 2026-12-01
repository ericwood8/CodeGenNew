using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.References;

/// <summary> The words of the rule, the same in every API: a key that names a row the caller cannot see is answered as one that names no row, so a key cannot be probed. </summary>
public static class ForeignRowWords
{
    public const string Type = ProblemTypes.RelatedRowMissing;
    public const string Title = "Related row missing";

    /// <summary> Whether a project can have keys to check: an API with sign-in and a tenant table or owned tables. </summary>
    public static bool Applies(ProjectSettings project) => project.ApiAuth && (project.TenantTable is not null || project.OwnedTables.Length > 0);

    public static string Detail(string noun) => $"The {noun} names a row that does not exist.";
}

/// <summary> The parent of an owner-limited parent that has no owner column of its own (<c>OwnedChildren</c>): the parent's column that points at it, its key and its owner column. </summary>
public sealed record ForeignRowThrough(ColumnModel Link, TableModel Table, ColumnModel Key, ColumnModel Owner);

/// <summary> A foreign key of a table whose parent is limited to a tenant or an owner, so a posted value must name a row the caller can see. <c>TenantColumn</c> is the parent's tenant column
/// (<c>SharedTenant</c>: a NULL one is every tenant's), <c>People</c> a parent that is the user table, whose rows a tenant sees by membership, <c>TenantKey</c> a parent that is the tenant table itself,
/// <c>Owner</c> the parent's own owner column and <c>Through</c> the row that decides the owner when it has none. <c>Joining</c> is the person of a membership row, who may be a person of no tenant yet. </summary>
public sealed record ForeignRow(ColumnModel Column, TableModel Parent, ColumnModel ParentKey, ColumnModel? TenantColumn, bool SharedTenant, TenantPeople? People, bool IsTenantTable,
    ColumnModel? Owner, ForeignRowThrough? Through, bool Joining = false)
{
    public bool TenantLimited => TenantColumn is not null || People is not null || IsTenantTable;

    public bool OwnerLimited => Owner is not null || Through is not null;
}

/// <summary> Which foreign keys the APIs check on create and update (<see cref="ForeignRow"/>). A table's own tenant column, owner column and the key it is owned through are left out: they are stamped
/// or checked already. A key over several columns is not checked. </summary>
public static class ForeignRowPlan
{
    public static IReadOnlyList<ForeignRow> For(TableModel table, ProjectSettings project, DatabaseModel database)
    {
        var rows = new List<ForeignRow>();
        if (!project.ApiAuth)
            return rows;
        var tenantTable = TenantPlan.TenantTableOf(database, project);
        bool tenancy = tenantTable is not null && TenantPlan.KeyOf(tenantTable) is not null;
        var people = tenancy ? TenantPlan.PeopleOf(database, project) : null;
        var shared = tenancy ? PermissionTables.SharedRoleTenant(database, project) : null;
        var ownTenant = tenancy ? TenantPlan.OwnedBy(table, project)?.Column : null;
        var ownOwner = OwnedTable.OwnerColumn(table, project);
        var ownThrough = OwnedTable.Through(table, project);

        foreach (var key in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedColumns.Count == 1))
        {
            var column = table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(key.ReferencingColumns[0]));
            var parent = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(key.ReferencedTable));
            var parentKey = parent?.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(key.ReferencedColumns[0]));
            if (column is null || parent is null || parentKey is null)
                continue;
            if (Same(column, ownTenant) || Same(column, ownOwner) || ownThrough?.ForeignKey.EqualsIgnoreCase(column.Name) == true)
                continue;

            // the person of a membership row is joining the tenant: one of no tenant may, another tenant's may not
            bool joining = people is not null && table == people.Membership.Table && Same(column, people.Membership.User);

            var tenantColumn = tenancy ? TenantPlan.OwnedBy(parent, project)?.Column : null;
            bool sharedTenant = shared is { } role && role.Table == parent;
            var parentPeople = people is not null && people.User.Table == parent ? people : null;
            bool isTenantTable = tenancy && parent == tenantTable;
            var owner = OwnedTable.OwnerColumn(parent, project);
            var through = owner is null ? ThroughOf(parent, project, database) : null;
            var row = new ForeignRow(column, parent, parentKey, sharedTenant ? shared!.Value.Column : tenantColumn, sharedTenant, parentPeople, isTenantTable, owner, through, joining);
            if (row.TenantLimited || row.OwnerLimited)
                rows.Add(row);
        }
        return rows;
    }

    /// <summary> Whether the table has a key it must fill that names a tenant-owned row: the generated tests then post a row of one tenant, parents and all, as another tenant. </summary>
    public static bool NeedsTenantCase(TableModel table, ProjectSettings project, DatabaseModel database) =>
        For(table, project, database).Any(r => r.TenantColumn is not null && !r.SharedTenant && !r.Column.IsNullable);

    /// <summary> Whether any table of the database has a key to check. </summary>
    public static bool Any(DatabaseModel database, ProjectSettings project) => database.Tables.Any(t => For(t, project, database).Count > 0);

    /// <summary> The table in words, as a sentence names it: <c>SalesOrder</c> is "sales order". </summary>
    public static string Noun(TableModel table) => Labels.Column(table.TableName).ToLowerInvariant();

    private static bool Same(ColumnModel column, ColumnModel? other) => other is not null && other.Name.EqualsIgnoreCase(column.Name);

    private static ForeignRowThrough? ThroughOf(TableModel parent, ProjectSettings project, DatabaseModel database)
    {
        if (OwnedTable.Through(parent, project) is not { } link)
            return null;
        var column = parent.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(link.ForeignKey));
        var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(link.ParentTable));
        var key = table?.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(link.ParentKey));
        var owner = table?.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(link.ParentOwner));
        return column is null || table is null || key is null || owner is null ? null : new ForeignRowThrough(column, table, key, owner);
    }
}
