using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Cart;

/// <summary> A row the test bodies point at (a required foreign key): where <c>Token</c> stands in a body, a test writes the key of a row the route lists. </summary>
public sealed record CartTestParent(string Token, string Table, string Route, string KeyJson);

/// <summary> The price list of a product table with no price of its own: a test finds a list of the currency that holds today, or adds one, and gives its product a price. </summary>
public sealed record CartTestPrices(string ListRoute, string ListBody, string ListKeyJson, string CurrencyJson, string FromJson, string ToJson, string? GroupJson, string PriceRoute, string PriceBody);

/// <summary> What an order's status does to its holds: the status a test gives the order and the route that shows the stock. </summary>
public sealed record CartTestSettle(string OrderRoute, string StatusJson, string Status);

/// <summary> What the generated cart tests send: a buyer row and a product row of their own, with <c>~U~</c> where each run writes a text that no other row holds, and the routes. The rows and the orders stay in the scratch database. </summary>
public sealed record CartTestPlan(CartShape Shape, string BuyerRoute, string BuyerBody, string BuyerKeyJson, string ProductRoute, string ProductBody, string ProductKeyJson, string NumberJson, string CartRoute, string? LedgerRoute)
{
    /// <summary> Where a body or a pasted line gets the run's own text. </summary>
    public const string Unique = "~U~";
    /// <summary> Where a price row gets the test's product and price list. </summary>
    public const string ProductToken = "~P~", ListToken = "~L~";

    private const int UniqueLength = 12;

    /// <summary> The price the test products are made with, and so the price a line of them has. </summary>
    public const int Price = 2;

    public IReadOnlyList<CartTestParent> Parents { get; init; } = [];
    public CartTestPrices? Prices { get; init; }
    public CartTestSettle? Settle { get; init; }
    /// <summary> With stock per location: the parent token of the location the tests receive stock at. </summary>
    public string? PlaceToken { get; init; }
    public string Currency { get; init; } = "USD";
    /// <summary> The rows belong to a tenant: the tests work in one, and a visitor (whose tenant is the host name's) is not played. </summary>
    public bool Tenanted { get; init; }
    /// <summary> Carts, orders or lists belong to an owner: the tests sign in as an administrator who is one. </summary>
    public bool NeedsOwner { get; init; }
    /// <summary> The owner the tests sign in as: a parent's token when the owner column is a foreign key, else a number. </summary>
    public string OwnerValue { get; init; } = "1";

