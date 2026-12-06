namespace CodeGenNew.Core.Cart;

/// <summary> The C# of the access request (<see cref="AccessRequestShape"/>) and the credit application download, written into the cart routes class:
/// <c>POST access-request</c> (anyone, limited), <c>POST access-request/{id}/approve</c> and <c>/refuse</c> (administrators) and <c>GET credit-application</c> (anyone). </summary>
public static class AccessRequestWriter
{
    public static string Records(AccessRequestShape a) =>
        "/// <summary> What an approval or a refusal did: the new customer and person, and the token with which the person sets a password (when the project has a password reset token table). </summary>\n"
        + "public sealed record AccessRequestDecision(string Status, long? Customer, long? User, string? Token);\n\n";

    public static string MapLines(AccessRequestShape a, string admin, string contextType) =>
        $"        app.MapPost(\"{AccessRequestWords.Path}\", RequestAccessAsync).AllowAnonymous().AddEndpointFilter(LimitRequestAsync);\n"
        + $"        app.MapPost(\"{AccessRequestWords.Path}/{{id}}/{AccessRequestWords.ApproveRoute}\", ({contextType} context, {a.Key.CSharpBase()} id) => DecideAccessAsync(context, id, true)){admin};\n"
        + $"        app.MapPost(\"{AccessRequestWords.Path}/{{id}}/{AccessRequestWords.RefuseRoute}\", ({contextType} context, {a.Key.CSharpBase()} id) => DecideAccessAsync(context, id, false)){admin};\n";

    public static string CreditMapLine(CreditApplicationShape c, string contextType, bool auth) =>
        $"        app.MapGet(\"{AccessRequestWords.CreditPath}\", ({contextType} context, HttpContext http) => {c.Asset.Table.TableName}Shape.DownloadAsync(context, http, {c.KeyText})){(auth ? ".AllowAnonymous()" : "")};\n";

