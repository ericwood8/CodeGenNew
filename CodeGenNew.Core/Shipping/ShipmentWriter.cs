using System.Text;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Core.Shipping;

/// <summary> The C# of <c>ShipmentTables</c>. <see cref="Context"/> is what the generated DbContext file holds (it is also the context of the desktop apps, so a desktop save is checked and an order's status
/// worked out there too); <see cref="MapLines"/> adds the routes of the shipment table to the ASP.NET API. </summary>
public static class ShipmentWriter
{
    private static string N(ColumnModel column) => column.CSharpName();

    private static string Quoted(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    /// <summary> The name of the class that holds the shipment rules and actions of one entry. </summary>
    public static string ClassOf(ShipmentShape s) => s.Shipment.TableName + "Shipping";

    public static string Context(IEnumerable<ShipmentShape> shapes, string contextType, ProjectSettings project)
    {
        var list = shapes.ToList();
        if (list.Count == 0)
            return "";
        var o = new StringBuilder();
        o.Append(TemplateText.FillAll("""

/// <summary> A write that the rules of ShipmentTables refuse. </summary>
public sealed class ShipmentRuleException(string message) : Exception(message);

/// <summary> ShipmentTables: after every save that touches a shipment, its items, an order or its lines, in the same transaction, the shipped quantities are checked against the ordered ones and the order's status is written. </summary>
public static class Shipping
{
    public sealed class Pending
    {

""", []));
        foreach (var s in list)
            o.Append($"        public readonly {ClassOf(s)}.Changed {s.Shipment.TableName} = new();\n");
        o.Append($"        public bool Any => {string.Join(" || ", list.Select(s => $"{s.Shipment.TableName}.Any"))};\n    }}\n\n");

        // a refused save leaves nothing tracked: a context that lives on (a desktop app) would otherwise keep the refused values
        void Each(string signature, Func<ShipmentShape, string> call, string before = "", string after = "", bool refuses = false)
        {
            o.Append($"    public static {signature}\n    {{\n{before}");
            if (refuses)
                o.Append("        try\n        {\n");
            foreach (var s in list)
                o.Append((refuses ? "    " : "") + $"        {call(s)};\n");
            if (refuses)
                o.Append("        }\n        catch (ShipmentRuleException)\n        {\n            context.ChangeTracker.Clear();\n            throw;\n        }\n");
            o.Append(after + "    }\n\n");
        }

        Each($"async Task<Pending> CollectAsync({contextType} context, CancellationToken cancellationToken)", s => $"await {ClassOf(s)}.CollectAsync(context, pending.{s.Shipment.TableName}, cancellationToken)", "        var pending = new Pending();\n", "        return pending;\n", true);
        Each($"Pending Collect({contextType} context)", s => $"{ClassOf(s)}.CollectAsync(context, pending.{s.Shipment.TableName}, default).GetAwaiter().GetResult()", "        var pending = new Pending();\n", "        return pending;\n", true);
        Each($"async Task LockAsync({contextType} context, Pending pending, CancellationToken cancellationToken)", s => $"await {ClassOf(s)}.LockAsync(context, pending.{s.Shipment.TableName}.Orders, cancellationToken)");
        Each($"void Lock({contextType} context, Pending pending)", s => $"{ClassOf(s)}.LockAsync(context, pending.{s.Shipment.TableName}.Orders, default).GetAwaiter().GetResult()");
        Each($"async Task ApplyAsync({contextType} context, Pending pending, CancellationToken cancellationToken)", s => $"await {ClassOf(s)}.ApplyAsync(context, pending.{s.Shipment.TableName}, cancellationToken)", refuses: true);
        Each($"void Apply({contextType} context, Pending pending)", s => $"{ClassOf(s)}.ApplyAsync(context, pending.{s.Shipment.TableName}, default).GetAwaiter().GetResult()", refuses: true);
        o.Length--;
        o.Append("}\n");
        foreach (var s in list)
            o.Append(Entry(s, contextType, project));
        return o.ToString();
    }

    private static string Entry(ShipmentShape s, string contextType, ProjectSettings project)
    {
        string shipment = s.Shipment.TableName, item = s.Item.TableName, line = s.Line.TableName, order = s.OrderTable.TableName;
        string orderKeyType = s.OrderKey.CSharpBase(), lineKeyType = s.LineKey.CSharpBase(), shipmentKeyType = s.Key.CSharpBase(), quantityType = s.Quantity.CSharpBase();
        string carriers = string.Concat(ShipmentPlan.CarrierUrls(project).Select(c => $"\n        [{Quoted(c.Carrier)}] = {Quoted(c.Url)},"));
        string carrierRead = s.Carrier is null ? "null" : "x." + N(s.Carrier);
        string trackingRead = s.Tracking is null ? "null" : "x." + N(s.Tracking);
        string descriptionRead = s.Description is null ? "null" : "x." + N(s.Description);
        string carrierSet = s.Carrier is null ? "" : $", {N(s.Carrier)} = carrier" + (s.Carrier.IsNullable ? "" : " ?? \"\"");
        string trackingSet = s.Tracking is null ? "" : $", {N(s.Tracking)} = trackingNumber" + (s.Tracking.IsNullable ? "" : " ?? \"\"");
        string needsCarrier = s.Carrier is { IsNullable: false }
            ? "        if (string.IsNullOrWhiteSpace(carrier))\n            throw new ShipmentRuleException(" + Quoted(ShipmentWords.NeedsCarrier) + ");\n"
            : "";
        string stamp = s.ShippedOn is null ? "" : $$"""

        await context.Set<{{shipment}}>().Where(x => x.{{N(s.Order)}} == order && x.{{N(s.ShippedOn)}} == null && (x.{{N(s.Status)}} == "{{ShipmentPlan.Sent}}" || x.{{N(s.Status)}} == "{{ShipmentPlan.Delivered}}"))
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.ShippedOn)}}, DateTime.Now), cancellationToken);
""";
        string shippedOnRead = s.ShippedOn is null ? "(DateTime?)null" : "x." + N(s.ShippedOn);

        return $$"""

/// <summary> The rules and actions of the shipments in {{shipment}}: {{item}} rows each ship a quantity of a {{line}} row of one {{order}} row. </summary>
public static class {{ClassOf(s)}}
{
    private static readonly Dictionary<string, string> CarrierPages = new(StringComparer.OrdinalIgnoreCase)
    {{{carriers}}
    };

    public sealed record OpenLine({{lineKeyType}} Line, string? Description, long Ordered, long Allocated, long Shipped, long Open);
    public sealed record Sent({{shipmentKeyType}} Shipment, string Status, string? Carrier, string? TrackingNumber, string? TrackingUrl);
    public sealed record OrderShipping({{orderKeyType}} Order, string Status, IReadOnlyList<OpenLine> Lines, IReadOnlyList<Sent> Shipments);

    /// <summary> The orders a pending save touches: <c>Orders</c> to check, <c>Derive</c> those whose status follows from the save. </summary>
    public sealed class Changed
    {
        public readonly HashSet<{{orderKeyType}}> Orders = [];
        public readonly HashSet<{{orderKeyType}}> Derive = [];
        public readonly List<{{shipment}}> Added = [];
        public bool Any => Orders.Count > 0 || Added.Count > 0;
    }

    /// <summary> The address of the carrier's tracking page for a number, or null when the carrier has none. </summary>
    public static string? TrackingUrl(string? carrier, string? number) =>
        !string.IsNullOrWhiteSpace(number) && CarrierPages.TryGetValue((carrier ?? "").Trim(), out var page) ? page.Replace("{{ShipmentPlan.NumberMark}}", Uri.EscapeDataString(number.Trim())) : null;

    private const string SlipStyle = {{Quoted(SlipStyle)}};

    private static string Word(string? status) => (status ?? "").Trim().ToLowerInvariant();

    private static bool Follows(string status) => status is "{{s.Placed.ToLowerInvariant()}}" or "{{s.Partly.ToLowerInvariant()}}" or "{{s.Shipped.ToLowerInvariant()}}";

    private static bool Derived(string status) => status is "{{s.Partly.ToLowerInvariant()}}" or "{{s.Shipped.ToLowerInvariant()}}";

    public static async Task CollectAsync({{contextType}} context, Changed changed, CancellationToken cancellationToken)
    {
        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;
            bool stored = entry.State != EntityState.Added;
            switch (entry.Entity)
            {
                case {{shipment}} row:
                    if (entry.State == EntityState.Added)
                        changed.Added.Add(row);
                    else
                    {
                        Derive(changed, row.{{N(s.Order)}});
                        foreach (var before in await context.Set<{{shipment}}>().AsNoTracking().Where(x => x.{{N(s.Key)}} == row.{{N(s.Key)}}).Select(x => x.{{N(s.Order)}}).ToListAsync(cancellationToken))
                            Derive(changed, before);
                    }
                    break;
                case {{item}} shipped:
                    var parents = new List<{{shipmentKeyType}}> { shipped.{{N(s.ItemShipment)}} };
                    if (stored)
                        parents.AddRange(await context.Set<{{item}}>().AsNoTracking().Where(x => x.{{N(s.ItemKey)}} == shipped.{{N(s.ItemKey)}}).Select(x => x.{{N(s.ItemShipment)}}).ToListAsync(cancellationToken));
                    foreach (var of in await context.Set<{{shipment}}>().AsNoTracking().Where(x => parents.Contains(x.{{N(s.Key)}})).Select(x => x.{{N(s.Order)}}).ToListAsync(cancellationToken))
                        Derive(changed, of);
                    break;
                case {{line}} ordered:
                    var orders = new List<{{orderKeyType}}> { ordered.{{N(s.LineOrder)}} };
                    if (stored)
                        orders.AddRange(await context.Set<{{line}}>().AsNoTracking().Where(x => x.{{N(s.LineKey)}} == ordered.{{N(s.LineKey)}}).Select(x => x.{{N(s.LineOrder)}}).ToListAsync(cancellationToken));
                    // a line change moves the status only of an order that has shipments
                    foreach (var of in await context.Set<{{shipment}}>().AsNoTracking().Where(x => orders.Contains(x.{{N(s.Order)}})).Select(x => x.{{N(s.Order)}}).Distinct().ToListAsync(cancellationToken))
                        Derive(changed, of);
                    break;
                case {{order}} head when entry.State != EntityState.Deleted:
                    var was = stored
                        ? Word(await context.Set<{{order}}>().AsNoTracking().Where(x => x.{{N(s.OrderKey)}} == head.{{N(s.OrderKey)}}).Select(x => x.{{N(s.OrderStatus)}}).FirstOrDefaultAsync(cancellationToken))
                        : "";
                    var now = Word(head.{{N(s.OrderStatus)}});
                    if (was == now)
                        break;
                    if (Derived(now) || (Derived(was) && await context.Set<{{shipment}}>().AsNoTracking().AnyAsync(x => x.{{N(s.Order)}} == head.{{N(s.OrderKey)}}, cancellationToken)))
                        throw new ShipmentRuleException({{Quoted(ShipmentWords.DerivedStatus)}});
                    if (stored)
                        changed.Orders.Add(head.{{N(s.OrderKey)}});
                    break;
            }
        }
    }

    private static void Derive(Changed changed, {{orderKeyType}} order)
    {
        changed.Orders.Add(order);
        changed.Derive.Add(order);
    }

    /// <summary> Takes the order rows first, in key order, so two saves of one order's shipments check one after the other. </summary>
    public static async Task LockAsync({{contextType}} context, IEnumerable<{{orderKeyType}}> orders, CancellationToken cancellationToken)
    {
        foreach (var order in orders.Order())
            await context.Set<{{order}}>().Where(x => x.{{N(s.OrderKey)}} == order).ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.OrderStatus)}}, x => x.{{N(s.OrderStatus)}}), cancellationToken);
    }

    public static async Task ApplyAsync({{contextType}} context, Changed changed, CancellationToken cancellationToken)
    {
        foreach (var added in changed.Added)
        {
            if (!changed.Orders.Contains(added.{{N(s.Order)}}))
                await LockAsync(context, new[] { added.{{N(s.Order)}} }, cancellationToken);
            Derive(changed, added.{{N(s.Order)}});
        }
        foreach (var order in changed.Orders.Order())
            await SettleAsync(context, order, changed.Derive.Contains(order), cancellationToken);
        if (changed.Orders.Count == 0)
            return;
        foreach (var entry in context.ChangeTracker.Entries<{{order}}>().Where(e => changed.Orders.Contains(e.Entity.{{N(s.OrderKey)}})).ToList())
            await entry.ReloadAsync(cancellationToken);
        foreach (var entry in context.ChangeTracker.Entries<{{shipment}}>().Where(e => changed.Orders.Contains(e.Entity.{{N(s.Order)}})).ToList())
            await entry.ReloadAsync(cancellationToken);
    }

    // refuses quantities and statuses that do not fit, then writes the order's status when the save asks for it
    private static async Task SettleAsync({{contextType}} context, {{orderKeyType}} order, bool derive, CancellationToken cancellationToken)
    {
        var head = await context.Set<{{order}}>().AsNoTracking().Where(x => x.{{N(s.OrderKey)}} == order).Select(x => new { Status = x.{{N(s.OrderStatus)}} }).FirstOrDefaultAsync(cancellationToken);
        if (head is null)
            return;
        var work = await ReadAsync(context, order, cancellationToken);
        if (work.WrongOrder)
            throw new ShipmentRuleException({{Quoted(ShipmentWords.WrongOrder)}});
        if (await context.Set<{{item}}>().AsNoTracking().AnyAsync(x => x.{{N(s.Quantity)}} <= 0 && context.Set<{{shipment}}>().Any(h => h.{{N(s.Key)}} == x.{{N(s.ItemShipment)}} && h.{{N(s.Order)}} == order), cancellationToken))
            throw new ShipmentRuleException({{Quoted(ShipmentWords.ZeroShipped)}});
        if (work.Lines.Any(x => x.Allocated > x.Ordered))
            throw new ShipmentRuleException({{Quoted(ShipmentWords.OverShipped)}});
        var status = Word(head.Status);
        if (!Follows(status))
        {
            if (work.Lines.Any(x => x.Shipped > 0))
                throw new ShipmentRuleException({{Quoted(ShipmentWords.OrderNotShippable)}});
            return;
        }
        if (!derive)
            return;{{stamp}}
        var next = work.Lines.Count > 0 && work.Lines.All(x => x.Shipped >= x.Ordered) ? "{{s.Shipped}}" : work.Lines.Any(x => x.Shipped > 0) ? "{{s.Partly}}" : "{{s.Placed}}";
        if (status != next.ToLowerInvariant())
            await context.Set<{{order}}>().Where(x => x.{{N(s.OrderKey)}} == order).ExecuteUpdateAsync(u => u.SetProperty(x => x.{{N(s.OrderStatus)}}, next), cancellationToken);
    }

    private static async Task<(List<OpenLine> Lines, bool WrongOrder)> ReadAsync({{contextType}} context, {{orderKeyType}} order, CancellationToken cancellationToken)
    {
        var lines = await context.Set<{{line}}>().AsNoTracking().Where(x => x.{{N(s.LineOrder)}} == order).OrderBy(x => x.{{N(s.LineKey)}})
            .Select(x => new { Id = x.{{N(s.LineKey)}}, Description = (string?){{descriptionRead}}, Ordered = (long)x.{{N(s.Ordered)}} }).ToListAsync(cancellationToken);
        var shipments = await context.Set<{{shipment}}>().AsNoTracking().Where(x => x.{{N(s.Order)}} == order)
            .Select(x => new { Id = x.{{N(s.Key)}}, Status = x.{{N(s.Status)}} }).ToListAsync(cancellationToken);
        var numbers = shipments.Select(x => x.Id).ToList();
        var items = await context.Set<{{item}}>().AsNoTracking().Where(x => numbers.Contains(x.{{N(s.ItemShipment)}}))
            .Select(x => new { Shipment = x.{{N(s.ItemShipment)}}, Line = x.{{N(s.ItemLine)}}, Quantity = (long)x.{{N(s.Quantity)}} }).ToListAsync(cancellationToken);
        var states = shipments.ToDictionary(x => x.Id, x => Word(x.Status));
        var known = lines.Select(x => x.Id).ToHashSet();
        var open = lines.Select(line =>
        {
            var own = items.Where(x => x.Line == line.Id).ToList();
            long allocated = own.Where(x => states[x.Shipment] is not ("{{ShipmentPlan.Returned}}" or "{{ShipmentPlan.Cancelled}}")).Sum(x => x.Quantity);
            long shipped = own.Where(x => states[x.Shipment] is "{{ShipmentPlan.Sent}}" or "{{ShipmentPlan.Delivered}}").Sum(x => x.Quantity);
            return new OpenLine(line.Id, line.Description, line.Ordered, allocated, shipped, Math.Max(0, line.Ordered - allocated));
        }).ToList();
        return (open, items.Any(x => !known.Contains(x.Line)));
    }

    /// <summary> What is left to ship of an order and the shipments it has; null when there is no such order. </summary>
    public static async Task<OrderShipping?> OrderAsync({{contextType}} context, {{orderKeyType}} order, CancellationToken cancellationToken = default)
    {
        var head = await context.Set<{{order}}>().AsNoTracking().Where(x => x.{{N(s.OrderKey)}} == order).Select(x => new { Status = x.{{N(s.OrderStatus)}} }).FirstOrDefaultAsync(cancellationToken);
        if (head is null)
            return null;
        var work = await ReadAsync(context, order, cancellationToken);
        var shipments = await context.Set<{{shipment}}>().AsNoTracking().Where(x => x.{{N(s.Order)}} == order).OrderBy(x => x.{{N(s.Key)}})
            .Select(x => new { Id = x.{{N(s.Key)}}, Status = x.{{N(s.Status)}}, Carrier = (string?){{carrierRead}}, Tracking = (string?){{trackingRead}} }).ToListAsync(cancellationToken);
        return new OrderShipping(order, (head.Status ?? "").Trim(), work.Lines, shipments.Select(x => new Sent(x.Id, x.Status.Trim(), x.Carrier, x.Tracking, TrackingUrl(x.Carrier, x.Tracking))).ToList());
    }

    /// <summary> Builds a shipment, still being packed, from everything of the order that is on no shipment yet. The answer is its number. </summary>
    public static async Task<{{shipmentKeyType}}> ShipOpenAsync({{contextType}} context, {{orderKeyType}} order, string? carrier, string? trackingNumber, CancellationToken cancellationToken = default)
    {
        carrier = string.IsNullOrWhiteSpace(carrier) ? null : carrier.Trim();
        trackingNumber = string.IsNullOrWhiteSpace(trackingNumber) ? null : trackingNumber.Trim();
{{needsCarrier}}        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(context, new[] { order }, cancellationToken);
        var head = await context.Set<{{order}}>().AsNoTracking().Where(x => x.{{N(s.OrderKey)}} == order).Select(x => new { Status = x.{{N(s.OrderStatus)}} }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new ShipmentRuleException({{Quoted(ShipmentWords.OrderMissing)}});
        if (!Follows(Word(head.Status)))
            throw new ShipmentRuleException({{Quoted(ShipmentWords.OrderNotShippable)}});
        var open = (await ReadAsync(context, order, cancellationToken)).Lines.Where(x => x.Open > 0).ToList();
        if (open.Count == 0)
            throw new ShipmentRuleException({{Quoted(ShipmentWords.NothingOpen)}});
        var shipment = new {{shipment}} { {{N(s.Order)}} = order, {{N(s.Status)}} = "{{ShipmentPlan.Packing}}"{{carrierSet}}{{trackingSet}} };
        context.Set<{{shipment}}>().Add(shipment);
        await context.SaveChangesAsync(cancellationToken);
        foreach (var line in open)
            context.Set<{{item}}>().Add(new {{item}} { {{N(s.ItemShipment)}} = shipment.{{N(s.Key)}}, {{N(s.ItemLine)}} = line.Line, {{N(s.Quantity)}} = ({{quantityType}})line.Open });
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return shipment.{{N(s.Key)}};
    }

    /// <summary> The packing slip of a shipment as a page to print; null when there is no such shipment. </summary>
    public static async Task<string?> SlipAsync({{contextType}} context, {{shipmentKeyType}} id, CancellationToken cancellationToken = default)
    {
        var head = await context.Set<{{shipment}}>().AsNoTracking().Where(x => x.{{N(s.Key)}} == id)
            .Select(x => new { Order = x.{{N(s.Order)}}, Status = x.{{N(s.Status)}}, Carrier = (string?){{carrierRead}}, Tracking = (string?){{trackingRead}}, ShippedOn = (DateTime?){{shippedOnRead}} }).FirstOrDefaultAsync(cancellationToken);
        if (head is null)
            return null;
        var items = await context.Set<{{item}}>().AsNoTracking().Where(x => x.{{N(s.ItemShipment)}} == id).OrderBy(x => x.{{N(s.ItemKey)}})
            .Select(x => new { Line = x.{{N(s.ItemLine)}}, Quantity = (long)x.{{N(s.Quantity)}} }).ToListAsync(cancellationToken);
        var lines = (await ReadAsync(context, head.Order, cancellationToken)).Lines.ToDictionary(x => x.Line);
        static string E(object? value) => System.Net.WebUtility.HtmlEncode(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "");
        var page = new System.Text.StringBuilder();
        page.Append("<!doctype html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title>Packing slip " + E(id) + "</title>\n");
        page.Append("<style>" + SlipStyle + "</style>\n</head>\n<body>\n");
        page.Append("<h1>Packing slip " + E(id) + "</h1>\n<p>Order " + E(head.Order) + "<br>Status " + E(head.Status.Trim()));
        if (head.Carrier is not null)
            page.Append("<br>Carrier " + E(head.Carrier));
        if (head.Tracking is not null)
            page.Append("<br>Tracking number " + E(head.Tracking));
        if (head.ShippedOn is { } shippedOn)
            page.Append("<br>Shipped on " + E(shippedOn.ToString("yyyy-MM-dd")));
        page.Append("</p>\n<table>\n<tr><th>Line</th><th>Description</th><th class=\"n\">Ordered</th><th class=\"n\">In this shipment</th></tr>\n");
        foreach (var item in items)
        {
            var line = lines.GetValueOrDefault(item.Line);
            page.Append("<tr><td>" + E(item.Line) + "</td><td>" + E(line?.Description) + "</td><td class=\"n\">" + E(line?.Ordered) + "</td><td class=\"n\">" + E(item.Quantity) + "</td></tr>\n");
        }
        page.Append("</table>\n<p><button onclick=\"window.print()\">Print</button></p>\n</body>\n</html>\n");
        return page.ToString();
    }
}

""".Replace("\r\n", "\n").TrimEnd('\n') + "\n";
    }

    /// <summary> The style of the packing slip, shared by every stack that writes one. </summary>
    public const string SlipStyle = "body{font-family:sans-serif;margin:2em}table{border-collapse:collapse;width:100%}th,td{border:1px solid #999;padding:4px 8px;text-align:left}td.n,th.n{text-align:right}@media print{button{display:none}}";

    /// <summary> The routes of the shipment table, for its row shape class. </summary>
    public static string Code(ShipmentShape s, string contextType)
    {
        string name = ClassOf(s), orderKeyType = s.OrderKey.CSharpBase(), keyType = s.Key.CSharpBase();
        string carrierRead = s.Carrier is null ? "(string?)null" : "x." + N(s.Carrier);
        string trackingRead = s.Tracking is null ? "(string?)null" : "x." + N(s.Tracking);
        return $$"""
    private static IResult ShipmentInvalid(string detail) => RowShapeProblems.Problem(400, "{{ShipmentWords.InvalidType}}", "{{ShipmentWords.InvalidTitle}}", detail);

    /// <summary> What is left to ship of an order and the shipments it has. </summary>
    public static async Task<IResult> OpenAsync({{contextType}} context, {{orderKeyType}}? order)
    {
        if (order is null)
            return ShipmentInvalid("{{ShipmentWords.NeedsOrder}}");
        return await {{name}}.OrderAsync(context, order.Value) is { } found ? Results.Ok(found) : ShipmentInvalid("{{ShipmentWords.OrderMissing}}");
    }

    /// <summary> A shipment of everything of the order that is on no shipment yet; the answer is the order as <c>open</c> gives it, with the new shipment's number. </summary>
    public static async Task<IResult> ShipOpenAsync({{contextType}} context, {{orderKeyType}}? order, string? carrier, string? trackingNumber)
    {
        if (order is null)
            return ShipmentInvalid("{{ShipmentWords.NeedsOrder}}");
        var shipment = await {{name}}.ShipOpenAsync(context, order.Value, carrier, trackingNumber);
        return Results.Created($"{{ApiRequests.Route(s.Shipment)}}/{shipment}", new { shipment, order = await {{name}}.OrderAsync(context, order.Value) });
    }

    public static async Task<IResult> SlipAsync({{contextType}} context, {{keyType}} id) =>
        await {{name}}.SlipAsync(context, id) is { } page ? Results.Content(page, "text/html; charset=utf-8") : Results.NotFound();

    /// <summary> The tracking number of a shipment and the address of its carrier's page for it (null when the carrier has none). </summary>
    public static async Task<IResult> TrackingAsync({{contextType}} context, {{keyType}} id)
    {
        var row = await context.Set<{{s.Shipment.TableName}}>().AsNoTracking().Where(x => x.{{N(s.Key)}} == id).Select(x => new { Carrier = {{carrierRead}}, Number = {{trackingRead}} }).FirstOrDefaultAsync();
        return row is null ? Results.NotFound() : Results.Ok(new { shipment = id, carrier = row.Carrier, trackingNumber = row.Number, url = {{name}}.TrackingUrl(row.Carrier, row.Number) });
    }


""".Replace("\r\n", "\n");
    }

    public static string MapLines(ShipmentShape s) =>
        $"        app.MapGet(\"§R/{ShipmentPlan.OpenRoute}\", ([FromServices] §CTX context, [FromQuery(Name = \"order\")] {s.OrderKey.CSharpBase()}? order) => OpenAsync(context, order))§AUTH;\n"
        + $"        app.MapPost(\"§R/{ShipmentPlan.ShipOpenRoute}\", ([FromServices] §CTX context, [FromQuery(Name = \"order\")] {s.OrderKey.CSharpBase()}? order, [FromQuery(Name = \"carrier\")] string? carrier, [FromQuery(Name = \"trackingNumber\")] string? trackingNumber) => ShipOpenAsync(context, order, carrier, trackingNumber))§AUTH;\n"
        + $"        app.MapGet(\"§R/{{id}}/{ShipmentPlan.SlipRoute}\", ([FromServices] §CTX context, {s.Key.CSharpBase()} id) => SlipAsync(context, id))§AUTH;\n"
        + $"        app.MapGet(\"§R/{{id}}/{ShipmentPlan.TrackingRoute}\", ([FromServices] §CTX context, {s.Key.CSharpBase()} id) => TrackingAsync(context, id))§AUTH;\n";
}
