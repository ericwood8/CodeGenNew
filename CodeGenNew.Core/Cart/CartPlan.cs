using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Stock;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Cart;

/// <summary> The order a cart is checked out into and an order is copied back from. <c>Copies</c> are line columns filled from the product column of the same name (item number, description). </summary>
public sealed record CartOrderShape(TableModel Table, ColumnModel Key, ColumnModel Buyer, ColumnModel? Status, string? PlacedStatus, ColumnModel? Currency, ColumnModel? Total, ColumnModel? PlacedOn,
    TableModel Line, ColumnModel LineKey, ColumnModel LineOrder, ColumnModel LineProduct, ColumnModel LineQuantity, ColumnModel LinePrice, IReadOnlyList<(ColumnModel Target, ColumnModel Source)> Copies, ColumnModel? Owner)
{
    public ColumnModel? Tenant { get; init; }
    public ColumnModel? LineTenant { get; init; }
    public CartThrough? Through { get; init; }

    /// <summary> Order columns that take the value of the cart column of the same name and type at checkout (the profit center, the ship method, the purchase order number). A column that cannot be NULL
    /// refuses the checkout while the cart has no value for it. </summary>
    public IReadOnlyList<(ColumnModel Target, ColumnModel Source)> FromCart { get; init; } = [];

    /// <summary> Whole-number columns of the order that cannot be NULL and default to a number in the database (the status a new order starts in): the entity would write 0, so checkout writes the default. </summary>
    public IReadOnlyList<(ColumnModel Column, string Value)> Defaults { get; init; } = [];

    /// <summary> The same for the order line; <see cref="CartOrderShape.Copies"/> targets are in it too, for the custom lines that copy nothing. </summary>
    public IReadOnlyList<(ColumnModel Column, string Value)> LineDefaults { get; init; } = [];

    /// <summary> The whole-number <c>LineNumber</c> column of the order line: 1, 2, 3 in the order of the cart's lines. </summary>
    public ColumnModel? LineNumber { get; init; }

    /// <summary> The text column that holds the number a buyer knows the order by (<c>OrderNumber</c>); the order's key is shown when there is none. </summary>
    public ColumnModel? Number { get; init; }

    /// <summary> An order status held as a key to a lookup table (<c>OrderStatusId</c>): the order tracker answers the lookup's text, since the order has no text status. </summary>
    public CartStatusLabel? StatusLabel { get; init; }

    /// <summary> What the buyer has to choose on the cart before it can be checked out: a nullable cart key to a lookup (the ship method) that the order cannot do without. </summary>
    public IReadOnlyList<CartNeed> Needs { get; init; } = [];

    /// <summary> The order line states a quantity in a unit (<c>UnitLineTables</c>): checkout writes the unit and the quantity in it. </summary>
    public Units.UnitLineShape? Units { get; init; }
}

/// <summary> A table owned through a parent row (<c>OwnedChildren</c>): <c>Link</c> is the table's foreign key, <c>Owner</c> the parent's owner column. </summary>
public sealed record CartThrough(ColumnModel Link, TableModel Parent, ColumnModel Key, ColumnModel Owner);

/// <summary> A cart status held as a key to a lookup table: <c>Column</c>, the status column of the cart, is a whole-number key to <c>Lookup</c>, and <c>Code</c> is the text of the lookup that names each status (OPEN, CONVERTED, ABANDONED). </summary>
public sealed record CartStatusKey(ColumnModel Column, TableModel Lookup, ColumnModel Key, ColumnModel Code);

/// <summary> A cart column the order needs filled (<c>Column</c> allows NULL on the cart, its order column does not): a key to <c>Lookup</c> whose <c>Text</c> the buyer reads. </summary>
public sealed record CartNeed(ColumnModel Column, TableModel Lookup, ColumnModel Key, ColumnModel Text);

/// <summary> A status column that is a key to <c>Lookup</c>, whose <c>Text</c> column is what a person reads (the name of the status). </summary>
public sealed record CartStatusLabel(ColumnModel Column, TableModel Lookup, ColumnModel Key, ColumnModel Text);

/// <summary> A visitor's cart column that cannot be NULL, taken from the row of <c>Table</c> whose text <c>Host</c> is the host name of the request (the profit center a site belongs to). </summary>
public sealed record CartHostKey(ColumnModel Target, TableModel Table, ColumnModel Key, ColumnModel Host);

/// <summary> A buyer's saved lists (<c>SavedListTables</c>). </summary>
public sealed record SavedListShape(TableModel List, ColumnModel Key, ColumnModel Buyer, ColumnModel Name, TableModel Item, ColumnModel ItemKey, ColumnModel ItemList, ColumnModel ItemProduct, ColumnModel Quantity, ColumnModel? Owner)
{
    public ColumnModel? Tenant { get; init; }
    public ColumnModel? ItemTenant { get; init; }
    public CartThrough? Through { get; init; }

    /// <summary> The saved list line states a quantity in a unit (<c>UnitLineTables</c>): adding the list puts the lines in the cart in their units. </summary>
    public Units.UnitLineShape? Units { get; init; }
}

/// <summary> The signed-in people who are buyers (<c>CartUserBuyerColumn</c>): a person with a value there reaches only that buyer's carts, lists and orders. </summary>
public sealed record CartPerson(TableModel Table, ColumnModel Name, ColumnModel Buyer);

/// <summary> The tables an abandoned cart and its lines move to (the cart table's and the line table's names with <c>Archive</c>); <c>Copied</c> are the source columns each has. </summary>
public sealed record CartArchiveShape(TableModel Cart, IReadOnlyList<(ColumnModel From, ColumnModel To)> Copied, ColumnModel? Stamp, TableModel Item, IReadOnlyList<(ColumnModel From, ColumnModel To)> ItemCopied, ColumnModel? ItemStamp);

/// <summary> The columns that hold a custom line (<c>QuickOrderCustomLines</c>): a line with no product, named by the buyer. Each allows NULL. </summary>
public sealed record CartCustomColumns(ColumnModel Name, ColumnModel? Maker, ColumnModel? Note, ColumnModel? Image)
{
    /// <summary> The most characters a column holds, or 0 when it has no limit. </summary>
    public static int Limit(ColumnModel? column) => column is { CharacterLength: > 0 } ? column.CharacterLength : 0;
}

/// <summary> The other numbers of a product, a row each: <c>Link</c> points at the product and <c>Value</c> holds the number. With a type table that has <c>IsSearched</c>, only the numbers of a searched type count. </summary>
public sealed record CartNumberList(TableModel Table, ColumnModel Link, ColumnModel Value, ColumnModel? Type = null, TableModel? TypeTable = null, ColumnModel? TypeKey = null, ColumnModel? Searched = null);

