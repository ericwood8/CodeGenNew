using CodeGenNew.Core.Api;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Cart;

/// <summary> The C# (ASP.NET) of the cart routes: <c>CartRoutes.cs</c>, written once for the database by API_Cart. Every route that puts a product in a cart sets its quantity, so a request sent twice changes nothing. </summary>
public static class CartWriter
{
    /// <summary> The pasted-line parser of the generated routes; with units the quantity may be followed by the code of a unit (<c>3 CS</c>). </summary>
    private static string ParseCode(bool units) => (units ? ParseWithUnits : ParseBase) + "\n";

    private const string ParseBase = """
    /// <summary> One line each: a number, then a tab, a comma or an x, then a quantity. </summary>
    private static List<(int Line, string Text, string Number, decimal? Quantity)> Parse(string? text)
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
""";

    private const string ParseWithUnits = """
    /// <summary> One line each: a number, then a tab, a comma or an x, then a quantity and, for a product with units, the code of the unit. </summary>
    private static List<(int Line, string Text, string Number, decimal? Quantity, string? Unit)> Parse(string? text)
    {
        var lines = new List<(int, string, string, decimal?, string?)>();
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
            string tail = at < 0 ? "" : line[(at + 1)..].Trim();
            string? unit = null;
            int cut = 0;
            while (cut < tail.Length && (char.IsAsciiDigit(tail[cut]) || tail[cut] == '.'))
                cut++;
            if (cut > 0 && cut < tail.Length)
            {
                unit = tail[cut..].Trim();
                tail = tail[..cut];
            }
            decimal? quantity = at >= 0 && decimal.TryParse(tail, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out decimal q) ? q : null;
            lines.Add((i + 1, line, number, number.Length == 0 ? null : quantity, quantity is null ? null : unit));
        }
        return lines;
    }
""";

