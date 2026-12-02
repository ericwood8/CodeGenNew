using CodeGenNew.Core.Api;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.OrderQuantity;

/// <summary> A line table whose quantity follows the order rule of its product: <c>Link</c> is the line's key to the product, and the product holds a smallest quantity, a multiple, or both.
/// <c>Tenant</c> and <c>ProductTenant</c> are set when the line and the product are both tenant-owned (the rule is then read within the line's tenant). <c>Prices</c> is set when price rows carry a rule too.
/// With <c>ProductOwner</c>, the product table's owner column, <c>GET order-rule</c> answers only for products the caller may see; a save judges every product. </summary>
public sealed record OrderQuantityShape(TableModel Line, ColumnModel Key, ColumnModel Quantity, ColumnModel Link, TableModel Product, ColumnModel ProductKey, ColumnModel? Minimum, ColumnModel? Multiple,
    ColumnModel? Tenant = null, ColumnModel? ProductTenant = null, OrderPriceSource? Prices = null, ColumnModel? ProductOwner = null, ColumnModel? Entered = null)
{
    /// <summary> The quantity box the rule is shown on: the quantity in the unit when the line names units (<c>UnitLineTables</c>), else the quantity. </summary>
    public ColumnModel Shown => Entered ?? Quantity;
}

/// <summary> The price rows that carry an order rule (<c>PriceListTables</c>). The row that counts is of the list in force today in the order's currency with no customer group: <c>Context</c> is the line's
/// column that leads to the currency, either the key to <c>Parent</c> (which holds <c>Currency</c>) or, with no parent, the line's own currency. </summary>
public sealed record OrderPriceSource(PriceListShape Rows, ColumnModel? Minimum, ColumnModel? Multiple, ColumnModel Context, TableModel? Parent, ColumnModel? ParentKey, ColumnModel Currency)
{
    /// <summary> The query parameter of <c>GET order-rule</c> that carries the line's <c>Context</c> value. </summary>
    public string Query => Parent is null ? "currency" : "document";
}

public static class OrderQuantityWords
{
    public const string RefusedType = ProblemTypes.Prefix + "order-quantity-refused";
    public const string RefusedTitle = "Quantity not allowed";
    public const string Refused = "The quantity does not follow the order rule: ";
    public const string MinimumWord = "Min ";
    public const string OnlyMultipleWord = "Multiples of ";
    public const string AlsoMultipleWord = ", multiples of ";
    public const string NumberFormat = "0.############";
}

/// <summary> <c>OrderQuantityTables=SalesOrderLine[:Quantity[:ItemId[:MinimumOrderQuantity[:OrderMultiple]]]]</c>: a line is saved only when its quantity is at least the product's minimum and a whole number of
/// the product's multiple (400 with the rule named; nothing is rounded). A saved line is judged again only when its product or quantity changes. <c>GET order-rule?product=</c> answers the rule for the form. </summary>
public static class OrderQuantityPlan
{
    public static readonly string[] QuantityColumns = ["Quantity", "Qty", "OrderQuantity", "OrderedQuantity", "QuantityOrdered"];
    public static readonly string[] MinimumColumns = ["MinimumOrderQuantity", "MinimumOrderQty", "MinOrderQuantity", "MinOrderQty", "MinimumQuantity"];
    public static readonly string[] MultipleColumns = ["OrderMultiple", "OrderQuantityMultiple", "QuantityMultiple", "OrderIncrement"];

    public static readonly string[] CurrencyColumns = ["CurrencyCode", "Currency"];

    public const string RuleRoute = "order-rule";
    public const string ProductQuery = "product";