/// <summary> A cart, its lines and the products they name. <c>MatchColumns</c> are the product columns a pasted number is matched against. </summary>
public sealed record CartShape(TableModel Cart, ColumnModel Key, ColumnModel Buyer, TableModel BuyerTable, ColumnModel BuyerKey, ColumnModel? BuyerName,
    ColumnModel Status, ColumnModel? Currency, ColumnModel? Created, ColumnModel? Touched, ColumnModel? Order,
    TableModel Item, ColumnModel ItemKey, ColumnModel ItemCart, ColumnModel ItemProduct, ColumnModel Quantity, ColumnModel UnitPrice, ColumnModel? Added,
    TableModel Product, ColumnModel ProductKey, ColumnModel? Number, ColumnModel? Description, ColumnModel? Price, IReadOnlyList<ColumnModel> MatchColumns,
    CartOrderShape? Orders, SavedListShape? Lists, PriceListShape? Prices, StockShape? Stock, ManufacturerNumberShape? Makers, ColumnModel? Owner)
{
    /// <summary> Where a pasted number is looked for after the product's own columns, or null. </summary>
    public CartNumberList? Numbers { get; init; }

    /// <summary> Whether quantities are whole numbers. </summary>
    public bool WholeQuantities => Quantity.IsIntegerColumn;

    /// <summary> Whole-number columns of the cart that cannot be NULL and default to a number in the database: the entity would write 0, so the cart writes the default. </summary>
    public IReadOnlyList<(ColumnModel Column, string Value)> Defaults { get; init; } = [];

    /// <summary> The date column that says when the cart was converted (<c>ConvertedOn</c>), which allows NULL: checkout writes it with the status. </summary>
    public ColumnModel? ConvertedOn { get; init; }

    /// <summary> Cart columns that cannot be NULL and take the value of the buyer's column of the same name and type when the cart is opened (the profit center a customer belongs to). </summary>
    public IReadOnlyList<(ColumnModel Target, ColumnModel Source)> FromBuyer { get; init; } = [];

    /// <summary> With <c>CartAnonymous</c>: the <see cref="FromBuyer"/> columns of a visitor's cart, taken from the row that names the host of the request (the first row answers a host nobody names). </summary>
    public IReadOnlyList<CartHostKey> FromHost { get; init; } = [];

    /// <summary> Set when <see cref="Status"/> is a key to a lookup table: the ASP.NET API compares the keys of the status words, which it reads from the lookup once. Null for a text status. </summary>
    public CartStatusKey? StatusKey { get; init; }

    /// <summary> The product column that describes a product whose <c>Description</c> is empty (its name). </summary>
    public ColumnModel? DescriptionFallback { get; init; }

    /// <summary> The column that keeps the hash of an anonymous cart's session key; null unless <c>CartAnonymous</c>. </summary>
    public ColumnModel? Session { get; init; }

    /// <summary> <c>AvailabilityBadges</c> on a product table that has the catalog routes: a cart line says what is available in the words of the catalog, in place of the quantity. </summary>
    public bool Availability { get; init; }

    /// <summary> <c>HighlightedPicks</c>: the cart page has the strip of featured products. </summary>
    public bool Picks { get; init; }

    /// <summary> <c>PageStrips</c>: the cart page ends with the named strips of the home. </summary>
    public bool PageStrips { get; init; }

    /// <summary> <c>HomeCarousel</c>: the Highlighted Picks show a few products at a time. </summary>
    public bool Carousel { get; init; }

    public CartPerson? Person { get; init; }

    /// <summary> The custom line columns of the cart item table; null unless <c>QuickOrderCustomLines</c>. </summary>
    public CartCustomColumns? Custom { get; init; }

    /// <summary> The same columns of the order line table, when the cart is checked out. </summary>
    public CartCustomColumns? CustomOrder { get; init; }

    /// <summary> The buyer's note on a line (<c>CartItemNoteColumn</c>): a text column of the cart item table that allows NULL. </summary>
    public ColumnModel? Note { get; init; }

    /// <summary> The order line column of the same name, which a checkout copies the note to. </summary>
    public ColumnModel? NoteOrder { get; init; }
    public CartArchiveShape? Archive { get; init; }
    public ColumnModel? Tenant { get; init; }
    public ColumnModel? ItemTenant { get; init; }
    public ColumnModel? ProductOwner { get; init; }
    public CartThrough? ProductThrough { get; init; }
    /// <summary> The cart belongs to its buyer's owner. </summary>
    public CartThrough? OwnerThrough { get; init; }

    /// <summary> The cart line states a quantity in a unit of the product (<c>UnitLineTables</c> names the cart item table): a product is put in the cart in a unit, and the cart view answers the unit and the quantity in it. </summary>
    public Units.UnitLineShape? Units { get; init; }
    public ColumnModel? ProductTenant { get; init; }
    public ColumnModel? BuyerTenant { get; init; }

    /// <summary> Checkout holds each line's quantity for the order (the products have stock levels, <c>StockTables</c>). </summary>
    public bool HoldsStock => Orders is not null && Stock is not null;

    /// <summary> The order statuses that commit and release the stock a checkout held. </summary>
    public string? CommitStatus { get; init; }
    public string? ReleaseStatus { get; init; }

    /// <summary> Whether an order's status settles its holds. </summary>
    public bool Settles => CommitStatus is not null || ReleaseStatus is not null;

    /// <summary> Whether any table the cart writes belongs to a tenant. </summary>
    public bool Tenanted => Tenant is not null || ItemTenant is not null || Orders is { Tenant: not null } or { LineTenant: not null } || Lists is { Tenant: not null };
}

/// <summary> The words, problem types and routes of the cart, the same in every stack. </summary>
public static class CartWords
{
    public const string ClosedType = ProblemTypes.Prefix + "cart-closed";
    public const string ClosedTitle = "Cart closed";
    public const string InvalidType = ProblemTypes.Prefix + "cart-invalid";
    public const string NoSite = "No site answers to this address.";
    public const string InvalidTitle = "Not a valid cart request";
    public const string UnknownType = ProblemTypes.Prefix + "cart-unknown";
    public const string UnknownTitle = "Not found";
    public const string EmptyType = ProblemTypes.Prefix + "cart-empty";
    public const string EmptyTitle = "Cart empty";
    public const string PriceChangedType = ProblemTypes.Prefix + "cart-price-changed";
    public const string PriceChangedTitle = "Prices changed";

    public const string NoCart = "There is no such cart.";
    public const string NoBuyer = "There is no such customer.";
    public const string NoProduct = "There is no such product.";
    public const string NoOrder = "This customer has no such order.";
    public const string NoList = "This customer has no such saved list.";
    public const string NotInCart = "The product is not in the cart.";
    public const string Closed = "The cart is no longer open.";
    public const string Empty = "The cart has no lines.";
    public const string QuantityPositive = "The quantity must be greater than zero.";
    public const string QuantityWhole = "The quantity must be a whole number.";
    public const string NoPrice = "There is no price for this product.";
    public const string MixedUnits = "This product is in two different units; use one unit for it.";
    public const string PriceChanged = "Prices changed since the products were added. The cart now has today's prices; check out again to accept them.";
    public const string NeedsBuyer = "Give the customer (customer=).";
    public const string NeedsTenant = "Sign in to a tenant to use carts.";
    public const string NeedsSignIn = "Sign in first.";
    public const string NotAnonymous = "This cart already has a customer.";

    public const string ShortStockType = ProblemTypes.Prefix + "cart-short-stock";
    public const string ShortStockTitle = "Not enough stock";
    public const string ShortStock = "Not enough stock for: ";

