using CodeGenNew.Core.Allowance;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Manufacturer;
using System.Text.RegularExpressions;
using CodeGenNew.Core.Party;
using CodeGenNew.Core.Payment;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Packing;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Traceability;
using CodeGenNew.Core.Shipping;
using CodeGenNew.Core.Stock;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Totals;
using CodeGenNew.Core.Tenant;
using CodeGenNew.Core.Approval;

namespace CodeGenNew.Core;

/// <summary> The shapes that need more than one table to see: a polymorphic link (its tables come from a check constraint), a snapshot (the parents it copies from), an archive beside its table, and the project-wide sets
/// (tenant table, user table, roles and permissions, feature flags). Like <see cref="TableShapeDetector"/> it only suggests. </summary>

public static class DatabaseShapeDetector
{
    private static readonly string[] TypeSuffixes = ["Type", "Table", "Kind"];
    private static readonly string[] TenantNames = ["TenantId", "OrganizationId", "AccountId", "CompanyId", "OrgId"];
    private static readonly string[] ArchiveSuffixes = ["Archive", "_Archive", "History", "_History"];
    private static readonly string[] FeatureDefaultNames = ["DefaultEnabled", "DefaultOn", "IsEnabled", "Enabled"];

    public static IReadOnlyList<DatabaseShapeDetection> Of(DatabaseModel database, ProjectSettings project) => [.. Detect(database, project)];

