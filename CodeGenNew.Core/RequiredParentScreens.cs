namespace CodeGenNew.Core;

/// <summary> The tables that get a screen because a screen needs their rows: a required (NOT NULL) foreign key of a screen table points at them. Without one, the drop-down of that key
/// could stay empty and the row could never be saved (a customer needs a customer status, an inventory row a city, a warehouse and a shelf). The rule follows the keys of the added
/// tables too, and adds only tables the API serves. The tenant table is left out: the API writes a row's tenant from the sign-in. On unless <c>RequiredParentScreens=false</c>. </summary>
public static class RequiredParentScreens
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProjectSettings, Lazy<HashSet<string>>> Known = new();

    /// <summary> Keeps the run's database, after the tables <c>OnlyTables</c> leaves out are gone, so a single table's template can ask <see cref="Adds"/>. </summary>
    public static void Remember(DatabaseModel database, ProjectSettings project)
    {
        Known.Remove(project);
        Known.Add(project, new Lazy<HashSet<string>>(() => Names(database, project).ToHashSet(StringComparer.OrdinalIgnoreCase)));
    }

    /// <summary> True when the table gets a screen (and a search endpoint) only because of this rule, in the run the generator remembered. </summary>
    public static bool Adds(string tableName, ProjectSettings project) =>
        Known.TryGetValue(project, out var names) && names.Value.Contains(tableName);

    /// <summary> The added tables, by name in alphabetical order: none of them is a screen already. </summary>
    public static List<string> Names(DatabaseModel database, ProjectSettings project)
    {
        if (!project.RequiredParentScreens)
            return [];
        var tables = database.Tables.Where(t => t.PrimaryKeyColumns.Count == 1).GroupBy(t => t.TableName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        bool Served(TableModel t) => t.HasCrudApi(project) || t.HasKeyedCrudApi(project);
        var screens = project.Screens.Length > 0
            ? project.Screens.Where(tables.ContainsKey).Select(n => tables[n]).ToList()
            : tables.Values.Where(t => Served(t) && t.NeedsOwnSearch(project)).ToList();
        var seen = screens.Select(t => t.TableName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = new List<string>();
        var queue = new Queue<TableModel>(screens);
        while (queue.Count > 0)
        {
            var table = queue.Dequeue();
            foreach (var key in table.ForeignKeys.Where(k => k.ReferencesPrimaryKey && IsRequired(table, k)))
            {
                if (seen.Contains(key.ReferencedTable) || !tables.TryGetValue(key.ReferencedTable, out var parent) || !Served(parent)
                    || parent.TableName.EqualsIgnoreCase(project.TenantTable) || LogTablePlan.IsListed(parent.TableName, project))
                    continue;
                seen.Add(parent.TableName);
                added.Add(parent.TableName);
                queue.Enqueue(parent);
            }
        }
        return added.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsRequired(TableModel table, ForeignKeyModel key) =>
        key.ReferencingColumns.All(name => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name)) is { IsNullable: false, IsComputed: false });
}
