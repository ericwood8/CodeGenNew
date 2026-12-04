using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Catalog;

/// <summary> The order lines whose quantity decides what is popular (<c>PopularFrom</c>): a table with a foreign key to the product table and a number to add up. </summary>
public sealed record CatalogPopular(TableModel Table, ColumnModel Product, ColumnModel Quantity);

/// <summary> What the home page of a product table reads (<c>StorefrontHome</c>): the two-level menu of the category tree, the manufacturers by letter, and the strips of featured products, featured categories and popular products.
/// <c>Picture</c> is the product's picture column for the tiles of the strips. </summary>
public sealed record CatalogHome(bool Menu, bool Manufacturers, ColumnModel? FeaturedProduct, ColumnModel? FeaturedCategory, CatalogPopular? Popular, ColumnModel? Picture)
{
    public bool Strips => FeaturedProduct is not null || FeaturedCategory is not null || Popular is not null;
}

public static class CatalogHomeWords
{
    public const string MenuRoute = "menu";
    public const string ManufacturersRoute = "manufacturers";
    public const string FeaturedRoute = "featured";
    public const string LetterParameter = "letter";
    public const int StripSize = 12;
    public const string BadLetterType = ProblemTypes.Prefix + "manufacturer-letter-invalid";
    public const string BadLetterTitle = "Not a valid letter";
    public const string BadLetter = "The letter is one character, or # for the names that start with something else.";
    public const string OtherLetter = "#";
}

/// <summary> <c>StorefrontHome=true</c> on a catalog (<c>FacetTables</c>): <c>GET categories/menu</c> answers the top categories each with its children and their counts (needs the category tree of <c>FacetListControls</c>),
/// <c>GET manufacturers</c> the manufacturers with a letter bar, and <c>GET featured</c> the strips named by <c>FeaturedColumn</c> (a flag column of the product table and of the category table) and <c>PopularFrom=OrderLine[:ProductColumn[:QuantityColumn]]</c>
/// (the products with the most quantity on the lines). </summary>
public static class CatalogHomePlan
{
    public static readonly string[] QuantityColumns = ["Quantity", "Qty", "OrderedQuantity", "QuantityOrdered"];

    public sealed record Entry(string Table, string? Product, string? Quantity);

    public static Entry? PopularEntry(ProjectSettings project) =>
        SettingParts.Items(project.PopularFrom).Select(p => new Entry(p[0], SettingParts.At(p, 1), SettingParts.At(p, 2))).FirstOrDefault();

    /// <summary> The home of a product table; null when <c>StorefrontHome</c> is off or nothing it draws can be read. </summary>
    public static CatalogHome? For(TableModel product, ProjectSettings project, DatabaseModel database, ColumnModel productKey, CatalogCategory? category, ColumnModel? maker, IReadOnlyList<ColumnModel> text)
    {
        if (!project.StorefrontHome)
            return null;
        ColumnModel? Flag(TableModel table) => project.FeaturedColumn.Length == 0 ? null : table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(project.FeaturedColumn) && c.IsBooleanColumn);
        var home = new CatalogHome(category is not null, maker is not null, Flag(product), category is null ? null : Flag(category.Table), Popular(product, project, database, productKey),
            Suggest.SuggestPlan.PictureColumns.Select(n => text.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).FirstOrDefault(c => c is not null));
        return home.Menu || home.Manufacturers || home.Strips ? home : null;
    }

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        if (!project.StorefrontHome)
        {
            if (project.FeaturedColumn.Length > 0 || project.PopularFrom.Length > 0)
                problems.Add("FeaturedColumn and PopularFrom need StorefrontHome=true.");
            return problems;
        }
        if (project.FacetTables.Length == 0)
            problems.Add("StorefrontHome needs FacetTables.");
        else if (!project.FacetListControls)
            problems.Add("StorefrontHome: the menu of categories needs FacetListControls=true and a category tree (TreeTables); without them the home has the manufacturers and the strips only.");
        if (project.FeaturedColumn.Length > 0 && !database.Tables.Any(t => t.Columns.Any(c => c.Name.EqualsIgnoreCase(project.FeaturedColumn) && c.IsBooleanColumn)))
            problems.Add($"FeaturedColumn: no table has a yes or no column named {project.FeaturedColumn}.");
        if (PopularEntry(project) is { } entry)
        {
            var products = CatalogPlan.Entries(project).Select(e => CatalogPlan.Resolve(e, project, database, out _)).Where(s => s is not null).Select(s => s!.Product).ToList();
            if (products.Count == 0 || products.All(p => Popular(p, project, database, p.PrimaryKeyColumns.FirstOrDefault()!) is null))
                problems.Add($"PopularFrom: {entry.Table} needs a foreign key to the product table and a number column to add up (PopularFrom={entry.Table}[:ProductColumn[:QuantityColumn]]).");
        }
        return problems;
    }

    private static CatalogPopular? Popular(TableModel product, ProjectSettings project, DatabaseModel database, ColumnModel productKey)
    {
        if (PopularEntry(project) is not { } entry || database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Table)) is not { } lines)
            return null;
        var fks = lines.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(product.TableName)).ToList();
        var fk = entry.Product is null ? (fks.Count == 1 ? fks[0] : null) : fks.FirstOrDefault(f => f.ReferencingColumns[0].EqualsIgnoreCase(entry.Product));
        if (fk is null || lines.FindColumn(fk.ReferencingColumns[0]) is not { } column || column.CSharpBase() != productKey.CSharpBase())
            return null;
        var quantity = entry.Quantity is not null ? lines.FindColumn(entry.Quantity) : QuantityColumns.Select(n => lines.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).FirstOrDefault(c => c is not null);
        return quantity is not null && (quantity.IsNumericColumn || quantity.IsIntegerColumn) && !quantity.IsBooleanColumn ? new CatalogPopular(lines, column, quantity) : null;
    }
}