    /// <summary> The plan, or null: a buyer, product or price table with a column the tests cannot fill (a foreign key to a table with no API, or a unique number), or keys the database does not number. </summary>
    public static CartTestPlan? For(DatabaseModel database, ProjectSettings project)
    {
        if (CartPlan.For(database, project) is not { Number: { } number } s)
            return null;
        if (!s.BuyerKey.IsIdentity || !s.ProductKey.IsIdentity || number.CharacterLength > 0 && number.CharacterLength < UniqueLength + 1)
            return null;
        var parents = new List<CartTestParent>();
        if (Body(database, s.BuyerTable, s.BuyerKey, project, [], parents) is not { } buyerBody)
            return null;
        var set = new Dictionary<ColumnModel, string> { [number] = "\"Z" + Unique + "\"" };
        if (s.Price is { } price)
            set[price] = Price.ToString();
        if (Body(database, s.Product, s.ProductKey, project, set, parents) is not { } productBody)
            return null;

        string currency = project.CurrencyCode ?? "USD";
        CartTestPrices? priced = null;
        if (s.Price is null)
        {
            if (s.Prices is not { } p || !p.ListKey.IsIdentity || !p.Key.IsIdentity || project.NoApiFor(p.Table.TableName, p.Table.LookupShape) || project.NoApiFor(p.ListTable.TableName, p.ListTable.LookupShape))
                return null;
            var listSet = new Dictionary<ColumnModel, string> { [p.Currency] = "\"" + currency + "\"", [p.ValidFrom] = "\"2000-01-01\"", [p.ValidTo] = "null" };
            if (p.Group is not null)
                listSet[p.Group] = "null";
            var priceSet = new Dictionary<ColumnModel, string> { [p.Item] = ProductToken, [p.List] = ListToken, [p.MinQuantity] = "1", [p.Price] = Price.ToString() };
            if (Body(database, p.ListTable, p.ListKey, project, listSet, parents) is not { } listBody || Body(database, p.Table, p.Key, project, priceSet, parents) is not { } priceBody)
                return null;
            priced = new CartTestPrices(ApiRequests.Route(p.ListTable), listBody, JsonNames.Camel(p.ListKey.Name), JsonNames.Camel(p.Currency.Name), JsonNames.Camel(p.ValidFrom.Name), JsonNames.Camel(p.ValidTo.Name),
                p.Group is null ? null : JsonNames.Camel(p.Group.Name), ApiRequests.Route(p.Table), priceBody);
        }

        // carts, orders and lists that belong to an owner are stamped from the sign-in, so the tests need one that names an owner
        var ownedTable = s.Owner is not null ? s.Cart : s.Orders?.Owner is not null ? s.Orders.Table : s.Lists?.Owner is not null ? s.Lists.List : null;
        var ownerColumn = s.Owner ?? s.Orders?.Owner ?? s.Lists?.Owner;
        string ownerValue = "1";
        if (ownerColumn is not null && ownedTable!.ForeignKeys.Any(f => f.ReferencingColumns.Any(r => r.EqualsIgnoreCase(ownerColumn.Name))))
        {
            if (Parent(database, ownedTable, ownerColumn, project, parents) is not { } token)
                return null;
            ownerValue = token;
        }
        if (ownerColumn is not null && !project.ApiAuth)
            return null;

        CartTestSettle? settle = null;
        if (s.Settles && s.Orders is { Status: { } status } orders && !project.NoApiFor(orders.Table.TableName, orders.Table.LookupShape))
        {
            // ShipmentTables: the shipped statuses follow from the shipments and cannot be set, so the test releases the stock instead
            var shipped = Shipping.ShipmentPlan.Statuses(project);
            bool derived = Shipping.ShipmentPlan.Entries(project).Count > 0 && (shipped.Partly.EqualsIgnoreCase(s.CommitStatus) || shipped.Shipped.EqualsIgnoreCase(s.CommitStatus));
            if ((derived ? s.ReleaseStatus : s.CommitStatus ?? s.ReleaseStatus) is { } reached)
                settle = new CartTestSettle(ApiRequests.Route(orders.Table), JsonNames.Camel(status.Name), reached);
        }

        string? ledger = s.HoldsStock ? ApiRequests.Route(s.Stock!.Ledger.Table) : null;
        string? place = null;
        if (ledger is not null && s.Stock!.Place is { } at && (place = Parent(database, s.Stock.Level, at.Level, project, parents)) is null)
            ledger = null;
        return new CartTestPlan(s, ApiRequests.Route(s.BuyerTable), buyerBody, JsonNames.Camel(s.BuyerKey.Name), ApiRequests.Route(s.Product), productBody, JsonNames.Camel(s.ProductKey.Name), JsonNames.Camel(number.Name), ApiRequests.Route(s.Cart), ledger)
        {
            Parents = parents,
            PlaceToken = place,
            Prices = priced,
            Settle = settle,
            Currency = currency,
            HiddenText = project.ApiAuth && project.HiddenPriceText.Length > 0 ? project.HiddenPriceText : null,
            Tenanted = s.Tenanted || s.ProductTenant is not null || s.BuyerTenant is not null,
            NeedsOwner = ownerColumn is not null,
            OwnerValue = ownerValue,
        };
    }