    public static string Code(AccessRequestShape a, string contextType, ProjectSettings project)
    {
        string N(ColumnModel c) => c.CSharpName();
        string applicant = a.Table.TableName, buyer = a.BuyerTable.TableName, user = a.User.Table.TableName;
        string keyType = a.Key.CSharpBase();
        var boxes = a.Boxes;
        var reads = string.Concat(boxes.Select(b => $"        string? {Var(b)} = Read(\"{b.Json}\");\n"));
        string missing = string.Join(" || ", boxes.Where(b => b.Required).Select(b => $"{Var(b)} is null"));
        string tooLong = string.Concat(boxes.Where(b => b.Max > 0).Select(b => $"        if ({Var(b)} is {{ Length: > {b.Max} }})\n            return Results.Problem(statusCode: 400, type: \"{AccessRequestWords.InvalidType}\", title: \"{AccessRequestWords.InvalidTitle}\", detail: \"{AccessRequestWords.TooLong(b.Label, b.Max)}\");\n"));
        string Assign(AccessRequestField b) => $"{N(b.Column)} = {Var(b)}{(b.Column.IsNullable ? "" : "!")}";
        string fill = string.Join(", ", boxes.Select(Assign));

        string buyerSet = string.Join(", ", new[]
        {
            a.BuyerName is null ? null : $"{N(a.BuyerName)} = request.{N(a.Name)}{(a.BuyerName.IsNullable ? "" : "!")}",
            a.BuyerEmail is null ? null : $"{N(a.BuyerEmail)} = request.{N(a.Email)}{(a.BuyerEmail.IsNullable ? "" : "!")}",
        }.OfType<string>());
        string buyerObject = buyerSet.Length == 0 ? $"new {buyer}()" : $"new {buyer} {{ {buyerSet} }}";
        string linkSet = a.UserBuyer is null ? "" : $", {N(a.UserBuyer)} = ({a.UserBuyer.CSharpBase()})customer.{N(a.BuyerKey)}";
        string tokenCode = "";
        string tokenValue = "null";
        if (a.Link is { } link)
        {
            var t = link.Token;
            string expiry = t.Expiry.CSharpBase() == "DateTimeOffset" ? "DateTimeOffset.Now" : "DateTime.Now";
            string ends = string.Concat(t.Ends.Where(e => e.IsBooleanColumn).Select(e => $", {N(e)} = false"));
            tokenCode = $$"""
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        context.Set<{{t.Table.TableName}}>().Add(new {{t.Table.TableName}} { {{N(t.Hash)}} = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token))).ToLowerInvariant(), {{N(t.Expiry)}} = {{expiry}}.AddDays({{AccessRequestWords.LinkDays}}), {{N(t.Person!)}} = ({{t.Person!.CSharpBase()}})person.{{N(a.UserKey)}}{{ends}} });
        await context.SaveChangesAsync();

""";
            tokenValue = "token";
        }
        return $$"""

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long Minute, int Count)> RequestVisits = new();

    // one address sends at most {{project.CartVisitorPerMinute}} access requests a minute (CartVisitorPerMinute); the count is of this instance
    private static async ValueTask<object?> LimitRequestAsync(EndpointFilterInvocationContext call, EndpointFilterDelegate next)
    {
        long minute = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute;
        if (RequestVisits.Count > 10000)
            RequestVisits.Clear();
        var seen = RequestVisits.AddOrUpdate(call.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", _ => (minute, 1), (_, old) => old.Minute == minute ? (minute, old.Count + 1) : (minute, 1));
        if (seen.Count > {{project.CartVisitorPerMinute}})
            return Results.Problem(statusCode: 429, type: "{{CartWords.BusyType}}", title: "{{CartWords.BusyTitle}}", detail: "{{CartWords.Busy}}");
        return await next(call);
    }

    /// <summary> A person asks for access: a row of {{applicant}} with the status {{AccessRequestWords.Pending}}. Nobody is signed in. </summary>
    private static async Task<IResult> RequestAccessAsync({{contextType}} context, [FromBody] Dictionary<string, string?>? body)
    {
        string? Read(string name) => body is not null && body.TryGetValue(name, out string? value) && value?.Trim() is { Length: > 0 } text ? text : null;
{{reads}}        if ({{missing}})
            return Results.Problem(statusCode: 400, type: "{{AccessRequestWords.InvalidType}}", title: "{{AccessRequestWords.InvalidTitle}}", detail: "{{AccessRequestWords.Required}}");
        if (!{{Var(boxes[1])}}!.Contains('@'))
            return Results.Problem(statusCode: 400, type: "{{AccessRequestWords.InvalidType}}", title: "{{AccessRequestWords.InvalidTitle}}", detail: "{{AccessRequestWords.BadEmail}}");
{{tooLong}}        context.Set<{{applicant}}>().Add(new {{applicant}} { {{fill}}, {{N(a.Status)}} = "{{AccessRequestWords.Pending}}" });
        await context.SaveChangesAsync();
        return Results.Json(new { message = "{{AccessRequestWords.Received}}" }, statusCode: 201);
    }

    /// <summary> An administrator approves or refuses a request. Approving makes the customer and the person (with no password) and, with a password reset token table, a token for the person to set one. </summary>
    private static async Task<IResult> DecideAccessAsync({{contextType}} context, {{keyType}} id, bool approve)
    {
        var request = await context.Set<{{applicant}}>().FirstOrDefaultAsync(x => x.{{N(a.Key)}} == id);
        if (request is null)
            return Results.Problem(statusCode: 404, type: "{{AccessRequestWords.UnknownType}}", title: "{{AccessRequestWords.UnknownTitle}}", detail: "{{AccessRequestWords.Unknown}}");
        if (!string.Equals(request.{{N(a.Status)}}?.Trim(), "{{AccessRequestWords.Pending}}", StringComparison.OrdinalIgnoreCase))
            return Results.Problem(statusCode: 409, type: "{{AccessRequestWords.DecidedType}}", title: "{{AccessRequestWords.DecidedTitle}}", detail: "{{AccessRequestWords.Decided}}");
        if (!approve)
        {
            request.{{N(a.Status)}} = "{{AccessRequestWords.Refused}}";
            await context.SaveChangesAsync();
            return Results.Ok(new AccessRequestDecision("{{AccessRequestWords.Refused}}", null, null, null));
        }
        string login = request.{{N(a.Email)}}!.Trim();
        string lowered = login.ToLower();
        if (await context.Set<{{user}}>().AsNoTracking().AnyAsync(x => x.{{N(a.User.UserName)}}.ToLower() == lowered))
            return Results.Problem(statusCode: 409, type: "{{AccessRequestWords.TakenType}}", title: "{{AccessRequestWords.TakenTitle}}", detail: "{{AccessRequestWords.Taken}}");
        await using var step = await context.Database.BeginTransactionAsync();
        var customer = {{buyerObject}};
        context.Set<{{buyer}}>().Add(customer);
        await context.SaveChangesAsync();
        var person = new {{user}} { {{N(a.User.UserName)}} = login, {{N(a.User.PasswordHash)}} = "{{AccessRequestWords.NoPassword}}"{{linkSet}} };
        context.Set<{{user}}>().Add(person);
        await context.SaveChangesAsync();
{{tokenCode}}        request.{{N(a.Status)}} = "{{AccessRequestWords.Approved}}";
        await context.SaveChangesAsync();
        await step.CommitAsync();
        return Results.Ok(new AccessRequestDecision("{{AccessRequestWords.Approved}}", customer.{{N(a.BuyerKey)}}, person.{{N(a.UserKey)}}, {{tokenValue}}));
    }

""";
    }

    private static string Var(AccessRequestField b) => "box" + char.ToUpperInvariant(b.Json[0]) + b.Json[1..];
}
