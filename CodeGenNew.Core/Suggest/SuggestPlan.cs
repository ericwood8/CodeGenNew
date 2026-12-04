using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Suggest;

public static class SuggestWords
{
    public const string Route = "suggest";
    public const string TermParameter = "term";
    public const string LimitParameter = "limit";
    public const int DefaultLimit = 5;
    public const int MaxLimit = 10;
    public const int MaxTermLength = 100;
    public const string Products = "products";
    public const string Categories = "categories";
    public const string Manufacturers = "manufacturers";
    public const string Placeholder = "Search products";
}

/// <summary> The product table, the text it is looked up by and the optional category table, manufacturer column and picture column that the suggestions also offer. </summary>
public sealed record SuggestShape(TableModel Product, ColumnModel Key, ColumnModel Title, ColumnModel? Code, ColumnModel? Picture, TableModel? Category, ColumnModel? CategoryKey, ColumnModel? CategoryName, ColumnModel? Maker);

/// <summary> <c>SuggestTables=Product[:CategoryTable[:ManufacturerColumn[:PictureColumn]]]</c>: the product table gets <c>GET suggest?term=&amp;limit=</c>, which answers a few products (key, title, catalog number, picture),
/// a few category names and a few manufacturers whose text contains the term, for a search box that offers them while the buyer types. The category table is found from the product's one foreign key into a
/// <c>TreeTables</c> table, the manufacturer column from <c>ManufacturerNumberTables</c> or a column named like a manufacturer, the picture from a column named like one. </summary>
public static class SuggestPlan
{
    public static readonly string[] TitleColumns = ["Name", "Title", "Description", "ShortDescription", "ProductName"];
    public static readonly string[] CodeColumns = ["CatalogNumber", "CatalogNo", "PartNumber", "Sku", "Code", "ItemNumber", "ProductCode"];
    public static readonly string[] PictureColumns = ["Picture", "PictureUrl", "Image", "ImageUrl", "ImagePath", "Thumbnail", "ThumbnailUrl"];
    public static readonly string[] MakerColumns = ["Manufacturer", "ManufacturerName", "ManufacturerCode", "Brand", "BrandName"];
    public static readonly string[] CategoryNameColumns = ["Name", "Title", "Description"];

    public sealed record Entry(string Table, string? Category, string? Maker, string? Picture);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.SuggestTables).Select(p => new Entry(p[0], SettingParts.At(p, 1), SettingParts.At(p, 2), SettingParts.At(p, 3))).ToList();

    public static bool IsProduct(string table, ProjectSettings project) => Entries(project).Any(e => e.Table.EqualsIgnoreCase(table));

    public static SuggestShape? For(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Table.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, project, database, out _) : null;

    public static SuggestShape? For(TableModel table, ProjectSettings project) =>
        Rate.RatePlan.Remembered(project) is { } database ? For(table, project, database) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (var entry in Entries(project))
        {
            Resolve(entry, project, database, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    public static SuggestShape? Resolve(Entry entry, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        string syntax = $"SuggestTables={entry.Table}[:CategoryTable[:ManufacturerColumn[:PictureColumn]]]";
        if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Table)) is not { } product)
        {
            problem = $"SuggestTables: {entry.Table} is not a table of the database.";
            return null;
        }
        if (product.PrimaryKeyColumns is not [{ IsIntegerColumn: true } key])
        {
            problem = $"SuggestTables: {product.TableName} needs a single whole-number key.";
            return null;
        }
        if (OwnedTable.OwnerColumn(product, project) is not null || OwnedTable.Through(product, project) is not null || Tenant.TenantPlan.OwnedBy(product, project) is not null)
        {
            problem = $"SuggestTables: {product.TableName} is limited to an owner or a tenant, which the suggest route does not read yet.";
            return null;
        }
        var text = product.Columns.Where(c => c.IsStringColumn && !c.IsPrimaryKey && c.CharacterLength is > 0 and <= 400 && !c.IsCredentialColumn).ToList();
        var title = Find(text, TitleColumns) ?? text.FirstOrDefault();
        if (title is null)
        {
            problem = $"SuggestTables: {product.TableName} has no text column to look a product up by ({syntax}).";
            return null;
        }
        var number = ManufacturerNumberPlan.For(product, project, database);
        var code = number?.Number ?? Find(text, CodeColumns);
        if (code is not null && code == title)
            code = null;
        ColumnModel? picture = null;
        if (entry.Picture is not null)
        {
            picture = product.FindColumn(entry.Picture);
            if (picture is not { IsStringColumn: true })
            {
                problem = $"SuggestTables: {product.TableName}.{entry.Picture} is not a text column ({syntax}).";
                return null;
            }
        }
        else
            picture = Find(text, PictureColumns);
        ColumnModel? maker = null;
        if (entry.Maker is not null)
        {
            maker = product.FindColumn(entry.Maker);
            if (maker is not { IsStringColumn: true })
            {
                problem = $"SuggestTables: {product.TableName}.{entry.Maker} is not a text column ({syntax}).";
                return null;
            }
        }
        else
            maker = number?.Maker ?? Find(text, MakerColumns);
        TableModel? category = null;
        ColumnModel? categoryKey = null, categoryName = null;
        var trees = SettingParts.Items(project.TreeTables).Select(p => p[0]).ToList();
        if (entry.Category is not null)
        {
            category = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Category));
            if (category is null)
            {
                problem = $"SuggestTables: {entry.Category} is not a table of the database ({syntax}).";
                return null;
            }
        }
        else
        {
            var parents = product.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && trees.Any(t => t.EqualsIgnoreCase(f.ReferencedTable))).ToList();
            if (parents.Count == 1)
                category = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(parents[0].ReferencedTable));
        }
        if (category is not null)
        {
            categoryKey = category.PrimaryKeyColumns is [{ IsIntegerColumn: true } k] ? k : null;
            categoryName = Find(category.Columns.Where(c => c.IsStringColumn && !c.IsPrimaryKey && !c.IsCredentialColumn).ToList(), CategoryNameColumns)
                ?? category.Columns.FirstOrDefault(c => c.IsStringColumn && !c.IsPrimaryKey && !c.IsCredentialColumn);
            if (categoryKey is null || categoryName is null)
            {
                problem = $"SuggestTables: {category.TableName} needs a single whole-number key and a text column for the name ({syntax}).";
                return null;
            }
            if (category.TableName.EqualsIgnoreCase(product.TableName) || OwnedTable.OwnerColumn(category, project) is not null || Tenant.TenantPlan.OwnedBy(category, project) is not null)
            {
                problem = $"SuggestTables: {category.TableName} cannot be the product table, or be limited to an owner or a tenant ({syntax}).";
                return null;
            }
        }
        return new SuggestShape(product, key, title, code, picture, category, categoryKey, categoryName, maker);
    }

    private static ColumnModel? Find(IReadOnlyList<ColumnModel> pool, string[] names)
    {
        foreach (string n in names)
            if (pool.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n)) is { } hit)
                return hit;
        return null;
    }
}
