using CodeGenNew.Core.Api;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Manufacturer;

/// <summary> A product addressed by two text columns, the manufacturer code and the manufacturer's catalog number. <c>Others</c> are the product's other numbers (item number, UPC, alternate part number);
/// <c>Numbers</c> is the optional table of old and alternate numbers, whose <c>Link</c> points at the product and whose <c>Value</c> holds the number. <c>Tenant</c> is the tenant column of a tenant-owned product
/// table (the pair is then held once within a tenant), and <c>NumberTenant</c> that of its numbers table. </summary>
public sealed record ManufacturerNumberShape(TableModel Product, ColumnModel Key, ColumnModel Maker, ColumnModel Number, IReadOnlyList<ColumnModel> Others,
    TableModel? Numbers, ColumnModel? Link, ColumnModel? Value, ColumnModel? Tenant = null, ColumnModel? NumberTenant = null);

public static class ManufacturerWords
{
    public const string TakenType = ProblemTypes.Prefix + "manufacturer-number-taken";
    public const string TakenTitle = "Manufacturer number taken";
    public const string Taken = "Another product already has this manufacturer and catalog number.";
    public const string ValueNeeded = "Give the number to look for (value=).";
    public const string Unknown = "No product has this manufacturer and number.";
    public const string UnknownType = ProblemTypes.Prefix + "manufacturer-number-unknown";
    public const string UnknownTitle = "Not found";
    public const int FindLimit = 50;
}

/// <summary> <c>ManufacturerNumberTables=ManufacturerProduct[:ManufacturerCode[:CatalogNumber[:ManufacturerProductNumber[:NumberValue]]]]</c>: a product is known by the pair of manufacturer code and
/// catalog number. A save that repeats the pair is refused (409; both trimmed and compared without regard to case), <c>GET by-number</c> finds products by any of their numbers, and
/// <c>GET by-manufacturer/{code}/{number}</c> answers the product, redirecting from an old or alternate number to the current pair. In a tenant-owned table the pair is held once within each tenant. </summary>
public static class ManufacturerNumberPlan
{
    public static readonly string[] MakerColumns = ["ManufacturerCode", "MfrCode", "ManufacturerShortCode", "BrandCode"];
    public static readonly string[] NumberColumns = ["CatalogNumber", "ManufacturerCatalogNumber", "ManufacturerPartNumber", "MfrCatalogNumber", "MfrPartNumber", "PartNumber"];
    public static readonly string[] OtherColumns = ["ItemNumber", "Upc", "Gtin", "Ean", "AlternatePartNumber", "AlternateNumber"];
    public static readonly string[] ValueColumns = ["NumberValue", "AlternateNumber", "PartNumber", "Number", "IdentifierValue", "Value"];

    public const string FindRoute = "by-number";
    public const string AddressRoute = "by-manufacturer";

