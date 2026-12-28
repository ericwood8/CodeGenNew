using System.Text;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Core.Quoting;

/// <summary> The C# of <c>QuoteTables</c> (seller side) and <c>RfqTables</c> (buyer side). <see cref="Context"/> is what the generated DbContext file holds (it is also the context of the desktop apps, so a desktop save is checked too);
/// <see cref="Code"/> and <see cref="MapLines"/> add the routes of the quote table, <see cref="CompareCode"/> and <see cref="CompareMapLine"/> the compare route of the request table. </summary>
public static class QuoteWriter
{
    private static string N(ColumnModel column) => column.CSharpName();

    private static string Quoted(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    /// <summary> The name of the class that holds the rules and actions of one entry. </summary>
    public static string ClassOf(QuoteShape s) => s.Table.TableName + "Quoting";

    public static string Context(IEnumerable<QuoteShape> shapes, string contextType)
    {
        var list = shapes.ToList();
        if (list.Count == 0)
            return "";
        var o = new StringBuilder();
        o.Append("""

/// <summary> A write that the rules of QuoteTables or RfqTables refuse. </summary>
public sealed class QuoteRuleException(string message) : Exception(message);

/// <summary> QuoteTables and RfqTables: before every save that touches a quote or its lines, an accepted or superseded quote is left as it is and its status is not changed by hand. </summary>
public static class Quoting
{

""".Replace("\r\n", "\n"));
        o.Append($"    public static async Task CheckAsync({contextType} context, CancellationToken cancellationToken)\n    {{\n");
        o.Append("        try\n        {\n");
        foreach (var s in list)
            o.Append($"            await {ClassOf(s)}.CheckAsync(context, cancellationToken);\n");
        o.Append("        }\n        catch (QuoteRuleException)\n        {\n            context.ChangeTracker.Clear();\n            throw;\n        }\n    }\n\n");
        o.Append($"    public static void Check({contextType} context) => CheckAsync(context, default).GetAwaiter().GetResult();\n}}\n");
        foreach (var s in list)
            o.Append(Entry(s, contextType));
        return o.ToString();
    }

    private static string Entry(QuoteShape s, string contextType)
    {
        string quote = s.Table.TableName, line = s.Line.TableName, order = s.Order.Table.TableName, orderLine = s.Order.Line.TableName;
        string keyType = s.Key.CSharpBase(), orderKeyType = s.Order.Key.CSharpBase(), revisionType = s.Revision.CSharpBase();
        string side = s.Buyer ? "BUYER side: a quotation of a request for quotation, priced by supplier" : "SELLER side: a quote to a customer";
        string validRead = s.ValidUntil is null ? "(DateTime?)null" : $"(DateTime?)x.{N(s.ValidUntil)}";
        string currencyRead = s.Currency is null ? "(string?)null" : $"(string?)x.{N(s.Currency)}";
        string requestRead = s.Request is null ? "" : $", Request = x.{N(s.Request.Link)}";

        // the lines to put on the order: seller lines name their item and quantity, buyer lines the request line that does
        string lineSelect = s.Buyer
            ? $$"""
        var lines = await (from l in context.Set<{{line}}>().AsNoTracking() join r in context.Set<{{s.Request!.Line.TableName}}>().AsNoTracking() on l.{{N(s.LineRequest!)}} equals r.{{N(s.Request.LineKey)}}
                           where l.{{N(s.LineQuote)}} == id orderby l.{{N(s.LineKey)}}
                           select new { Item = r.{{N(s.Request.LineItem)}}, Quantity = (decimal)r.{{N(s.Request.LineQuantity)}}, Price = (decimal)l.{{N(s.LinePrice)}} }).ToListAsync(cancellationToken);
"""
            : $$"""
        var lines = await context.Set<{{line}}>().AsNoTracking().Where(x => x.{{N(s.LineQuote)}} == id).OrderBy(x => x.{{N(s.LineKey)}})
            .Select(x => new { Item = x.{{N(s.LineItem!)}}, Quantity = (decimal)x.{{N(s.LineQuantity!)}}, Price = (decimal)x.{{N(s.LinePrice)}} }).ToListAsync(cancellationToken);
""";
        var copies = s.Order.Copies;
        string itemClass = s.ItemTable.TableName;
        string itemKeyOf = N(s.ItemKey);
        string copyLoad = copies.Count == 0 ? "" : $$"""
        var itemIds = lines.Select(x => x.Item).Distinct().ToList();
        var items = await context.Set<{{itemClass}}>().AsNoTracking().Where(x => itemIds.Contains(x.{{itemKeyOf}})).ToDictionaryAsync(x => x.{{itemKeyOf}}, cancellationToken);

""";
        string copySet = string.Concat(copies.Select(c => $", {N(c.Target)} = items[line.Item].{N(c.Source)}{Fallback(c.Source, c.Target)}"));
        string orderStatusSet = s.Order.Status is null || s.Order.PlacedStatus is null ? "" : $", {N(s.Order.Status)} = {Quoted(s.Order.PlacedStatus)}";
        string orderCurrencySet = s.Order.Currency is null || s.Currency is null ? "" : $", {N(s.Order.Currency)} = head.Currency{(s.Order.Currency.IsNullable ? "" : " ?? \"\"")}";
        string orderTotalSet = s.Order.Total is null ? "" : $", {N(s.Order.Total)} = ({s.Order.Total.CSharpBase()})total";
        string orderPlacedSet = s.Order.PlacedOn is null ? "" : $", {N(s.Order.PlacedOn)} = {StampTime.CSharp(s.Order.PlacedOn)}";
        string lineTotalSet = s.Order.LineTotal is null ? "" : $", {N(s.Order.LineTotal)} = ({s.Order.LineTotal.CSharpBase()})(line.Quantity * line.Price)";
        string acceptedStamp = s.AcceptedOn is null ? "" : $".SetProperty(x => x.{N(s.AcceptedOn)}, DateTime.Today)";
        string linkOrder = s.OrderLink is null ? "" : $$"""

        await context.Set<{{quote}}>().Where(x => x.{{N(s.Key)}} == id).ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.OrderLink)}}, order.{{N(s.Order.Key)}}), cancellationToken);
""";
        string partyGuard = s.PartyOptional ? $"        if (head.Party is null)\n            throw new QuoteRuleException({Quoted(QuoteWords.NoCustomer)});\n" : "";
        string partyValue = s.PartyOptional ? ".Value" : "";
        string requestCheck = s.Request is null ? "" : $$"""
        if (head.Request is { } asked && Word(await context.Set<{{s.Request.Table.TableName}}>().AsNoTracking().Where(x => x.{{N(s.Request.Key)}} == asked).Select(x => x.{{N(s.Request.Status)}}).FirstOrDefaultAsync(cancellationToken)) is "{{QuotePlan.RequestClosed}}" or "{{QuotePlan.RequestCancelled}}")
            throw new QuoteRuleException({{Quoted(QuoteWords.RequestClosed)}});
""";
        string requestClose = s.Request is null ? "" : $$"""

        // the others that were still open are turned down and the request is closed
        await context.Set<{{quote}}>().Where(x => x.{{N(s.Request.Link)}} == head.Request && x.{{N(s.Key)}} != id && (x.{{N(s.Status)}} == "{{QuotePlan.Draft}}" || x.{{N(s.Status)}} == "{{QuotePlan.Submitted}}"))
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.Status)}}, "{{QuotePlan.Rejected}}"), cancellationToken);
        await context.Set<{{s.Request.Table.TableName}}>().Where(x => x.{{N(s.Request.Key)}} == head.Request && x.{{N(s.Request.Status)}} != "{{QuotePlan.RequestClosed}}" && x.{{N(s.Request.Status)}} != "{{QuotePlan.RequestCancelled}}")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.Request.Status)}}, "{{QuotePlan.RequestClosed}}"), cancellationToken);
""";