    public const string CatalogRoute = "catalog";
    /// <summary> The most products one catalog search answers. </summary>
    public const int CatalogTake = 50;
    public const string BusyType = ProblemTypes.Prefix + "cart-too-many";
    public const string BusyTitle = "Too many requests";
    public const string Busy = "Too many requests from this address. Wait a minute.";
    public const string NoShop = "There is no shop at this address.";
    public const string MineRoute = "mine";
    public const string GuestRoute = "open-anonymous";
    public const string ClaimRoute = "claim";
    /// <summary> The request header that carries an anonymous cart's session key. </summary>
    public const string SessionHeader = "X-Cart-Session";
    public const string HoldReference = "order ";

    // why a pasted line was not added
    public const string NoQuantity = "No quantity found.";
    public const string ZeroQuantity = "The quantity must be more than zero.";
    public const string NoMatch = "No product has this number.";
    public const string ManyMatches = "More than one product has this number.";

    /// <summary> With <c>QuickOrderChoices</c>: the most candidates a held line lists. </summary>
    public const int ChoiceLimit = 10;

    // with QuickOrderCustomLines: a line that matches no product is kept under the name the buyer typed
    public const string CustomRoute = "custom";
    public const string CustomMaker = "MISC";
    public const string CustomNote = "TBD";
    public const string NeedsPrice = "Needs a price.";
    public const string NoLine = "There is no such line.";
    public const string NoCustomName = "Give the product a name.";

    // with QuickOrderExcel: the template to fill in and the file that comes back
    public const string TemplateRoute = "quick-order/template";
    public const string UploadRoute = "upload";
    public const string TemplateFile = "quick-order.xlsx";
    public const string TemplateSheet = "Quick order";
    public const string TemplateNumber = "Catalog number";
    public const string TemplateQuantity = "Quantity";
    public const string TemplateUnit = "Unit";
    public const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string NeedsFile = "Send an .xlsx file.";
    public const string NotXlsx = "The file is not an .xlsx workbook.";
    public const string TooBig = "The file is larger than the limit.";

    public const string Open = "open";
    public const string Converted = "converted";
    public const string Abandoned = "abandoned";
    public const string Placed = "placed";

    public const string BuyerQuery = "customer";
    public const string OpenRoute = "open";
    public const string ViewRoute = "view";
    public const string ProductsRoute = "products";
    /// <summary> The last segment of the route that writes a line's note: <c>PUT {id}/products/{product}/note</c>. </summary>
    public const string NoteRoute = "note";
    /// <summary> <c>GET {id}/count</c>: how many lines and how much quantity a cart holds. </summary>
    public const string CountRoute = "count";
    public const string NeedsRoute = "needs";
    public const string NoChoice = "There is no such choice.";
    /// <summary> <c>POST {id}/products/{product}/save-for-later</c>: the line moves into the buyer's saved list of this name. </summary>
    public const string SaveRoute = "save-for-later";
    public const string SavedListName = "Saved for later";
    public const string ByMakerRoute = "by-manufacturer";
    public const string QuickRoute = "quick-order";
    public const string ReorderRoute = "reorder";
    public const string AddListRoute = "add-list";
    public const string ChoicesRoute = "choices";
    public const string CheckoutRoute = "checkout";
    public const string ExpireRoute = "expire";

    /// <summary> The most lines one paste may hold. </summary>
    public const int PasteLimit = 500;
    public const string TooMany = "Paste at most 500 lines at a time.";
}

/// <summary> <c>CartTable=Cart</c>, <c>CartItemTable</c> (the cart table's name plus <c>Item</c>), <c>CartOrderTable</c> and <c>CartOrderLineTable</c> (with them a cart is checked out and an order put back),
/// <c>CartExpiryDays</c> and <c>SavedListTables=SavedList:SavedListItem</c>. The columns are found by their foreign keys and usual names. </summary>
public static class CartPlan
{
    public const int DefaultExpiryDays = 30;
    public const int DefaultHoldDays = 7;
    private static readonly string[] HostNames = ["HostName", "Host", "Domain"];
    private static readonly string[] ConvertedNames = ["ConvertedOn", "ConvertedAt"];
    private static readonly string[] SessionNames = ["SessionKey", "SessionToken", "SessionHash"];

    internal static readonly string[] StatusNames = ["Status", "CartStatus", "State"];
    internal static readonly string[] CurrencyNames = ["CurrencyCode", "Currency"];
    private static readonly string[] CreatedNames = ["CreatedOn", "CreatedAt", "Created"];
    private static readonly string[] TouchedNames = ["LastTouchedOn", "UpdatedOn", "UpdatedAt", "ModifiedOn"];
    internal static readonly string[] QuantityNames = ["Quantity", "Qty"];
    internal static readonly string[] UnitPriceNames = ["UnitPrice", "Price", "ItemPrice"];
    private static readonly string[] AddedNames = ["AddedOn", "AddedAt", "CreatedOn"];
    private static readonly string[] ProductPriceNames = ["ListPrice", "UnitPrice", "Price", "SellPrice"];
    internal static readonly string[] OrderNumberNames = ["OrderNumber", "OrderNo", "Number"];
    private static readonly string[] NumberNames = ["ItemNumber", "Sku", "ProductNumber", "PartNumber", "CatalogNumber", "Number", "ProductCode", "ItemCode", "Upc", "AlternatePartNumber", "Barcode", "Gtin", "Ean"];
    private static readonly string[] DescriptionNames = ["Description", "ItemDescription", "ProductName", "Name", "Title"];
    private static readonly string[] BuyerNames = ["Name", "CustomerName", "CompanyName", "Title"];
    internal static readonly string[] TotalNames = ["Total", "TotalAmount", "OrderTotal"];
    internal static readonly string[] PlacedNames = ["PlacedOn", "OrderDate", "OrderedOn", "PlacedAt"];

    public static bool IsListed(ProjectSettings project) => project.CartTable.Length > 0;

