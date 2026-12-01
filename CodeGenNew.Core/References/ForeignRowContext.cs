using System.Text;

namespace CodeGenNew.Core.References;

/// <summary> The part of the EF context (CS_DbContext) that checks the foreign keys of <see cref="ForeignRowPlan"/> before a save: the ASP.NET API's saves, its child rows and imports, and the desktop app's
/// all go through it. The tenant of the context limits a parent through its query filter; <c>VisibleOwners</c> (set by the API for a caller who is not an administrator) limits the owners. </summary>
public static class ForeignRowContext
{
    /// <summary> The contexts' constructors subscribe with this line. </summary>
    public const string Subscribe = "        SavingChanges += (_, _) => RefuseForeignRows();";

    /// <summary> Whether <see cref="Members"/> writes the check, so the constructors subscribe it. </summary>
    public static bool Checks(string members) => members.Contains("RefuseForeignRows");

    /// <summary> The members of the context class; empty when no key needs the check and there are no owned tables. <paramref name="tables"/> are the tables the context holds. </summary>
    public static string Members(IReadOnlyList<TableModel> tables, ProjectSettings project, DatabaseModel database, bool tenancy)
    {
        var held = tables.ToHashSet();
        var checkedTables = tables.Select(t => (Table: t, Rows: ForeignRowPlan.For(t, project, database).Where(r => held.Contains(r.Parent)).ToList())).Where(t => t.Rows.Count > 0).ToList();
        var o = new StringBuilder();
        // the API sets the property whether or not a key needs it, so it is there for every project with owned tables
        if (project.ApiAuth && project.OwnedTables.Length > 0)
            o.Append("\n    /// <summary> The owners the caller may act for (OwnedTables), or null for every owner. The API sets it before it saves. </summary>\n    public IReadOnlyCollection<int>? VisibleOwners { get; set; }\n");
        if (checkedTables.Count == 0)
            return o.ToString();
        o.Append('\n');
        o.Append("    // A foreign key may only name a row the caller can see (a row of their tenant, or of an owner they act for); another's row is refused in the words of a missing one. A value an update leaves as it is stays unjudged.\n");
        o.Append("    private void RefuseForeignRows()\n    {\n        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())\n        {\n");
        o.Append("            Microsoft.EntityFrameworkCore.ChangeTracking.PropertyValues? stored = null;\n");
        o.Append("            // the posted value of a key that is new or differs from the stored one; null when there is nothing to check\n");
        o.Append("            object? Posted(string name)\n            {\n                var member = entry.Property(name);\n                if (member.IsTemporary || member.CurrentValue is null || (entry.State == EntityState.Modified && !member.IsModified))\n                    return null;\n");
        o.Append("                if (entry.State == EntityState.Added)\n                    return member.CurrentValue;\n                stored ??= entry.GetDatabaseValues();\n                return stored is not null && Equals(stored[name], member.CurrentValue) ? null : member.CurrentValue;\n            }\n\n");
        o.Append("            switch (entry.Entity)\n            {\n");
        foreach (var (table, rows) in checkedTables)
        {
            string noun = ForeignRowPlan.Noun(table);
            o.Append($"                case {table.TableName} _:\n");   // a type pattern: the context's property of the same name would otherwise be read
            int number = 0;
            foreach (var row in rows)
            {
                string id = "id" + ++number + table.TableName;
                var limits = new List<string>();
                if (row.TenantLimited && tenancy)
                    limits.Add("CurrentTenantId is not null");
                if (row.OwnerLimited && project.OwnedTables.Length > 0)
                    limits.Add("VisibleOwners is not null");
                if (limits.Count == 0)
                    continue;
                string parent = row.Parent.TableName, key = row.ParentKey.CSharpName();
                var tests = new List<string> { $"p.{key} == {id}" };
                if (row.Owner is not null)
                    tests.Add($"(VisibleOwners == null || VisibleOwners.Contains(p.{row.Owner.CSharpName()}))");
                else if (row.Through is { } through)
                    tests.Add($"(VisibleOwners == null || Set<{through.Table.TableName}>().Any(g => g.{through.Key.CSharpName()} == p.{through.Link.CSharpName()} && VisibleOwners.Contains(g.{through.Owner.CSharpName()})))");
                o.Append($"                    if (({string.Join(" || ", limits)}) && Posted(\"{row.Column.CSharpName().TrimStart('@')}\") is {row.ParentKey.CSharpBase()} {id}\n");
                string seen = $"Set<{parent}>().Any(p => {string.Join(" && ", tests)})";
                if (row is { Joining: true, People: { } people })   // the person of a membership row may already work here or be of no tenant yet
                {
                    string of = $"Set<{people.Membership.Table.TableName}>().IgnoreQueryFilters().Any(m => m.{people.Membership.User.CSharpName()} == p.{people.Key.CSharpName()}";
                    seen = $"Set<{parent}>().IgnoreQueryFilters().Any(p => p.{key} == {id} && ({of} && m.{people.Membership.Tenant.CSharpName()} == CurrentTenantId) || !{of}) && {PlatformAccounts.NotAdministratorCs(people.User, project, "p")}))";
                }
                o.Append($"                        && !{seen})\n");
                o.Append($"                        throw new ForeignRowException(\"{ForeignRowWords.Detail(noun)}\");\n");
            }
            o.Append("                    break;\n");
        }
        o.Append("            }\n        }\n    }\n");
        return o.ToString();
    }

    /// <summary> The exception, beside the context class. </summary>
    public const string Exception = """

        /// <summary> A save that names a row the caller cannot see; the API answers it as a key that names no row. </summary>
        public sealed class ForeignRowException(string message) : Exception(message);
        """;
}