        // the next revision copies every column of the earlier one but the key, and says which it follows
        var overridden = new[] { s.Key, s.Revision, s.Status, s.AcceptedOn, s.OrderLink, s.Previous }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string headCopy = string.Concat(s.Table.Columns.Where(c => !c.IsPrimaryKey && !c.IsComputed && !c.IsIdentity && !overridden.Contains(c.Name)).Select(c => $"            {N(c)} = old.{N(c)},\n"));
        var lineOverridden = new[] { s.LineKey, s.LineQuote }.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string lineCopy = string.Concat(s.Line.Columns.Where(c => !c.IsPrimaryKey && !c.IsComputed && !c.IsIdentity && !lineOverridden.Contains(c.Name)).Select(c => $", {N(c)} = l.{N(c)}"));
        string previousSet = s.Previous is null ? "" : $"            {N(s.Previous)} = id,\n";

        return $$"""

/// <summary> The rules and actions of the quotes in {{quote}} ({{side}}): accept turns one into a row of {{order}}, revise copies it into the next revision and retires it, and an accepted or superseded one is read-only. </summary>
public static class {{ClassOf(s)}}
{
    public sealed record Accepted({{keyType}} Quote, {{orderKeyType}} Order, string Status);
    public sealed record Revised({{keyType}} Previous, {{keyType}} Quote, {{revisionType}} Revision);

    private static string Word(string? status) => (status ?? "").Trim().ToLowerInvariant();

    private static bool Frozen(string status) => status is "{{QuotePlan.Accepted}}" or "{{QuotePlan.Superseded}}";

    private static bool Open(string status) => status is "{{QuotePlan.Draft}}" or "{{QuotePlan.Submitted}}";

    /// <summary> Refuses a save that changes a quote or a line of a quote that is accepted or superseded, or sets either status by hand. </summary>
    public static async Task CheckAsync({{contextType}} context, CancellationToken cancellationToken)
    {
        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;
            switch (entry.Entity)
            {
                case {{quote}} row:
                    string now = Word(row.{{N(s.Status)}});
                    string was = entry.State == EntityState.Added ? "" : Word(await context.Set<{{quote}}>().AsNoTracking().Where(x => x.{{N(s.Key)}} == row.{{N(s.Key)}}).Select(x => x.{{N(s.Status)}}).FirstOrDefaultAsync(cancellationToken));
                    if (Frozen(was))
                        throw new QuoteRuleException({{Quoted(QuoteWords.Frozen)}});
                    if (entry.State != EntityState.Deleted && was != now && Frozen(now))
                        throw new QuoteRuleException({{Quoted(QuoteWords.StatusByAction)}});
                    break;
                case {{line}} row:
                    var quotes = new List<{{keyType}}> { row.{{N(s.LineQuote)}} };
                    if (entry.State != EntityState.Added)
                        quotes.AddRange(await context.Set<{{line}}>().AsNoTracking().Where(x => x.{{N(s.LineKey)}} == row.{{N(s.LineKey)}}).Select(x => x.{{N(s.LineQuote)}}).ToListAsync(cancellationToken));
                    foreach (var status in await context.Set<{{quote}}>().AsNoTracking().Where(x => quotes.Contains(x.{{N(s.Key)}})).Select(x => x.{{N(s.Status)}}).ToListAsync(cancellationToken))
                        if (Frozen(Word(status)))
                            throw new QuoteRuleException({{Quoted(QuoteWords.Frozen)}});
                    break;
            }
        }
    }

    /// <summary> Turns a draft or submitted quote that has not expired into an order and its lines, in one transaction; null when there is no such quote. </summary>
    public static async Task<Accepted?> AcceptAsync({{contextType}} context, {{keyType}} id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var head = await context.Set<{{quote}}>().AsNoTracking().Where(x => x.{{N(s.Key)}} == id)
            .Select(x => new { Status = x.{{N(s.Status)}}, Valid = {{validRead.Replace("(DateTime?)x.", "(DateTime?)x.")}}, Party = x.{{N(s.Party)}}, Currency = {{currencyRead}}{{requestRead}} }).FirstOrDefaultAsync(cancellationToken);
        if (head is null)
            return null;
        if (!Open(Word(head.Status)))
            throw new QuoteRuleException({{Quoted(QuoteWords.NotOpen)}});
{{partyGuard}}        if (head.Valid is { } valid && valid.Date < DateTime.Today)
            throw new QuoteRuleException({{Quoted(QuoteWords.Expired)}});
{{requestCheck}}{{lineSelect}}        if (lines.Count == 0)
            throw new QuoteRuleException({{Quoted(QuoteWords.NoLines)}});
        // only a quote that is still open is taken, so two accepts make one order
        int taken = await context.Set<{{quote}}>().Where(x => x.{{N(s.Key)}} == id && (x.{{N(s.Status)}} == "{{QuotePlan.Draft}}" || x.{{N(s.Status)}} == "{{QuotePlan.Submitted}}"))
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.Status)}}, "{{QuotePlan.Accepted}}"){{acceptedStamp}}, cancellationToken);
        if (taken == 0)
            throw new QuoteRuleException({{Quoted(QuoteWords.NotOpen)}});
{{copyLoad}}        decimal total = lines.Sum(x => x.Quantity * x.Price);
        var order = new {{order}} { {{N(s.Order.Party)}} = head.Party{{partyValue}}{{orderStatusSet}}{{orderCurrencySet}}{{orderTotalSet}}{{orderPlacedSet}} };
        context.Set<{{order}}>().Add(order);
        await context.SaveChangesAsync(cancellationToken);
        foreach (var line in lines)
            context.Set<{{orderLine}}>().Add(new {{orderLine}} { {{N(s.Order.LineOrder)}} = order.{{N(s.Order.Key)}}, {{N(s.Order.LineItem)}} = line.Item, {{N(s.Order.LineQuantity)}} = ({{s.Order.LineQuantity.CSharpBase()}})line.Quantity, {{N(s.Order.LinePrice)}} = ({{s.Order.LinePrice.CSharpBase()}})line.Price{{lineTotalSet}}{{copySet}} });
        await context.SaveChangesAsync(cancellationToken);{{linkOrder}}{{requestClose}}
        await transaction.CommitAsync(cancellationToken);
        return new Accepted(id, order.{{N(s.Order.Key)}}, "{{QuotePlan.Accepted}}");
    }

    /// <summary> Copies a quote that is not accepted or superseded into the next revision, a draft with the same lines, and retires the earlier one; null when there is no such quote. </summary>
    public static async Task<Revised?> ReviseAsync({{contextType}} context, {{keyType}} id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var old = await context.Set<{{quote}}>().AsNoTracking().FirstOrDefaultAsync(x => x.{{N(s.Key)}} == id, cancellationToken);
        if (old is null)
            return null;
        if (Frozen(Word(old.{{N(s.Status)}})))
            throw new QuoteRuleException({{Quoted(QuoteWords.NotRevisable)}});
        var lines = await context.Set<{{line}}>().AsNoTracking().Where(x => x.{{N(s.LineQuote)}} == id).OrderBy(x => x.{{N(s.LineKey)}}).ToListAsync(cancellationToken);
        int retired = await context.Set<{{quote}}>().Where(x => x.{{N(s.Key)}} == id && x.{{N(s.Status)}} != "{{QuotePlan.Accepted}}" && x.{{N(s.Status)}} != "{{QuotePlan.Superseded}}")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.Status)}}, "{{QuotePlan.Superseded}}"), cancellationToken);
        if (retired == 0)
            throw new QuoteRuleException({{Quoted(QuoteWords.NotRevisable)}});
        var next = new {{quote}}
        {
{{headCopy}}{{previousSet}}            {{N(s.Revision)}} = ({{revisionType}})(old.{{N(s.Revision)}} + 1),
            {{N(s.Status)}} = "{{QuotePlan.Draft}}",
        };
        context.Set<{{quote}}>().Add(next);
        await context.SaveChangesAsync(cancellationToken);
        foreach (var l in lines)
            context.Set<{{line}}>().Add(new {{line}} { {{N(s.LineQuote)}} = next.{{N(s.Key)}}{{lineCopy}} });
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new Revised(id, next.{{N(s.Key)}}, next.{{N(s.Revision)}});
    }

    /// <summary> Marks every draft or submitted quote whose validity date has passed as expired; the answer is how many. </summary>
    public static async Task<int> ExpireDueAsync({{contextType}} context, CancellationToken cancellationToken = default) =>
{{ExpireBody(s, quote)}}
{{CompareMethod(s, contextType)}}}

""".Replace("\r\n", "\n");
    }

    private static string ExpireBody(QuoteShape s, string quote) => s.ValidUntil is null
        ? "        0;"
        : $$"""
        await context.Set<{{quote}}>().Where(x => (x.{{N(s.Status)}} == "{{QuotePlan.Draft}}" || x.{{N(s.Status)}} == "{{QuotePlan.Submitted}}") && x.{{N(s.ValidUntil)}} < DateTime.Today)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.Status)}}, "{{QuotePlan.Expired}}"), cancellationToken);
""";

    // a copied column the item may leave NULL goes to a column that may not
    private static string Fallback(ColumnModel source, ColumnModel target) =>
        source.IsNullable && !target.IsNullable ? source.IsStringColumn ? " ?? \"\"" : " ?? default" : "";

    /// <summary> The compare of a request for quotation: for each line what each live quotation offers, each quotation's total when it prices every line, and the cheapest. Buyer side only. </summary>
    private static string CompareMethod(QuoteShape s, string contextType)
    {
        if (s.Request is not { } r)
            return "";
        string request = r.Table.TableName, line = s.Line.TableName, quote = s.Table.TableName, requestLine = r.Line.TableName;
        string requestKeyType = r.Key.CSharpBase();
        string title = r.Title is null ? "(string?)null" : $"(string?)x.{N(r.Title)}";
        string description = r.ItemDescription is null ? "(string?)null" : $"(string?)i.{N(r.ItemDescription)}";
        string partyName = s.PartyName is null ? "(string?)null" : $"(string?)p.{N(s.PartyName)}";
        string valid = s.ValidUntil is null ? "(DateTime?)null" : $"(DateTime?)q.{N(s.ValidUntil)}";
        return $$"""

    /// <summary> The quotations of a request side by side; null when there is no such request. </summary>
    public static async Task<object?> CompareAsync({{contextType}} context, {{requestKeyType}} id, CancellationToken cancellationToken = default)
    {
        var head = await context.Set<{{request}}>().AsNoTracking().Where(x => x.{{N(r.Key)}} == id).Select(x => new { Status = x.{{N(r.Status)}}, Title = {{title}} }).FirstOrDefaultAsync(cancellationToken);
        if (head is null)
            return null;
        var wanted = await (from l in context.Set<{{requestLine}}>().AsNoTracking() join i in context.Set<{{r.ItemTable.TableName}}>().AsNoTracking() on l.{{N(r.LineItem)}} equals i.{{N(r.ItemKey)}}
                            where l.{{N(r.LineRequest)}} == id orderby l.{{N(r.LineKey)}}
                            select new { Line = l.{{N(r.LineKey)}}, Item = l.{{N(r.LineItem)}}, Description = {{description}}, Quantity = (decimal)l.{{N(r.LineQuantity)}} }).ToListAsync(cancellationToken);
        var offers = await (from q in context.Set<{{quote}}>().AsNoTracking() join p in context.Set<{{s.PartyTable.TableName}}>().AsNoTracking() on q.{{N(s.Party)}} equals p.{{N(s.PartyKey)}}
                            where q.{{N(r.Link)}} == id && (q.{{N(s.Status)}} == "{{QuotePlan.Draft}}" || q.{{N(s.Status)}} == "{{QuotePlan.Submitted}}" || q.{{N(s.Status)}} == "{{QuotePlan.Accepted}}")
                            orderby q.{{N(s.Key)}}
                            select new { Id = q.{{N(s.Key)}}, Supplier = q.{{N(s.Party)}}, Name = {{partyName}}, Revision = q.{{N(s.Revision)}}, Status = q.{{N(s.Status)}}, Valid = {{valid}} }).ToListAsync(cancellationToken);
        var ids = offers.Select(x => x.Id).ToList();
        var prices = await context.Set<{{line}}>().AsNoTracking().Where(x => ids.Contains(x.{{N(s.LineQuote)}})).Select(x => new { Quote = x.{{N(s.LineQuote)}}, Line = x.{{N(s.LineRequest!)}}, Price = (decimal)x.{{N(s.LinePrice)}} }).ToListAsync(cancellationToken);
        var quotations = offers.Select(q =>
        {
            var own = prices.Where(x => x.Quote == q.Id).ToDictionary(x => x.Line, x => x.Price);
            bool complete = wanted.Count > 0 && wanted.All(w => own.ContainsKey(w.Line));
            return new { quotation = q.Id, supplier = q.Supplier, supplierName = q.Name, revision = q.Revision, status = q.Status.Trim(), validUntil = q.Valid, complete, total = complete ? wanted.Sum(w => w.Quantity * own[w.Line]) : (decimal?)null };
        }).ToList();
        var best = quotations.Where(x => x.complete).OrderBy(x => x.total).ThenBy(x => x.quotation).FirstOrDefault()?.quotation;
        var lines = wanted.Select(w =>
        {
            var priced = offers.Select(q => new { q, price = prices.FirstOrDefault(x => x.Quote == q.Id && x.Line == w.Line)?.Price }).Where(x => x.price is not null)
                .Select(x => new { quotation = x.q.Id, supplier = x.q.Supplier, supplierName = x.q.Name, price = x.price!.Value, total = x.price!.Value * w.Quantity }).ToList();
            return new { line = w.Line, item = w.Item, description = w.Description, quantity = w.Quantity, offers = priced, cheapest = priced.OrderBy(x => x.price).ThenBy(x => x.quotation).FirstOrDefault()?.quotation };
        }).ToList();
        return new { request = id, status = head.Status.Trim(), title = head.Title, lines, quotations, best };
    }

""";
    }

    /// <summary> The routes of the quote table, for its row shape class. </summary>
    public static string Code(QuoteShape s, string contextType)
    {
        string name = ClassOf(s), keyType = s.Key.CSharpBase(), route = ApiRequests.Route(s.Table);
        return $$"""
    /// <summary> Turns the quote into an order in one transaction. </summary>
    public static async Task<IResult> QuoteAcceptAsync({{contextType}} context, {{keyType}} id) =>
        await {{name}}.AcceptAsync(context, id) is { } done ? Results.Ok(done) : Results.NotFound();

    /// <summary> Copies the quote into its next revision and retires it. </summary>
    public static async Task<IResult> QuoteReviseAsync({{contextType}} context, {{keyType}} id) =>
        await {{name}}.ReviseAsync(context, id) is { } made ? Results.Created($"{{route}}/{made.Quote}", made) : Results.NotFound();

    /// <summary> Marks the quotes whose validity date has passed as expired. </summary>
    public static async Task<IResult> QuoteExpireDueAsync({{contextType}} context) =>
        Results.Ok(new { expired = await {{name}}.ExpireDueAsync(context) });

""".Replace("\r\n", "\n");
    }

    public static string MapLines(QuoteShape s) =>
        $"        app.MapPost(\"§R/{{id}}/{QuotePlan.AcceptRoute}\", ([FromServices] §CTX context, {s.Key.CSharpBase()} id) => QuoteAcceptAsync(context, id))§AUTH;\n"
        + $"        app.MapPost(\"§R/{{id}}/{QuotePlan.ReviseRoute}\", ([FromServices] §CTX context, {s.Key.CSharpBase()} id) => QuoteReviseAsync(context, id))§AUTH;\n"
        + $"        app.MapPost(\"§R/{QuotePlan.ExpireRoute}\", ([FromServices] §CTX context) => QuoteExpireDueAsync(context))§AUTH;\n";

    /// <summary> The compare route of the request table, for its row shape class. </summary>
    public static string CompareCode(QuoteShape s, string contextType) => $$"""
    /// <summary> The quotations of a request for quotation side by side. </summary>
    public static async Task<IResult> QuoteCompareAsync({{contextType}} context, {{s.Request!.Key.CSharpBase()}} id) =>
        await {{ClassOf(s)}}.CompareAsync(context, id) is { } answer ? Results.Ok(answer) : Results.NotFound();

""".Replace("\r\n", "\n");

    public static string CompareMapLine(QuoteShape s) =>
        $"        app.MapGet(\"§R/{{id}}/{QuotePlan.CompareRoute}\", ([FromServices] §CTX context, {s.Request!.Key.CSharpBase()} id) => QuoteCompareAsync(context, id))§AUTH;\n";
}