    /// <summary> Whether the cart is generated for this database: the setting is there and resolves. </summary>
    public static CartShape? For(DatabaseModel database, ProjectSettings project) => IsListed(project) ? Resolve(database, project, out _) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        if (!IsListed(project))
        {
            return project.SavedListTables.Length > 0 ? ["SavedListTables needs CartTable: a saved list is put into a cart."]
                : project.CartAnonymous || project.CartUserBuyerColumn.Length > 0 ? ["CartAnonymous and CartUserBuyerColumn need CartTable."] : [];
        }
        Resolve(database, project, out string? problem);
        var problems = new List<string>();
        if (problem is not null)
            problems.Add(problem);
        if (project.AccessModeFor(database.Dialect) != DbAccessMode.LinqOverEf)
            problems.Add("CartTable needs AccessMode=Ef.");
        return problems;
    }

    internal static TableModel? Table(DatabaseModel database, string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));

    internal static ColumnModel? Named(TableModel table, string[] names, Func<ColumnModel, bool> fits) =>
        names.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && fits(c))).FirstOrDefault(c => c is not null);

    // the one single-column foreign key of a table to another table
    internal static ColumnModel? KeyTo(TableModel from, TableModel to) =>
        from.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(to.TableName))
            .Select(f => from.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is not null);

    internal static ColumnModel? SingleKey(TableModel table) => table.PrimaryKeyColumns is [{ IsIntegerColumn: true } key] ? key : null;

    internal static bool IsAmount(ColumnModel c) => (c.IsIntegerColumn || c.IsNumericColumn || c.SqlType is System.Data.SqlDbType.Money or System.Data.SqlDbType.SmallMoney) && !c.IsPrimaryKey;

    // a column an insert must give a value: not null, not an identity, no default and not computed
    internal static bool MustFill(ColumnModel c) => !c.IsNullable && !c.IsIdentity && !c.IsComputed && c.DatabaseDefaultSql is null;

    /// <summary> Whole-number columns that cannot be NULL and have a plain number (not 0) as their database default, left out of <paramref name="written"/>. The generated entity writes 0 for them,
    /// which a key to a lookup refuses, so the cart writes the default itself. </summary>
    internal static List<(ColumnModel Column, string Value)> NumberDefaults(TableModel table, IEnumerable<ColumnModel?> written)
    {
        var names = written.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = new List<(ColumnModel, string)>();
        foreach (var c in table.Columns.Where(c => !c.IsNullable && c.IsIntegerColumn && !c.IsIdentity && !c.IsComputed && !c.IsPrimaryKey && !names.Contains(c.Name)))
        {
            var match = c.DatabaseDefaultSql is null ? null : System.Text.RegularExpressions.Regex.Match(c.DatabaseDefaultSql.Trim(), @"^\(*(-?\d+)\)*$");
            if (match is { Success: true } && match.Groups[1].Value != "0")
                found.Add((c, match.Groups[1].Value));
        }
        return found;
    }

    private static string? Unfilled(TableModel table, IEnumerable<ColumnModel?> written)
    {
        var names = written.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = table.Columns.Where(c => MustFill(c) && !names.Contains(c.Name)).Select(c => c.Name).ToList();
        return missing.Count == 0 ? null : $"{table.TableName} has columns that need a value the cart cannot give ({string.Join(", ", missing)}); give them defaults or allow NULL";
    }

    // a table's own owner column, or its owner through a parent. A cart, order or list is served through a parent only by the buyer column, which the cart writes; a product through any parent
    private static string? OwnerProblem(DatabaseModel database, TableModel table, ColumnModel? buyer, ProjectSettings project, out ColumnModel? owner, out CartThrough? through)
    {
        owner = OwnedTable.OwnerColumn(table, project);
        through = null;
        if (owner is not null || OwnedTable.Through(table, project) is not { } link)
            return null;
        var parent = Table(database, link.ParentTable);
        var column = table.FindColumn(link.ForeignKey);
        var key = parent?.FindColumn(link.ParentKey);
        var parentOwner = parent is null ? null : OwnedTable.OwnerColumn(parent, project);
        if (column is null || parent is null || key is null || parentOwner is null)
            return $"{table.TableName} is owned through {link.ParentTable}, which has no owner column";
        if (buyer is not null && column != buyer)
            return $"{table.TableName} is owned through {link.ParentTable} by {column.Name}; the cart serves ownership through the buyer ({buyer.Name}) only";
        through = new CartThrough(column, parent, key, parentOwner);
        return null;
    }

    private static ColumnModel? TenantOf(TableModel table, ProjectSettings project) => TenantPlan.OwnedBy(table, project)?.Column;

    internal static CartPerson? PersonOf(DatabaseModel database, ProjectSettings project, TableModel buyerTable, out string? problem)
    {
        problem = null;
        if (project.CartUserBuyerColumn.Length == 0)
            return null;
        if (!project.ApiAuth || UserTable.Resolve(database, project).Plan is not { } people)
        {
            problem = "CartUserBuyerColumn needs ApiAuth and a UserTable.";
            return null;
        }
        var column = people.Table.FindColumn(project.CartUserBuyerColumn);
        if (column is not { IsIntegerColumn: true } || !people.Table.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(column.Name) && f.ReferencedTable.EqualsIgnoreCase(buyerTable.TableName)))
        {
            problem = $"CartUserBuyerColumn: {people.Table.TableName}.{project.CartUserBuyerColumn} must be a whole-number column with a foreign key to {buyerTable.TableName}.";
            return null;
        }
        return new CartPerson(people.Table, people.UserName, column);
    }

    private static CartArchiveShape? ArchiveOf(DatabaseModel database, TableModel cart, ColumnModel key, TableModel item, ColumnModel itemCart)
    {
        if (Table(database, ArchivePlan.ArchiveName(cart.TableName)) is not { PrimaryKeyColumns.Count: > 0 } carts || Table(database, ArchivePlan.ArchiveName(item.TableName)) is not { PrimaryKeyColumns.Count: > 0 } items)
            return null;

        bool refusesIdentity = DialectInfo.For(database.Dialect).RefusesKeyForIdentityColumn;
        List<(ColumnModel From, ColumnModel To)> Pairs(TableModel from, TableModel to) =>
            from.Columns.Where(c => !c.IsComputed).Select(c => (From: c, To: to.FindColumn(c.Name))).Where(p => p.To is { IsComputed: false } && !(p.To.IsIdentity && refusesIdentity)).Select(p => (p.From, p.To!)).ToList();
        var copied = Pairs(cart, carts);
        var itemCopied = Pairs(item, items);
        if (!copied.Any(p => p.From == key) || !itemCopied.Any(p => p.From == itemCart))
            return null;
        static ColumnModel? Stamp(TableModel table) => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(ArchivePlan.ArchivedOnName) && c.IsDateColumn);
        return new CartArchiveShape(carts, copied, Stamp(carts), items, itemCopied, Stamp(items));
    }

    // "placed", unless the table's checks name the status values and leave it out: then the column's default
    internal static string StatusWhenPlaced(TableModel order, ColumnModel status)
    {
        var checks = order.CheckConstraints.Where(c => c.Definition.Contains(status.DbName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (checks.Count == 0 || checks.Any(c => c.Definition.Contains("'" + CartWords.Placed + "'", StringComparison.OrdinalIgnoreCase)))
            return CartWords.Placed;
        string text = status.DatabaseDefaultSql ?? "";
        int from = text.IndexOf('\''), to = text.LastIndexOf('\'');
        return from >= 0 && to > from ? text[(from + 1)..to] : CartWords.Placed;
    }

    private static CartShape? Resolve(DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        string cartName = project.CartTable, itemName = project.CartItemTable.Length > 0 ? project.CartItemTable : project.CartTable + "Item";
        if (Table(database, cartName) is not { } cart)
            return Fail($"CartTable: {cartName} is not a table of the database.", out problem);
        if (Table(database, itemName) is not { } item)
            return Fail($"CartItemTable: {itemName} is not a table of the database.", out problem);
        var key = SingleKey(cart);
        var itemKey = SingleKey(item);
        if (key is null || itemKey is null)
            return Fail($"CartTable: {cart.TableName} and {item.TableName} each need a single whole-number key.", out problem);

        TableModel? orderTable = null, lineTable = null;
        if (project.CartOrderTable.Length > 0)
        {
            orderTable = Table(database, project.CartOrderTable);
            lineTable = Table(database, project.CartOrderLineTable.Length > 0 ? project.CartOrderLineTable : project.CartOrderTable + "Line");
            if (orderTable is null || lineTable is null)
                return Fail("CartOrderTable and CartOrderLineTable must name tables of the database.", out problem);
        }

        var order = orderTable is null ? null : KeyTo(cart, orderTable);
        var keyedStatus = StatusKeyOf(cart, database);
        var buyerKeys = cart.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencingColumns[0].EqualsIgnoreCase(keyedStatus?.Column.Name ?? "") && (orderTable is null || !f.ReferencedTable.EqualsIgnoreCase(orderTable.TableName))
            && (project.TenantTable is null || !f.ReferencedTable.EqualsIgnoreCase(project.TenantTable))).ToList();
        var buyerFk = buyerKeys.FirstOrDefault(f => f.ReferencingColumns[0].EqualsIgnoreCase("CustomerId") || f.ReferencingColumns[0].EqualsIgnoreCase("BuyerId"))
            ?? (buyerKeys.Count(f => f.ReferencingColumns[0].EndsWith("CustomerId", StringComparison.OrdinalIgnoreCase) || f.ReferencingColumns[0].EndsWith("BuyerId", StringComparison.OrdinalIgnoreCase)) == 1
                ? buyerKeys.First(f => f.ReferencingColumns[0].EndsWith("CustomerId", StringComparison.OrdinalIgnoreCase) || f.ReferencingColumns[0].EndsWith("BuyerId", StringComparison.OrdinalIgnoreCase)) : null)
            ?? (buyerKeys.Count == 1 ? buyerKeys[0] : null);
        var buyer = buyerFk is null ? null : cart.FindColumn(buyerFk.ReferencingColumns[0]);
        var buyerTable = buyerFk is null ? null : Table(database, buyerFk.ReferencedTable);
        if (buyer is null || buyerTable is null || SingleKey(buyerTable) is not { } buyerKey || !buyer.IsIntegerColumn)
            return Fail($"CartTable: {cart.TableName} needs a foreign key to the table of buyers (CustomerId).", out problem);
        var status = Named(cart, StatusNames, c => c.IsStringColumn);
        CartStatusKey? statusKey = null;
        if (status is null && keyedStatus is { } keyed)
        {
            status = keyed.Column;
            statusKey = keyed;
        }
        if (status is null)
            return Fail($"CartTable: {cart.TableName} needs a text column Status, or a key CartStatusId to a table with a text Code.", out problem);
        var currency = Named(cart, CurrencyNames, c => c.IsStringColumn);
        var created = Named(cart, CreatedNames, c => c.IsDateColumn);
        var touched = Named(cart, TouchedNames, c => c.IsDateColumn);

        var itemCart = KeyTo(item, cart);
        var unitTables = Units.UnitPlan.All(database, project).Select(u => u.UnitTable.TableName).ToList();
        var productFk = item.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(cart.TableName)
            && (project.TenantTable is null || !f.ReferencedTable.EqualsIgnoreCase(project.TenantTable)) && !unitTables.Any(t => t.EqualsIgnoreCase(f.ReferencedTable))
            && !IsUnitLabel(item, f)).ToList() is [var only] ? only : null;
        var itemProduct = productFk is null ? null : item.FindColumn(productFk.ReferencingColumns[0]);
        var product = productFk is null ? null : Table(database, productFk.ReferencedTable);
        var quantity = Named(item, QuantityNames, IsAmount);
        var unitPrice = Named(item, UnitPriceNames, IsAmount);
        if (itemCart is null || itemProduct is null || product is null || SingleKey(product) is not { } productKey || !itemProduct.IsIntegerColumn || quantity is null || unitPrice is null)
            return Fail($"CartItemTable: {item.TableName} needs a foreign key to {cart.TableName}, one foreign key to the products, Quantity and UnitPrice.", out problem);
        var added = Named(item, AddedNames, c => c.IsDateColumn);

        CartCustomColumns? custom = null, customOrder = null;
        if (project.QuickOrderCustomLines)
        {
            if (!itemProduct.IsNullable)
                return Fail($"QuickOrderCustomLines: {item.TableName}.{itemProduct.Name} must allow NULL, because a custom line has no product.", out problem);
            custom = CustomOf(item);
            if (custom is null)
                return Fail($"QuickOrderCustomLines: {item.TableName} needs a text column CustomName that allows NULL (and may have CustomManufacturer, CustomNote and CustomImage).", out problem);
            if (UnitsOf(item, product, project, database) is not null || ArchiveOf(database, cart, key, item, itemCart) is not null)
                return Fail("QuickOrderCustomLines cannot be used with UnitLineTables on the cart lines or with the archive tables of the cart.", out problem);
        }

        ColumnModel? note = null, noteOrder = null;
        if (project.CartItemNoteColumn.Length > 0)
        {
            note = item.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(project.CartItemNoteColumn) && c.IsStringColumn && c.IsNullable);
            if (note is null)
                return Fail($"CartItemNoteColumn: {item.TableName} needs a text column {project.CartItemNoteColumn} that allows NULL.", out problem);
        }

        // the number a buyer sees is the first column of the usual names that always has a value (an alternate item number may be empty)
        var number = Named(product, NumberNames, c => c.IsStringColumn && !c.IsNullable) ?? Named(product, NumberNames, c => c.IsStringColumn);
        var description = Named(product, DescriptionNames, c => c.IsStringColumn && c != number);
        // a product with a name and no description is described by its name
        var descriptionFallback = description is null ? null : Named(product, DescriptionNames, c => c.IsStringColumn && c != number && c != description);
        var price = Named(product, ProductPriceNames, IsAmount);
        var matches = NumberNames.Select(n => product.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).OfType<ColumnModel>().ToList();
        var makers = ManufacturerNumberPlan.For(product, project, database);
        if (makers is not null)
        {
            number = makers.Number;
            matches = [makers.Number, .. makers.Others];
        }
        var numberList = makers is { Numbers: { } old, Link: { } oldLink, Value: { } oldValue } ? new CartNumberList(old, oldLink, oldValue) : null;
        if (project.CartNumberTable.Length > 0)
        {
            numberList = NumberList(project.CartNumberTable, product, database);
            if (numberList is null)
                return Fail($"CartNumberTable: {project.CartNumberTable} needs to be a table with a key to {product.TableName} and a text column named {string.Join(" or ", NumberValueNames)}.", out problem);
        }
        if (matches.Count == 0)
            return Fail($"CartTable: {product.TableName} needs a number column (ItemNumber, Sku, CatalogNumber) a pasted line can name.", out problem);

        var prices = database.Tables.Select(t => PriceListPlan.For(t, project, database)).OfType<PriceListShape>()
            .FirstOrDefault(s => s.Table.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(s.Item.Name) && f.ReferencedTable.EqualsIgnoreCase(product.TableName)));
        if (prices is null && price is null)
            return Fail($"CartTable: {product.TableName} needs a price column (ListPrice) or a price list of PriceListTables.", out problem);
        // the products' stock: a table with no location when there is one, else the stock per location, which a checkout takes from the locations with the most
        var stock = database.Tables.Select(t => StockPlan.ForLevel(t, project, database)).OfType<StockShape>().Where(s => s.ItemTable.TableName.EqualsIgnoreCase(product.TableName)).OrderBy(s => s.Place is null ? 0 : 1).FirstOrDefault();

        if (OwnerProblem(database, cart, buyer, project, out var cartOwner, out var cartThrough) is { } ownerProblem)
            return Fail($"CartTable: {ownerProblem}.", out problem);
        if (OwnerProblem(database, product, null, project, out var productOwner, out var productThrough) is { } productProblem)
            return Fail($"CartTable: {productProblem}.", out problem);
        var productTenant = TenantOf(product, project);
        var cartTenant = TenantOf(cart, project);
        var itemTenant = TenantOf(item, project);

        ColumnModel? session = null;
        if (project.CartAnonymous)
        {
            session = Named(cart, SessionNames, c => c.IsStringColumn && (c.CharacterLength <= 0 || c.CharacterLength >= 64));
            if (session is not { IsNullable: true } || !buyer.IsNullable)
                return Fail($"CartAnonymous: {cart.TableName} needs a text column SessionKey of at least 64 characters, and both it and {buyer.Name} must allow NULL.", out problem);
            if (cartOwner is not null || productOwner is not null || cartThrough is not null || productThrough is not null)
                return Fail("CartAnonymous cannot be used when carts or products belong to an owner: a visitor who has not signed in has none.", out problem);
            if (project.TenantTable is not null && TenantPlan.HostColumnOf(database, project) is null)
                return Fail("CartAnonymous with TenantTable needs TenantHostColumn: a visitor's tenant is the one the host name names.", out problem);
        }
        var person = PersonOf(database, project, buyerTable, out string? personProblem);
        if (personProblem is not null)
            return Fail(personProblem, out problem);

        var cartWritten = new[] { buyer, status, currency, created, touched, cartOwner, cartTenant, session, order }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fromBuyer = cart.Columns.Where(c => MustFill(c) && !cartWritten.Contains(c.Name) && !c.IsPrimaryKey && !c.IsDateColumn)
            .Select(c => (Target: c, Source: buyerTable.Columns.FirstOrDefault(p => p.Name.EqualsIgnoreCase(c.Name) && p.CSharpBase() == c.CSharpBase() && !p.IsPrimaryKey)))
            .Where(pair => pair.Source is not null).Select(pair => (pair.Target, pair.Source!)).ToList();
        var fromHost = new List<CartHostKey>();
        if (project.CartAnonymous)
        {
            foreach (var (target, _) in fromBuyer)
            {
                var link = cart.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(target.Name));
                var owner = link is null ? null : Table(database, link.ReferencedTable);
                var ownerKey = owner is null ? null : SingleKey(owner);
                var host = owner is null ? null : HostNames.Select(n => owner.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).OfType<ColumnModel>().FirstOrDefault();
                if (owner is null || ownerKey is null || host is null)
                    return Fail($"CartAnonymous: {cart.TableName}.{target.Name} cannot be NULL and comes from the customer, which a visitor's cart has none of; allow NULL, or make it a key to a table with a text column HostName that names the site.", out problem);
                fromHost.Add(new CartHostKey(target, owner, ownerKey, host));
            }
        }
        var cartDefaults = NumberDefaults(cart, [buyer, status, currency, created, touched, cartOwner, cartTenant, session, order, .. fromBuyer.Select(c => c.Target)]);
        if (Unfilled(cart, [buyer, status, currency, created, touched, cartOwner, cartTenant, session, .. fromBuyer.Select(c => c.Target)]) is { } cartMissing)
            return Fail($"CartTable: {cartMissing}.", out problem);
        if (Unfilled(item, [itemCart, itemProduct, quantity, unitPrice, added, itemTenant, custom?.Name, custom?.Maker, custom?.Note, custom?.Image, note]) is { } itemMissing)
            return Fail($"CartItemTable: {itemMissing}.", out problem);

        CartOrderShape? orders = null;
        if (orderTable is not null)
        {
            var orderKey = SingleKey(orderTable);
            var lineKey = SingleKey(lineTable!);
            var orderBuyer = KeyTo(orderTable, buyerTable);
            var lineOrder = KeyTo(lineTable!, orderTable);
            var lineProduct = KeyTo(lineTable!, product);
            var lineQuantity = Named(lineTable!, QuantityNames, IsAmount);
            var linePrice = Named(lineTable!, UnitPriceNames, IsAmount);
            if (orderKey is null || lineKey is null || orderBuyer is null || lineOrder is null || lineProduct is null || lineQuantity is null || linePrice is null)
                return Fail($"CartOrderTable: {orderTable.TableName} needs a key to {buyerTable.TableName}, and {lineTable!.TableName} needs keys to {orderTable.TableName} and {product.TableName}, Quantity and UnitPrice.", out problem);
            var orderStatus = Named(orderTable, StatusNames, c => c.IsStringColumn);
            string? placed = orderStatus is null ? null : StatusWhenPlaced(orderTable, orderStatus);
            var orderCurrency = Named(orderTable, CurrencyNames, c => c.IsStringColumn);
            var total = Named(orderTable, TotalNames, IsAmount);
            var placedOn = Named(orderTable, PlacedNames, c => c.IsDateColumn);
            if (note is not null)
                noteOrder = lineTable!.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(note.Name) && c.IsStringColumn);
            var written = new[] { lineOrder, lineProduct, lineQuantity, linePrice, TenantOf(lineTable!, project), noteOrder }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var copies = lineTable!.Columns.Where(c => !written.Contains(c.Name) && !c.IsPrimaryKey && !c.IsComputed)
                .Select(c => (Target: c, Source: product.Columns.FirstOrDefault(p => p.Name.EqualsIgnoreCase(c.Name) && p.CSharpBase() == c.CSharpBase() && !p.IsPrimaryKey)))
                .Where(pair => pair.Source is not null).Select(pair => (pair.Target, pair.Source!)).ToList();
            if (OwnerProblem(database, orderTable, orderBuyer, project, out var orderOwner, out var orderThrough) is { } orderOwnerProblem)
                return Fail($"CartOrderTable: {orderOwnerProblem}.", out problem);
            if (orderOwner is not null && cartOwner is null)
                return Fail($"CartOrderTable: {orderTable.TableName} has its own owner column and {cart.TableName} none, so the cart has no owner to give its order.", out problem);
            var orderTenant = TenantOf(orderTable, project);
            var lineTenant = TenantOf(lineTable, project);
            var orderWritten = new[] { orderBuyer, orderStatus, orderCurrency, total, placedOn, orderOwner, orderTenant }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var fromCart = orderTable.Columns.Where(c => !orderWritten.Contains(c.Name) && !c.IsPrimaryKey && !c.IsIdentity && !c.IsComputed && !c.IsDateColumn)
                .Select(c => (Target: c, Source: cart.Columns.FirstOrDefault(p => p.Name.EqualsIgnoreCase(c.Name) && p.CSharpBase() == c.CSharpBase() && !p.IsPrimaryKey && p != status)))
                .Where(pair => pair.Source is not null).Select(pair => (pair.Target, pair.Source!)).ToList();
            var orderDefaults = NumberDefaults(orderTable, [orderBuyer, orderStatus, orderCurrency, total, placedOn, orderOwner, orderTenant, .. fromCart.Select(c => c.Target)]);
            var lineNumber = lineTable.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase("LineNumber") && c.IsIntegerColumn && !c.IsIdentity);
            if (Unfilled(orderTable, [orderBuyer, orderStatus, orderCurrency, total, placedOn, orderOwner, orderTenant, .. fromCart.Select(c => c.Target)]) is { } orderMissing)
                return Fail($"CartOrderTable: {orderMissing}.", out problem);
            var snapshot = SnapshotPlan.For(lineTable, project, database);
            // a snapshot column copied from the product is a copy too (the Rust API fills it from here)
            foreach (var copy in snapshot?.Copies.Where(c => c.Parent.TableName.EqualsIgnoreCase(product.TableName)) ?? [])
            {
                copies.RemoveAll(c => c.Item1.Name.EqualsIgnoreCase(copy.Target.Name));
                copies.Add((copy.Target, copy.Source));
            }
            if (custom is not null)
            {
                if (!lineProduct.IsNullable)
                    return Fail($"QuickOrderCustomLines: {lineTable.TableName}.{lineProduct.Name} must allow NULL, because the order line of a custom line has no product.", out problem);
                customOrder = CustomOf(lineTable);
                if (customOrder is null)
                    return Fail($"QuickOrderCustomLines: {lineTable.TableName} needs a text column CustomName that allows NULL (and may have CustomManufacturer, CustomNote and CustomImage).", out problem);
                if (stock is not null)
                    return Fail("QuickOrderCustomLines cannot be used with a checkout that holds stock (StockTables on the products).", out problem);
                if (copies.Any(c => MustFill(c.Item1) && !c.Item1.IsStringColumn) || snapshot?.Copies.Any(c => c.Parent.TableName.EqualsIgnoreCase(product.TableName)) == true)
                    return Fail($"QuickOrderCustomLines: {lineTable.TableName} has columns copied from the product that a custom line cannot fill; allow NULL, or use text columns.", out problem);
            }
            if (Unfilled(lineTable, [lineOrder, lineProduct, lineQuantity, linePrice, lineTenant, noteOrder, lineNumber, .. copies.Select(c => c.Target), .. snapshot?.Owned ?? [], customOrder?.Name, customOrder?.Maker, customOrder?.Note, customOrder?.Image]) is { } lineMissing)
                return Fail($"CartOrderLineTable: {lineMissing}.", out problem);
            orders = new CartOrderShape(orderTable, orderKey, orderBuyer, orderStatus, placed, orderCurrency, total, placedOn,
                lineTable, lineKey, lineOrder, lineProduct, lineQuantity, linePrice, copies, orderOwner) { FromCart = fromCart, Defaults = orderDefaults, LineDefaults = NumberDefaults(lineTable, [lineOrder, lineProduct, lineQuantity, linePrice, lineTenant, noteOrder, lineNumber, customOrder?.Name, customOrder?.Maker, customOrder?.Note, customOrder?.Image]), LineNumber = lineNumber, Number = orderTable.Columns.FirstOrDefault(c => OrderNumberNames.Any(n => c.Name.EqualsIgnoreCase(n)) && c.IsStringColumn), StatusLabel = orderStatus is null ? StatusLabelOf(orderTable, database) : null, Needs = NeedsOf(cart, fromCart, database), Tenant = orderTenant, LineTenant = lineTenant, Through = orderThrough, Units = UnitsOf(lineTable, product, project, database) };
        }

        SavedListShape? lists = null;
        if (project.SavedListTables.Length > 0)
        {
            var parts = project.SavedListTables[0].Split(':', StringSplitOptions.TrimEntries);
            string listName = parts[0], listItemName = parts.Length > 1 && parts[1].Length > 0 ? parts[1] : parts[0] + "Item";
            if (Table(database, listName) is not { } list || Table(database, listItemName) is not { } listItem)
                return Fail($"SavedListTables: {listName} and {listItemName} must be tables of the database.", out problem);
            var listKey = SingleKey(list);
            var listItemKey = SingleKey(listItem);
            var listBuyer = KeyTo(list, buyerTable);
            var listTitle = Named(list, ["Name", "Title", "ListName"], c => c.IsStringColumn);
            var itemList = KeyTo(listItem, list);
            var listProduct = KeyTo(listItem, product);
            var listQuantity = Named(listItem, QuantityNames, IsAmount);
            if (listKey is null || listItemKey is null || listBuyer is null || listTitle is null || itemList is null || listProduct is null || listQuantity is null)
                return Fail($"SavedListTables: {list.TableName} needs a key to {buyerTable.TableName} and a Name; {listItem.TableName} needs keys to {list.TableName} and {product.TableName} and a Quantity.", out problem);
            if (OwnerProblem(database, list, listBuyer, project, out var listOwner, out var listThrough) is { } listOwnerProblem)
                return Fail($"SavedListTables: {listOwnerProblem}.", out problem);
            lists = new SavedListShape(list, listKey, listBuyer, listTitle, listItem, listItemKey, itemList, listProduct, listQuantity, listOwner) { Tenant = TenantOf(list, project), ItemTenant = TenantOf(listItem, project), Through = listThrough, Units = UnitsOf(listItem, product, project, database) };
        }

        if (project.CartSaveForLater)
        {
            if (lists is null)
                return Fail("CartSaveForLater needs SavedListTables.", out problem);
            if (lists.Owner is not null || lists.Through is not null || lists.Tenant is not null || lists.ItemTenant is not null || lists.Units is not null || UnitsOf(item, product, project, database) is not null)
                return Fail("CartSaveForLater cannot be used when the saved lists belong to an owner or a tenant, or when the cart lines are in units.", out problem);
            if (Unfilled(lists.List, [lists.Key, lists.Buyer, lists.Name]) is { } listMissing)
                return Fail($"CartSaveForLater: {listMissing}.", out problem);
            if (Unfilled(lists.Item, [lists.ItemList, lists.ItemProduct, lists.Quantity]) is { } listItemMissing)
                return Fail($"CartSaveForLater: {listItemMissing}.", out problem);
        }

        string? commit = project.CartCommitStatus.Length > 0 ? project.CartCommitStatus : null;
        string? release = project.CartReleaseStatus.Length > 0 ? project.CartReleaseStatus : null;
        if (commit is not null || release is not null)
        {
            int reference = stock?.Reservation.Reference?.CharacterLength ?? 0;
            if (orders?.Status is null || stock?.Reservation.Reference is null || (reference > 0 && reference < 18))
                return Fail("CartCommitStatus and CartReleaseStatus need an order table with a Status column and stock reservations with a Reference column of at least 18 characters.", out problem);
            if (string.Equals(commit, release, StringComparison.OrdinalIgnoreCase))
                return Fail("CartCommitStatus and CartReleaseStatus must differ.", out problem);
        }
        bool tenanted = cartTenant is not null || itemTenant is not null || orders is { Tenant: not null } or { LineTenant: not null } || lists is { Tenant: not null };
        if (project.CartSweepMinutes > 0 && tenanted)
            return Fail("CartSweepMinutes cannot be used when carts or orders belong to a tenant: the scheduled run works for no tenant. Schedule POST expire for each tenant instead.", out problem);

        return new CartShape(cart, key, buyer, buyerTable, buyerKey, Named(buyerTable, BuyerNames, c => c.IsStringColumn), status, currency, created, touched, order,
            item, itemKey, itemCart, itemProduct, quantity, unitPrice, added, product, productKey, number, description, price, matches, orders, lists, prices, stock, makers, cartOwner)
        {
            Numbers = numberList,
            Session = session,
            Availability = project.AvailabilityBadges && Catalog.CatalogPlan.ForProduct(product, project, database) is { Availability: true },
            Picks = Catalog.CatalogPlan.ForProduct(product, project, database) is { Home: { Picks: true } },
            PageStrips = Catalog.CatalogPlan.ForProduct(product, project, database) is { Home: { PageStrips: true } },
            Carousel = Catalog.CatalogPlan.ForProduct(product, project, database) is { Home: { Carousel: true } },
            Units = UnitsOf(item, product, project, database),
            FromBuyer = fromBuyer,
            ConvertedOn = Named(cart, ConvertedNames, c => c.IsDateColumn && c.IsNullable),
            Defaults = cartDefaults,
            FromHost = fromHost,
            StatusKey = statusKey,
            DescriptionFallback = descriptionFallback,
            Person = person,
            Custom = custom,
            CustomOrder = customOrder,
            Note = note,
            NoteOrder = noteOrder,
            Archive = ArchiveOf(database, cart, key, item, itemCart),
            Tenant = cartTenant,
            ItemTenant = itemTenant,
            ProductOwner = productOwner,
            ProductThrough = productThrough,
            OwnerThrough = cartThrough,
            ProductTenant = productTenant,
            BuyerTenant = TenantOf(buyerTable, project),
            CommitStatus = commit,
            ReleaseStatus = release,
        };
    }

    private static readonly string[] UnitLabelNames = ["UnitOfMeasureId", "UnitId"];

    /// <summary> A key on a line to a plain unit lookup (<c>UnitOfMeasureId</c>) that may be NULL: a label of the line, not the product. The cart does not read or write it. </summary>
    private static bool IsUnitLabel(TableModel line, ForeignKeyModel key) =>
        line.FindColumn(key.ReferencingColumns[0]) is { IsNullable: true } column && UnitLabelNames.Any(n => column.Name.EndsWith(n, StringComparison.OrdinalIgnoreCase));

    internal static readonly string[] StatusKeyNames = ["CartStatusId", "StatusId"];
    private static readonly string[] StatusCodeNames = ["Code", "StatusCode"];

    /// <summary> A key to a lookup table with a whole-number key and a text code, named CartStatusId or StatusId (a table prefix is allowed: ShopCartStatusId); null when the cart has none. </summary>
    internal static List<CartNeed> NeedsOf(TableModel cart, IEnumerable<(ColumnModel Target, ColumnModel Source)> fromCart, DatabaseModel database)
    {
        var needs = new List<CartNeed>();
        foreach (var (target, source) in fromCart.Where(p => p.Source.IsNullable && !p.Target.IsNullable))
            if (cart.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(source.Name)) is { } link
                && Table(database, link.ReferencedTable) is { } lookup && SingleKey(lookup) is { } key
                && StatusTextNames.Select(n => lookup.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).OfType<ColumnModel>().FirstOrDefault() is { } text)
                needs.Add(new CartNeed(source, lookup, key, text));
        return needs;
    }

    internal static readonly string[] StatusTextNames = ["Name", "Description", "Caption", "Code"];

    /// <summary> The status column of a table that is a key to a lookup with a text column to read. </summary>
    internal static CartStatusLabel? StatusLabelOf(TableModel table, DatabaseModel database)
    {
        foreach (var link in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && StatusKeyNames.Any(n => f.ReferencingColumns[0].EndsWith(n, StringComparison.OrdinalIgnoreCase))))
            if (table.FindColumn(link.ReferencingColumns[0]) is { } column && Table(database, link.ReferencedTable) is { } lookup && SingleKey(lookup) is { } key
                && StatusTextNames.Select(n => lookup.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).OfType<ColumnModel>().FirstOrDefault() is { } text)
                return new CartStatusLabel(column, lookup, key, text);
        return null;
    }

    internal static CartStatusKey? StatusKeyOf(TableModel cart, DatabaseModel database)
    {
        foreach (var link in cart.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && StatusKeyNames.Any(n => f.ReferencingColumns[0].EndsWith(n, StringComparison.OrdinalIgnoreCase))))
        {
            if (cart.FindColumn(link.ReferencingColumns[0]) is not { IsIntegerColumn: true, IsNullable: false } column
                || Table(database, link.ReferencedTable) is not { } lookup || SingleKey(lookup) is not { IsIntegerColumn: true } key)
                continue;
            if (StatusCodeNames.Select(n => lookup.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).OfType<ColumnModel>().FirstOrDefault() is { } code)
                return new CartStatusKey(column, lookup, key, code);
        }
        return null;
    }

    private static CartCustomColumns? CustomOf(TableModel table)
    {
        ColumnModel? Text(string name) => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name) && c.IsStringColumn && c.IsNullable);
        return Text("CustomName") is { } named ? new CartCustomColumns(named, Text("CustomManufacturer"), Text("CustomNote"), Text("CustomImage")) : null;
    }

    // a line table of UnitLineTables whose item is the cart's product, with the unit on the line itself
    private static Units.UnitLineShape? UnitsOf(TableModel line, TableModel product, ProjectSettings project, DatabaseModel database) =>
        Units.UnitPlan.ForLine(line, project, database) is { Via: null } shape && shape.Pack.ItemTable.TableName.EqualsIgnoreCase(product.TableName) ? shape : null;

    private static readonly string[] NumberValueNames = ["Value", "NumberValue", "Number", "AlternateNumber"];

    private static CartNumberList? NumberList(string name, TableModel product, DatabaseModel database)
    {
        var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        if (table is null)
            return null;
        var link = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(product.TableName)).Select(f => table.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsNullable: false });
        var value = NumberValueNames.Select(table.FindColumn).FirstOrDefault(c => c is { IsStringColumn: true });
        if (link is null || value is null)
            return null;
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedColumns.Count == 1))
        {
            var types = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable));
            var searched = types?.FindColumn("IsSearched");
            if (searched is { IsBooleanColumn: true } && types!.FindColumn(fk.ReferencedColumns[0]) is { } typeKey && table.FindColumn(fk.ReferencingColumns[0]) is { } type)
                return new CartNumberList(table, link, value, type, types, typeKey, searched);
        }
        return new CartNumberList(table, link, value);
    }

    private static CartShape? Fail(string text, out string? problem)
    {
        problem = text;
        return null;
    }

    /// <summary> One pasted line: a number, then a tab, a comma or an x, then a quantity. <c>Quantity</c> is null when no quantity is found. Blank lines are left out. </summary>
    public static IReadOnlyList<(int Line, string Text, string Number, decimal? Quantity)> Parse(string? text)
    {
        var lines = new List<(int, string, string, decimal?)>();
        string[] all = (text ?? "").Split('\n');
        for (int i = 0; i < all.Length; i++)
        {
            string line = all[i].Trim();
            if (line.Length == 0)
                continue;
            int at = Math.Max(line.LastIndexOf('\t'), line.LastIndexOf(','));
            if (at < 0)
            {
                for (int x = line.Length - 2; x > 0; x--)
                {
                    if (line[x] is 'x' or 'X' && char.IsWhiteSpace(line[x - 1]) && line[(x + 1)..].TrimStart() is { Length: > 0 } rest && char.IsAsciiDigit(rest[0]))
                    {
                        at = x;
                        break;
                    }
                }
            }
            string number = at < 0 ? line : line[..at].Trim();
            decimal? quantity = at >= 0 && decimal.TryParse(line[(at + 1)..].Trim(), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out decimal q) ? q : null;
            lines.Add((i + 1, line, number, number.Length == 0 ? null : quantity));
        }
        return lines;
    }
}
