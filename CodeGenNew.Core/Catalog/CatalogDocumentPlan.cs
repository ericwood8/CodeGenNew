using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Catalog;

/// <summary> The documents of a product (<c>ProductDocuments</c>): a table with one row for each document, a foreign key to the product, a name, a link and, when it has one, a kind (Spec Sheet, Installation Guide). </summary>
public sealed record CatalogDocuments(TableModel Table, ColumnModel Key, ColumnModel Product, ColumnModel Name, ColumnModel Url, ColumnModel? Kind);

/// <summary> <c>ProductDocuments=ProductDocument[:ProductColumn[:NameColumn[:UrlColumn[:KindColumn]]]]</c>: the product page lists the rows of the table that belong to the product, with their kind and a link. </summary>
public static class CatalogDocumentPlan
{
    public static readonly string[] NameColumns = ["Name", "Title", "FileName", "Description"];
    public static readonly string[] UrlColumns = ["Url", "Link", "Path", "Location", "FileName"];
    public static readonly string[] KindColumns = ["Kind", "DocumentKind", "DocumentType", "Type", "Category"];

    public sealed record Entry(string Table, string? Product, string? Name, string? Url, string? Kind);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.ProductDocuments).Select(p => new Entry(p[0], SettingParts.At(p, 1), SettingParts.At(p, 2), SettingParts.At(p, 3), SettingParts.At(p, 4))).ToList();

    public static bool IsDocumentTable(string table, ProjectSettings project) => Entries(project).Any(e => e.Table.EqualsIgnoreCase(table));

    /// <summary> The documents table whose product column points at <paramref name="product"/>, or null. </summary>
    public static CatalogDocuments? For(TableModel product, ProjectSettings project, DatabaseModel database)
    {
        foreach (var entry in Entries(project))
            if (Resolve(entry, database, out _) is { } found && found.Table.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(found.Product.Name) && f.ReferencedTable.EqualsIgnoreCase(product.TableName)))
                return found;
        return null;
    }

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (var entry in Entries(project))
        {
            Resolve(entry, database, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    public static CatalogDocuments? Resolve(Entry entry, DatabaseModel database, out string? problem)
    {
        problem = null;
        string syntax = $"ProductDocuments={entry.Table}[:ProductColumn[:NameColumn[:UrlColumn[:KindColumn]]]]";
        if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Table)) is not { } table)
        {
            problem = $"ProductDocuments: {entry.Table} is not a table of the database.";
            return null;
        }
        if (table.PrimaryKeyColumns is not [{ IsIntegerColumn: true } key])
        {
            problem = $"ProductDocuments: {table.TableName} needs a single whole-number key.";
            return null;
        }
        var fks = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1).ToList();
        var fk = entry.Product is null ? (fks.Count == 1 ? fks[0] : null) : fks.FirstOrDefault(f => f.ReferencingColumns[0].EqualsIgnoreCase(entry.Product));
        if (fk is null || table.FindColumn(fk.ReferencingColumns[0]) is not { } product)
        {
            problem = $"ProductDocuments: {table.TableName} needs exactly one foreign key to the product table, or name the product column ({syntax}).";
            return null;
        }
        var text = table.Columns.Where(c => c.IsStringColumn && !c.IsPrimaryKey && !c.IsCredentialColumn).ToList();
        ColumnModel? Find(string? named, string[] names) => named is not null ? table.FindColumn(named) : names.Select(n => text.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).FirstOrDefault(c => c is not null);
        var name = Find(entry.Name, NameColumns);
        var url = Find(entry.Url, UrlColumns);
        var kind = Find(entry.Kind, KindColumns);
        if (name is not { IsStringColumn: true } || url is not { IsStringColumn: true } || name.Name.EqualsIgnoreCase(url.Name) || (entry.Kind is not null && kind is not { IsStringColumn: true }))
        {
            problem = $"ProductDocuments: {table.TableName} needs a text column for the name and one for the link ({syntax}).";
            return null;
        }
        return new CatalogDocuments(table, key, product, name, url, kind is { IsStringColumn: true } && !kind.Name.EqualsIgnoreCase(name.Name) && !kind.Name.EqualsIgnoreCase(url.Name) ? kind : null);
    }
}
