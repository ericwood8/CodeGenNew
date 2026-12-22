using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Core.Cart;

/// <summary> The C# of guest order tracking (<see cref="OrderTrackShape"/>): <c>GET order-track?number=&amp;email=</c>, written into the cart routes class. </summary>
public static class OrderTrackWriter
{
    public static string MapLine(bool auth) =>
        $"        app.MapGet(\"{OrderTrackWords.Path}\", TrackAsync){(auth ? ".AllowAnonymous()" : "")}.AddEndpointFilter(LimitTrackAsync);\n";

    public static string Records(OrderTrackShape t)
    {
        string text = "/// <summary> One line of the order a guest tracks. </summary>\npublic sealed record OrderTrackLine(string? Description, decimal Quantity, decimal UnitPrice);\n\n";
        text += "/// <summary> One shipment of the order a guest tracks, with the address of the carrier's page when the carrier has one. </summary>\npublic sealed record OrderTrackShipment(string? Status, string? Carrier, string? Tracking, string? TrackingUrl, DateTime? ShippedOn);\n\n";
        return text + "/// <summary> The status, lines and shipments of an order. </summary>\npublic sealed record OrderTrackView(string Number, string? Status, DateTime? PlacedOn, string? Currency, decimal? Total, IReadOnlyList<OrderTrackLine> Lines, IReadOnlyList<OrderTrackShipment> Shipments);\n\n";
    }