    public sealed record Entry(string Product, string? Maker, string? Number, string? Numbers, string? Value);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.ManufacturerNumberTables).Select(p => new Entry(p[0], SettingParts.At(p, 1), SettingParts.At(p, 2), SettingParts.At(p, 3), SettingParts.At(p, 4))).ToList();

    public static bool IsProductTable(string table, ProjectSettings project) => Entries(project).Any(e => e.Product.EqualsIgnoreCase(table));

    public static bool IsNumberTable(string table, ProjectSettings project) => Entries(project).Any(e => e.Numbers is not null && e.Numbers.EqualsIgnoreCase(table));

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProjectSettings, DatabaseModel> Known = new();

    /// <summary> Keeps the database of a run for the templates that see one table at a time, which need the table of old and alternate numbers. </summary>
    public static void Remember(DatabaseModel database, ProjectSettings project)
    {
        if (project.ManufacturerNumberTables.Length == 0)
            return;
        Known.Remove(project);
        Known.Add(project, database);
    }

    /// <summary> The shape of a listed product table when the generator remembered the database of the run; null otherwise. </summary>
    public static ManufacturerNumberShape? For(TableModel table, ProjectSettings project) => Known.TryGetValue(project, out var database) ? For(table, project, database) : null;

    /// <summary> The shape when <paramref name="table"/> is a listed product table. </summary>
    public static ManufacturerNumberShape? For(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Product.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, database, project, out _) : null;

    /// <summary> Every reason the setting cannot be served by <paramref name="database"/>. </summary>
    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (var entry in Entries(project))
        {
            Resolve(entry, database, project, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    /// <summary> One sentence for each product table with no unique index on exactly the two key columns (with the tenant column, in a tenant-owned table): the rule is a read and then a save, so only the
    /// database stops two saves at the same moment. </summary>
    public static List<string> MissingIndexes(DatabaseModel database, ProjectSettings project)
    {
        var missing = new List<string>();
        foreach (var entry in Entries(project))
            if (Resolve(entry, database, project, out _) is { } shape && PairIndexOf(shape) is null)
                missing.Add(shape.Tenant is null
                    ? $"{shape.Product.DbTableName} is addressed by {shape.Maker.DbName} and {shape.Number.DbName} without a unique index on the two: two requests at once can store the same pair. Add a unique index on the two columns; the database then refuses the second one."
                    : $"{shape.Product.DbTableName} is addressed by {shape.Maker.DbName} and {shape.Number.DbName} within a tenant without a unique index on {shape.Tenant.DbName} and the two: two requests at once can store the same pair. Add a unique index on the three columns; an index on the two alone would refuse the pair another tenant holds.");
        return missing;
    }

    /// <summary> The unique indexes on the key pair of the product tables of the run the generator remembered, so a save one of them refuses answers as the rule does. </summary>
    public static IReadOnlyList<Party.PartyPlan.PairIndex> PairIndexes(ProjectSettings project)
    {
        if (!Known.TryGetValue(project, out var database))
            return [];
        var found = new List<Party.PartyPlan.PairIndex>();
        foreach (var entry in Entries(project))
            if (Resolve(entry, database, project, out _) is { } shape && PairIndexOf(shape) is { } index)
                found.Add(new Party.PartyPlan.PairIndex(shape.Product.DbTableName, index.Name, index.Columns));
        return found;
    }

    private static IndexModel? PairIndexOf(ManufacturerNumberShape shape)
    {
        string[] pair = shape.Tenant is null ? [shape.Maker.DbName, shape.Number.DbName] : [shape.Tenant.DbName, shape.Maker.DbName, shape.Number.DbName];
        return shape.Product.Indexes.FirstOrDefault(i => i.IsUnique && i.Columns.Count == pair.Length && pair.All(p => i.Columns.Any(c => c.EqualsIgnoreCase(p))));
    }

    public static ManufacturerNumberShape? Resolve(Entry entry, DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        string prefix = $"ManufacturerNumberTables: {entry.Product}";
        string syntax = $"ManufacturerNumberTables={entry.Product}:ManufacturerColumn:NumberColumn[:NumberTable[:ValueColumn]]";
        if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Product)) is not { } product)
        {
            problem = $"{prefix} is not a table of the database.";
            return null;
        }
        if (product.PrimaryKeyColumns is not [{ IsIntegerColumn: true } key])
        {
            problem = $"{prefix} needs a single whole-number key.";
            return null;
        }
        if (Refused(product, project) is { } refusal)
        {
            problem = $"{prefix}: {refusal}";
            return null;
        }
        var maker = Column(product, entry.Maker, MakerColumns);
        var number = Column(product, entry.Number, NumberColumns);
        if (maker is not { IsStringColumn: true, IsNullable: false } || number is not { IsStringColumn: true, IsNullable: false } || maker.Name.EqualsIgnoreCase(number.Name))
        {
            problem = $"{prefix} needs two different text columns that cannot be NULL, the manufacturer code and the catalog number ({syntax}).";
            return null;
        }
        var tenant = TenantPlan.OwnedBy(product, project)?.Column;
        var others = OtherColumns.Select(n => product.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).OfType<ColumnModel>()
            .Where(c => !c.Name.EqualsIgnoreCase(maker.Name) && !c.Name.EqualsIgnoreCase(number.Name)).ToList();

        // the number table is the one the entry names, or the only table with one key to the product and a column of numbers
        TableModel? numbers = null;
        if (entry.Numbers is not null)
        {
            numbers = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Numbers));
            if (numbers is null)
            {
                problem = $"{prefix}: {entry.Numbers} is not a table of the database.";
                return null;
            }
        }
        else
        {
            var candidates = database.Tables.Where(t => t.TableName.StartsWith(product.TableName, StringComparison.OrdinalIgnoreCase) && !t.TableName.EqualsIgnoreCase(product.TableName)
                && LinksTo(t, product).Count == 1 && Column(t, null, ValueColumns) is { IsStringColumn: true }).ToList();
            numbers = candidates.Count == 1 ? candidates[0] : null;
        }
        if (numbers is null)
            return new ManufacturerNumberShape(product, key, maker, number, others, null, null, null, tenant);

        var links = LinksTo(numbers, product);
        if (links.Count != 1 || numbers.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(links[0].ReferencingColumns[0])) is not { } link)
        {
            problem = $"{prefix}: {numbers.TableName} needs exactly one single-column foreign key to {product.TableName} (it has {links.Count}).";
            return null;
        }
        var value = Column(numbers, entry.Value, ValueColumns);
        if (value is not { IsStringColumn: true, IsNullable: false })
        {
            problem = $"{prefix}: {numbers.TableName} needs a text column that cannot be NULL for the number ({syntax}).";
            return null;
        }
        if (Refused(numbers, project) is { } numberRefusal)
        {
            problem = $"{prefix}: {numberRefusal}";
            return null;
        }
        var numberTenant = TenantPlan.OwnedBy(numbers, project)?.Column;
        if (tenant is null != numberTenant is null)
        {
            problem = $"{prefix} and {numbers.TableName} are not limited alike: give both the tenant column, or neither, so a tenant reads only its own numbers.";
            return null;
        }
        return new ManufacturerNumberShape(product, key, maker, number, others, numbers, link, value, tenant, numberTenant);
    }

    private static string? Refused(TableModel table, ProjectSettings project)
    {
        if (RowShapeWords.NeverChanged(table, project) is { } never)
            return $"{table.TableName} {never}, so it has no numbers to keep apart.";
        if (OwnedTable.OwnerColumn(table, project) is not null || OwnedTable.Through(table, project) is not null)
            return $"{table.TableName} is limited to an owner, which the number routes do not read yet.";
        if (TenantPlan.IsTenantTable(table, project))
            return $"{table.TableName} is the TenantTable, which cannot be a product table.";
        return null;
    }

    private static List<ForeignKeyModel> LinksTo(TableModel from, TableModel to) =>
        from.ForeignKeys.Where(f => f.ReferencedTable.EqualsIgnoreCase(to.TableName) && f.ReferencingColumns.Count == 1).ToList();

    private static ColumnModel? Column(TableModel table, string? named, string[] defaults) =>
        named is not null
            ? table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(named))
            : defaults.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).FirstOrDefault(c => c is not null);
}
