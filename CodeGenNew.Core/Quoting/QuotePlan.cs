using CodeGenNew.Core.Api;
using CodeGenNew.Core.Cart;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Quoting;

public static class QuoteWords
{
    public const string RuleType = ProblemTypes.Prefix + "quote-rule";
    public const string RuleTitle = "Quote not allowed";

    public const string Frozen = "An accepted or superseded quote cannot be changed.";
    public const string StatusByAction = "A quote becomes accepted or superseded by accepting or revising it, not by changing its status.";
    public const string NotOpen = "Only a draft or submitted quote can be accepted.";
    public const string Expired = "The validity date of the quote has passed.";
    public const string NoLines = "A quote with no lines cannot be accepted.";
    public const string RequestClosed = "The request for quotation is already closed or cancelled.";
    public const string NotRevisable = "An accepted or superseded quote cannot be revised.";
    public const string Missing = "The quote does not exist.";
    public const string RequestMissing = "The request for quotation does not exist.";
}

/// <summary> The order a quote turns into when it is accepted: a sales order on the seller side, a purchase order on the buyer side. <c>Copies</c> are line columns filled from the item column of the same name (item number, description). </summary>
public sealed record QuoteOrderShape(TableModel Table, ColumnModel Key, ColumnModel Party, ColumnModel? Status, string? PlacedStatus, ColumnModel? Currency, ColumnModel? Total, ColumnModel? PlacedOn,
    TableModel Line, ColumnModel LineKey, ColumnModel LineOrder, ColumnModel LineItem, ColumnModel LineQuantity, ColumnModel LinePrice, ColumnModel? LineTotal, IReadOnlyList<(ColumnModel Target, ColumnModel Source)> Copies);

/// <summary> Buyer side: the request for quotation the quotations answer, its lines (an item and a quantity each) and the item table they name. </summary>
public sealed record QuoteRequestShape(TableModel Table, ColumnModel Key, ColumnModel Status, ColumnModel? Title,
    TableModel Line, ColumnModel LineKey, ColumnModel LineRequest, ColumnModel LineItem, ColumnModel LineQuantity,
    TableModel ItemTable, ColumnModel ItemKey, ColumnModel? ItemDescription, ColumnModel Link);

/// <summary> A quote (seller side, <c>QuoteTables</c>) or a quotation of a request for quotation (buyer side, <c>RfqTables</c>): a party, a revision number, a status, a validity date, lines with a price, and the order it becomes when it is accepted.
/// <see cref="Buyer"/> says which side. A seller's lines name an item and a quantity; a buyer's lines name the request line they price. </summary>
public sealed record QuoteShape(bool Buyer, TableModel Table, ColumnModel Key, ColumnModel Party, TableModel PartyTable, ColumnModel PartyKey, ColumnModel? PartyName, ColumnModel Revision, ColumnModel Status,
    ColumnModel? ValidUntil, ColumnModel? AcceptedOn, ColumnModel? Currency, ColumnModel? Previous, ColumnModel? OrderLink,
    TableModel Line, ColumnModel LineKey, ColumnModel LineQuote, ColumnModel LinePrice, ColumnModel? LineItem, ColumnModel? LineQuantity, ColumnModel? LineRequest,
    TableModel ItemTable, ColumnModel ItemKey, QuoteOrderShape Order, QuoteRequestShape? Request)
{
    /// <summary> Which side of the trade the entry is. </summary>
    public string Side => Buyer ? "buyer" : "seller";
}

/// <summary> The table is the request for quotation of a buyer side entry (<c>RfqTables</c>): it carries the compare route. </summary>
public sealed record RfqShape(QuoteShape Quote);

/// <summary> The table is the line table of a quote: a write to it is refused once its quote is accepted or superseded. </summary>
public sealed record QuoteLineOf(QuoteShape Quote);

/// <summary> Quotes, requests for quotation and quotations (item 41).
/// Seller side (<c>QuoteTables=Quote:QuoteLine:Order:OrderLine</c>): a customer asks us for a price. The quote has a revision number and a validity date; accept turns it into a sales order in one transaction, revise copies it into the next revision and retires it.
/// Buyer side (<c>RfqTables=Request:RequestLine:Quotation:QuotationLine:Order:OrderLine</c>): we ask several suppliers. Each supplier's quotation prices the lines of one request; compare puts them side by side, accept turns the chosen one into a purchase order, rejects the others and closes the request. </summary>
public static class QuotePlan
{
    // the statuses of a quote and of a request
    public const string Draft = "draft";
    public const string Submitted = "submitted";
    public const string Accepted = "accepted";
    public const string Rejected = "rejected";
    public const string Expired = "expired";
    public const string Superseded = "superseded";
    public const string RequestSent = "sent";
    public const string RequestClosed = "closed";
    public const string RequestCancelled = "cancelled";