    private static IEnumerable<DatabaseShapeDetection> Detect(DatabaseModel database, ProjectSettings project)
    {
        foreach (var table in database.Tables.OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var s in TableShapeDetector.Of(table, project))
                yield return new(table.TableName, s);
            foreach (var s in new[] { Polymorphic(table, database, project), Quotes(table, database, project), OrderTrack(table, database, project), QuoteRequest(table, database, project), Requests(table, database, project), Snapshot(table, database, project), Archive(table, database, project), Party(table, database, project), ManufacturerNumber(table, database, project), OrderRules(table, database, project), Cart(table, database, project), SavedList(table, database, project), Rate(table, database, project), PriceList(table, database, project), BankAccount(table, database, project), Installments(table, database, project), PaymentMeans(table, database, project), Ledger(table, database, project), Stock(table, database, project), Shipments(table, database, project), Packing(table, database, project), Lots(table, database, project), Identifiers(table, database, project), PackLevels(table, database, project), Relations(table, database, project), Classifications(table, database, project), Facets(table, database, project), ProductDocuments(table, database, project), PopularLines(table, database, project), FeaturedFlag(table, database, project), TaxLine(table, database, project), Allowance(table, database, project),
                Approval(table, database, project), RateDocument(table, database, project), DocumentTotals(table, database, project) })
                if (s is not null)
                    yield return new(table.TableName, s);
        }
        foreach (var table in database.Tables.OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase))
            if (DetailParts.Of(database, table, project).Order(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } parts)
                yield return new(table.TableName, new ShapeSuggestion("Master and detail", "", "", true, $"its form holds its parts: {string.Join(", ", parts)}"));
        foreach (var d in new[] { Tenant(database, project), User(database, project), Permissions(database, project), Features(database, project), Subscription(database, project) })
            if (d is not null)
                yield return d;
    }

    // a project-wide choice is still about one table, the one that holds it, so the right-click menu of that table offers it
    private static DatabaseShapeDetection ProjectWide(DatabaseModel database, string table, ShapeSuggestion suggestion) =>
        new(database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(table))?.TableName ?? table, suggestion, true);

    private static readonly string[] DocCurrencyNames = ["CurrencyCode", "Currency"];
    private static readonly string[] DocRateNames = ["ExchangeRate", "FxRate", "ConversionRate"];
    private static readonly string[] DocAmountNames = ["Total", "TotalAmount", "Amount", "GrandTotal"];
    private static readonly string[] DocBaseNames = ["BaseTotal", "BaseAmount", "TotalBase", "ConvertedTotal", "ConvertedAmount"];
    private static readonly string[] DocDayNames = ["InvoiceDate", "DocumentDate", "OrderDate", "IssueDate", "TaxPoint"];
    private static readonly string[] ApprovalSideColumns = ["ApprovalStatusId", "RequestedBy", "RequestedOn", "DecidedBy", "Revision"];

    /// <summary> A table with a <c>&lt;Table&gt;Approval</c> side table that has the columns of a request cycle (the table SP_ApprovalTable writes). </summary>
    private static ShapeSuggestion? Approval(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (project.RowApprovals.Contains(table.TableName, StringComparer.OrdinalIgnoreCase) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var side = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(ApprovalPlan.SideName(table.TableName)));
        if (side is null || !ApprovalSideColumns.Append(table.TableName + "Id").All(n => side.Columns.Any(c => c.Name.EqualsIgnoreCase(n))))
            return null;
        var listed = project.WithOverrides([new("RowApprovals", string.Join(",", project.RowApprovals.Append(table.TableName)))]);
        string? problem = ApprovalPlan.Resolve(database, listed).Problems.FirstOrDefault(p => p.StartsWith($"RowApprovals: {table.TableName}", StringComparison.OrdinalIgnoreCase) || p.StartsWith("RowApprovals needs", StringComparison.Ordinal));
        string why = $"{side.TableName} holds one row for each request to approve a row of {table.TableName}";
        return new ShapeSuggestion("Row approvals", "RowApprovals", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A document with a currency, the rate it was written with, an amount and the amount in the base currency. </summary>
    private static ShapeSuggestion? RateDocument(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (RateDocumentPlan.IsListed(table.TableName, project) || RatePlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        ColumnModel? Find(string[] names, Func<ColumnModel, bool> kind) => table.Columns.FirstOrDefault(c => !c.IsPrimaryKey && kind(c) && names.Any(n => c.Name.EqualsIgnoreCase(n)));
        bool Number(ColumnModel c) => !c.IsNullable && c.IsFractionalColumn;
        var currency = Find(DocCurrencyNames, c => c.IsStringColumn && !c.IsNullable);
        var rate = Find(DocRateNames, Number);
        var amount = Find(DocAmountNames, Number);
        var baseAmount = Find(DocBaseNames, Number);
        if (currency is null || rate is null || amount is null || baseAmount is null)
            return null;
        var day = Find(DocDayNames, c => c.IsDateColumn);
        string item = $"{table.TableName}:{currency.Name}:{rate.Name}:{amount.Name}:{baseAmount.Name}" + (day is null ? "" : ":" + day.Name);
        var listed = project.WithOverrides([new("RateDocuments", string.Join(",", project.RateDocuments.Append(item)))]);
        string? problem = RateDocumentPlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"RateDocuments: {table.TableName}", StringComparison.OrdinalIgnoreCase));
        string why = $"{currency.Name} and {rate.Name} turn {amount.Name} into {baseAmount.Name}, the way a document keeps its exchange rate";
        return new ShapeSuggestion("Exchange rate on a document", "RateDocuments", item, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    private static readonly string[] SubscriptionStatusNames = ["Status", "StatusId", "SubscriptionStatusId"];

    /// <summary> The one table with Subscription in its name, a plan and a status and a tenant column. It also needs <c>PlanTable</c>, so it fits only when the project names that. </summary>
    private static DatabaseShapeDetection? Subscription(DatabaseModel database, ProjectSettings project)
    {
        if (project.SubscriptionTable is not null)
            return null;
        var found = database.Tables.Where(t => t.TableName.ContainsIgnoreCase("Subscription") && t.Columns.Any(c => c.Name.EqualsIgnoreCase("PlanId") && c.IsInt32Column && !c.IsNullable)
            && t.Columns.Any(c => !c.IsNullable && SubscriptionStatusNames.Any(n => c.Name.EqualsIgnoreCase(n))) && t.Columns.Any(c => !c.IsNullable && c.IsInt32Column && TenantNames.Any(n => c.Name.EqualsIgnoreCase(n)))).ToList();
        if (found is not [var table])
            return null;
        var plan = table.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase("PlanId"))?.ReferencedTable;
        var overrides = new List<KeyValuePair<string, string>> { new("SubscriptionTable", table.TableName) };
        if (project.PlanTable is null && plan is not null)
            overrides.Add(new("PlanTable", plan));
        var listed = project.WithOverrides(overrides);
        string? problem = project.PlanTable is null ? $"PlanTable={plan ?? "the plan table"} also has to be set" : SubscriptionFeature.Problems(database, listed).FirstOrDefault(p => p.StartsWith("SubscriptionTable:", StringComparison.Ordinal));
        string why = "has a plan, a status and a tenant column";
        return ProjectWide(database, table.TableName, new ShapeSuggestion("Subscription table", "SubscriptionTable", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}"));
    }

    private static ShapeSuggestion? Polymorphic(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (PolymorphicPlan.IsLinkTable(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        foreach (var type in table.Columns.Where(c => c.IsStringColumn && !c.IsPrimaryKey))
        {
            string? suffix = TypeSuffixes.FirstOrDefault(s => type.Name.EndsWithIgnoreCase(s) && type.Name.Length > s.Length);
            if (suffix is null)
                continue;
            string stem = type.Name[..^suffix.Length];
            var id = table.Columns.FirstOrDefault(c => c.IsIntegerColumn && !c.IsPrimaryKey && c.Name.EqualsIgnoreCase(stem + "Id"));
            if (id is null || table.ForeignKeys.Any(f => f.ReferencingColumns.Any(c => c.EqualsIgnoreCase(id.Name) || c.EqualsIgnoreCase(type.Name))))
                continue;
            var targets = database.Tables.Where(t => !t.TableName.EqualsIgnoreCase(table.TableName)
                && table.CheckConstraints.Any(k => k.Definition.ContainsIgnoreCase(type.Name) && Regex.IsMatch(k.Definition, $"'{Regex.Escape(t.TableName)}'", RegexOptions.IgnoreCase)))
                .Select(t => t.TableName).ToList();
            if (targets.Count < 2)
                return new ShapeSuggestion("Polymorphic link", "PolymorphicLinks", $"{table.TableName}:{type.Name}:{id.Name}", false,
                    $"{type.Name} and {id.Name} look like a link to rows of several tables, but no check constraint names the tables; name them as PolymorphicLinks={table.TableName}:{type.Name}:{id.Name}:Table1|Table2");
            string item = $"{table.TableName}:{type.Name}:{id.Name}:{string.Join("|", targets)}";
            var listed = project.WithOverrides([new("PolymorphicLinks", string.Join(",", project.PolymorphicLinks.Append(item)))]);
            string? problem = PolymorphicPlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"PolymorphicLinks: {table.TableName}", StringComparison.Ordinal));
            return new ShapeSuggestion("Polymorphic link", "PolymorphicLinks", item, problem is null, problem is null ? $"{type.Name} names one of {string.Join(", ", targets)} and {id.Name} is its key" : $"{type.Name} and {id.Name} look like a link, but {problem}");
        }
        return null;
    }

    private static readonly string[] PartySchemeNames = ["Scheme", "SchemeCode", "IdentifierType", "IdentifierScheme"];
    private static readonly string[] PartyValueNames = ["Value", "Identifier", "IdentifierValue", "Number"];

    /// <summary> A table of identifiers: a scheme and a value, both text that cannot be NULL, under one foreign key to another table. </summary>
    private static ShapeSuggestion? Party(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (PartyPlan.IsListed(table.TableName, project))
            return null;
        var scheme = table.Columns.FirstOrDefault(c => c.IsStringColumn && !c.IsNullable && PartySchemeNames.Any(n => c.Name.EqualsIgnoreCase(n)));
        var value = table.Columns.FirstOrDefault(c => c.IsStringColumn && !c.IsNullable && PartyValueNames.Any(n => c.Name.EqualsIgnoreCase(n)));
        var parents = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(table.TableName)).Select(f => f.ReferencedTable).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (scheme is null || value is null || parents.Count != 1 || PartyPlan.IsPartyTable(parents[0], project))
            return null;
        string item = $"{parents[0]}:{table.TableName}" + (scheme.Name.EqualsIgnoreCase(PartyPlan.DefaultScheme) && value.Name.EqualsIgnoreCase(PartyPlan.DefaultValue) ? "" : $":{scheme.Name}:{value.Name}");
        var listed = project.WithOverrides([new("PartyTables", string.Join(",", project.PartyTables.Append(item)))]);
        string? problem = PartyPlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"PartyTables: {parents[0]}", StringComparison.OrdinalIgnoreCase));
        string why = $"{scheme.Name} and {value.Name} identify a row of {parents[0]}";
        return new ShapeSuggestion("Party identifiers", "PartyTables", item, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A table addressed by a manufacturer code and a catalog number, both text that cannot be NULL. </summary>
    private static ShapeSuggestion? ManufacturerNumber(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (ManufacturerNumberPlan.IsProductTable(table.TableName, project) || ManufacturerNumberPlan.IsNumberTable(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var maker = FindColumn(table.Columns, ManufacturerNumberPlan.MakerColumns, c => c.IsStringColumn && !c.IsNullable);
        var number = FindColumn(table.Columns, ManufacturerNumberPlan.NumberColumns, c => c.IsStringColumn && !c.IsNullable);
        if (maker is null || number is null)
            return null;
        return Payment("ManufacturerNumberTables", "Products by manufacturer number", table.TableName, $"{maker.Name} and {number.Name} together look like the address of a product (the manufacturer and its catalog number)",
            p => ManufacturerNumberPlan.Problems(database, p), table.TableName, project, project.ManufacturerNumberTables);
    }

    private static readonly string[] OrderLineNames = ["OrderLine", "OrderItem", "OrderDetail", "CartItem", "CartLine"];

    /// <summary> An order or cart line whose product holds a smallest quantity or a multiple. </summary>
    private static ShapeSuggestion? OrderRules(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (OrderQuantity.OrderQuantityPlan.IsLineTable(table.TableName, project) || !OrderLineNames.Any(n => table.TableName.EndsWith(n, StringComparison.OrdinalIgnoreCase))
            || OrderQuantity.OrderQuantityPlan.Resolve(new(table.TableName, null, null, null, null), database, project, out _) is not { } rule)
            return null;
        string columns = string.Join(" and ", new[] { rule.Minimum?.Name, rule.Multiple?.Name }.OfType<string>());
        return Payment("OrderQuantityTables", "Order quantity rules", table.TableName, $"{rule.Product.TableName} has {columns}, which the quantity of {table.TableName} can be checked against",
            p => OrderQuantity.OrderQuantityPlan.Problems(database, p), table.TableName, project, project.OrderQuantityTables);
    }

    /// <summary> A cart: a table named so, with a status and a line table of its own, that the cart routes can serve. </summary>
    private static ShapeSuggestion? Cart(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (Core.Cart.CartPlan.IsListed(project) || !table.TableName.EndsWith("Cart", StringComparison.OrdinalIgnoreCase)
            || !database.Tables.Any(t => t.TableName.EqualsIgnoreCase(table.TableName + "Item")))
            return null;
        var listed = project.WithOverrides([new("CartTable", table.TableName)]);
        var problems = Core.Cart.CartPlan.Problems(database, listed).Where(p => !p.EndsWith("AccessMode=Ef.", StringComparison.Ordinal)).ToList();
        string why = $"{table.TableName} and {table.TableName}Item look like a cart (name the order tables too as CartOrderTable and CartOrderLineTable for checkout and reorder)";
        return new ShapeSuggestion("Shopping cart", "CartTable", table.TableName, problems.Count == 0, problems.Count == 0 ? why : $"{why}, but {problems[0]}");
    }

    /// <summary> The seller quote table (<c>QuoteTables</c>) that has a text column for an email: a visitor can ask for a quote on the product page, and the request is written as a quote with the status requested and no customer. </summary>
    private static ShapeSuggestion? QuoteRequest(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (project.QuoteRequestTable.Length > 0 || !Core.Quoting.QuotePlan.Entries(project).Any(e => !e.Buyer && e.Quote.EqualsIgnoreCase(table.TableName)) || !Core.Quoting.QuoteIntakePlan.HasEmail(table))
            return null;
        var problems = Core.Quoting.QuoteRequestPlan.Problems(project.WithOverrides([new("QuoteRequestTable", table.TableName)]), database);
        string why = $"{table.TableName} has an email column, so a visitor can ask for a quote on the product page: the request is written as a quote with the status requested and no customer (POST quote-request and a Request a Quote form)";
        return new ShapeSuggestion("Request a Quote", "QuoteRequestTable", table.TableName, problems.Count == 0, problems.Count == 0 ? why : $"{why}, but {problems[0]}");
    }

    private static readonly string[] OrderTrackEmailNames = ["Email", "EmailAddress", "BillingEmailAddress", "ContactEmail", "PrimaryEmail"];

    /// <summary> The customer table of a cart with order tables that has an email column: a guest can track an order by its number and that email. </summary>
    private static ShapeSuggestion? OrderTrack(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (Core.Cart.OrderTrackPlan.IsListed(project) || Core.Cart.CartPlan.For(database, project) is not { Orders: not null } cart || !cart.BuyerTable.TableName.EqualsIgnoreCase(table.TableName))
            return null;
        var email = OrderTrackEmailNames.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).FirstOrDefault(c => c is not null);
        if (email is null)
            return null;
        var problems = Core.Cart.OrderTrackPlan.Problems(database, project.WithOverrides([new("OrderTrackEmail", email.Name)]));
        string why = $"{table.TableName}.{email.Name} holds the email of the customer of an order, so a guest can track an order with its number and that email (GET order-track and a Track Order page)";
        return new ShapeSuggestion("Guest order tracking", "OrderTrackEmail", email.Name, problems.Count == 0, problems.Count == 0 ? why : $"{why}, but {problems[0]}");
    }

    /// <summary> A buyer's saved lists, in a database that has a cart: a table named *List with an *ListItem table of products and quantities. </summary>
    private static ShapeSuggestion? SavedList(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (project.SavedListTables.Length > 0 || !table.TableName.EndsWith("List", StringComparison.OrdinalIgnoreCase) || !table.TableName.Contains("Saved", StringComparison.OrdinalIgnoreCase) && !table.TableName.Contains("Favorite", StringComparison.OrdinalIgnoreCase))
            return null;
        var items = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(table.TableName + "Item"));
        var cart = database.Tables.FirstOrDefault(t => t.TableName.EndsWith("Cart", StringComparison.OrdinalIgnoreCase) && database.Tables.Any(i => i.TableName.EqualsIgnoreCase(t.TableName + "Item")));
        if (items is null || cart is null)
            return null;
        string entry = $"{table.TableName}:{items.TableName}";
        var listed = project.WithOverrides([new("CartTable", project.CartTable.Length > 0 ? project.CartTable : cart.TableName), new("SavedListTables", entry)]);
        string? problem = Core.Cart.CartPlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith("SavedListTables", StringComparison.Ordinal));
        string why = $"{entry.Replace(":", " and ")} look like lists a buyer saves to put in the cart";
        return new ShapeSuggestion("Saved lists", "SavedListTables", entry, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    private static readonly string[] RateFromNames = [RatePlan.DefaultFrom, "FromCurrencyCode", "BaseCurrency", "BaseCurrencyCode", "SourceCurrency"];
    private static readonly string[] RateToNames = [RatePlan.DefaultTo, "ToCurrencyCode", "QuoteCurrency", "QuoteCurrencyCode", "TargetCurrency"];
    private static readonly string[] RateNames = [RatePlan.DefaultRate, "ExchangeRate", "FxRate", "ConversionRate"];
    private static readonly string[] RateDayNames = [RatePlan.DefaultDay, "ExchangeDate", "EffectiveDate", "AsOfDate", "OnDate", "ValidFrom"];

    /// <summary> A table of exchange rates: two currency columns, a rate and a day. </summary>
    private static ShapeSuggestion? Rate(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (RatePlan.IsListed(table.TableName, project))
            return null;
        ColumnModel? Find(string[] names, Func<ColumnModel, bool> kind) => table.Columns.FirstOrDefault(c => !c.IsNullable && kind(c) && names.Any(n => c.Name.EqualsIgnoreCase(n)));
        var from = Find(RateFromNames, c => c.IsStringColumn);
        var to = Find(RateToNames, c => c.IsStringColumn);
        var rate = Find(RateNames, c => c.IsNumericColumn);
        var day = Find(RateDayNames, c => c.IsDateColumn);
        if (from is null || to is null || rate is null || day is null)
            return null;
        bool plain = from.Name.EqualsIgnoreCase(RatePlan.DefaultFrom) && to.Name.EqualsIgnoreCase(RatePlan.DefaultTo) && rate.Name.EqualsIgnoreCase(RatePlan.DefaultRate) && day.Name.EqualsIgnoreCase(RatePlan.DefaultDay);
        string item = plain ? table.TableName : $"{table.TableName}:{from.Name}:{to.Name}:{rate.Name}:{day.Name}";
        var listed = project.WithOverrides([new("RateTables", string.Join(",", project.RateTables.Append(item)))]);
        string? problem = RatePlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"RateTables: {table.TableName}", StringComparison.OrdinalIgnoreCase));
        string why = $"{from.Name} and {to.Name} with a {rate.Name} from {day.Name} look like exchange rates";
        return new ShapeSuggestion("Exchange rates", "RateTables", item, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    private static readonly string[] TaxRateNames = ["TaxRate", "VatRate", "SalesTaxRate", "TaxPercent", "TaxPercentage"];
    private static readonly string[] TaxAmountNames = ["TaxAmount", "VatAmount", "Tax", "Vat", "SalesTax"];
    private static readonly string[] TaxableNames = ["LineTotal", "LineAmount", "TaxableAmount", "NetAmount", "Net", "Subtotal", "Amount"];
    private static readonly string[] CategoryRateNames = [TaxWords.DefaultCategoryRate, "Percent", "Percentage", "TaxRate", "RatePercent"];
    private static readonly string[] CategoryFromNames = ["ValidFrom", "EffectiveFrom", "StartDate", "EffectiveDate"];
    private static readonly string[] CategoryToNames = ["ValidTo", "EffectiveTo", "EndDate", "ExpiryDate"];
    private static readonly string[] LineDayNames = ["LineDate", "TaxPoint", "TaxDate", "InvoiceDate", "DocumentDate"];
    private static readonly string[] DocumentNames = ["InvoiceId", "DocumentId", "OrderId", "SalesInvoiceId", "SalesOrderId"];

    private static readonly string[] PriceMinNames = [PriceListPlan.DefaultMinQuantity, "MinQty", "MinimumQuantity", "FromQuantity", "QuantityFrom", "BreakQuantity"];
    private static readonly string[] PriceItemNames = [PriceListPlan.DefaultItem, "ProductId", "ProductItemId", "ProductVariantId", "SkuId"];
    private static readonly string[] PriceNames = [PriceListPlan.DefaultPrice, "UnitPrice", "ListPrice"];
    private static readonly string[] PriceCurrencyNames = [PriceListPlan.DefaultCurrency, "Currency", "CurrencyId"];
    private static readonly string[] PriceGroupNames = [PriceListPlan.DefaultGroup, "CustomerGroupCode", "CustomerSegment"];

    /// <summary> A price row: a key to a list table that has a currency and a period, an item, a minimum quantity and a price. </summary>
    private static ShapeSuggestion? PriceList(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (PriceListPlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        ColumnModel? Find(IEnumerable<ColumnModel> columns, string[] names, Func<ColumnModel, bool> kind) => columns.FirstOrDefault(c => kind(c) && names.Any(n => c.Name.EqualsIgnoreCase(n)));
        var min = Find(table.Columns, PriceMinNames, c => !c.IsNullable && c.IsNumericColumn);
        var price = Find(table.Columns, PriceNames, c => !c.IsNullable && c.IsFractionalColumn);
        var item = Find(table.Columns, PriceItemNames, c => !c.IsNullable && c.IsIntegerColumn);
        if (min is null || price is null || item is null)
            return null;
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(table.TableName) && !f.ReferencingColumns[0].EqualsIgnoreCase(item.Name)))
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable)) is not { } lists)
                continue;
            var currency = Find(lists.Columns, PriceCurrencyNames, c => !c.IsNullable && c.IsStringColumn);
            var from = Find(lists.Columns, [PriceListPlan.DefaultValidFrom, "StartDate", "EffectiveFrom"], c => !c.IsNullable && c.IsDateOnlyColumn);
            var to = Find(lists.Columns, [PriceListPlan.DefaultValidTo, "EndDate", "EffectiveTo"], c => c.IsNullable && c.IsDateOnlyColumn);
            if (currency is null || from is null || to is null)
                continue;
            var group = Find(lists.Columns, PriceGroupNames, c => c.IsStringColumn);
            string list = fk.ReferencingColumns[0];
            bool plain = list.EqualsIgnoreCase(PriceListPlan.DefaultList) && item.Name.EqualsIgnoreCase(PriceListPlan.DefaultItem) && min.Name.EqualsIgnoreCase(PriceListPlan.DefaultMinQuantity) && price.Name.EqualsIgnoreCase(PriceListPlan.DefaultPrice)
                && lists.TableName.EqualsIgnoreCase(PriceListPlan.DefaultListTable) && currency.Name.EqualsIgnoreCase(PriceListPlan.DefaultCurrency) && from.Name.EqualsIgnoreCase(PriceListPlan.DefaultValidFrom) && to.Name.EqualsIgnoreCase(PriceListPlan.DefaultValidTo) && group is null;
            string entry = plain ? table.TableName : $"{table.TableName}:{list}:{item.Name}:{min.Name}:{price.Name}:{lists.TableName}:{currency.Name}:{from.Name}:{to.Name}" + (group is null ? "" : ":" + group.Name);
            var listed = project.WithOverrides([new("PriceListTables", string.Join(",", project.PriceListTables.Append(entry)))]);
            string? problem = PriceListPlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"PriceListTables: {table.TableName}", StringComparison.OrdinalIgnoreCase));
            string why = $"{list} points at {lists.TableName}, which has a currency and a period, and {min.Name} with {price.Name} look like quantity breaks of a price list";
            return new ShapeSuggestion("Price lists with quantity breaks", "PriceListTables", entry, problem is null, problem is null ? why : $"{why}, but {problem}");
        }
        return null;
    }

    private static ColumnModel? FindColumn(IEnumerable<ColumnModel> columns, string[] names, Func<ColumnModel, bool> kind) => columns.FirstOrDefault(c => kind(c) && names.Any(n => c.Name.EqualsIgnoreCase(n)));

    private static ShapeSuggestion? Payment(string setting, string title, string entry, string why, Func<ProjectSettings, List<string>> problems, string table, ProjectSettings project, string[] current)
    {
        var listed = project.WithOverrides([new(setting, string.Join(",", current.Append(entry)))]);
        string? problem = problems(listed).FirstOrDefault(p => p.StartsWith($"{setting}: {table}", StringComparison.OrdinalIgnoreCase));
        return new ShapeSuggestion(title, setting, entry, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A bank account: a text column that holds an IBAN. </summary>
    private static ShapeSuggestion? BankAccount(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (PaymentPlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var iban = FindColumn(table.Columns, [PaymentPlan.DefaultIban, "IbanNumber", "IbanCode"], c => c.IsStringColumn);
        if (iban is null)
            return null;
        string entry = iban.Name.EqualsIgnoreCase(PaymentPlan.DefaultIban) ? table.TableName : $"{table.TableName}:{iban.Name}";
        return Payment("BankAccountTables", "Bank accounts with a checked IBAN", entry, $"{iban.Name} holds an IBAN, which has a length and a check digit to verify", p => PaymentPlan.Problems(database, p), table.TableName, project, project.BankAccountTables);
    }

    private static readonly string[] DocumentTotalNames = ["Total", "TotalAmount", "GrandTotal", "PayableAmount", "AmountDue", "DocumentTotal"];
    private static readonly string[] DocumentDateNames = ["OrderedOn", "PlacedOn", "IssueDate", "InvoiceDate", "DocumentDate", "OrderDate", "IssuedOn"];

    /// <summary> An installment: a number, a due date and an amount, with a key to a document that has a total. </summary>
    private static ShapeSuggestion? Installments(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (PaymentPlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var seq = FindColumn(table.Columns, [PaymentPlan.DefaultSequence, "InstallmentNo", "InstallmentNo", "InstallmentNumber"], c => !c.IsNullable && c.IsIntegerColumn);
        var due = FindColumn(table.Columns, [PaymentPlan.DefaultDue, "DueOn"], c => !c.IsNullable && c.IsLocalDateColumn);
        var amount = FindColumn(table.Columns, [PaymentPlan.DefaultAmount, "InstallmentAmount", "InstallmentAmount"], c => !c.IsNullable && c.IsFractionalColumn);
        if (seq is null || due is null || amount is null)
            return null;
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(table.TableName)))
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable)) is not { } documents)
                continue;
            var total = FindColumn(documents.Columns, DocumentTotalNames, c => !c.IsNullable && c.IsFractionalColumn);
            if (total is null)
                continue;
            bool plain = seq.Name.EqualsIgnoreCase(PaymentPlan.DefaultSequence) && due.Name.EqualsIgnoreCase(PaymentPlan.DefaultDue) && amount.Name.EqualsIgnoreCase(PaymentPlan.DefaultAmount);
            string entry = $"{table.TableName}:{fk.ReferencingColumns[0]}:{documents.TableName}:{total.Name}" + (plain ? "" : $":{seq.Name}:{due.Name}:{amount.Name}");
            return Payment("InstallmentTables", "Installment schedules", entry, $"{fk.ReferencingColumns[0]} points at {documents.TableName}, which has a total, and {seq.Name} with {due.Name} and {amount.Name} look like installments", p => PaymentPlan.Problems(database, p), table.TableName, project, project.InstallmentTables);
        }
        return null;
    }

    /// <summary> A payment means row: a key to a document that has a date, a key to payment terms that have days to pay, and a due date that may be empty. </summary>
    private static ShapeSuggestion? PaymentMeans(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (PaymentPlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var due = FindColumn(table.Columns, [PaymentPlan.DefaultDue, "DueOn"], c => c.IsNullable && c.IsLocalDateColumn);
        if (due is null)
            return null;
        TableModel? terms = null, documents = null;
        string? termsColumn = null, documentColumn = null;
        ColumnModel? days = null, date = null;
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(table.TableName)))
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable)) is not { } other)
                continue;
            if (terms is null && FindColumn(other.Columns, [PaymentPlan.DefaultDays, "NetDays", "DueDays"], c => !c.IsNullable && c.IsIntegerColumn) is { } d)
                (terms, termsColumn, days) = (other, fk.ReferencingColumns[0], d);
            else if (documents is null && FindColumn(other.Columns, DocumentDateNames, c => !c.IsNullable && c.IsLocalDateColumn) is { } dt)
                (documents, documentColumn, date) = (other, fk.ReferencingColumns[0], dt);
        }
        if (terms is null || documents is null || days is null || date is null)
            return null;
        bool plain = termsColumn!.EqualsIgnoreCase(PaymentPlan.DefaultTerms) && due.Name.EqualsIgnoreCase(PaymentPlan.DefaultDue) && terms.TableName.EqualsIgnoreCase(PaymentPlan.DefaultTermsTable) && days.Name.EqualsIgnoreCase(PaymentPlan.DefaultDays);
        string entry = $"{table.TableName}:{documentColumn}:{documents.TableName}:{date.Name}" + (plain ? "" : $":{termsColumn}:{due.Name}:{terms.TableName}:{days.Name}");
        return Payment("PaymentTermsTables", "Due date from payment terms", entry, $"{termsColumn} points at {terms.TableName}, which has days to pay, and {due.Name} can be worked out from the date of {documents.TableName}", p => PaymentPlan.Problems(database, p), table.TableName, project, project.PaymentTermsTables);
    }

    /// <summary> A payment ledger: text kind and status columns, an amount, a gateway id and an idempotency key, with a key to a document that has a total. </summary>
    private static ShapeSuggestion? Ledger(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (LedgerPlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var kind = FindColumn(table.Columns, [LedgerPlan.DefaultKind, "TransactionKind", "TransactionType"], c => !c.IsNullable && c.IsStringColumn);
        var status = FindColumn(table.Columns, [LedgerPlan.DefaultStatus, "TransactionStatus"], c => !c.IsNullable && c.IsStringColumn);
        var amount = FindColumn(table.Columns, [LedgerPlan.DefaultAmount, "TransactionAmount"], c => !c.IsNullable && c.IsFractionalColumn);
        var gateway = FindColumn(table.Columns, [LedgerPlan.DefaultGatewayId, "GatewayTransactionId", "ProviderId"], c => !c.IsNullable && c.IsStringColumn);
        var key = FindColumn(table.Columns, [LedgerPlan.DefaultIdempotencyKey, "IdempotenceKey"], c => !c.IsNullable && c.IsStringColumn);
        if (kind is null || status is null || amount is null || gateway is null || key is null)
            return null;
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(table.TableName)))
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable)) is not { } documents)
                continue;
            var total = FindColumn(documents.Columns, DocumentTotalNames, c => !c.IsNullable && c.IsFractionalColumn);
            if (total is null)
                continue;
            bool plain = kind.Name.EqualsIgnoreCase(LedgerPlan.DefaultKind) && status.Name.EqualsIgnoreCase(LedgerPlan.DefaultStatus) && amount.Name.EqualsIgnoreCase(LedgerPlan.DefaultAmount) && gateway.Name.EqualsIgnoreCase(LedgerPlan.DefaultGatewayId) && key.Name.EqualsIgnoreCase(LedgerPlan.DefaultIdempotencyKey);
            string entry = $"{table.TableName}:{fk.ReferencingColumns[0]}:{documents.TableName}:{total.Name}" + (plain ? "" : $":{kind.Name}:{status.Name}:{amount.Name}:{gateway.Name}:{key.Name}");
            return Payment("LedgerTables", "Payment transaction ledger", entry, $"{gateway.Name} and {key.Name} with {kind.Name}, {status.Name} and {amount.Name} look like a ledger of payments of {documents.TableName}", p => LedgerPlan.Problems(database, p), table.TableName, project, project.LedgerTables);
        }
        return null;
    }

    /// <summary> An attribute table: one foreign key to a product and two text columns, a name that cannot be NULL and a value, and nothing else but the key. Read back as facets by the product table. </summary>
    private static ShapeSuggestion? Facets(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (CatalogPlan.IsAttributeTable(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }] || table.Columns.Count != 4 || table.ForeignKeys.Count(f => f.ReferencingColumns.Count == 1) != 1)
            return null;
        var name = FindColumn(table.Columns, CatalogPlan.NameColumns, c => c.IsStringColumn && !c.IsNullable);
        var value = FindColumn(table.Columns, CatalogPlan.ValueColumns, c => c.IsStringColumn);
        if (name is null || value is null)
            return null;
        return Payment("FacetTables", "Catalog search with facets", table.TableName, $"{name.Name} and {value.Name} per product look like the attributes of a catalog (voltage, size, material) that can be counted as facets", p => CatalogPlan.Problems(database, p), table.TableName, project, project.FacetTables);
    }

    private static IEnumerable<CatalogShape> Catalogs(DatabaseModel database, ProjectSettings project) =>
        CatalogPlan.Entries(project).Select(e => CatalogPlan.Resolve(e, project, database, out _)).OfType<CatalogShape>();

    private static bool PointsAt(TableModel table, TableModel product) =>
        table.ForeignKeys.Count(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(product.TableName)) == 1;

    /// <summary> A document table of a catalog: one foreign key to the product table, a text name and a text link. Listed on the product page. </summary>
    private static ShapeSuggestion? ProductDocuments(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (CatalogDocumentPlan.IsDocumentTable(table.TableName, project) || CatalogPlan.IsAttributeTable(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        if (Catalogs(database, project).FirstOrDefault(c => PointsAt(table, c.Product)) is not { } catalog)
            return null;
        var name = FindColumn(table.Columns, CatalogDocumentPlan.NameColumns, c => c.IsStringColumn && !c.IsNullable);
        var url = FindColumn(table.Columns, CatalogDocumentPlan.UrlColumns, c => c.IsStringColumn);
        if (name is null || url is null)
            return null;
        return Payment("ProductDocuments", "Product documents", table.TableName, $"{name.Name} and {url.Name} per product of {catalog.Product.TableName} look like spec sheets and guides, listed on the product page", p => CatalogDocumentPlan.Problems(database, p), table.TableName, project, project.ProductDocuments);
    }

    /// <summary> Lines of a product table of a catalog with a quantity: the quantity sold makes a product popular on the storefront home. </summary>
    private static ShapeSuggestion? PopularLines(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (project.PopularFrom.Length > 0 || CatalogPlan.IsAttributeTable(table.TableName, project) || CatalogDocumentPlan.IsDocumentTable(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        if (Catalogs(database, project).FirstOrDefault(c => PointsAt(table, c.Product)) is not { } catalog || FindColumn(table.Columns, ["Quantity", "Qty"], c => !c.IsNullable && (c.IsNumericColumn || c.IsIntegerColumn) && !c.IsBooleanColumn) is not { } quantity)
            return null;
        var listed = project.WithOverrides([new("StorefrontHome", "true"), new("PopularFrom", table.TableName)]);
        string? problem = CatalogHomePlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith("PopularFrom", StringComparison.Ordinal));
        string why = $"{table.TableName}.{quantity.Name} per product of {catalog.Product.TableName} says which products sell most, for the popular strip of the storefront home (StorefrontHome=true)";
        return new ShapeSuggestion("Popular products", "PopularFrom", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A yes or no column named IsFeatured on the product table of a catalog: the featured strip of the storefront home. </summary>
    private static ShapeSuggestion? FeaturedFlag(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (project.FeaturedColumn.Length > 0 || Catalogs(database, project).FirstOrDefault(c => c.Product.TableName.EqualsIgnoreCase(table.TableName)) is not { } catalog
            || FindColumn(table.Columns, ["IsFeatured", "Featured"], c => c.IsBooleanColumn) is not { } flag)
            return null;
        return new ShapeSuggestion("Featured products", "FeaturedColumn", flag.Name, true, $"{table.TableName}.{flag.Name} marks the featured products of the catalog for the storefront home (StorefrontHome=true; a category table with the same column marks the featured categories)");
    }

    /// <summary> A stock level table: a key to an item, a quantity on hand and a quantity reserved, with a ledger table (Kind, Quantity) and a table of holds (Quantity, Status, ExpiresOn) beside it. </summary>
    private static ShapeSuggestion? Stock(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (StockPlan.IsLevel(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var onHand = FindColumn(table.Columns, [StockPlan.DefaultOnHand, "QtyOnHand", "Quantity"], c => !c.IsNullable && c.IsIntegerColumn);
        var reserved = FindColumn(table.Columns, [StockPlan.DefaultReserved, "QtyReserved", "Allocated"], c => !c.IsNullable && c.IsIntegerColumn);
        if (onHand is null || reserved is null || onHand.Name.EqualsIgnoreCase(reserved.Name))
            return null;
        // a key to a table of places (a location, warehouse, bin, shop or site) says the stock is kept per location
        bool Places(ForeignKeyModel f) => new[] { "Location", "Warehouse", "Bin", "Site", "Shop", "Store" }.Any(w => f.ReferencedTable.EndsWith(w, StringComparison.OrdinalIgnoreCase));
        ColumnModel? Column(ForeignKeyModel f) => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(f.ReferencingColumns[0])) is { IsIntegerColumn: true, IsNullable: false } c ? c : null;
        var keys = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && Column(f) is not null).ToList();
        var location = keys.Where(Places).Select(Column).FirstOrDefault();
        var item = keys.Where(f => location is null || !Places(f)).Select(Column).FirstOrDefault();
        if (item is null)
            return null;
        string stem = location is null
            ? table.TableName.EndsWith("Level", StringComparison.OrdinalIgnoreCase) && table.TableName.Length > 5 ? table.TableName[..^5] : table.TableName
            : StockPlan.PlaceStem(table.TableName);
        string ledger = stem + "Ledger", holds = stem + "Reservation";
        if (!database.Tables.Any(t => t.TableName.EqualsIgnoreCase(ledger)) || !database.Tables.Any(t => t.TableName.EqualsIgnoreCase(holds)))
            return null;
        bool plain = item.Name.EqualsIgnoreCase(StockPlan.DefaultItem) && onHand.Name.EqualsIgnoreCase(StockPlan.DefaultOnHand) && reserved.Name.EqualsIgnoreCase(StockPlan.DefaultReserved);
        if (location is not null)
        {
            string placed = $"{table.TableName}:{location.Name}" + (plain ? "" : $":{item.Name}:{onHand.Name}:{reserved.Name}:{ledger}:{holds}");
            return Payment("StockLocationTables", "Stock per location", placed, $"{onHand.Name} and {reserved.Name} per {item.Name} and {location.Name} with {ledger} and {holds} look like stock kept for each location", p => StockPlan.Problems(database, p), table.TableName, project, project.StockLocationTables);
        }
        string entry = table.TableName + (plain ? "" : $":{item.Name}:{onHand.Name}:{reserved.Name}:{ledger}:{holds}");
        return Payment("StockTables", "Inventory and stock reservation", entry, $"{onHand.Name} and {reserved.Name} per {item.Name} with {ledger} and {holds} look like a stock level with its ledger and holds", p => StockPlan.Problems(database, p), table.TableName, project, project.StockTables);
    }

    private static readonly string[] ShipmentNames = ["Shipment", "Delivery", "Despatch", "Dispatch", "Parcel", "Consignment"];

    /// <summary> A table named like a shipment with a <c>&lt;Table&gt;Item</c> table whose rows each ship a quantity of a line of the shipment's order. </summary>
    private static ShapeSuggestion? Shipments(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (ShipmentPlan.IsShipment(table.TableName, project) || !ShipmentNames.Any(table.TableName.ContainsIgnoreCase))
            return null;
        var entry = new ShipmentPlan.Entry(table.TableName, table.TableName + "Item", ShipmentPlan.DefaultQuantity, ShipmentPlan.DefaultQuantity);
        if (ShipmentPlan.Resolve(entry, project, database, out _) is not { } shape)
            return null;
        return Payment("ShipmentTables", "Shipments and split fulfillment", $"{table.TableName}:{shape.Item.TableName}", $"{shape.Item.TableName} ships a quantity of {shape.Line.TableName} rows of one {shape.OrderTable.TableName}",
            p => ShipmentPlan.Problems(database, p), table.TableName, project, project.ShipmentTables);
    }

    private static readonly string[] QuoteNames = ["Quote", "Quotation", "Estimate", "Proposal"];
    private static readonly string[] RequestNames = ["RequestForQuot", "Rfq", "RequestForProposal"];

    // the order a quote header names through a key that may be NULL, and that order's line table
    private static (TableModel Order, TableModel Line)? OrderOf(TableModel header, DatabaseModel database)
    {
        foreach (var fk in header.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && header.FindColumn(f.ReferencingColumns[0]) is { IsIntegerColumn: true, IsNullable: true } && !f.ReferencedTable.EqualsIgnoreCase(header.TableName)))
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable)) is { } order
                && database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(order.TableName + "Line")) is { } line)
                return (order, line);
        return null;
    }

    /// <summary> SELLER side: a table named like a quote, with a <c>&lt;Table&gt;Line</c> table and a key that may be NULL to the order it becomes, that answers no request for quotation. </summary>
    private static ShapeSuggestion? Quotes(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (QuotePlan.IsQuote(table.TableName, project) || QuoteNames.All(n => !table.TableName.ContainsIgnoreCase(n)) || table.TableName.EndsWith("Line", StringComparison.OrdinalIgnoreCase)
            || table.ForeignKeys.Any(f => RequestNames.Any(n => f.ReferencedTable.ContainsIgnoreCase(n))) || OrderOf(table, database) is not { } target)
            return null;
        var entry = new QuotePlan.Entry(false, null, null, table.TableName, table.TableName + "Line", target.Order.TableName, target.Line.TableName);
        if (QuotePlan.Resolve(entry, project, database, out _) is not { } shape)
            return null;
        string text = $"{table.TableName}:{table.TableName}Line:{target.Order.TableName}:{target.Line.TableName}";
        return Payment("QuoteTables", "Quotes (seller side)", text, $"{shape.Table.TableName} has revisions and a validity date and turns into {shape.Order.Table.TableName} when it is accepted",
            p => QuotePlan.Problems(database, p), table.TableName, project, project.QuoteTables);
    }

    /// <summary> BUYER side: a table named like a request for quotation with a <c>&lt;Table&gt;Line</c> table, and a quotation table whose key points at it. </summary>
    private static ShapeSuggestion? Requests(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (QuotePlan.IsRequest(table.TableName, project) || RequestNames.All(n => !table.TableName.ContainsIgnoreCase(n)) || table.TableName.EndsWith("Line", StringComparison.OrdinalIgnoreCase))
            return null;
        var quotation = database.Tables.FirstOrDefault(t => QuoteNames.Any(n => t.TableName.ContainsIgnoreCase(n)) && !t.TableName.EndsWith("Line", StringComparison.OrdinalIgnoreCase)
            && t.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(table.TableName)));
        if (quotation is null || OrderOf(quotation, database) is not { } target)
            return null;
        var entry = new QuotePlan.Entry(true, table.TableName, table.TableName + "Line", quotation.TableName, quotation.TableName + "Line", target.Order.TableName, target.Line.TableName);
        if (QuotePlan.Resolve(entry, project, database, out _) is not { } shape)
            return null;
        string text = $"{table.TableName}:{table.TableName}Line:{quotation.TableName}:{quotation.TableName}Line:{target.Order.TableName}:{target.Line.TableName}";
        return Payment("RfqTables", "Requests for quotation (buyer side)", text, $"{shape.Table.TableName} answers {table.TableName}: compare them side by side and accepting one turns it into {shape.Order.Table.TableName}",
            p => QuotePlan.Problems(database, p), table.TableName, project, project.RfqTables);
    }

    private static readonly string[] PackingNames = ["Unit", "Package", "Pallet", "Carton", "Container", "Packaging"];

    /// <summary> A table named like a packing unit that holds units of its own kind (a nullable key to itself) and has a <c>&lt;Table&gt;Item</c> table of what it holds. The unit table must also be listed in <c>TreeTables</c>, which the suggestion adds when it checks the setting. </summary>
    private static ShapeSuggestion? Packing(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (PackingPlan.IsListed(table.TableName, project) || !PackingNames.Any(table.TableName.ContainsIgnoreCase)
            || !table.ForeignKeys.Any(f => f.ReferencedTable.EqualsIgnoreCase(table.TableName) && f.ReferencingColumns.Count == 1 && table.FindColumn(f.ReferencingColumns[0]) is { IsNullable: true }))
            return null;
        string content = table.TableName + "Item";
        if (!database.Tables.Any(t => t.TableName.EqualsIgnoreCase(content)))
            return null;
        string tree = table.ForeignKeys.First(f => f.ReferencedTable.EqualsIgnoreCase(table.TableName)).ReferencingColumns[0];
        var listed = project.WithOverrides([new("PackingTables", string.Join(",", project.PackingTables.Append(table.TableName))), new("TreeTables", string.Join(",", project.TreeTables.Append(TreePlan.IsListed(table.TableName, project) ? null : table.TableName + ":" + tree).OfType<string>()))]);
        string? problem = PackingPlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"PackingTables: {table.TableName}", StringComparison.OrdinalIgnoreCase)) ?? TreePlan.Problem(table, listed);
        string why = $"{table.TableName} holds units of its own kind and {content} says what each holds, which look like packing units (a pallet that holds cartons that hold items); {table.TableName} is also listed in TreeTables";
        return new ShapeSuggestion("Packing hierarchy", "PackingTables", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    private static readonly string[] LotNames = ["Lot", "Batch"];

    /// <summary> A table named like a lot (or a batch) with a key to an item, a text lot number and a date; a table of serial numbers that names the lot and the item goes with it. </summary>
    private static ShapeSuggestion? Lots(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (TracePlan.IsListed(table.TableName, project) || !LotNames.Any(table.TableName.ContainsIgnoreCase))
            return null;
        string? serial = database.Tables.FirstOrDefault(t => t.TableName.ContainsIgnoreCase("Serial") && t.ForeignKeys.Any(f => f.ReferencedTable.EqualsIgnoreCase(table.TableName)))?.TableName;
        string entry = serial is null ? table.TableName : table.TableName + ":" + serial;
        var listed = project.WithOverrides([new("LotTables", string.Join(",", project.LotTables.Append(entry)))]);
        if (TracePlan.Resolve(new TracePlan.Entry(table.TableName, serial), listed, database, out string? problem) is null && problem is null)
            return null;
        string why = $"{table.TableName} holds lots of an item with a lot number and dates{(serial is null ? "" : $", and {serial} names the lot of each serial")}: a lot can be traced to every ledger line and serial that moved it, and the first to expire is picked first";
        return new ShapeSuggestion("Lots and serial numbers", "LotTables", entry, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A table of identifiers: a text scheme and a text value that name an item, together under a unique index. </summary>
    private static ShapeSuggestion? Identifiers(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (TracePlan.IsListed(table.TableName, project) || !table.TableName.ContainsIgnoreCase("Identifier") || table.TableName.ContainsIgnoreCase("Party"))
            return null;
        TracePlan.ResolveIdentifier(table, project, out string? problem);
        if (problem is not null && table.FindColumn(TracePlan.SchemeColumns.FirstOrDefault(c => table.FindColumn(c) is not null) ?? "") is null)
            return null;
        string why = $"{table.TableName} pairs a scheme and a value with an item: a scheme and value belong to one row, and a lookup finds the item by any identifier";
        return new ShapeSuggestion("Item identifiers", "IdentifierTables", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A table of the pack levels of an item: a key to the item, a key to a unit table that has a text code, and how many of the base unit one unit holds. </summary>
    private static ShapeSuggestion? PackLevels(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (Units.UnitPlan.IsListed(table.TableName, project) || !table.TableName.ContainsIgnoreCase("Unit") || table.TableName.ContainsIgnoreCase("Handling"))
            return null;
        Units.UnitPlan.Resolve(table, project, database, out string? problem);
        if (problem is not null && table.FindColumn(Units.UnitPlan.QuantityColumns.FirstOrDefault(c => table.FindColumn(c) is not null) ?? "") is null)
            return null;
        string why = $"{table.TableName} records how many of the base unit each unit of an item holds: a unit holds more than zero, an item has a unit once and one base unit, and a convert route turns a quantity in one unit into another";
        return new ShapeSuggestion("Units of measure", "UnitTables", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A table named like a relation between items (<c>ItemRelation</c>, <c>RelatedItem</c>) with two keys to one item table that cannot be NULL. </summary>
    private static ShapeSuggestion? Relations(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (ClassifyPlan.IsRelation(table.TableName, project) || !(table.TableName.ContainsIgnoreCase("Relation") || table.TableName.ContainsIgnoreCase("Related")))
            return null;
        ClassifyPlan.ResolveRelation(table, project, out string? problem);
        if (problem is not null && table.ForeignKeys.Count(f => f.ReferencingColumns.Count == 1) < 2)
            return null;
        string why = $"{table.TableName} pairs an item with a related item: an item is never related to itself and a pair and kind is recorded once";
        return new ShapeSuggestion("Related items", "RelationTables", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A table named like the classification of items (<c>ItemClassification</c>) with a key to an item and a key to a category table that has a text code. </summary>
    private static ShapeSuggestion? Classifications(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (ClassifyPlan.IsLink(table.TableName, project) || !table.TableName.ContainsIgnoreCase("Classification"))
            return null;
        ClassifyPlan.ResolveLink(table, project, database, out string? problem);
        if (problem is not null && table.ForeignKeys.Count(f => f.ReferencingColumns.Count == 1) < 2)
            return null;
        string why = $"{table.TableName} puts an item in a category: the category table answers the items in a category with that code and in every category under it";
        return new ShapeSuggestion("Classification of items", "ClassificationTables", table.TableName, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    /// <summary> A document line with a key to a tax category table, a tax rate, a taxable amount and a tax amount. </summary>
    private static ShapeSuggestion? TaxLine(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (TaxLinePlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        ColumnModel? Find(IEnumerable<ColumnModel> columns, string[] names, Func<ColumnModel, bool> kind) => columns.FirstOrDefault(c => kind(c) && names.Any(n => c.Name.EqualsIgnoreCase(n)));
        bool Number(ColumnModel c) => !c.IsNullable && c.IsFractionalColumn;
        var rate = Find(table.Columns, TaxRateNames, Number);
        var tax = Find(table.Columns, TaxAmountNames, Number);
        var taxable = Find(table.Columns, TaxableNames, Number);
        if (rate is null || tax is null || taxable is null)
            return null;
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(table.TableName)))
        {
            var category = table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(fk.ReferencingColumns[0]));
            var parent = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable));
            if (category is not { IsIntegerColumn: true } || parent is null || !parent.TableName.ContainsIgnoreCase("Tax") && !parent.TableName.ContainsIgnoreCase("Vat") && !parent.TableName.ContainsIgnoreCase("Levy"))
                continue;
            var parentRate = Find(parent.Columns, CategoryRateNames, Number);
            if (parentRate is null)
                continue;
            var from = Find(parent.Columns, CategoryFromNames, c => !c.IsNullable && c.IsDateColumn);
            var to = from is null ? null : Find(parent.Columns, CategoryToNames, c => c.IsDateColumn);
            var day = from is null ? null : Find(table.Columns, LineDayNames, c => !c.IsNullable && c.IsDateColumn);
            var document = Find(table.Columns, DocumentNames, c => c.IsIntegerColumn && !c.IsPrimaryKey);
            var label = parent.Columns.FirstOrDefault(c => c.IsStringColumn && (c.Name.EqualsIgnoreCase("Code") || c.Name.EqualsIgnoreCase("Name")));
            var parts = new List<string> { table.TableName, category.Name, rate.Name, taxable.Name, tax.Name, parent.TableName, parentRate.Name, from?.Name ?? "", to?.Name ?? "", day?.Name ?? "", document?.Name ?? "", document is null ? "" : label?.Name ?? "" };
            while (parts[^1].Length == 0)
                parts.RemoveAt(parts.Count - 1);
            string item = string.Join(":", parts);
            var listed = project.WithOverrides([new("TaxLines", string.Join(",", project.TaxLines.Append(item)))]);
            string? problem = TaxLinePlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"TaxLines: {table.TableName}", StringComparison.OrdinalIgnoreCase));
            string why = $"{category.Name} points at {parent.TableName}, whose {parentRate.Name} looks like the rate the line carries in {rate.Name}, with the tax in {tax.Name}";
            return new ShapeSuggestion("Tax lines", "TaxLines", item, problem is null, problem is null ? why : $"{why}, but {problem}");
        }
        return null;
    }

    private static readonly string[] AllowanceFlagNames = [AllowanceChargeWords.DefaultFlag, "IsAllowance", "ChargeIndicator", "IsSurcharge", "IsDiscount"];
    private static readonly string[] AllowanceBaseNames = [AllowanceChargeWords.DefaultBase, "BasisAmount", "BaseValue"];
    private static readonly string[] AllowancePercentNames = [AllowanceChargeWords.DefaultPercent, "PercentageRate", "Percent"];

    /// <summary> A table of discounts and surcharges: a yes/no column, a base amount, a percentage and an amount, in a table whose name says allowance, charge or discount. </summary>
    private static ShapeSuggestion? Allowance(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (AllowanceChargePlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }]
            || !new[] { "Allowance", "Charge", "Discount" }.Any(n => table.TableName.ContainsIgnoreCase(n)))
            return null;
        ColumnModel? Find(string[] names, Func<ColumnModel, bool> kind) => table.Columns.FirstOrDefault(c => kind(c) && names.Any(n => c.Name.EqualsIgnoreCase(n)));
        var flag = Find(AllowanceFlagNames, c => !c.IsNullable && c.CSharpBase() == "bool");
        var baseColumn = Find(AllowanceBaseNames, c => c.IsFractionalColumn);
        var percent = Find(AllowancePercentNames, c => c.IsFractionalColumn);
        var amount = Find(["Amount", "ChargeAmount", "AllowanceAmount"], c => !c.IsNullable && c.IsFractionalColumn);
        if (flag is null || baseColumn is null || percent is null || amount is null)
            return null;
        var document = table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(table.TableName))
            .Select(f => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(f.ReferencingColumns[0]))).FirstOrDefault(c => c is { IsIntegerColumn: true } && DocumentNames.Any(n => c.Name.EqualsIgnoreCase(n)));
        string item = $"{table.TableName}:{flag.Name}:{baseColumn.Name}:{percent.Name}:{amount.Name}" + (document is null ? "" : ":" + document.Name);
        var listed = project.WithOverrides([new("AllowanceCharges", string.Join(",", project.AllowanceCharges.Append(item)))]);
        string? problem = AllowanceChargePlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"AllowanceCharges: {table.TableName}", StringComparison.OrdinalIgnoreCase));
        string why = $"{flag.Name} says charge or allowance, and {amount.Name} can be worked out from {baseColumn.Name} and {percent.Name}";
        return new ShapeSuggestion("Allowances and charges", "AllowanceCharges", item, problem is null, problem is null ? why : $"{why}, but {problem}");
    }

    private static readonly (string Part, string[] Names)[] TotalsPartNames =
    [
        (DocumentTotalsWords.PartLines, ["ItemsTotal", "LinesTotal", "LineTotal", "Subtotal", "SubTotal"]),
        (DocumentTotalsWords.PartAllowances, ["AllowanceTotal", "AllowancesTotal", "DiscountTotal"]),
        (DocumentTotalsWords.PartCharges, ["ChargeTotal", "ChargesTotal", "SurchargeTotal"]),
        (DocumentTotalsWords.PartTaxExclusive, ["TaxExclusive", "TaxExclusiveAmount", "NetTotal", "TotalExcludingTax"]),
        (DocumentTotalsWords.PartTax, ["TaxTotal", "TaxAmount", "VatTotal", "VatAmount"]),
        (DocumentTotalsWords.PartTaxInclusive, ["TaxInclusive", "TaxInclusiveAmount", "GrossTotal", "TotalIncludingTax"]),
        (DocumentTotalsWords.PartPrepaid, ["Prepaid", "PrepaidAmount", "AmountPaid"]),
        (DocumentTotalsWords.PartRounding, ["Rounding", "RoundingAmount", "PayableRoundingAmount"]),
        (DocumentTotalsWords.PartPayable, ["Payable", "PayableAmount", "AmountDue", "TotalDue"]),
    ];
    private static readonly string[] TotalsLineAmountNames = ["LineTotal", "LineAmount", "ExtendedAmount", "ExtendedPrice", "Amount", "Total"];

    /// <summary> A header whose columns are named like the totals of a document (a lines total and a payable or tax-inclusive total at least) beside a line table that points at it. </summary>
    private static ShapeSuggestion? DocumentTotals(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (DocumentTotalsPlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true }])
            return null;
        var parts = new List<(string Part, ColumnModel Column)>();
        foreach (var (part, names) in TotalsPartNames)
            if (table.Columns.FirstOrDefault(c => !c.IsPrimaryKey && c.IsFractionalColumn && names.Any(n => c.Name.EqualsIgnoreCase(n)) && parts.All(p => p.Column != c)) is { } column)
                parts.Add((part, column));
        if (!parts.Any(p => p.Part == DocumentTotalsWords.PartLines) || !parts.Any(p => p.Part is DocumentTotalsWords.PartPayable or DocumentTotalsWords.PartTaxInclusive))
            return null;
        foreach (var lines in database.Tables.Where(t => !t.TableName.EqualsIgnoreCase(table.TableName) && !AllowanceChargePlan.IsListed(t.TableName, project)))
        {
            var key = lines.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(table.TableName)).Select(f => lines.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(f.ReferencingColumns[0]))).FirstOrDefault(c => c is { IsIntegerColumn: true });
            var amount = lines.Columns.FirstOrDefault(c => c.IsFractionalColumn && TotalsLineAmountNames.Any(n => c.Name.EqualsIgnoreCase(n)));
            if (key is null || amount is null || !lines.TableName.ContainsIgnoreCase("Line") && !lines.TableName.ContainsIgnoreCase("Item"))
                continue;
            var items = new List<string> { table.TableName, lines.TableName, key.Name, amount.Name };
            items.AddRange(parts.Select(p => $"{p.Part}={p.Column.Name}"));
            if (table.Columns.FirstOrDefault(c => c.CSharpBase() == "string" && (c.Name.EqualsIgnoreCase("Currency") || c.Name.EqualsIgnoreCase("CurrencyCode"))) is { } currency)
                items.Add($"{DocumentTotalsWords.TokenCurrency}={currency.Name}");
            string item = string.Join(":", items);
            var listed = project.WithOverrides([new("DocumentTotals", string.Join(",", project.DocumentTotals.Append(item)))]);
            string? problem = DocumentTotalsPlan.Problems(database, listed).FirstOrDefault(p => p.StartsWith($"DocumentTotals: {table.TableName}", StringComparison.OrdinalIgnoreCase));
            string why = $"{table.TableName} has the columns of a document's totals ({string.Join(", ", parts.Select(p => p.Column.Name))}) and {lines.TableName} holds its lines in {amount.Name}";
            return new ShapeSuggestion("Document totals", "DocumentTotals", item, problem is null, problem is null ? why : $"{why}, but {problem}");
        }
        return null;
    }

    private static ShapeSuggestion? Snapshot(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (SnapshotPlan.IsListed(table.TableName, project) || table.PrimaryKeyColumns.Count != 1 || !table.Columns.Any(c => c.Name.EqualsIgnoreCase("Quantity")))
            return null;
        var copies = new List<string>();
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedColumns.Count == 1))
        {
            var parent = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(fk.ReferencedTable));
            if (parent is null || parent.TableName.EqualsIgnoreCase(table.TableName))
                continue;
            foreach (var source in parent.Columns.Where(c => !c.IsPrimaryKey && !c.IsAuditColumn && !c.IsComputed))
                foreach (var own in table.Columns.Where(c => !c.IsPrimaryKey && !c.Name.EqualsIgnoreCase(fk.ReferencingColumns[0]) && !copies.Any(x => x.StartsWith(c.Name + "<-", StringComparison.OrdinalIgnoreCase))))
                {
                    bool named = own.Name.EqualsIgnoreCase(source.Name) || own.Name.EqualsIgnoreCase(parent.TableName + source.Name) || (source.Name.EqualsIgnoreCase("Price") && own.Name.EqualsIgnoreCase("UnitPrice"));
                    if (named && own.HasSameTypeAs(source) && own.CharacterLength == source.CharacterLength)
                        copies.Add($"{own.Name}<-{parent.TableName}.{source.Name}");
                }
        }
        return copies.Count == 0 ? null
            : new ShapeSuggestion("Snapshot at checkout", "SnapshotColumns", $"{table.TableName}:{string.Join("+", copies)}", false,
                $"has {table.Columns.First(c => c.Name.EqualsIgnoreCase("Quantity")).Name} and columns that look like copies of its parents' columns; if they are copies taken when the row is saved, SnapshotColumns={table.TableName}:{string.Join("+", copies)} writes them (check the list, this is a guess)");
    }

    private static ShapeSuggestion? Archive(TableModel table, DatabaseModel database, ProjectSettings project)
    {
        if (ArchivePlan.Entries(project).Any(e => e.Table.EqualsIgnoreCase(table.TableName)))
            return null;
        var archive = database.Tables.FirstOrDefault(t => ArchiveSuffixes.Any(s => t.TableName.EqualsIgnoreCase(table.TableName + s))
            && table.Columns.Where(c => !c.IsComputed).All(c => t.Columns.Any(a => a.Name.EqualsIgnoreCase(c.Name))));
        return archive is null ? null
            : new ShapeSuggestion("Archive", "ArchiveTables", $"{table.TableName}:90", false,
                $"{archive.TableName} has every column of {table.TableName}; ArchiveTables={table.TableName}:DAYS keeps that many days of rows and moves older ones there (choose the days; the plan expects the name {ArchivePlan.ArchiveName(table.TableName)})");
    }

    private static DatabaseShapeDetection? Tenant(DatabaseModel database, ProjectSettings project)
    {
        if (project.TenantTable is not null)
            return null;
        var owners = database.Tables.SelectMany(t => t.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && TenantNames.Any(n => n.EqualsIgnoreCase(f.ReferencingColumns[0]))
                && t.Columns.Any(c => c.Name.EqualsIgnoreCase(f.ReferencingColumns[0]) && !c.IsNullable && c.IsIntegerColumn) && !t.TableName.EqualsIgnoreCase(f.ReferencedTable)).Select(f => f.ReferencedTable))
            .GroupBy(n => n, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).FirstOrDefault();
        if (owners is null || owners.Count() < 2 || owners.Count() * 2 < database.Tables.Count - 1)
            return null;
        return ProjectWide(database, owners.Key, new ShapeSuggestion("Tenant table", "TenantTable", owners.Key, project.ApiAuth,
            $"{owners.Count()} tables have a required tenant column that points at {owners.Key}{(project.ApiAuth ? "" : "; TenantTable also needs ApiAuth")}"));
    }

    private static DatabaseShapeDetection? User(DatabaseModel database, ProjectSettings project)
    {
        if (project.UserTable is not null)
            return null;
        var users = database.Tables.Where(t => t.Columns.Any(c => c.IsStringColumn && UserTable.UserNameNames.Any(n => c.Name.EqualsIgnoreCase(n)))
            && t.Columns.Any(c => c.IsStringColumn && UserTable.PasswordHashNames.Any(n => c.Name.EqualsIgnoreCase(n)))).ToList();
        return users is [var only]
            ? ProjectWide(database, only.TableName, new ShapeSuggestion("User table", "UserTable", only.TableName, project.ApiAuth, $"has a login name and a password hash{(project.ApiAuth ? "" : "; UserTable also needs ApiAuth")}"))
            : null;
    }

    private static DatabaseShapeDetection? Permissions(DatabaseModel database, ProjectSettings project)
    {
        if (project.PermissionTables.Length > 0)
            return null;
        TableModel? Find(params string[] names) => database.Tables.FirstOrDefault(t => names.Any(n => t.TableName.EqualsIgnoreCase(n)));
        var role = Find("Role", "Roles");
        var permission = Find("Permission", "Permissions");
        if (role is null || permission is null)
            return null;
        bool Points(TableModel t, TableModel to) => t.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(to.TableName));
        var rolePermission = database.Tables.FirstOrDefault(t => t.IsJunctionTable && Points(t, role) && Points(t, permission));
        var userRole = database.Tables.FirstOrDefault(t => t.IsJunctionTable && Points(t, role) && !Points(t, permission));
        return rolePermission is null || userRole is null ? null
            : ProjectWide(database, role.TableName, new ShapeSuggestion("Roles and permissions", "PermissionTables", $"{role.TableName},{permission.TableName},{rolePermission.TableName},{userRole.TableName}", project.ApiAuth && project.UserTable is not null,
                $"{role.TableName}, {permission.TableName} and their two junctions are the four tables{(project.ApiAuth && project.UserTable is not null ? "" : "; PermissionTables also needs ApiAuth and UserTable")}"));
    }

    private static DatabaseShapeDetection? Features(DatabaseModel database, ProjectSettings project)
    {
        if (project.FeatureTables.Length > 0)
            return null;
        foreach (var flag in database.Tables.Where(t => t.PrimaryKeyColumns is [{ IsIntegerColumn: true }] && t.Columns.Any(c => c.Name.EqualsIgnoreCase("Name") && c.IsStringColumn)
            && t.Columns.Any(c => c.IsBooleanColumn && !c.IsNullable && FeatureDefaultNames.Any(n => c.Name.EqualsIgnoreCase(n)))))
        {
            var overrides = database.Tables.FirstOrDefault(t => t.ForeignKeys.Count(f => f.ReferencedTable.EqualsIgnoreCase(flag.TableName)) == 1 && t.Columns.Any(c => c.IsBooleanColumn && !c.IsNullable && c.Name.EqualsIgnoreCase("IsEnabled")));
            if (overrides is not null)
                return ProjectWide(database, flag.TableName, new ShapeSuggestion("Feature flags", "FeatureTables", $"{flag.TableName},{overrides.TableName}", project.ApiAuth, $"{flag.TableName} has a name and a default, and {overrides.TableName} refers to it with a yes/no column{(project.ApiAuth ? "" : "; FeatureTables also needs ApiAuth")}"));
        }
        return null;
    }
}

/// <summary> One suggestion of <see cref="DatabaseShapeDetector.Of"/>: the table it is about and the suggestion. <see cref="ProjectWide"/> is true when the setting is a choice for the whole project (the tenant table,
/// the user table, roles and permissions, feature flags, subscriptions); the table is the one that holds it, so the menu of that table offers it, and a run reports it without needing the table to have an API. </summary>
public sealed record DatabaseShapeDetection(string Table, ShapeSuggestion Suggestion, bool ProjectWide = false);