    public static string File(DatabaseModel database, ProjectSettings project, string contextType, string[] usings)
    {
        var s = CartPlan.For(database, project)!;
        var o = s.Orders;
        var lists = s.Lists;
        string cart = s.Cart.TableName, item = s.Item.TableName, product = s.Product.TableName;
        string idType = s.Key.CSharpBase(), productType = s.ProductKey.CSharpBase(), qtyType = s.Quantity.CSharpBase(), priceType = s.UnitPrice.CSharpBase();
        string route = ApiRequests.Route(s.Cart);
        string auth = project.ApiAuth ? ".RequireAuthorization()" : "";
        // the routes an anonymous cart is used through: the session key is checked where the cart is read
        bool guests = s.Session is not null;
        // a visitor of a project with tenants works in the tenant the host name names
        bool byHost = guests && project.ApiAuth && project.TenantTable is not null;
        string open = project.ApiAuth && guests ? ".AllowAnonymous().AddEndpointFilter(LimitVisitorsAsync)" + (byHost ? ".AddEndpointFilter(VisitorTenantAsync)" : "") : auth;
        var person = s.Person;
        var prices = s.Prices;
        // HiddenPriceText and PriceGroupColumn: who sees the cart's prices and which price list is theirs
        var access = PriceAccessPlan.For(database, project);
        bool hides = access is { Hides: true };
        // the visitor's catalog answers every caller (with the text in place of a price); every other cart route is only for who sees prices
        string browse = open;
        if (hides)
        {
            auth += ".AddEndpointFilter(NeedPricesAsync)";
            open += ".AddEndpointFilter(NeedPricesAsync)";
        }
        bool pricesOwned = prices is { Owner: not null } or { ListOwner: not null };
        string buyerType = s.BuyerKey.CSharpBase();
        string admin = project.ApiAuth ? ".RequireAuthorization().RequireWriteRoles([AuthNames.AdminRole])" : "";
        bool owned = s.Owner is not null || o?.Owner is not null || lists?.Owner is not null || s.ProductOwner is not null || pricesOwned
            || s.OwnerThrough is not null || o?.Through is not null || lists?.Through is not null || s.ProductThrough is not null;
        string Tenant(ColumnModel? column) => column is null ? "" : $", {column.CSharpName()} = context.CurrentTenantId!.Value";

        string N(ColumnModel c) => c.CSharpName();

        // UnitLineTables names the cart item table: a product is put in the cart in one of its units
        var units = s.Units;
        static string Nullable(string type) => type.EndsWith('?') ? type : type + "?";
        string unitType = units is null ? "" : Nullable(units.Unit.CSharpBase()), enteredType = units is null ? "" : Nullable(units.Entered.CSharpBase());
        string unitParam = units is null ? "" : ", string? unit = null";
        string wantedType = $"(int Line, string Text, {productType} Product, decimal Quantity{(units is null ? "" : ", string? Unit")})";
        string Now(ColumnModel c) => c.CSharpBase() switch { "DateOnly" => "DateOnly.FromDateTime(DateTime.Now)", "DateTimeOffset" => "DateTimeOffset.Now", _ => "DateTime.Now" };
        string Visible(ColumnModel? owner, string query, string name, CartThrough? via = null) =>
            owner is not null ? $"{query}.Where(x => {name} == null || {name}.Contains(x.{N(owner)}))"
            : via is null ? query
            : $"{query}.Where(x => {name} == null || context.Set<{via.Parent.TableName}>().Any(p => p.{N(via.Key)} == x.{N(via.Link)} && {name}.Contains(p.{N(via.Owner)})))";
        string Scope(ColumnModel? owner, CartThrough? via = null) => owner is null && via is null ? "" : "\n        int[]? visible = await VisibleAsync(http);";
        string NullSafe(ColumnModel c, string row) => c.IsNullable ? $"({row}.{N(c)} != null && {row}.{N(c)}!.ToLower() == wanted)" : $"{row}.{N(c)}.ToLower() == wanted";

        var b = new System.Text.StringBuilder();
        foreach (string u in usings)
            b.Append($"using {u};\n");
        if (guests)
            b.Append("using System.Security.Cryptography;\n");
        b.Append("using Microsoft.AspNetCore.Mvc;\nusing Microsoft.EntityFrameworkCore;\n\nnamespace " + (project.ApiNamespace ?? "MyApp.ApiService.Apis") + ";\n\n");

        // an anonymous cart is checked out and filled from orders and lists only after a customer took it
        string NeedsOwnBuyer() => guests ? $"\n        if (cart.{N(s.Buyer)} is null)\n            return Invalid(\"{CartWords.NeedsBuyer}\");" : "";

        string FindChecks()
        {
            var checks = new System.Text.StringBuilder();
            if (guests)
                checks.Append($"        // a cart with no customer is opened by its session key only\n        if (found is {{ {N(s.Buyer)}: null }})\n            return SessionOf(http) is {{ }} hash && found.{N(s.Session!)} == hash ? found : null;\n"
                    + (project.ApiAuth ? "        if (found is not null && http.User.Identity?.IsAuthenticated != true)\n            return null;\n" : ""));
            if (person is not null)
                checks.Append($"        if (found is not null && await MineAsync(context, http) is {{ }} mine && found.{N(s.Buyer)} != mine)\n            return null;\n");
            return checks.ToString();
        }
        // a person who is a buyer acts for that buyer only
        string MineLines() => person is null ? "" : $"        if (await MineAsync(context, http) is {{ }} mine)\n        {{\n            if (customer is not null && customer != mine)\n                return Unknown(\"{CartWords.NoBuyer}\");\n            customer = mine;\n        }}\n";

        string PersonCode() => person is null ? "" : $$"""

    // the customer the signed-in person is; null for a person who may act for any customer
    private static async Task<{{buyerType}}?> MineAsync({{contextType}} context, HttpContext http)
    {
        string name = http.User.Identity?.Name ?? "";
        return name.Length == 0 ? null : await context.Set<{{person.Table.TableName}}>().AsNoTracking().Where(x => x.{{N(person.Name)}} == name).Select(x => ({{buyerType}}?)x.{{N(person.Buyer)}}).FirstOrDefaultAsync();
    }

    private static async Task<IResult> MineRouteAsync({{contextType}} context, HttpContext http) => Results.Ok(new { customer = await MineAsync(context, http) });

""";

        string ProductsCode()
        {
            string body = s.ProductOwner is null && s.ProductThrough is null
                ? $"    private static Task<IQueryable<{product}>> ProductsAsync({contextType} context, HttpContext http) => Task.FromResult(context.Set<{product}>().AsNoTracking());\n"
                : $"    private static async Task<IQueryable<{product}>> ProductsAsync({contextType} context, HttpContext http)\n    {{\n        int[]? visible = await VisibleAsync(http);\n        return {Visible(s.ProductOwner, $"context.Set<{product}>().AsNoTracking()", "visible", s.ProductThrough)};\n    }}\n";
            return "\n    // the products the caller may buy\n" + body;
        }

        string GuestCode()
        {
            if (!guests)
                return "";
            string catalogNumber = s.Number is null ? "\"\"" : s.Number.IsNullable ? $"x.{N(s.Number)} ?? \"\"" : $"x.{N(s.Number)}";
            string catalogDescription = s.Description is null ? "\"\"" : s.Description.IsNullable ? $"x.{N(s.Description)} ?? \"\"" : $"x.{N(s.Description)}";
            var searched = new[] { s.Number, s.Description }.OfType<ColumnModel>().Select(c => c.IsNullable ? $"(x.{N(c)} != null && x.{N(c)}!.ToLower().Contains(wanted))" : $"x.{N(c)}.ToLower().Contains(wanted)").ToList();
            string where = searched.Count == 0 ? "" : $"        if (wanted.Length > 0)\n            products = products.Where(x => {string.Join(" || ", searched)});\n";
            string orderBy = N(s.Number ?? s.ProductKey);
            string priced = s.Currency is null ? "" : $" {N(s.Currency)} = \"{project.CurrencyCode ?? "USD"}\" ";
            string limit = !project.ApiAuth ? "" : $$"""

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long Minute, int Count)> Visits = new();

    // one address makes at most {{project.CartVisitorPerMinute}} requests a minute without a sign-in (CartVisitorPerMinute); the count is of this instance
    private static async ValueTask<object?> LimitVisitorsAsync(EndpointFilterInvocationContext call, EndpointFilterDelegate next)
    {
        var http = call.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true)
        {
            long minute = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute;
            if (Visits.Count > 10000)
                Visits.Clear();
            var seen = Visits.AddOrUpdate(http.Connection.RemoteIpAddress?.ToString() ?? "", _ => (minute, 1), (_, old) => old.Minute == minute ? (minute, old.Count + 1) : (minute, 1));
            if (seen.Count > {{project.CartVisitorPerMinute}})
                return Results.Problem(statusCode: 429, type: "{{CartWords.BusyType}}", title: "{{CartWords.BusyTitle}}", detail: "{{CartWords.Busy}}");
        }
        return await next(call);
    }

""";
            if (byHost)
            {
                var tenantTable = TenantPlan.TenantTableOf(database, project)!;
                var tenantKey = TenantPlan.KeyOf(tenantTable)!;
                string alive = (tenantTable.IsActiveColumn is { } active ? $" && t.{N(active)} == true" : "") + (TenantPlan.DeletedFlagOf(tenantTable) is { } gone ? $" && t.{N(gone)} == false" : "");
                limit += $$"""
    // a visitor works in the tenant the host name names (TenantHostColumn); a host that names no tenant that is switched on has no shop
    private static async ValueTask<object?> VisitorTenantAsync(EndpointFilterInvocationContext call, EndpointFilterDelegate next)
    {
        var http = call.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true)
        {
            var context = http.RequestServices.GetRequiredService<{{contextType}}>();
            if (await TenantHost.FindAsync(context, http, http.RequestAborted) is not int tenant
                || !await context.Set<{{tenantTable.TableName}}>().IgnoreQueryFilters().AnyAsync(t => t.{{N(tenantKey)}} == tenant{{alive}}))
                return Unknown("{{CartWords.NoShop}}");
            http.Items[ClaimsTenantScope.VisitorKey] = tenant;
        }
        return await next(call);
    }

""";
            }
            string guestCurrency = s.Currency is null ? "" : "[FromQuery] string? currency";
            string guestSet = s.Currency is null ? "" : $", {N(s.Currency)} = string.IsNullOrWhiteSpace(currency) ? \"{project.CurrencyCode ?? "USD"}\" : currency.Trim().ToUpperInvariant()";
            string created = (s.Created is null ? "" : $", {N(s.Created)} = {Now(s.Created)}") + (s.Touched is null || s.Touched == s.Created ? "" : $", {N(s.Touched)} = {Now(s.Touched)}");
            return limit + $$"""

    /// <summary> The products a visitor may search: number, description and today's price for one. </summary>
    private static async Task<IResult> CatalogAsync({{contextType}} context, HttpContext http, [FromQuery] string? search)
    {
        string wanted = (search ?? "").Trim().ToLower();
        var products = await ProductsAsync(context, http);
{{where}}        var rows = await products.OrderBy(x => x.{{orderBy}}).Take({{CartWords.CatalogTake}}).Select(x => new { Product = x.{{N(s.ProductKey)}}, Number = {{catalogNumber}}, Description = {{catalogDescription}} }).ToListAsync();
        var cart = new {{cart}} {{{priced}}};
{{(access is { OwnGroup: true } ? $"        if (await PriceBuyerAsync(context, http) is {{ }} own)\n            cart.{N(s.Buyer)} = own;\n" : "")}}{{(hides ? $"        bool sees = {PriceAccessCode.Sees(access!)};\n" : "")}}        var found = new List<object>();
        foreach (var row in rows)
            found.Add(new { product = row.Product, number = row.Number, description = row.Description, price = {{(hides ? "sees ? await PriceAsync(context, http, cart, row.Product, 1) : null, priceText = sees ? null : " + CSharpText.Quote(access!.HiddenText!) : "await PriceAsync(context, http, cart, row.Product, 1)")}} });
        return Results.Ok(found);
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))).ToLowerInvariant();

    private static string? SessionOf(HttpContext http) => http.Request.Headers["{{CartWords.SessionHeader}}"].ToString() is { Length: > 0 } key ? Hash(key) : null;

    /// <summary> A new cart for a visitor, with the session key that opens it again. </summary>
    private static async Task<IResult> OpenGuestAsync({{contextType}} context{{(s.Currency is null ? "" : ", ")}}{{guestCurrency}})
    {
        string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var cart = new {{cart}} { {{N(s.Status)}} = "{{CartWords.Open}}", {{N(s.Session!)}} = Hash(key){{guestSet}}{{created}}{{Tenant(s.Tenant)}} };
        context.Set<{{cart}}>().Add(cart);
        await context.SaveChangesAsync();
        return Results.Ok(new CartGuest(key, await ViewAsync(context, cart)));
    }

    /// <summary> Gives a visitor's cart to a customer: it becomes that customer's cart, or its lines are added to the open cart the customer already has. </summary>
    private static async Task<IResult> ClaimAsync({{contextType}} context, HttpContext http, {{idType}} id, [FromQuery(Name = "{{CartWords.BuyerQuery}}")] {{buyerType}}? customer)
    {
        if (await FindAsync(context, http, id) is not { } guest)
            return Unknown("{{CartWords.NoCart}}");
        if (guest.{{N(s.Buyer)}} is not null)
            return Invalid("{{CartWords.NotAnonymous}}");
        if (!IsOpen(guest))
            return Closed();
{{MineLines()}}        if (customer is not { } buyer)
            return Invalid("{{CartWords.NeedsBuyer}}");
        if (!await context.Set<{{s.BuyerTable.TableName}}>().AnyAsync(x => x.{{N(s.BuyerKey)}} == buyer))
            return Unknown("{{CartWords.NoBuyer}}");
        var unmatched = new List<CartUnmatched>();
        var cart = await context.Set<{{cart}}>().Where(x => x.{{N(s.Buyer)}} == buyer && x.{{N(s.Status)}} == "{{CartWords.Open}}").OrderByDescending(x => x.{{N(s.Key)}}).FirstOrDefaultAsync();
        if (cart is null)
        {
            guest.{{N(s.Buyer)}} = buyer;
            guest.{{N(s.Session!)}} = null;
            Touch(guest);
            await context.SaveChangesAsync();
            cart = guest;
        }
        else
        {
            var lines = await context.Set<{{item}}>().AsNoTracking().Where(x => x.{{N(s.ItemCart)}} == id).OrderBy(x => x.{{N(s.ItemKey)}}).ToListAsync();
            int number = 0;
            foreach (var line in lines)
            {
                number++;
{{ClaimLines()}}                if (await PutAsync(context, http, cart, line.{{N(s.ItemProduct)}}, total{{(units is null ? "" : ", unit")}}) is { } why)
                    unmatched.Add(new(number, "", why));
            }
            guest.{{N(s.Status)}} = "{{CartWords.Abandoned}}";
            await context.SaveChangesAsync();
        }
        return Results.Ok(new CartResult(await ViewAsync(context, cart), unmatched));
    }

""";
        }

        // a visitor's line keeps its unit when the customer's cart has no line of the product, or one in the same unit: the quantities are added in that unit
        string ClaimLines()
        {
            string held = $"                var held = await context.Set<{item}>().AsNoTracking().Where(x => x.{N(s.ItemCart)} == cart.{N(s.Key)} && x.{N(s.ItemProduct)} == line.{N(s.ItemProduct)})";
            if (units is null)
                return held + $".Select(x => (decimal?)x.{N(s.Quantity)}).FirstOrDefaultAsync();\n                decimal total = (held ?? 0) + (decimal)line.{N(s.Quantity)};\n";
            return held + $".Select(x => new {{ Quantity = (decimal)x.{N(s.Quantity)}, Unit = x.{N(units.Unit)}, Entered = (decimal?)x.{N(units.Entered)} }}).FirstOrDefaultAsync();\n"
                + $"                decimal total = (held?.Quantity ?? 0) + (decimal)line.{N(s.Quantity)};\n                string? unit = null;\n"
                + $"                if (line.{N(units.Unit)} is {{ }} lineUnit && line.{N(units.Entered)} is {{ }} lineEntered && (held is null || (held.Unit == lineUnit && held.Entered is not null)))\n                {{\n"
                + $"                    unit = await context.Set<{units.Pack.UnitTable.TableName}>().AsNoTracking().Where(x => x.{N(units.Pack.UnitKey)} == lineUnit).Select(x => x.{N(units.Pack.UnitCode)}).FirstOrDefaultAsync();\n"
                + $"                    total = (held?.Entered ?? 0) + (decimal)lineEntered;\n                }}\n";
        }

        string SettleCode()
        {
            if (!s.Settles)
                return "";
            // a shipment's writes also move the order's status
            var under = new[] { o!.Table }.Concat(Shipping.ShipmentPlan.MovingTables(database, project, o.Table)).Select(t => $"http.Request.Path.StartsWithSegments(\"{ApiRequests.Route(t)}\")").ToList();
            string movesOrder = under.Count == 1 ? under[0] : "(" + string.Join(" || ", under) + ")";
            var h = s.Stock!.Reservation;
            string hold = h.Table.TableName, shape = s.Stock.Ledger.Table.TableName + "Shape", orderKey = o!.Key.CSharpBase();
            string Step(string? status, string method) => status is null ? "" : $"            if (status == \"{status.ToLowerInvariant()}\")\n            {{\n                await {shape}.{method}(context, hold.Id);\n                settled++;\n            }}\n";
            return $$"""

    /// <summary> Commits the stock held for an order whose status now says {{s.CommitStatus ?? "-"}}, and releases it when it says {{s.ReleaseStatus ?? "-"}}. </summary>
    public static async Task<int> SettleAsync({{contextType}} context)
    {
        var holds = await context.Set<{{hold}}>().AsNoTracking().Where(x => x.{{N(h.Status)}} == "{{Stock.StockPlan.Held}}" && x.{{N(h.Reference!)}} != null && x.{{N(h.Reference!)}}!.StartsWith("{{CartWords.HoldReference}}"))
            .Select(x => new { Id = x.{{N(h.Key)}}, Reference = x.{{N(h.Reference!)}} }).ToListAsync();
        var wanted = holds.Select(x => new { x.Id, Order = {{orderKey}}.TryParse(x.Reference!.AsSpan({{CartWords.HoldReference.Length}}), out var number) ? number : default }).Where(x => x.Order != default).ToList();
        var numbers = wanted.Select(x => x.Order).Distinct().ToList();
        var statuses = await context.Set<{{o.Table.TableName}}>().AsNoTracking().Where(x => numbers.Contains(x.{{N(o.Key)}})).Select(x => new { Id = x.{{N(o.Key)}}, Status = x.{{N(o.Status!)}} }).ToDictionaryAsync(x => x.Id, x => (x.Status ?? "").Trim().ToLowerInvariant());
        int settled = 0;
        foreach (var hold in wanted)
        {
            if (!statuses.TryGetValue(hold.Order, out var status))
                continue;
{{Step(s.CommitStatus, "CommitAsync")}}{{Step(s.ReleaseStatus, "ReleaseAsync")}}        }
        return settled;
    }

    // after a write under the orders route the holds are settled, before the answer is sent
    private static Task SettleAfterOrderAsync(HttpContext http, RequestDelegate next)
    {
        if (!HttpMethods.IsGet(http.Request.Method) && {{movesOrder}})
            http.Response.OnStarting(async () =>
            {
                if (http.Response.StatusCode >= 400)
                    return;
                try
                {
                    await SettleAsync(http.RequestServices.GetRequiredService<{{contextType}}>());
                }
                catch (Exception ex)
                {
                    http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Cart").LogError(ex, "The stock holds of the orders were not settled; POST expire settles them.");
                }
            });
        return next(http);
    }

""";
        }

        string SweepCode() => project.CartSweepMinutes <= 0 ? "" : $$"""

    // the expiry every {{project.CartSweepMinutes}} minutes (CartSweepMinutes); run it in one instance of the API only
    private static async Task SweepAsync(IServiceProvider services, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes({{project.CartSweepMinutes}}));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                try
                {
                    using var scope = services.CreateScope();
                    await ExpireAsync(scope.ServiceProvider.GetRequiredService<{{contextType}}>(), null);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    services.GetRequiredService<ILoggerFactory>().CreateLogger("Cart").LogError(ex, "The scheduled cart expiry failed.");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

""";

        string ArchiveCode()
        {
            if (s.Archive is not { } archive || (s.Touched ?? s.Created) is null)
                return "";
            string Copy((ColumnModel From, ColumnModel To) pair)
            {
                string value = $"row.{N(pair.From)}";
                if (pair.From.IsNullable && !pair.To.IsNullable)
                    value = pair.From.IsStringColumn ? value + " ?? \"\"" : pair.From.IsBinaryColumn ? value + " ?? []" : value + ".GetValueOrDefault()";
                return $"{N(pair.To)} = {value}";
            }
            string Set(IReadOnlyList<(ColumnModel From, ColumnModel To)> pairs, ColumnModel? stamped) =>
                string.Join(", ", pairs.Select(Copy).Concat(stamped is null ? [] : [$"{N(stamped)} = {Now(stamped)}"]));
            return $$"""

    // moves the abandoned carts and their lines to {{archive.Cart.TableName}} and {{archive.Item.TableName}}, each cart in its own transaction
    private static async Task<int> ArchiveAsync({{contextType}} context)
    {
        var ids = await context.Set<{{cart}}>().Where(x => x.{{N(s.Status)}} == "{{CartWords.Abandoned}}").Select(x => x.{{N(s.Key)}}).ToListAsync();
        int archived = 0;
        foreach (var id in ids)
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var row = await context.Set<{{cart}}>().AsNoTracking().FirstOrDefaultAsync(x => x.{{N(s.Key)}} == id && x.{{N(s.Status)}} == "{{CartWords.Abandoned}}");
            if (row is null)
                continue;
            context.Set<{{archive.Cart.TableName}}>().Add(new {{archive.Cart.TableName}} { {{Set(archive.Copied, archive.Stamp)}} });
            foreach (var line in await context.Set<{{item}}>().AsNoTracking().Where(x => x.{{N(s.ItemCart)}} == id).ToListAsync())
                context.Set<{{archive.Item.TableName}}>().Add(Archived(line));
            await context.SaveChangesAsync();
            await context.Set<{{item}}>().Where(x => x.{{N(s.ItemCart)}} == id).ExecuteDeleteAsync();
            await context.Set<{{cart}}>().Where(x => x.{{N(s.Key)}} == id).ExecuteDeleteAsync();
            await transaction.CommitAsync();
            archived++;
        }
        return archived;
    }

    private static {{archive.Item.TableName}} Archived({{item}} row) => new() { {{Set(archive.ItemCopied, archive.ItemStamp)}} };

""";
        }

        // holds that ran out are given back first, each in its own transaction
        string ExpireHolds() => s.HoldsStock
            ? $"        foreach (var line in lines)\n            await {s.Stock!.Ledger.Table.TableName}Shape.ExpireAsync(context, ({s.Stock.Item.CSharpBase()})line.{N(s.ItemProduct)});\n"
            : "";

        string HoldStock()
        {
            if (!s.HoldsStock)
                return "";
            var stock = s.Stock!;
            var l = stock.Ledger;
            var h = stock.Reservation;
            string level = stock.Level.TableName, itemType = stock.Item.CSharpBase(), q = stock.QuantityType;
            int refMax = new[] { l.Reference?.CharacterLength ?? 0, h.Reference?.CharacterLength ?? 0 }.Where(n => n > 0).DefaultIfEmpty(0).Min();
            string reference = $"\"{CartWords.HoldReference}\" + order.{N(o!.Key)}";
            if (refMax > 0 && refMax < 18)
                reference = $"order.{N(o.Key)}.ToString()";
            string holdRef = h.Reference is null ? "" : $", {N(h.Reference)} = reference";
            string ledgerRef = l.Reference is null ? "" : $", {N(l.Reference)} = reference";
            string expires = l.Expires is null ? "" : $", {N(l.Expires)} = expires";
            string numbers = s.Number is null ? "short_.Select(x => x.ToString())" : $"await context.Set<{product}>().Where(x => short_.Contains(x.{N(s.ProductKey)})).Select(x => x.{N(s.Number)}{(s.Number.IsNullable ? " ?? \"\"" : "")}).ToListAsync()";
            // stock per location: from the location with the most available, and the next when one is not enough; each part is a hold of its own
            string at = stock.Place is { } place ? N(place.Level) : "";
            string holdLines = stock.Place is { } held
                ? $$"""
            var left = quantity;
            for (int attempt = 0; left > 0 && attempt < 100; attempt++)
            {
                var best = await context.Set<{{level}}>().AsNoTracking().Where(x => x.{{N(stock.Item)}} == item && x.{{N(stock.OnHand)}} - x.{{N(stock.Reserved)}} > 0)
                    .OrderByDescending(x => x.{{N(stock.OnHand)}} - x.{{N(stock.Reserved)}}).ThenBy(x => x.{{at}}).Select(x => new { Location = x.{{at}}, Available = x.{{N(stock.OnHand)}} - x.{{N(stock.Reserved)}} }).FirstOrDefaultAsync();
                if (best is null)
                    break;
                var location = best.Location;
                var take = Math.Min(left, best.Available);
                if (await context.Set<{{level}}>().Where(x => x.{{N(stock.Item)}} == item && x.{{at}} == location && x.{{N(stock.OnHand)}} - x.{{N(stock.Reserved)}} >= take)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.{{N(stock.Reserved)}}, x => x.{{N(stock.Reserved)}} + take)) == 0)
                    continue;   // another checkout took some of it: look again
                context.Set<{{h.Table.TableName}}>().Add(new {{h.Table.TableName}} { {{N(h.Item)}} = item, {{N(held.Hold)}} = location, {{N(h.Quantity)}} = take, {{N(h.Status)}} = "{{Stock.StockPlan.Held}}", {{N(h.Created)}} = now, {{N(h.Expires)}} = expires{{holdRef}} });
                context.Set<{{l.Table.TableName}}>().Add(new {{l.Table.TableName}} { {{N(l.Item)}} = item, {{N(held.Ledger)}} = location, {{N(l.Kind)}} = "{{Stock.StockPlan.Reservation}}", {{N(l.Quantity)}} = take, {{N(l.Stamp)}} = now{{ledgerRef}}{{expires}} });
                left -= take;
            }
            if (left > 0)
                short_.Add(wanted.Key);
"""
                : $$"""
            if (await context.Set<{{level}}>().Where(x => x.{{N(stock.Item)}} == item && x.{{N(stock.OnHand)}} - x.{{N(stock.Reserved)}} >= quantity)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.{{N(stock.Reserved)}}, x => x.{{N(stock.Reserved)}} + quantity)) == 0)
            {
                short_.Add(wanted.Key);
                continue;
            }
            context.Set<{{h.Table.TableName}}>().Add(new {{h.Table.TableName}} { {{N(h.Item)}} = item, {{N(h.Quantity)}} = quantity, {{N(h.Status)}} = "{{Stock.StockPlan.Held}}", {{N(h.Created)}} = now, {{N(h.Expires)}} = expires{{holdRef}} });
            context.Set<{{l.Table.TableName}}>().Add(new {{l.Table.TableName}} { {{N(l.Item)}} = item, {{N(l.Kind)}} = "{{Stock.StockPlan.Reservation}}", {{N(l.Quantity)}} = quantity, {{N(l.Stamp)}} = now{{ledgerRef}}{{expires}} });
""";
            return $$"""
        // the stock of each product is held for the order; guarded updates in product order, so two checkouts never take the last one
        var now = DateTime.Now;
        var expires = now.AddDays({{project.CartHoldDays}});
        string reference = {{reference}};
        var short_ = new List<{{productType}}>();
        foreach (var wanted in lines.GroupBy(x => x.{{N(s.ItemProduct)}}).OrderBy(g => g.Key))
        {
            var item = ({{itemType}})wanted.Key;
            var quantity = ({{q}})Math.Ceiling(wanted.Sum(x => (decimal)x.{{N(s.Quantity)}}));
{{holdLines}}        }
        if (short_.Count > 0)   // leaving here rolls the order back
            return Results.Problem(statusCode: 409, type: "{{CartWords.ShortStockType}}", title: "{{CartWords.ShortStockTitle}}", detail: "{{CartWords.ShortStock}}" + string.Join(", ", {{numbers}}) + ".");
        await context.SaveChangesAsync();

""";
        }

        // ---- the shapes of the answers ----
        b.Append($$"""
public sealed record CartLineView({{productType}} Product, string Number, string Description, decimal Quantity, decimal UnitPrice, decimal LineTotal, long? Available{{(units is null ? "" : ", string? Unit, decimal? UnitQuantity, decimal? PackPrice")}});

public sealed record CartView({{idType}} Id, {{buyerType}}? Customer, string Status, string? Currency, decimal Total, IReadOnlyList<CartLineView> Lines);

/// <summary> A pasted line, or a line of an order or list, that could not be put in the cart, and why. </summary>
public sealed record CartUnmatched(int Line, string Text, string Reason);

public sealed record CartResult(CartView Cart, IReadOnlyList<CartUnmatched> Unmatched);

public sealed record CartQuantity(decimal Quantity{{(units is null ? "" : ", string? Unit = null")}});

public sealed record CartPaste(string? Text);
{{(guests ? "\n/// <summary> A new anonymous cart and the key that opens it again; only the key's hash is stored. </summary>\npublic sealed record CartGuest(string Session, CartView Cart);\n" : "")}}

/// <summary> The cart routes of {{cart}}: open, read, set and remove a product, quick order{{(o is null ? "" : ", reorder, checkout")}}{{(lists is null ? "" : ", add a saved list")}} and expiry. Generated by API_Cart. </summary>
public static class CartRoutes
{
    public static void Register(WebApplication app)
    {
        app.MapPost("{{route}}/{{CartWords.OpenRoute}}", OpenAsync){{auth}};
        app.MapGet("{{route}}/{id}/{{CartWords.ViewRoute}}", ReadAsync){{open}};
        app.MapPut("{{route}}/{id}/{{CartWords.ProductsRoute}}/{product}", SetProductAsync){{open}};
        app.MapDelete("{{route}}/{id}/{{CartWords.ProductsRoute}}/{product}", RemoveProductAsync){{open}};

""");
        if (s.Makers is not null)
            b.Append($"        app.MapPut(\"{route}/{{id}}/{CartWords.ByMakerRoute}/{{code}}/{{number}}\", SetByMakerAsync){open};\n");
        b.Append($"        app.MapPost(\"{route}/{{id}}/{CartWords.QuickRoute}\", QuickOrderAsync){open};\n");
        if (guests)
        {
            b.Append($"        app.MapPost(\"{route}/{CartWords.GuestRoute}\", OpenGuestAsync){open};\n");
            b.Append($"        app.MapGet(\"{route}/{CartWords.CatalogRoute}\", CatalogAsync){browse};\n");
            b.Append($"        app.MapPost(\"{route}/{{id}}/{CartWords.ClaimRoute}\", ClaimAsync){auth};\n");
        }
        if (person is not null)
            b.Append($"        app.MapGet(\"{route}/{CartWords.MineRoute}\", MineRouteAsync){auth};\n");
        b.Append($"        app.MapGet(\"{route}/{CartWords.ChoicesRoute}\", ChoicesAsync){auth};\n");
        if (o is not null)
        {
            b.Append($"        app.MapPost(\"{route}/{{id}}/{CartWords.ReorderRoute}\", ReorderAsync){auth};\n");
            b.Append($"        app.MapPost(\"{route}/{{id}}/{CartWords.CheckoutRoute}\", CheckoutAsync){auth};\n");
        }
        if (lists is not null)
            b.Append($"        app.MapPost(\"{route}/{{id}}/{CartWords.AddListRoute}\", AddListAsync){auth};\n");
        b.Append($"        app.MapPost(\"{route}/{CartWords.ExpireRoute}\", ExpireAsync){admin};\n");
        if (s.Settles)
            b.Append("        app.Use(SettleAfterOrderAsync);\n");
        if (project.CartSweepMinutes > 0)
            b.Append("        app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(() => SweepAsync(app.Services, app.Lifetime.ApplicationStopping)));\n");
        b.Append("    }\n\n");

        // ---- helpers ----
        b.Append($$"""
    private static IResult Invalid(string detail) => Results.Problem(statusCode: 400, type: "{{CartWords.InvalidType}}", title: "{{CartWords.InvalidTitle}}", detail: detail);
    private static IResult Unknown(string detail) => Results.Problem(statusCode: 404, type: "{{CartWords.UnknownType}}", title: "{{CartWords.UnknownTitle}}", detail: detail);
    private static IResult Closed() => Results.Problem(statusCode: 409, type: "{{CartWords.ClosedType}}", title: "{{CartWords.ClosedTitle}}", detail: "{{CartWords.Closed}}");


""");
        if (owned)
            b.Append("""
    // the owners the caller may see; null for every owner
    private static async Task<int[]?> VisibleAsync(HttpContext http) =>
        (await http.RequestServices.GetRequiredService<IOwnerScope>().VisibleOwnersAsync(http.User, http.RequestAborted))?.ToArray();


""");

        b.Append($$"""
    /// <summary> The cart, when the caller may use it. </summary>
    private static async Task<{{cart}}?> FindAsync({{contextType}} context, HttpContext http, {{idType}} id)
    {{{Scope(s.Owner, s.OwnerThrough)}}
        var found = await {{Visible(s.Owner, $"context.Set<{cart}>()", "visible", s.OwnerThrough)}}.FirstOrDefaultAsync(x => x.{{N(s.Key)}} == id);
{{FindChecks()}}        return found;
    }

    private static bool IsOpen({{cart}} cart) => string.Equals(cart.{{N(s.Status)}}?.Trim(), "{{CartWords.Open}}", StringComparison.OrdinalIgnoreCase);

    private static void Touch({{cart}} cart)
    {
{{(s.Touched is null ? "" : $"        cart.{N(s.Touched)} = {Now(s.Touched)};\n")}}    }


""");

        if (access is not null)
        {
            b.Append(PriceAccessCode.Members(access, contextType));
            if (hides)
                b.Append("    // HiddenPriceText: a caller who may not see prices has no cart\n    private static async ValueTask<object?> NeedPricesAsync(EndpointFilterInvocationContext call, EndpointFilterDelegate next)\n    {\n        var http = call.HttpContext;\n"
                    + (PriceAccessCode.Sees(access).StartsWith("await ", StringComparison.Ordinal) ? $"        var context = http.RequestServices.GetRequiredService<{contextType}>();\n" : "")
                    + $"        return {PriceAccessCode.Sees(access)} ? await next(call) : PriceHidden();\n    }}\n\n\n");
        }

        // ---- today's price ----
        string currencyValue = s.Currency is null ? $"\"{project.CurrencyCode ?? "USD"}\"" : $"(cart.{N(s.Currency)} ?? \"{project.CurrencyCode ?? "USD"}\")";
        string listed = "";
        if (s.Prices is { } p)
            listed = $"        if (await {p.Table.TableName}Shape.FindPriceAsync(context, product, quantity, DateTime.Today, {currencyValue}.Trim().ToUpperInvariant(), {(access?.Group is null ? "null" : $"await BuyerGroupAsync(context, cart.{N(s.Buyer)})")}{(pricesOwned ? ", await VisibleAsync(http)" : "")}) is {{ }} row)\n            return (decimal)row.{N(p.Price)};\n";
        string own = s.Price is null ? "        return null;\n"
            : $"        return await context.Set<{product}>().AsNoTracking().Where(x => x.{N(s.ProductKey)} == product).Select(x => (decimal?)x.{N(s.Price)}).FirstOrDefaultAsync();\n";
        if (units is { } pack)
            b.Append($$"""
    // the unit of a product that a code names: one of the product's own pack levels
    private static async Task<{{unitType}}> UnitOfAsync({{contextType}} context, {{productType}} product, string code)
    {
        string wanted = code.Trim().ToLower();
        return await (from p in context.Set<{{pack.Pack.Table.TableName}}>().AsNoTracking()
                      join u in context.Set<{{pack.Pack.UnitTable.TableName}}>().AsNoTracking() on p.{{N(pack.Pack.Unit)}} equals u.{{N(pack.Pack.UnitKey)}}
                      where p.{{N(pack.Pack.Item)}} == product && u.{{N(pack.Pack.UnitCode)}}.ToLower() == wanted
                      select ({{unitType}})u.{{N(pack.Pack.UnitKey)}}).FirstOrDefaultAsync();
    }


""");
        b.Append($$"""
    /// <summary> Today's price of a product for the quantity{{(s.Prices is null ? "" : " (the price list of the cart's currency, else the product's own price)")}}; null when there is none. </summary>
    private static async Task<decimal?> PriceAsync({{contextType}} context, HttpContext http, {{cart}} cart, {{productType}} product, decimal quantity)
    {
{{listed}}{{own}}    }


""");

        // ---- set one product ----
        // a unit the product has gives the quantity of the base unit, which is what is priced
        string UnitBlock = units is null ? "" : $$"""
        {{unitType}} unitId = null;
        decimal entered = quantity;
        if (!string.IsNullOrWhiteSpace(unit))
        {
            unitId = await UnitOfAsync(context, product, unit);
            if (unitId is null)
                return "{{Units.UnitWords.Unknown}}";
            var probe = new {{item}} { {{N(s.ItemProduct)}} = product, {{N(units.Unit)}} = unitId, {{N(units.Entered)}} = ({{enteredType}})entered };
            if (await {{Units.UnitWriter.LineClass(units)}}.ApplyAsync(context, probe) is { } refusedUnit)
                return refusedUnit.Detail;
            quantity = (decimal)probe.{{N(s.Quantity)}};
        }

""";
        string UnitSet = units is null ? "" : $"        line.{N(units.Unit)} = unitId;\n        line.{N(units.Entered)} = unitId is null ? null : ({enteredType})entered;\n";
        string check = RowShapeWriter.HasSaveCheck(s.Item, project)
            ? $$"""
        if (await {{item}}Shape.CheckSaveAsync(context, line, isNew) is { } refused)
        {
            if (!isNew)
                await context.Entry(line).ReloadAsync();
            return refused is Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult problem ? problem.ProblemDetails.Detail ?? problem.ProblemDetails.Title : "{{CartWords.InvalidTitle}}";
        }

""" : "";
        b.Append($$"""
    /// <summary> Sets the quantity of a product in the cart at today's price, adding the line when the cart has none. Answers why not, or null. </summary>
    private static async Task<string?> PutAsync({{contextType}} context, HttpContext http, {{cart}} cart, {{productType}} product, decimal quantity{{unitParam}})
    {
        if (quantity <= 0)
            return "{{CartWords.QuantityPositive}}";
{{(s.WholeQuantities ? $"        if ({(units is null ? "quantity != decimal.Truncate(quantity)" : "(string.IsNullOrWhiteSpace(unit) && quantity != decimal.Truncate(quantity))")} || quantity > int.MaxValue)\n            return \"{CartWords.QuantityWhole}\";\n" : "")}}        if (!await (await ProductsAsync(context, http)).AnyAsync(x => x.{{N(s.ProductKey)}} == product))
            return "{{CartWords.NoProduct}}";
{{(s.ItemTenant is null ? "" : $"        if (context.CurrentTenantId is null)\n            return \"{CartWords.NeedsTenant}\";\n")}}{{UnitBlock}}        if (await PriceAsync(context, http, cart, product, quantity) is not { } price)
            return "{{CartWords.NoPrice}}";
        var line = await context.Set<{{item}}>().FirstOrDefaultAsync(x => x.{{N(s.ItemCart)}} == cart.{{N(s.Key)}} && x.{{N(s.ItemProduct)}} == product);
        bool isNew = line is null;
        line ??= new {{item}} { {{N(s.ItemCart)}} = cart.{{N(s.Key)}}, {{N(s.ItemProduct)}} = product{{(s.Added is null ? "" : $", {N(s.Added)} = {Now(s.Added)}")}}{{Tenant(s.ItemTenant)}} };
        line.{{N(s.Quantity)}} = ({{qtyType}})quantity;
{{UnitSet}}        line.{{N(s.UnitPrice)}} = ({{priceType}})price;
{{check}}        if (isNew)
            context.Set<{{item}}>().Add(line);
        Touch(cart);
        await context.SaveChangesAsync();
        return null;
    }


""");

        // ---- view ----
        string numberSelect = s.Number is null ? "\"\"" : s.Number.IsNullable ? $"x.{N(s.Number)} ?? \"\"" : $"x.{N(s.Number)}";
        string descriptionSelect = s.Description is null ? "\"\"" : s.Description.IsNullable ? $"x.{N(s.Description)} ?? \"\"" : $"x.{N(s.Description)}";
        string available = "";
        string availableValue = "null";
        if (s.Stock is { } stock)
        {
            available = $"        var stock = await context.Set<{stock.Level.TableName}>().AsNoTracking().Where(x => productIds.Contains(x.{N(stock.Item)}))\n            .Select(x => new {{ x.{N(stock.Item)}, x.{N(stock.OnHand)}, x.{N(stock.Reserved)} }}).ToListAsync();\n";
            availableValue = stock.Place is null
                ? $"stock.Where(x => x.{N(stock.Item)} == line.{N(s.ItemProduct)}).Select(x => (long?)(x.{N(stock.OnHand)} - x.{N(stock.Reserved)})).FirstOrDefault()"
                : $"stock.Any(x => x.{N(stock.Item)} == line.{N(s.ItemProduct)}) ? stock.Where(x => x.{N(stock.Item)} == line.{N(s.ItemProduct)}).Sum(x => (long)(x.{N(stock.OnHand)} - x.{N(stock.Reserved)})) : (long?)null";
        }
        string unitNames = units is null ? "" : $"        var unitIds = lines.Where(x => x.{N(units.Unit)} != null).Select(x => x.{N(units.Unit)}!.Value).Distinct().ToList();\n"
            + $"        var unitCodes = await context.Set<{units.Pack.UnitTable.TableName}>().AsNoTracking().Where(x => unitIds.Contains(x.{N(units.Pack.UnitKey)})).Select(x => new {{ Id = x.{N(units.Pack.UnitKey)}, Code = x.{N(units.Pack.UnitCode)} }}).ToDictionaryAsync(x => x.Id, x => x.Code);\n";
        string unitValues = units is null ? "" : $", line.{N(units.Unit)} is {{ }} unitId ? unitCodes.GetValueOrDefault(unitId) : null, (decimal?)line.{N(units.Entered)}, {(units.PerUnit is null ? "null" : $"(decimal?)line.{N(units.PerUnit)}")}";
        b.Append($$"""
    private static async Task<CartView> ViewAsync({{contextType}} context, {{cart}} cart)
    {
        var lines = await context.Set<{{item}}>().AsNoTracking().Where(x => x.{{N(s.ItemCart)}} == cart.{{N(s.Key)}}).OrderBy(x => x.{{N(s.ItemKey)}}).ToListAsync();
        var productIds = lines.Select(x => x.{{N(s.ItemProduct)}}).ToList();
        var products = await context.Set<{{product}}>().AsNoTracking().Where(x => productIds.Contains(x.{{N(s.ProductKey)}}))
            .Select(x => new { Id = x.{{N(s.ProductKey)}}, Number = {{numberSelect}}, Description = {{descriptionSelect}} }).ToDictionaryAsync(x => x.Id);
{{available}}{{unitNames}}        var views = lines.Select(line =>
        {
            decimal quantity = (decimal)line.{{N(s.Quantity)}}, price = (decimal)line.{{N(s.UnitPrice)}};
            products.TryGetValue(line.{{N(s.ItemProduct)}}, out var named);
            return new CartLineView(line.{{N(s.ItemProduct)}}, named?.Number ?? "", named?.Description ?? "", quantity, price, quantity * price, {{availableValue}}{{unitValues}});
        }).ToList();
        return new CartView(cart.{{N(s.Key)}}, cart.{{N(s.Buyer)}}, (cart.{{N(s.Status)}} ?? "").Trim(), {{(s.Currency is null ? "null" : $"cart.{N(s.Currency)}?.Trim()")}}, views.Sum(x => x.LineTotal), views);
    }


""");

        // ---- open, read, set, remove ----
        string ownerValue = "";
        string ownerSet = "";
        if (s.Owner is { } cartOwner)
        {
            ownerValue = "        if (!int.TryParse(http.User.FindFirst(AuthNames.OwnerClaim)?.Value, out int owner))\n            return Invalid(\"Your sign-in names no owner.\");\n";
            ownerSet = $", {N(cartOwner)} = owner";
        }
        string currencyParam = s.Currency is null ? "" : ", [FromQuery] string? currency";
        string currencySet = s.Currency is null ? "" : $", {N(s.Currency)} = string.IsNullOrWhiteSpace(currency) ? \"{project.CurrencyCode ?? "USD"}\" : currency.Trim().ToUpperInvariant()";
        string sameCurrency = "";
        b.Append($$"""
    /// <summary> The open cart of a customer, made when there is none. </summary>
    private static async Task<IResult> OpenAsync({{contextType}} context, HttpContext http, [FromQuery(Name = "{{CartWords.BuyerQuery}}")] {{s.BuyerKey.CSharpBase()}}? customer{{currencyParam}})
    {
{{MineLines()}}        if (customer is not { } buyer)
            return Invalid("{{CartWords.NeedsBuyer}}");
{{(s.OwnerThrough is null ? "" : "        int[]? visible = await VisibleAsync(http);\n")}}        if (!await {{Visible(s.OwnerThrough?.Owner, $"context.Set<{s.BuyerTable.TableName}>()", "visible")}}.AnyAsync(x => x.{{N(s.BuyerKey)}} == buyer))
            return Unknown("{{CartWords.NoBuyer}}");{{(s.Tenant is null ? "" : $"\n        if (context.CurrentTenantId is null)\n            return Invalid(\"{CartWords.NeedsTenant}\");")}}{{sameCurrency}}{{Scope(s.Owner)}}
        var cart = await {{Visible(s.Owner, $"context.Set<{cart}>()", "visible", s.OwnerThrough)}}.Where(x => x.{{N(s.Buyer)}} == buyer && x.{{N(s.Status)}} == "{{CartWords.Open}}").OrderByDescending(x => x.{{N(s.Key)}}).FirstOrDefaultAsync();
        if (cart is null)
        {
{{ownerValue}}            cart = new {{cart}} { {{N(s.Buyer)}} = buyer, {{N(s.Status)}} = "{{CartWords.Open}}"{{currencySet}}{{(s.Created is null ? "" : $", {N(s.Created)} = {Now(s.Created)}")}}{{(s.Touched is null || s.Touched == s.Created ? "" : $", {N(s.Touched)} = {Now(s.Touched)}")}}{{ownerSet}}{{Tenant(s.Tenant)}} };
            context.Set<{{cart}}>().Add(cart);
            await context.SaveChangesAsync();
        }
        return Results.Ok(await ViewAsync(context, cart));
    }

    private static async Task<IResult> ReadAsync({{contextType}} context, HttpContext http, {{idType}} id) =>
        await FindAsync(context, http, id) is { } cart ? Results.Ok(await ViewAsync(context, cart)) : Unknown("{{CartWords.NoCart}}");

    private static async Task<IResult> SetProductAsync({{contextType}} context, HttpContext http, {{idType}} id, {{productType}} product, CartQuantity body)
    {
        if (await FindAsync(context, http, id) is not { } cart)
            return Unknown("{{CartWords.NoCart}}");
        if (!IsOpen(cart))
            return Closed();
        if (await PutAsync(context, http, cart, product, body.Quantity{{(units is null ? "" : ", body.Unit")}}) is { } why)
            return why == "{{CartWords.NoProduct}}" ? Unknown(why) : Invalid(why);
        return Results.Ok(await ViewAsync(context, cart));
    }

    private static async Task<IResult> RemoveProductAsync({{contextType}} context, HttpContext http, {{idType}} id, {{productType}} product)
    {
        if (await FindAsync(context, http, id) is not { } cart)
            return Unknown("{{CartWords.NoCart}}");
        if (!IsOpen(cart))
            return Closed();
        var line = await context.Set<{{item}}>().FirstOrDefaultAsync(x => x.{{N(s.ItemCart)}} == cart.{{N(s.Key)}} && x.{{N(s.ItemProduct)}} == product);
        if (line is not null)
        {
            context.Set<{{item}}>().Remove(line);
            Touch(cart);
            await context.SaveChangesAsync();
        }
        return Results.Ok(await ViewAsync(context, cart));
    }


""");

        // ---- numbers ----
        var main = s.Number is not null && s.MatchColumns.Contains(s.Number) ? s.Number : s.MatchColumns[0];
        var others = s.MatchColumns.Where(c => c != main).ToList();
        var other = new System.Text.StringBuilder();
        if (others.Count > 0)
            other.Append($"        if (found.Count == 0)\n            found = await products.Where(x => {string.Join(" || ", others.Select(c => NullSafe(c, "x")))}).Select(x => x.{N(s.ProductKey)}).Take(2).ToListAsync();\n");
        if (s.Makers is { Numbers: not null } numbers)
            other.Append($"        if (found.Count == 0)\n            found = await context.Set<{numbers.Numbers.TableName}>().AsNoTracking().Where(x => x.{N(numbers.Value!)}.ToLower() == wanted && products.Any(p => p.{N(s.ProductKey)} == x.{N(numbers.Link!)})).Select(x => x.{N(numbers.Link!)}).Distinct().Take(2).ToListAsync();\n");
        b.Append($$"""
    // the products a number names: its own number first, then the other numbers a product is known by
    private static async Task<List<{{productType}}>> MatchAsync({{contextType}} context, HttpContext http, string number)
    {
        string wanted = number.Trim().ToLower();
        var products = await ProductsAsync(context, http);
        var found = await products.Where(x => {{NullSafe(main, "x")}}).Select(x => x.{{N(s.ProductKey)}}).Take(2).ToListAsync();
{{other}}        return found;
    }


""");
        if (s.Makers is { } maker)
            b.Append($$"""
    private static async Task<IResult> SetByMakerAsync({{contextType}} context, HttpContext http, {{idType}} id, string code, string number, CartQuantity body)
    {
        string wantedCode = code.Trim().ToLower(), wanted = number.Trim().ToLower();
        var found = await (await ProductsAsync(context, http)).Where(x => x.{{N(maker.Maker)}}.ToLower() == wantedCode && x.{{N(maker.Number)}}.ToLower() == wanted).Select(x => x.{{N(s.ProductKey)}}).Take(2).ToListAsync();
        return found.Count == 1 ? await SetProductAsync(context, http, id, found[0], body) : Unknown("{{CartWords.NoProduct}}");
    }


""");

        // ---- quick order, reorder, list ----
        // lines of one product that name different units cannot be added together
        string mixed = units is null ? "" : $"            if (group.Select(x => x.Unit?.Trim().ToLower()).Distinct().Count() > 1)\n            {{\n                unmatched.AddRange(group.Select(x => new CartUnmatched(x.Line, x.Text, \"{CartWords.MixedUnits}\")));\n                continue;\n            }}\n";
        b.Append($$"""
    private static async Task<IResult> QuickOrderAsync({{contextType}} context, HttpContext http, {{idType}} id, CartPaste body)
    {
        if (await FindAsync(context, http, id) is not { } cart)
            return Unknown("{{CartWords.NoCart}}");
        if (!IsOpen(cart))
            return Closed();
        var lines = Parse(body.Text);
        if (lines.Count > {{CartWords.PasteLimit}})
            return Invalid("{{CartWords.TooMany}}");
        var unmatched = new List<CartUnmatched>();
        var wanted = new List<{{wantedType}}>();
        foreach (var (line, text, number, quantity{{(units is null ? "" : ", unit")}}) in lines)
        {
            if (quantity is not { } asked)
            {
                unmatched.Add(new(line, text, "{{CartWords.NoQuantity}}"));
                continue;
            }
            var found = await MatchAsync(context, http, number);
            if (found.Count != 1)
                unmatched.Add(new(line, text, found.Count == 0 ? "{{CartWords.NoMatch}}" : "{{CartWords.ManyMatches}}"));
            else
                wanted.Add((line, text, found[0], asked{{(units is null ? "" : ", unit")}}));
        }
        await PutAllAsync(context, http, cart, wanted, unmatched);
        return Results.Ok(new CartResult(await ViewAsync(context, cart), unmatched.OrderBy(x => x.Line).ToList()));
    }

    // lines of one product are added together, then the product is set once
    private static async Task PutAllAsync({{contextType}} context, HttpContext http, {{cart}} cart, List<{{wantedType}}> wanted, List<CartUnmatched> unmatched)
    {
        foreach (var group in wanted.GroupBy(x => x.Product))
        {
{{mixed}}            if (await PutAsync(context, http, cart, group.Key, group.Sum(x => x.Quantity){{(units is null ? "" : ", group.First().Unit")}}) is { } why)
                unmatched.AddRange(group.Select(x => new CartUnmatched(x.Line, x.Text, why)));
        }
    }

{{ParseCode(units is not null)}}

""");

        // ---- choices ----
        string orderChoices = "new object[0]";
        string orderQuery = "";
        if (o is not null)
        {
            string date = o.PlacedOn is null ? "(object?)null" : $"x.{N(o.PlacedOn)}";
            string total = o.Total is null ? "(object?)null" : $"x.{N(o.Total)}";
            orderQuery = $"        var orders = await {Visible(o.Owner, $"context.Set<{o.Table.TableName}>().AsNoTracking()", "visible", o.Through)}.Where(x => x.{N(o.Buyer)} == buyer).OrderByDescending(x => x.{N(o.Key)}).Take(50)\n            .Select(x => new {{ id = x.{N(o.Key)}, placedOn = {date}, total = {total} }}).ToListAsync();\n";
            orderChoices = "orders";
        }
        string listQuery = "";
        string listChoices = "new object[0]";
        if (lists is not null)
        {
            listQuery = $"        var lists = await {Visible(lists.Owner, $"context.Set<{lists.List.TableName}>().AsNoTracking()", "visible", lists.Through)}.Where(x => x.{N(lists.Buyer)} == buyer).OrderBy(x => x.{N(lists.Name)})\n            .Select(x => new {{ id = x.{N(lists.Key)}, name = x.{N(lists.Name)}, lines = context.Set<{lists.Item.TableName}>().Count(i => i.{N(lists.ItemList)} == x.{N(lists.Key)}) }}).ToListAsync();\n";
            listChoices = "lists";
        }
        bool choicesLimited = o?.Owner is not null || lists?.Owner is not null || o?.Through is not null || lists?.Through is not null;
        string choiceScope = choicesLimited ? "        int[]? visible = await VisibleAsync(http);\n" : "";
        string choiceHttp = choicesLimited || person is not null ? ", HttpContext http" : "";
        b.Append($$"""
    /// <summary> What a customer's cart can be filled from: the orders and the saved lists. </summary>
    private static async Task<IResult> ChoicesAsync({{contextType}} context{{choiceHttp}}, [FromQuery(Name = "{{CartWords.BuyerQuery}}")] {{s.BuyerKey.CSharpBase()}}? customer)
    {
{{MineLines()}}        if (customer is not { } buyer)
            return Invalid("{{CartWords.NeedsBuyer}}");
{{choiceScope}}{{orderQuery}}{{listQuery}}        return Results.Ok(new { orders = {{orderChoices}}, lists = {{listChoices}} });
    }


""");

        string NamedLines(string table, ColumnModel link, ColumnModel productColumn, ColumnModel quantity, ColumnModel key, string owner, Units.UnitLineShape? lineUnits = null) => $$"""
        var rows = await context.Set<{{table}}>().AsNoTracking().Where(x => x.{{N(link)}} == {{owner}}).OrderBy(x => x.{{N(key)}}).Select(x => new { x.{{N(productColumn)}}, x.{{N(quantity)}}{{(units is null || lineUnits is null ? "" : $", x.{N(lineUnits.Unit)}, x.{N(lineUnits.Entered)}")}} }).ToListAsync();
        var ids = rows.Select(x => x.{{N(productColumn)}}).ToList();
        var names = await context.Set<{{product}}>().AsNoTracking().Where(x => ids.Contains(x.{{N(s.ProductKey)}})).Select(x => new { Id = x.{{N(s.ProductKey)}}, Number = {{numberSelect}} }).ToDictionaryAsync(x => x.Id, x => x.Number);
{{(units is null || lineUnits is null ? "" : $"        var unitIds = rows.Where(x => x.{N(lineUnits.Unit)} != null).Select(x => x.{N(lineUnits.Unit)}!.Value).Distinct().ToList();\n        var unitCodes = await context.Set<{units.Pack.UnitTable.TableName}>().AsNoTracking().Where(x => unitIds.Contains(x.{N(units.Pack.UnitKey)})).Select(x => new {{ Id = x.{N(units.Pack.UnitKey)}, Code = x.{N(units.Pack.UnitCode)} }}).ToDictionaryAsync(x => x.Id, x => x.Code);\n")}}        var wanted = rows.Select((x, i) => (Line: i + 1, Text: names.GetValueOrDefault(x.{{N(productColumn)}}) ?? "", Product: x.{{N(productColumn)}}{{(productColumn.IsNullable ? ".GetValueOrDefault()" : "")}}, {{(units is null || lineUnits is null ? $"Quantity: (decimal)x.{N(quantity)}{(units is null ? "" : ", Unit: (string?)null")}" : $"Quantity: x.{N(lineUnits.Unit)} != null && x.{N(lineUnits.Entered)} != null ? (decimal)x.{N(lineUnits.Entered)}!.Value : (decimal)x.{N(quantity)}, Unit: x.{N(lineUnits.Unit)} is {{ }} unit ? unitCodes.GetValueOrDefault(unit) : null")}})).ToList();
        var unmatched = new List<CartUnmatched>();
        await PutAllAsync(context, http, cart, wanted, unmatched);
        return Results.Ok(new CartResult(await ViewAsync(context, cart), unmatched.OrderBy(x => x.Line).ToList()));
""";

        if (o is not null)
            b.Append($$"""
    /// <summary> Puts the products of an earlier order of the cart's customer in the cart, at today's price. </summary>
    private static async Task<IResult> ReorderAsync({{contextType}} context, HttpContext http, {{idType}} id, [FromQuery(Name = "order")] {{o.Key.CSharpBase()}}? order)
    {
        if (await FindAsync(context, http, id) is not { } cart)
            return Unknown("{{CartWords.NoCart}}");
        if (!IsOpen(cart))
            return Closed();{{NeedsOwnBuyer()}}{{Scope(o.Owner, o.Through)}}
        if (order is not { } from || !await {{Visible(o.Owner, $"context.Set<{o.Table.TableName}>()", "visible", o.Through)}}.AnyAsync(x => x.{{N(o.Key)}} == from && x.{{N(o.Buyer)}} == cart.{{N(s.Buyer)}}{{(s.Buyer.IsNullable && !o.Buyer.IsNullable ? ".GetValueOrDefault()" : "")}}))
            return Unknown("{{CartWords.NoOrder}}");
{{NamedLines(o.Line.TableName, o.LineOrder, o.LineProduct, o.LineQuantity, o.LineKey, "from", o.Units)}}
    }


""");
        if (lists is not null)
            b.Append($$"""
    /// <summary> Puts every product of a saved list of the cart's customer in the cart, at today's price. </summary>
    private static async Task<IResult> AddListAsync({{contextType}} context, HttpContext http, {{idType}} id, [FromQuery(Name = "list")] {{lists.Key.CSharpBase()}}? list)
    {
        if (await FindAsync(context, http, id) is not { } cart)
            return Unknown("{{CartWords.NoCart}}");
        if (!IsOpen(cart))
            return Closed();{{NeedsOwnBuyer()}}{{Scope(lists.Owner, lists.Through)}}
        if (list is not { } from || !await {{Visible(lists.Owner, $"context.Set<{lists.List.TableName}>()", "visible", lists.Through)}}.AnyAsync(x => x.{{N(lists.Key)}} == from && x.{{N(lists.Buyer)}} == cart.{{N(s.Buyer)}}{{(s.Buyer.IsNullable && !lists.Buyer.IsNullable ? ".GetValueOrDefault()" : "")}}))
            return Unknown("{{CartWords.NoList}}");
{{NamedLines(lists.Item.TableName, lists.ItemList, lists.ItemProduct, lists.Quantity, lists.ItemKey, "from", lists.Units)}}
    }


""");

        // ---- checkout ----
        if (o is not null)
        {
            var orderSet = new List<string> { $"{N(o.Buyer)} = cart.{N(s.Buyer)}{(s.Buyer.IsNullable && !o.Buyer.IsNullable ? ".GetValueOrDefault()" : "")}" };
            if (o.Status is not null)
                orderSet.Add($"{N(o.Status)} = \"{o.PlacedStatus}\"");
            if (o.Currency is not null)
                orderSet.Add($"{N(o.Currency)} = {currencyValue}");
            if (o.PlacedOn is not null)
                orderSet.Add($"{N(o.PlacedOn)} = {Now(o.PlacedOn)}");
            if (o.Total is not null)
                orderSet.Add($"{N(o.Total)} = ({o.Total.CSharpBase()})lines.Sum(x => (decimal)x.{N(s.Quantity)} * (decimal)x.{N(s.UnitPrice)})");
            if (o.Owner is not null && s.Owner is not null)
                orderSet.Add($"{N(o.Owner)} = cart.{N(s.Owner)}");
            var lineSet = new List<string>
            {
                $"{N(o.LineOrder)} = order.{N(o.Key)}", $"{N(o.LineProduct)} = line.{N(s.ItemProduct)}",
                $"{N(o.LineQuantity)} = ({o.LineQuantity.CSharpBase()})line.{N(s.Quantity)}", $"{N(o.LinePrice)} = ({o.LinePrice.CSharpBase()})line.{N(s.UnitPrice)}"
            };
            if (units is not null && o.Units is { } orderUnits)
            {
                lineSet.Add($"{N(orderUnits.Unit)} = ({Nullable(orderUnits.Unit.CSharpBase())})line.{N(units.Unit)}");
                lineSet.Add($"{N(orderUnits.Entered)} = ({Nullable(orderUnits.Entered.CSharpBase())})line.{N(units.Entered)}");
            }
            if (o.Tenant is not null)
                orderSet.Add($"{N(o.Tenant)} = context.CurrentTenantId!.Value");
            if (o.LineTenant is not null)
                lineSet.Add($"{N(o.LineTenant)} = context.CurrentTenantId!.Value");
            lineSet.AddRange(o.Copies.Select(c => $"{N(c.Target)} = from.{N(c.Source)}{(c.Source.IsNullable && !c.Target.IsNullable && c.Target.IsStringColumn ? " ?? \"\"" : "")}"));
            string from = o.Copies.Count == 0 ? "" : $"            var from = await context.Set<{product}>().AsNoTracking().FirstAsync(x => x.{N(s.ProductKey)} == line.{N(s.ItemProduct)});\n";
            string lineCheck = RowShapeWriter.HasSaveCheck(o.Line, project)
                ? $"            if (await {o.Line.TableName}Shape.CheckSaveAsync(context, row, true) is {{ }} refused)\n                return refused;\n" : "";
            string cartCheck = RowShapeWriter.HasSaveCheck(s.Item, project)
                ? $"        foreach (var line in lines)\n        {{\n            if (await {item}Shape.CheckSaveAsync(context, line, true) is {{ }} refusedLine)\n                return refusedLine;\n        }}\n" : "";
            string link = s.Order is null ? "" : $".SetProperty(x => x.{N(s.Order)}, order.{N(o.Key)})";
            b.Append($$"""
    /// <summary> Turns the cart into an order and its lines in one transaction and marks it converted. A price that changed since a product was added is written to the cart and answered 409, so the buyer sees it first. </summary>
    private static async Task<IResult> CheckoutAsync({{contextType}} context, HttpContext http, {{idType}} id)
    {
        if (await FindAsync(context, http, id) is not { } cart)
            return Unknown("{{CartWords.NoCart}}");
        if (!IsOpen(cart))
            return Closed();{{NeedsOwnBuyer()}}
        var lines = await context.Set<{{item}}>().Where(x => x.{{N(s.ItemCart)}} == id).OrderBy(x => x.{{N(s.ItemKey)}}).ToListAsync();
        if (lines.Count == 0)
            return Results.Problem(statusCode: 400, type: "{{CartWords.EmptyType}}", title: "{{CartWords.EmptyTitle}}", detail: "{{CartWords.Empty}}");
        bool changed = false;
        foreach (var line in lines)
        {
{{(s.ProductOwner is null && s.ProductThrough is null ? "" : $"            if (!await (await ProductsAsync(context, http)).AnyAsync(x => x.{N(s.ProductKey)} == line.{N(s.ItemProduct)}))\n                return Invalid(\"{CartWords.NoProduct}\");\n")}}            if (await PriceAsync(context, http, cart, line.{{N(s.ItemProduct)}}, (decimal)line.{{N(s.Quantity)}}) is not { } price)
                return Invalid("{{CartWords.NoPrice}}");
            if ((decimal)line.{{N(s.UnitPrice)}} != price)
            {
                line.{{N(s.UnitPrice)}} = ({{priceType}})price;
                changed = true;
            }
        }
        if (changed)
        {
            Touch(cart);
            await context.SaveChangesAsync();
            return Results.Problem(statusCode: 409, type: "{{CartWords.PriceChangedType}}", title: "{{CartWords.PriceChangedTitle}}", detail: "{{CartWords.PriceChanged}}");
        }
{{cartCheck}}{{(o.Tenant is null && o.LineTenant is null ? "" : $"        if (context.CurrentTenantId is null)\n            return Invalid(\"{CartWords.NeedsTenant}\");\n")}}{{ExpireHolds()}}        await using var transaction = await context.Database.BeginTransactionAsync();
        // the guarded update comes first, so two checkouts of one cart make one order
        if (await context.Set<{{cart}}>().Where(x => x.{{N(s.Key)}} == id && x.{{N(s.Status)}} == "{{CartWords.Open}}").ExecuteUpdateAsync(set => set.SetProperty(x => x.{{N(s.Status)}}, "{{CartWords.Converted}}")) == 0)
            return Closed();
        var order = new {{o.Table.TableName}} { {{string.Join(", ", orderSet)}} };
        context.Set<{{o.Table.TableName}}>().Add(order);
        await context.SaveChangesAsync();
        foreach (var line in lines)
        {
{{from}}            var row = new {{o.Line.TableName}} { {{string.Join(", ", lineSet)}} };
{{lineCheck}}            context.Set<{{o.Line.TableName}}>().Add(row);
            await context.SaveChangesAsync();
        }
{{(link.Length == 0 ? "" : $"        await context.Set<{cart}>().Where(x => x.{N(s.Key)} == id).ExecuteUpdateAsync(set => set{link});\n")}}{{HoldStock()}}        await transaction.CommitAsync();
        return Results.Ok(new { order = order.{{N(o.Key)}} });
    }


""");
        }

        // ---- expiry ----
        var stamp = s.Touched ?? s.Created;
        string days = project.CartExpiryDays.ToString();
        string settled = s.Settles ? ", settled = await SettleAsync(context)" : "";
        string body = stamp is null
            ? $"        return Results.Ok(new {{ abandoned = 0{settled} }});   // the cart has no time to age by\n"
            : $$"""
        var before = {{Now(stamp)}}.AddDays(-(days is > 0 ? days.Value : {{days}}));
        int abandoned = await context.Set<{{cart}}>().Where(x => x.{{N(s.Status)}} == "{{CartWords.Open}}" && x.{{N(stamp)}} < before)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.{{N(s.Status)}}, "{{CartWords.Abandoned}}"));
{{(s.Archive is null ? $"        return Results.Ok(new {{ abandoned{settled} }});\n" : $"        return Results.Ok(new {{ abandoned, archived = await ArchiveAsync(context){settled} }});\n")}}
""";
        b.Append($$"""
    /// <summary> Marks the open carts nobody touched for {{days}} days (CartExpiryDays, or days=) as abandoned. </summary>
    private static async Task<IResult> ExpireAsync({{contextType}} context, [FromQuery] int? days)
    {
{{body}}    }
{{ArchiveCode()}}{{SettleCode()}}{{SweepCode()}}{{ProductsCode()}}{{PersonCode()}}{{GuestCode()}}}

""");
        return b.ToString();
    }
}