    public const string AcceptRoute = "accept";
    public const string ReviseRoute = "revise";
    public const string ExpireRoute = "expire-due";
    public const string CompareRoute = "compare";

    public static readonly string[] RevisionColumns = ["RevisionNo", "Revision", "RevisionNumber"];
    public static readonly string[] ValidColumns = ["ValidUntil", "ValidTo", "ExpiresOn", "ExpiryDate", "ValidThrough"];
    public static readonly string[] AcceptedColumns = ["AcceptedOn", "AcceptedAt", "AcceptedDate"];
    public static readonly string[] PartyWords = ["Customer", "Supplier", "Party", "Buyer", "Vendor"];
    public static readonly string[] PartyNameColumns = ["LegalName", "Name", "CustomerName", "TradingName", "CompanyName"];
    public static readonly string[] ItemDescriptionColumns = ["ItemDescription", "Description", "Name", "ItemNumber"];
    public static readonly string[] TitleColumns = ["Title", "Name", "Subject", "Description"];
    public static readonly string[] LineTotalColumns = ["LineTotal", "Amount", "ExtendedPrice"];

    public sealed record Entry(bool Buyer, string? Request, string? RequestLine, string Quote, string Line, string Order, string OrderLine);

    public static IReadOnlyList<Entry> Entries(ProjectSettings project) =>
        SettingParts.Items(project.QuoteTables).Select(p => new Entry(false, null, null, p[0], SettingParts.At(p, 1) ?? p[0] + "Line", SettingParts.At(p, 2) ?? "", SettingParts.At(p, 3) ?? (SettingParts.At(p, 2) ?? "") + "Line"))
            .Concat(SettingParts.Items(project.RfqTables).Select(p => new Entry(true, p[0], SettingParts.At(p, 1) ?? p[0] + "Line", SettingParts.At(p, 2) ?? "", SettingParts.At(p, 3) ?? (SettingParts.At(p, 2) ?? "") + "Line", SettingParts.At(p, 4) ?? "", SettingParts.At(p, 5) ?? (SettingParts.At(p, 4) ?? "") + "Line")))
            .ToList();

    public static bool IsQuote(string table, ProjectSettings project) => Entries(project).Any(e => e.Quote.EqualsIgnoreCase(table));

    public static bool IsLine(string table, ProjectSettings project) => Entries(project).Any(e => e.Line.EqualsIgnoreCase(table));

    public static bool IsRequest(string table, ProjectSettings project) => Entries(project).Any(e => e.Buyer && e.Request!.EqualsIgnoreCase(table));

    public static IReadOnlyList<QuoteShape> All(DatabaseModel database, ProjectSettings project) =>
        Entries(project).Select(e => Resolve(e, project, database, out _)).OfType<QuoteShape>().ToList();

    public static QuoteShape? ForQuote(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Quote.EqualsIgnoreCase(table.TableName)) is { } entry ? Resolve(entry, project, database, out _) : null;