    // the token of a row of the table a foreign key points at; null when its API cannot list one
    private static string? Parent(DatabaseModel database, TableModel table, ColumnModel column, ProjectSettings project, List<CartTestParent> parents)
    {
        var key = table.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(column.Name));
        var parent = key is null ? null : database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(key.ReferencedTable));
        if (parent is null || parent.PrimaryKeyColumns is not [{ IsIntegerColumn: true } parentKey] || project.NoApiFor(parent.TableName, parent.LookupShape))
            return null;
        if (parents.FirstOrDefault(p => p.Table == parent.TableName) is { } known)
            return known.Token;
        var added = new CartTestParent($"~F{parents.Count}~", parent.TableName, ApiRequests.Route(parent), JsonNames.Camel(parentKey.Name));
        parents.Add(added);
        return added.Token;
    }

    // a new row: the given values, NULL where a column allows it (so no order rule applies), 0 for the tenant the server writes, a listed row's key for a required foreign key,
    // a text of the run for a unique text column, else an example
    private static string? Body(DatabaseModel database, TableModel table, ColumnModel key, ProjectSettings project, Dictionary<ColumnModel, string> given, List<CartTestParent> parents)
    {
        var parts = new List<string>();
        var columns = ApiSampleValues.BodyColumns(table);
        var tenant = Tenant.TenantPlan.OwnedBy(table, project)?.Column;
        // a given column is sent even when an example body would leave it out
        foreach (var c in columns.Concat(given.Keys.Where(g => !columns.Contains(g))))
        {
            string value;
            bool linked = table.ForeignKeys.Any(f => f.ReferencingColumns.Any(r => r.EqualsIgnoreCase(c.Name)));
            if (given.TryGetValue(c, out string? set))
                value = set;
            else if (c == key || c == tenant)
                value = "0";
            else if (c.IsNullable)
                value = "null";
            else if (linked)
            {
                if (c.IsInUniqueIndex || Parent(database, table, c, project, parents) is not { } token)
                    return null;
                value = token;
            }
            else if (c.IsInUniqueIndex)
            {
                if (!c.IsStringColumn || c.CharacterLength > 0 && c.CharacterLength < UniqueLength + 1)
                    return null;
                value = "\"U" + Unique + "\"";
            }
            else
                value = c.ValidExample(project, table.TableName);
            if (value == "null" && !c.IsNullable)
                return null;
            parts.Add(ApiSampleValues.Json(JsonNames.Camel(c.Name)) + ": " + value);
        }
        return "{ " + string.Join(", ", parts) + " }";
    }

    public bool HasOrders => Shape.Orders is not null;
    public bool HasGuests => Shape.Session is not null && !Tenanted;

    /// <summary> The text a caller who may not see prices gets (<c>HiddenPriceText</c>); null when prices are not hidden. </summary>
    public string? HiddenText { get; init; }
    public string LedgerItemJson => "item";

    /// <summary> Keeps the parts of a test text that the project's cart has. </summary>
    public string Parts(string text)
    {
        string Block(string source, string name, bool keep)
        {
            string open = "«" + name + "\n", close = "»" + name + "\n";
            while (source.IndexOf(open, StringComparison.Ordinal) is var from and >= 0)
            {
                int to = source.IndexOf(close, from, StringComparison.Ordinal);
                string inside = source[(from + open.Length)..to];
                source = source[..from] + (keep ? inside : "") + source[(to + close.Length)..];
            }
            return source;
        }
        text = text.Replace("\r\n", "\n") + "\n";   // so a block closed on the last line is found
        text = Block(Block(Block(Block(text, "ORDERS", HasOrders), "HOLDS", LedgerRoute is not null), "GUESTS", HasGuests && HiddenText is null), "HIDDEN", HasGuests && HiddenText is not null);
        text = Block(Block(Block(Block(text, "PRICES", Prices is not null), "SETTLE", Settle is not null && LedgerRoute is not null), "PARENTS", Parents.Count > 0), "NOPARENTS", Parents.Count == 0);
        text = Block(Block(text, "CUSTOM", Shape.Custom is not null), "NOCUSTOM", Shape.Custom is null);
        return Block(Block(Block(Block(text, "TENANT", Tenanted), "OWNER", NeedsOwner), "CURRENCY", Shape.Currency is not null), "NOCURRENCY", Shape.Currency is null).TrimEnd('\n');
    }
}