    public sealed record Entry(string Line, string? Quantity, string? Link, string? Minimum, string? Multiple);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.OrderQuantityTables).Select(p => new Entry(p[0], SettingParts.At(p, 1), SettingParts.At(p, 2), SettingParts.At(p, 3), SettingParts.At(p, 4))).ToList();

    public static bool IsLineTable(string table, ProjectSettings project) => Entries(project).Any(e => e.Line.EqualsIgnoreCase(table));

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProjectSettings, DatabaseModel> Known = new();

    /// <summary> Keeps the database of a run for the templates that see one table at a time, which need the product table. </summary>
    public static void Remember(DatabaseModel database, ProjectSettings project)
    {
        if (project.OrderQuantityTables.Length == 0)
            return;
        Known.Remove(project);
        Known.Add(project, database);
    }

    /// <summary> The database of the run the generator remembered, or null. </summary>
    public static DatabaseModel? Remembered(ProjectSettings project) => Known.TryGetValue(project, out var database) ? database : null;

    /// <summary> The shape of a listed line table when the generator remembered the database of the run; null otherwise. </summary>
    public static OrderQuantityShape? For(TableModel table, ProjectSettings project) => Known.TryGetValue(project, out var database) ? For(table, project, database) : null;

    /// <summary> The shape when <paramref name="table"/> is a listed line table. </summary>
    public static OrderQuantityShape? For(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Line.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, database, project, out _) : null;

    /// <summary> Every line table of the run that can be served. </summary>
    public static IReadOnlyList<OrderQuantityShape> All(DatabaseModel database, ProjectSettings project) =>
        Entries(project).Select(e => Resolve(e, database, project, out _)).OfType<OrderQuantityShape>().ToList();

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

    public static OrderQuantityShape? Resolve(Entry entry, DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        string prefix = $"OrderQuantityTables: {entry.Line}";
        string syntax = $"OrderQuantityTables={entry.Line}:QuantityColumn:ProductColumn:MinimumColumn:MultipleColumn";
        if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Line)) is not { } line)
        {
            problem = $"{prefix} is not a table of the database.";
            return null;
        }
        if (line.PrimaryKeyColumns is not [{ IsIntegerColumn: true } key])
        {
            problem = $"{prefix} needs a single whole-number key.";
            return null;
        }
        if (RowShapeWords.NeverChanged(line, project) is { } never)
        {
            problem = $"{prefix} {never}, so it has no quantity to check.";
            return null;
        }
        var quantity = Column(line, entry.Quantity, QuantityColumns);
        if (quantity is null || !IsAmount(quantity))
        {
            problem = $"{prefix} needs a whole-number or decimal quantity column ({syntax}).";
            return null;
        }

        // the product is the table behind the named column, or the only table behind a key of the line that holds a minimum or a multiple, itself or in its price rows
        var candidates = new List<(ColumnModel Link, TableModel Product, ColumnModel? Minimum, ColumnModel? Multiple)>();
        foreach (var foreign in line.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1))
        {
            if (line.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(foreign.ReferencingColumns[0])) is not { } link
                || (entry.Link is not null && !link.Name.EqualsIgnoreCase(entry.Link))
                || database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(foreign.ReferencedTable)) is not { } referenced)
                continue;
            var minimum = Column(referenced, entry.Minimum, MinimumColumns) is { } low && IsAmount(low) ? low : null;
            var multiple = Column(referenced, entry.Multiple, MultipleColumns) is { } step && IsAmount(step) ? step : null;
            if (minimum is not null || multiple is not null || PriceRules(entry, referenced, database, project) is not null)
                candidates.Add((link, referenced, minimum, multiple));
        }
        if (candidates.Count != 1)
        {
            problem = candidates.Count == 0
                ? $"{prefix} needs a single-column foreign key to a table with a minimum ({MinimumColumns[0]}) or a multiple ({MultipleColumns[0]}) column ({syntax})."
                : $"{prefix} has keys to several tables with order rules; name the product column ({syntax}).";
            return null;
        }
        var (productLink, product, min, mult) = candidates[0];
        if (product.PrimaryKeyColumns is not [{ IsIntegerColumn: true } productKey])
        {
            problem = $"{prefix}: {product.TableName} needs a single whole-number key.";
            return null;
        }
        if (OwnedTable.Through(product, project) is not null)
        {
            problem = $"{prefix}: {product.TableName} is limited to an owner through its parent, which the rule does not read yet; give it the owner column.";
            return null;
        }
        var tenant = TenantPlan.OwnedBy(line, project)?.Column;
        var productTenant = TenantPlan.OwnedBy(product, project)?.Column;
        bool within = tenant is not null && productTenant is not null;
        OrderPriceSource? prices = null;
        if (PriceRules(entry, product, database, project) is { } rows)
        {
            prices = PriceSource(line, productLink, rows, database, project, out string? why);
            if (prices is null)
            {
                problem = $"{prefix}: {rows.Rows.Table.TableName} holds order rules, but {why}";
                return null;
            }
        }
        return new OrderQuantityShape(line, key, quantity, productLink, product, productKey, min, mult, within ? tenant : null, within ? productTenant : null, prices, OwnedTable.OwnerColumn(product, project), Units.UnitPlan.ForLine(line, project, database)?.Entered);
    }

    // the price table of the product whose rows hold a minimum or a multiple (the column of the quantity break is not a minimum)
    private static (PriceListShape Rows, ColumnModel? Minimum, ColumnModel? Multiple)? PriceRules(Entry entry, TableModel product, DatabaseModel database, ProjectSettings project)
    {
        foreach (var priced in PriceListPlan.Entries(project))
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(priced.Table)) is not { } table || PriceListPlan.For(table, project, database) is not { } rows
                || !table.ForeignKeys.Any(f => f.ReferencedTable.EqualsIgnoreCase(product.TableName) && f.ReferencingColumns.Any(c => c.EqualsIgnoreCase(rows.Item.Name))))
                continue;
            ColumnModel? Rule(string? named, string[] defaults) =>
                Column(table, named, defaults) is { } c && IsAmount(c) && !c.Name.EqualsIgnoreCase(rows.MinQuantity.Name) ? c : null;
            var minimum = Rule(entry.Minimum, MinimumColumns);
            var multiple = Rule(entry.Multiple, MultipleColumns);
            if (minimum is not null || multiple is not null)
                return (rows, minimum, multiple);
        }
        return null;
    }

    // where a line's currency comes from: its own column, or the one parent behind a key of the line that has a currency
    private static OrderPriceSource? PriceSource(TableModel line, ColumnModel productLink, (PriceListShape Rows, ColumnModel? Minimum, ColumnModel? Multiple) rows, DatabaseModel database, ProjectSettings project, out string? why)
    {
        why = null;
        if (rows.Rows.IsLimited || OwnedTable.OwnerColumn(rows.Rows.ListTable, project) is not null || TenantPlan.OwnedBy(rows.Rows.ListTable, project) is not null)
        {
            why = "price rows limited to an owner or a tenant are not read for an order rule yet.";
            return null;
        }
        if (Column(line, null, CurrencyColumns) is { IsStringColumn: true } own)
            return new OrderPriceSource(rows.Rows, rows.Minimum, rows.Multiple, own, null, null, own);
        var parents = new List<OrderPriceSource>();
        foreach (var foreign in line.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1))
        {
            if (line.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(foreign.ReferencingColumns[0])) is not { IsIntegerColumn: true } link || link.Name.EqualsIgnoreCase(productLink.Name)
                || database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(foreign.ReferencedTable)) is not { PrimaryKeyColumns: [{ IsIntegerColumn: true } parentKey] } parent
                || Column(parent, null, CurrencyColumns) is not { IsStringColumn: true } currency)
                continue;
            parents.Add(new OrderPriceSource(rows.Rows, rows.Minimum, rows.Multiple, link, parent, parentKey, currency));
        }
        if (parents.Count == 1)
            return parents[0];
        why = parents.Count == 0 ? $"neither the line nor a parent of it has a currency column ({CurrencyColumns[0]})." : "the line has several parents with a currency column.";
        return null;
    }

    private static bool IsAmount(ColumnModel column) => column.IsIntegerColumn || column.IsDecimalColumn || column.IsMoneyColumn;

    private static ColumnModel? Column(TableModel table, string? named, string[] defaults) =>
        named is not null
            ? table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(named))
            : defaults.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).FirstOrDefault(c => c is not null);
}