    public static QuoteShape? ForQuote(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForQuote(table, project, d) : null;

    public static QuoteLineOf? ForLine(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Line.EqualsIgnoreCase(table.TableName)) is { } entry && Resolve(entry, project, database, out _) is { } shape ? new QuoteLineOf(shape) : null;

    public static QuoteLineOf? ForLine(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForLine(table, project, d) : null;

    public static RfqShape? ForRequest(TableModel table, ProjectSettings project, DatabaseModel database) =>
        Entries(project).FirstOrDefault(e => e.Buyer && e.Request!.EqualsIgnoreCase(table.TableName)) is { } entry && Resolve(entry, project, database, out _) is { } shape ? new RfqShape(shape) : null;

    public static RfqShape? ForRequest(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } d ? ForRequest(table, project, d) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        foreach (var entry in Entries(project))
        {
            Resolve(entry, project, database, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        var orders = Entries(project).Select(e => Resolve(e, project, database, out _)).OfType<QuoteShape>().GroupBy(s => s.Table.TableName).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (orders.Count > 0)
            problems.Add($"QuoteTables and RfqTables: {string.Join(", ", orders)} is the quote table of two entries.");
        return problems;
    }

    private static bool Limited(TableModel t, ProjectSettings project) => OwnedTable.OwnerColumn(t, project) is not null || OwnedTable.Through(t, project) is not null || TenantPlan.OwnedBy(t, project) is not null;

    public static QuoteShape? Resolve(Entry entry, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        string setting = entry.Buyer ? "RfqTables" : "QuoteTables";
        string lead = entry.Buyer ? entry.Request! : entry.Quote;
        string syntax = entry.Buyer ? "RfqTables=Request:RequestLine:Quotation:QuotationLine:Order:OrderLine" : "QuoteTables=Quote:QuoteLine:Order:OrderLine";
        TableModel? Find(string? name) => name is null ? null : database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
        var header = Find(entry.Quote);
        var line = Find(entry.Line);
        var orderTable = Find(entry.Order);
        var orderLineTable = Find(entry.OrderLine);
        var requestTable = entry.Buyer ? Find(entry.Request) : null;
        var requestLineTable = entry.Buyer ? Find(entry.RequestLine) : null;
        string[] named = entry.Buyer ? [entry.Request!, entry.RequestLine!, entry.Quote, entry.Line, entry.Order, entry.OrderLine] : [entry.Quote, entry.Line, entry.Order, entry.OrderLine];
        if (header is null || line is null || orderTable is null || orderLineTable is null || (entry.Buyer && (requestTable is null || requestLineTable is null)))
        {
            problem = $"{setting}: {lead}: {string.Join(", ", named)} must all be tables of the database ({syntax}).";
            return null;
        }
        var tables = new[] { header, line, orderTable, orderLineTable, requestTable, requestLineTable }.OfType<TableModel>().ToList();
        if (tables.Any(t => Limited(t, project)))
        {
            problem = $"{setting}: {lead}: {string.Join(", ", tables.Select(t => t.TableName))} are limited to an owner or a tenant, which the quote routes do not read yet.";
            return null;
        }

        var key = CartPlan.SingleKey(header);
        var lineKey = CartPlan.SingleKey(line);
        var orderKey = CartPlan.SingleKey(orderTable);
        var orderLineKey = CartPlan.SingleKey(orderLineTable);
        if (key is not { IsIdentity: true } || lineKey is not { IsIdentity: true } || orderKey is not { IsIdentity: true } || orderLineKey is not { IsIdentity: true })
        {
            problem = $"{setting}: {lead}: {string.Join(", ", new[] { header, line, orderTable, orderLineTable }.Select(t => t.TableName))} each need a single whole-number key numbered by the database.";
            return null;
        }

        // the request side: a request, its lines, and the key of the quotation to the request
        QuoteRequestShape? request = null;
        ColumnModel? requestLink = null;
        ColumnModel? lineRequest = null;
        if (entry.Buyer)
        {
            var requestKey = CartPlan.SingleKey(requestTable!);
            var requestLineKey = CartPlan.SingleKey(requestLineTable!);
            requestLink = CartPlan.KeyTo(header, requestTable!);
            lineRequest = CartPlan.KeyTo(line, requestLineTable!);
            var lineOfRequest = CartPlan.KeyTo(requestLineTable!, requestTable!);
            var itemFk = requestLineTable!.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(requestTable!.TableName)
                    && requestLineTable.FindColumn(f.ReferencingColumns[0]) is { IsIntegerColumn: true, IsNullable: false })
                .Select(f => (Column: requestLineTable.FindColumn(f.ReferencingColumns[0])!, Table: Find(f.ReferencedTable))).FirstOrDefault(p => p.Table is not null && CartPlan.SingleKey(p.Table) is not null);
            var requestQuantity = CartPlan.Named(requestLineTable, CartPlan.QuantityNames, c => CartPlan.IsAmount(c) && !c.IsNullable);
            var requestStatus = CartPlan.Named(requestTable!, CartPlan.StatusNames, c => c.IsStringColumn && !c.IsNullable);
            if (requestKey is not { IsIdentity: true } || requestLineKey is null || requestLink is null || lineRequest is null || lineOfRequest is null || itemFk.Column is null || requestQuantity is null || requestStatus is null)
            {
                problem = $"{setting}: {lead}: {requestTable!.TableName} needs a Status that cannot be NULL, {requestLineTable.TableName} a key to it, a key to the item table and a Quantity, {header.TableName} a key to {requestTable.TableName}, and {line.TableName} a key to {requestLineTable.TableName} ({syntax}).";
                return null;
            }
            request = new QuoteRequestShape(requestTable!, requestKey, requestStatus, CartPlan.Named(requestTable!, TitleColumns, c => c.IsStringColumn), requestLineTable, requestLineKey, lineOfRequest, itemFk.Column, requestQuantity,
                itemFk.Table!, CartPlan.SingleKey(itemFk.Table!)!, CartPlan.Named(itemFk.Table!, ItemDescriptionColumns, c => c.IsStringColumn), requestLink);
        }

        var revision = CartPlan.Named(header, RevisionColumns, c => c.IsIntegerColumn && !c.IsNullable);
        var status = CartPlan.Named(header, CartPlan.StatusNames, c => c.IsStringColumn && !c.IsNullable);
        var validUntil = CartPlan.Named(header, ValidColumns, c => c.IsDateColumn && c.CSharpBase() == "DateTime");
        var acceptedOn = CartPlan.Named(header, AcceptedColumns, c => c.IsDateColumn && c.IsNullable && c.CSharpBase() == "DateTime");
        var currency = CartPlan.Named(header, CartPlan.CurrencyNames, c => c.IsStringColumn);
        var previous = header.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(header.TableName))
            .Select(f => header.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true, IsNullable: true });
        var orderLink = header.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(orderTable.TableName))
            .Select(f => header.FindColumn(f.ReferencingColumns[0])).FirstOrDefault(c => c is { IsIntegerColumn: true, IsNullable: true });
        if (revision is null || status is null)
        {
            problem = $"{setting}: {lead}: {header.TableName} needs a RevisionNo (a whole number that cannot be NULL) and a Status (text that cannot be NULL) ({syntax}).";
            return null;
        }
        if (status.CharacterLength is > 0 and var length && new[] { Draft, Submitted, Accepted, Rejected, Expired, Superseded }.Max(w => w.Length) > length)
        {
            problem = $"{setting}: {lead}: {header.TableName}.{status.Name} is too short for {Superseded}.";
            return null;
        }

