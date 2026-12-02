using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Traceability;

public static class ClassifyWords
{
    public const string SelfType = ProblemTypes.Prefix + "relation-self";
    public const string SelfTitle = "Item related to itself";
    public const string Self = "An item cannot be related to itself.";
    public const string TakenType = ProblemTypes.Prefix + "relation-taken";
    public const string TakenTitle = "Relation already recorded";
    public const string Taken = "These two items already have that kind of relation.";
    public const string InvalidType = ProblemTypes.Prefix + "classification-invalid";
    public const string InvalidTitle = "Not a valid classification request";
    public const string NeedsCode = "Give the classification code (code=), and the scheme (scheme=) if you know it.";
    public const string NoCode = "No category has that code.";
}

/// <summary> <c>RelationTables=ItemRelation</c> resolved: a table of related items (two keys to the same item table and, optionally, the kind of relation). </summary>
public sealed record RelationShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Related, ColumnModel? Type);

/// <summary> <c>ClassificationTables=ItemClassification</c> resolved: the table that puts an item in a category, the category table (its code, its name, its parent when the categories are a tree and its scheme) and the item key. </summary>
public sealed record ClassifyShape(TableModel Link, ColumnModel LinkItem, ColumnModel LinkCategory, TableModel Category, ColumnModel Key, ColumnModel Code, ColumnModel? Name, ColumnModel? Parent,
    ColumnModel? SchemeKey, TableModel? SchemeTable, ColumnModel? SchemeId, ColumnModel? SchemeCode);

/// <summary> Related items and the classification of items by a commodity code (item 42). <c>RelationTables=ItemRelation</c> refuses an item related to itself (400) and a pair and kind that is already recorded (409);
/// <c>ClassificationTables=ItemClassification</c> gives the category table <c>GET classified?code=&amp;scheme=</c>: the items in the category with that code and in every category under it. </summary>
public static class ClassifyPlan
{
    public const string ClassifiedRoute = "classified";

    public static readonly string[] TypeColumns = ["RelationType", "Kind", "Type"];
    public static readonly string[] CodeColumns = ["Code", "CategoryCode"];
    public static readonly string[] NameColumns = ["Name", "Title", "Description"];
    public static readonly string[] SchemeCodeColumns = ["Code", "SchemeCode", "Name"];

    public static bool IsRelation(string table, ProjectSettings project) => project.RelationTables.Any(t => t.EqualsIgnoreCase(table));

    public static bool IsLink(string table, ProjectSettings project) => project.ClassificationTables.Any(t => t.EqualsIgnoreCase(table));

    public static RelationShape? ForRelation(TableModel table, ProjectSettings project, DatabaseModel database) => IsRelation(table.TableName, project) ? ResolveRelation(table, project, out _) : null;

    public static RelationShape? ForRelation(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForRelation(table, project, d) : null;

    /// <summary> The shape for the category table of a <c>ClassificationTables</c> entry. </summary>
    public static ClassifyShape? ForCategory(TableModel table, ProjectSettings project, DatabaseModel database) =>
        project.ClassificationTables.Select(name => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name))).OfType<TableModel>()
            .Select(link => ResolveLink(link, project, database, out _)).FirstOrDefault(s => s is not null && s.Category.TableName.EqualsIgnoreCase(table.TableName));

    public static ClassifyShape? ForCategory(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForCategory(table, project, d) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (string name in project.RelationTables)
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name)) is not { } table)
                problems.Add($"RelationTables: {name} is not a table of the database.");
            else if (ResolveRelation(table, project, out string? problem) is null && problem is not null)
                problems.Add(problem);
        }
        foreach (string name in project.ClassificationTables)
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name)) is not { } table)
                problems.Add($"ClassificationTables: {name} is not a table of the database.");
            else if (ResolveLink(table, project, database, out string? problem) is null && problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    private static bool Limited(TableModel t, ProjectSettings project) => OwnedTable.OwnerColumn(t, project) is not null || OwnedTable.Through(t, project) is not null || TenantPlan.OwnedBy(t, project) is not null;

    private static ColumnModel? Pick(TableModel t, string[] names, Func<ColumnModel, bool> kind) => names.Select(t.FindColumn).FirstOrDefault(c => c is not null && kind(c));

    public static RelationShape? ResolveRelation(TableModel table, ProjectSettings project, out string? problem)
    {
        problem = null;
        const string setting = "RelationTables";
        var keys = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1).GroupBy(f => f.ReferencedTable, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() >= 2);
        var pair = keys?.Select(f => table.FindColumn(f.ReferencingColumns[0])).Where(c => c is { IsIntegerColumn: true, IsNullable: false }).OfType<ColumnModel>().ToList();
        if (table.PrimaryKeyColumns is not [{ IsIntegerColumn: true, IsIdentity: true } key] || pair is not { Count: >= 2 })
        {
            problem = $"{setting}: {table.TableName} needs a single whole-number key numbered by the database and two keys to one item table that cannot be NULL.";
            return null;
        }
        if (Limited(table, project))
        {
            problem = $"{setting}: {table.TableName} is limited to an owner or a tenant, which the relation check does not read yet.";
            return null;
        }
        var item = pair.FirstOrDefault(c => !c.Name.StartsWith("Related", StringComparison.OrdinalIgnoreCase)) ?? pair[0];
        var related = pair.First(c => c.Name != item.Name);
        return new RelationShape(table, key, item, related, Pick(table, TypeColumns, c => c.IsStringColumn));
    }

    public static ClassifyShape? ResolveLink(TableModel link, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        const string setting = "ClassificationTables";
        TableModel? Find(string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        var fks = link.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && link.FindColumn(f.ReferencingColumns[0]) is { IsIntegerColumn: true }).ToList();
        var categoryFk = fks.FirstOrDefault(f => Find(f.ReferencedTable) is { } t && Pick(t, CodeColumns, c => c.IsStringColumn) is not null);
        var itemFk = fks.FirstOrDefault(f => f != categoryFk);
        if (categoryFk is null || itemFk is null || Find(categoryFk.ReferencedTable) is not { } category || category.PrimaryKeyColumns is not [{ IsIntegerColumn: true } key])
        {
            problem = $"{setting}: {link.TableName} needs a key to an item table and a key to a category table that has a text Code and a single whole-number key.";
            return null;
        }
        if (Limited(link, project) || Limited(category, project))
        {
            problem = $"{setting}: {link.TableName} and {category.TableName} are limited to an owner or a tenant, which the classified route does not read yet.";
            return null;
        }
        var parent = category.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(category.TableName)).Select(f => category.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true });
        ColumnModel? schemeKey = null, schemeId = null, schemeCode = null;
        TableModel? schemeTable = null;
        foreach (var f in category.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(category.TableName)))
            if (Find(f.ReferencedTable) is { } candidate && candidate.PrimaryKeyColumns is [{ IsIntegerColumn: true } sid] && Pick(candidate, SchemeCodeColumns, c => c.IsStringColumn) is { } code && category.FindColumn(f.ReferencingColumns[0]) is { } sk)
            {
                schemeTable = candidate;
                schemeKey = sk;
                schemeId = sid;
                schemeCode = code;
                break;
            }
        return new ClassifyShape(link, link.FindColumn(itemFk.ReferencingColumns[0])!, link.FindColumn(categoryFk.ReferencingColumns[0])!, category, key, Pick(category, CodeColumns, c => c.IsStringColumn)!,
            Pick(category, NameColumns, c => c.IsStringColumn), parent, schemeKey, schemeTable, schemeId, schemeCode);
    }
}