    public static string Code(OrderTrackShape t, string contextType, ProjectSettings project)
    {
        var o = t.Orders;
        string order = o.Table.TableName, buyer = t.BuyerTable.TableName, line = o.Line.TableName;
        string N(ColumnModel c) => c.CSharpName();
        string numberType = t.Number.CSharpBase();
        string parse = t.NumberIsText ? "string key = number.Trim();" : $"if (!{numberType}.TryParse(number.Trim(), out {numberType} key))\n            return Unknown();";
        string numberWhere = $"x.{N(t.Number)} == key";
        string emailHas = t.Email.IsNullable ? $"x.{N(t.Email)} != null && x.{N(t.Email)}!.ToLower() == wanted" : $"x.{N(t.Email)}.ToLower() == wanted";
        string status = o.Status is null && o.StatusLabel is null ? "null" : "found.Status?.Trim()";
        string placed = o.PlacedOn is null ? "null" : "found.PlacedOn";
        string currency = o.Currency is null ? "null" : "found.Currency";
        string total = o.Total is null ? "null" : $"(decimal?)found.Total";
        string orderSelect = $"new {{ Id = x.{N(o.Key)}, Buyer = x.{N(o.Buyer)}, Number = x.{N(t.Number)}"
            + (o.Status is not null ? $", Status = x.{N(o.Status)}" : o.StatusLabel is { } label ? $", Status = context.Set<{label.Lookup.TableName}>().Where(l => l.{N(label.Key)} == x.{N(label.Column)}).Select(l => l.{N(label.Text)}).FirstOrDefault()" : "")
            + (o.PlacedOn is null ? "" : $", PlacedOn = (DateTime?)x.{N(o.PlacedOn)}")
            + (o.Currency is null ? "" : $", Currency = x.{N(o.Currency)}")
            + (o.Total is null ? "" : $", Total = x.{N(o.Total)}") + " }";
        string descriptionRead = t.Description is null ? "null" : $"x.{N(t.Description)}";
        string shipments = "new List<OrderTrackShipment>()";
        string shipmentCode = "";
        if (t.Shipment is { } s)
        {
            string shipment = s.Shipment.TableName, cls = ShipmentWriter.ClassOf(s);
            string carrier = s.Carrier is null ? "null" : $"x.{N(s.Carrier)}", tracking = s.Tracking is null ? "null" : $"x.{N(s.Tracking)}";
            string shipped = s.ShippedOn is null ? "null" : $"(DateTime?)x.{N(s.ShippedOn)}";
            string trackingUrl = s.Carrier is null || s.Tracking is null ? "null" : $"{cls}.TrackingUrl(x.Carrier, x.Tracking)";
            shipmentCode = $$"""
        var sent = await context.Set<{{shipment}}>().AsNoTracking().Where(x => x.{{N(s.Order)}} == found.Id).OrderBy(x => x.{{N(s.Key)}})
            .Select(x => new { Status = x.{{N(s.Status)}}, Carrier = {{carrier}}, Tracking = {{tracking}}, ShippedOn = {{shipped}} }).ToListAsync();

""";
            shipments = $"sent.Select(x => new OrderTrackShipment(x.Status?.Trim(), x.Carrier, x.Tracking, {trackingUrl}, x.ShippedOn)).ToList()";
        }
        return $$"""

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long Minute, int Count)> TrackVisits = new();

    // one address makes at most {{project.CartVisitorPerMinute}} order lookups a minute (CartVisitorPerMinute); the count is of this instance
    private static async ValueTask<object?> LimitTrackAsync(EndpointFilterInvocationContext call, EndpointFilterDelegate next)
    {
        long minute = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute;
        if (TrackVisits.Count > 10000)
            TrackVisits.Clear();
        var seen = TrackVisits.AddOrUpdate(call.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", _ => (minute, 1), (_, old) => old.Minute == minute ? (minute, old.Count + 1) : (minute, 1));
        if (seen.Count > {{project.CartVisitorPerMinute}})
            return Results.Problem(statusCode: 429, type: "{{CartWords.BusyType}}", title: "{{CartWords.BusyTitle}}", detail: "{{CartWords.Busy}}");
        return await next(call);
    }

    // a wrong number and a wrong email answer the same, so the route cannot be used to find orders
    private static IResult Unknown() => Results.Problem(statusCode: 404, type: "{{OrderTrackWords.UnknownType}}", title: "{{OrderTrackWords.UnknownTitle}}", detail: "{{OrderTrackWords.Unknown}}");

    /// <summary> The status, lines and shipments of an order, for a guest who knows its number and the email of its customer. </summary>
    private static async Task<IResult> TrackAsync({{contextType}} context, [FromQuery(Name = "{{OrderTrackWords.NumberParameter}}")] string? number, [FromQuery(Name = "{{OrderTrackWords.EmailParameter}}")] string? email)
    {
        if (string.IsNullOrWhiteSpace(number) || string.IsNullOrWhiteSpace(email))
            return Results.Problem(statusCode: 400, type: "{{OrderTrackWords.InvalidType}}", title: "{{OrderTrackWords.InvalidTitle}}", detail: "{{OrderTrackWords.Invalid}}");
        {{parse}}
        string wanted = email.Trim().ToLower();
        var found = await context.Set<{{order}}>().AsNoTracking().Where(x => {{numberWhere}}).Select(x => {{orderSelect}}).FirstOrDefaultAsync();
        if (found is null || !await context.Set<{{buyer}}>().AsNoTracking().AnyAsync(x => x.{{N(t.BuyerKey)}} == found.Buyer && {{emailHas}}))
            return Unknown();
        var lines = await context.Set<{{line}}>().AsNoTracking().Where(x => x.{{N(o.LineOrder)}} == found.Id).OrderBy(x => x.{{N(o.LineKey)}})
            .Select(x => new OrderTrackLine({{descriptionRead}}, (decimal)x.{{N(o.LineQuantity)}}, {{(o.LinePrice.IsNullable ? "(x." + N(o.LinePrice) + " ?? 0)" : "(decimal)x." + N(o.LinePrice))}})).ToListAsync();
{{shipmentCode}}        return Results.Ok(new OrderTrackView(found.Number.ToString()!, {{status}}, {{placed}}, {{currency}}, {{total}}, lines, {{shipments}}));
    }

""";
    }
}