        // the party the quote is for: the one key to a table that is not the request, the order or the quote itself
        var parties = header.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(header.TableName) && !f.ReferencedTable.EqualsIgnoreCase(orderTable.TableName)
                && !(requestTable is not null && f.ReferencedTable.EqualsIgnoreCase(requestTable.TableName)) && header.FindColumn(f.ReferencingColumns[0]) is { IsIntegerColumn: true, IsNullable: false }
                && Find(f.ReferencedTable) is { } target && CartPlan.SingleKey(target) is not null)
            .Select(f => (Column: header.FindColumn(f.ReferencingColumns[0])!, Table: Find(f.ReferencedTable)!)).ToList();
        var named2 = parties.Where(p => PartyWords.Any(w => p.Column.Name.ContainsIgnoreCase(w))).ToList();
        var party = named2.Count == 1 ? named2[0] : parties.Count == 1 ? parties[0] : default;
        if (party.Column is null)
        {
            problem = $"{setting}: {lead}: {header.TableName} needs one key to the {(entry.Buyer ? "supplier" : "customer")} table that cannot be NULL ({syntax}).";
            return null;
        }

        // the lines: a price, and an item and a quantity (seller) or the request line they price (buyer)
        var lineQuote = CartPlan.KeyTo(line, header);
        var linePrice = CartPlan.Named(line, CartPlan.UnitPriceNames, c => CartPlan.IsAmount(c) && !c.IsNullable);
        ColumnModel? lineItem = null, lineQuantity = null;
        TableModel? itemTable;
        if (entry.Buyer)
            itemTable = request!.ItemTable;
        else
        {
            var itemFk = line.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(header.TableName) && line.FindColumn(f.ReferencingColumns[0]) is { IsIntegerColumn: true, IsNullable: false })
                .Select(f => (Column: line.FindColumn(f.ReferencingColumns[0])!, Table: Find(f.ReferencedTable))).Where(p => p.Table is not null && CartPlan.SingleKey(p.Table) is not null).ToList();
            lineItem = itemFk.Count == 1 ? itemFk[0].Column : null;
            itemTable = itemFk.Count == 1 ? itemFk[0].Table : null;
            lineQuantity = CartPlan.Named(line, CartPlan.QuantityNames, c => CartPlan.IsAmount(c) && !c.IsNullable);
        }
        if (lineQuote is null || linePrice is null || itemTable is null || (!entry.Buyer && (lineItem is null || lineQuantity is null)))
        {
            problem = $"{setting}: {lead}: {line.TableName} needs a key to {header.TableName}, a UnitPrice that cannot be NULL{(entry.Buyer ? "" : ", one key to the item table and a Quantity")} ({syntax}).";
            return null;
        }

        // the order it becomes
        var orderParty = CartPlan.KeyTo(orderTable, party.Table);
        var orderLineOrder = CartPlan.KeyTo(orderLineTable, orderTable);
        var orderLineItem = CartPlan.KeyTo(orderLineTable, itemTable);
        var orderQuantity = CartPlan.Named(orderLineTable, CartPlan.QuantityNames, CartPlan.IsAmount);
        var orderPrice = CartPlan.Named(orderLineTable, CartPlan.UnitPriceNames, CartPlan.IsAmount);
        if (orderParty is null || orderLineOrder is null || orderLineItem is null || orderQuantity is null || orderPrice is null)
        {
            problem = $"{setting}: {lead}: {orderTable.TableName} needs a key to {party.Table.TableName}, and {orderLineTable.TableName} needs keys to {orderTable.TableName} and {itemTable.TableName}, Quantity and UnitPrice ({syntax}).";
            return null;
        }
        var orderStatus = CartPlan.Named(orderTable, CartPlan.StatusNames, c => c.IsStringColumn);
        string? placed = orderStatus is null ? null : CartPlan.StatusWhenPlaced(orderTable, orderStatus);
        var orderCurrency = CartPlan.Named(orderTable, CartPlan.CurrencyNames, c => c.IsStringColumn);
        var orderTotal = CartPlan.Named(orderTable, CartPlan.TotalNames, CartPlan.IsAmount);
        var orderPlacedOn = CartPlan.Named(orderTable, CartPlan.PlacedNames, c => c.IsDateColumn);
        var lineTotal = CartPlan.Named(orderLineTable, LineTotalColumns, CartPlan.IsAmount);
        var written = new[] { orderLineOrder, orderLineItem, orderQuantity, orderPrice, lineTotal }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var copies = orderLineTable.Columns.Where(c => !written.Contains(c.Name) && !c.IsPrimaryKey && !c.IsComputed)
            .Select(c => (Target: c, Source: itemTable.Columns.FirstOrDefault(p => p.Name.EqualsIgnoreCase(c.Name) && p.CSharpBase() == c.CSharpBase() && !p.IsPrimaryKey)))
            .Where(pair => pair.Source is not null).Select(pair => (pair.Target, pair.Source!)).ToList();
        if (Unfilled(orderTable, [orderParty, orderStatus, orderCurrency, orderTotal, orderPlacedOn]) is { } orderMissing)
        {
            problem = $"{setting}: {lead}: {orderMissing}.";
            return null;
        }
        if (Unfilled(orderLineTable, [orderLineOrder, orderLineItem, orderQuantity, orderPrice, lineTotal, .. copies.Select(c => c.Target)]) is { } lineMissing)
        {
            problem = $"{setting}: {lead}: {lineMissing}.";
            return null;
        }
        if (!orderQuantity.IsIntegerColumn && (lineQuantity ?? request?.LineQuantity) is { IsIntegerColumn: true })
        {
            problem = $"{setting}: {lead}: {orderLineTable.TableName}.{orderQuantity.Name} must hold whole numbers, as the quoted quantity does.";
            return null;
        }
        var order = new QuoteOrderShape(orderTable, orderKey, orderParty, orderStatus, placed, orderCurrency, orderTotal, orderPlacedOn, orderLineTable, orderLineKey, orderLineOrder, orderLineItem, orderQuantity, orderPrice, lineTotal, copies);
        return new QuoteShape(entry.Buyer, header, key, party.Column, party.Table, CartPlan.SingleKey(party.Table)!, CartPlan.Named(party.Table, PartyNameColumns, c => c.IsStringColumn), revision, status, validUntil, acceptedOn, currency, previous, orderLink,
            line, lineKey, lineQuote, linePrice, lineItem, lineQuantity, lineRequest, itemTable, CartPlan.SingleKey(itemTable)!, order, request);
    }

    private static string? Unfilled(TableModel table, IEnumerable<ColumnModel?> written)
    {
        var names = written.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = table.Columns.Where(c => CartPlan.MustFill(c) && !names.Contains(c.Name)).Select(c => c.Name).ToList();
        return missing.Count == 0 ? null : $"{table.TableName} has columns that need a value accepting a quote cannot give ({string.Join(", ", missing)}); give them defaults or allow NULL";
    }
}
