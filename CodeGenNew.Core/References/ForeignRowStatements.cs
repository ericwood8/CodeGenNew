using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.References;

/// <summary> The statements the Python and Rust APIs count a parent with: one for the caller's tenant and one for the caller's owner, each given the posted key and then the tenant or owner. A parent the table's
/// soft delete hides is not counted. </summary>
public static class ForeignRowStatements
{
    public static string? Tenant(ForeignRow row, ProjectSettings project, DialectInfo di, string id, string tenant)
    {
        if (row.People is { } people)
        {
            string member = di.QuoteTable(people.Membership.Table.SchemaName, people.Membership.Table.DbTableName);
            string person = $"m.{di.Quote(people.Membership.User.DbName)} = p.{di.Quote(people.Key.DbName)}";
            string mine = $"EXISTS (SELECT 1 FROM {member} m WHERE {person} AND m.{di.Quote(people.Membership.Tenant.DbName)} = {tenant})";
            // the person of a membership row may already work here or belong to no tenant yet
            return Count(row, project, di, id, row.Joining ? $"({mine} OR NOT EXISTS (SELECT 1 FROM {member} m WHERE {person}){PlatformAccounts.NotAdministratorSql(people.User, project, di, "p")})" : mine);
        }
        if (row.IsTenantTable)
            return Count(row, project, di, id, $"p.{di.Quote(row.ParentKey.DbName)} = {tenant}");
        if (row.TenantColumn is not { } column)
            return null;
        string name = "p." + di.Quote(column.DbName);
        // a shared row (NULL) is every tenant's
        return Count(row, project, di, id, row.SharedTenant ? $"({name} = {tenant} OR {name} IS NULL)" : $"{name} = {tenant}");
    }

    public static string? Owner(ForeignRow row, ProjectSettings project, DialectInfo di, string id, string owner)
    {
        if (row.Owner is { } column)
            return Count(row, project, di, id, $"p.{di.Quote(column.DbName)} = {owner}");
        if (row.Through is not { } through)
            return null;
        string table = di.QuoteTable(through.Table.SchemaName, through.Table.DbTableName);
        return Count(row, project, di, id, $"EXISTS (SELECT 1 FROM {table} g WHERE g.{di.Quote(through.Key.DbName)} = p.{di.Quote(through.Link.DbName)} AND g.{di.Quote(through.Owner.DbName)} = {owner})");
    }

    private static string Count(ForeignRow row, ProjectSettings project, DialectInfo di, string id, string condition) =>
        $"SELECT COUNT(*) FROM {di.QuoteTable(row.Parent.SchemaName, row.Parent.DbTableName)} p WHERE p.{di.Quote(row.ParentKey.DbName)} = {id} AND {condition}{RustTable.Of(row.Parent, project).LiveAnd("p")}";
}
