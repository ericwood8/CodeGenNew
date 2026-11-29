using System.Text;

namespace CodeGenNew.Core.Manufacturer;

/// <summary> The C# (ASP.NET) of <c>ManufacturerNumberTables</c> inside the product table's shape class: the unique rule, <c>GET by-number</c> and <c>GET by-manufacturer/{code}/{number}</c>. </summary>
public static class ManufacturerNumberWriter
{
    /// <summary> The members of <c>&lt;Table&gt;Shape</c>. </summary>
    public static string Code(ManufacturerNumberShape shape, string contextType, string route)
    {
        string t = shape.Product.TableName, maker = shape.Maker.CSharpName(), number = shape.Number.CSharpName(), key = shape.Key.CSharpName();
        var any = new StringBuilder($"p.{number}.ToLower() == wanted");
        var old = new StringBuilder();
        foreach (var other in shape.Others)
        {
            string name = other.CSharpName();
            string match = other.IsNullable ? $"(p.{name} != null && p.{name}.ToLower() == wanted)" : $"p.{name}.ToLower() == wanted";
            any.Append(" || ").Append(match);
            old.Append(old.Length == 0 ? "" : " || ").Append(match);
        }
        string alternates = "";
        if (shape.Numbers is not null)
        {
            alternates = $"        var alternates = context.Set<{shape.Numbers.TableName}>().AsNoTracking().Where(n => n.{shape.Value!.CSharpName()}.ToLower() == wanted);\n";
            string held = $"alternates.Any(n => n.{shape.Link!.CSharpName()} == p.{key})";
            any.Append(" || ").Append(held);
            old.Append(old.Length == 0 ? "" : " || ").Append(held);
        }
        string redirect = old.Length == 0 ? "" : TemplateText.FillAll(RedirectText, ("§T", t), ("§MAKER", maker), ("§NUMBER", number), ("§KEY", key), ("§ALTERNATES", alternates), ("§OLD", old.ToString()), ("§ROUTE", route),
            ("§ADDRESS", ManufacturerNumberPlan.AddressRoute));

        // IgnoreQueryFilters drops the tenant filter with the soft-delete one, so the pair of a tenant-owned table is looked for within the caller's tenant (an OData write is checked before the row is stamped)
        string sameTenant = shape.Tenant is null ? "" : $"x.{shape.Tenant.CSharpName()} == context.CurrentTenantId && ";
        return TemplateText.FillAll(CodeText, ("§SAMETENANT", sameTenant), ("§CTX", contextType), ("§T", t), ("§MAKER", maker), ("§NUMBER", number), ("§KEY", key), ("§ALTERNATES", alternates), ("§ANY", any.ToString()),
            ("§REDIRECT", redirect), ("§LIMIT", ManufacturerWords.FindLimit.ToString()), ("§W_TAKEN", ManufacturerWords.Taken), ("§W_VALUE", ManufacturerWords.ValueNeeded),
            ("§W_UNKNOWN", ManufacturerWords.Unknown), ("§UNKNOWN_TYPE", ManufacturerWords.UnknownType), ("§UNKNOWN_TITLE", ManufacturerWords.UnknownTitle),
            ("§TAKEN_TYPE", ManufacturerWords.TakenType), ("§TAKEN_TITLE", ManufacturerWords.TakenTitle));
    }

    public const string SaveLines = "        if (await CheckManufacturerNumberAsync(context, row) is { } makerNumberProblem)\n            return makerNumberProblem;\n";

    /// <summary> The two map lines; <c>§R</c>, <c>§CTX</c> and <c>§AUTH</c> are filled by the caller. </summary>
    public const string MapLines =
        "        app.MapGet(\"§R/" + ManufacturerNumberPlan.FindRoute + "\", ([FromServices] §CTX context, [FromQuery] string? value, [FromQuery] string? manufacturer) => ByNumberAsync(context, value, manufacturer))§AUTH;\n"
        + "        app.MapGet(\"§R/" + ManufacturerNumberPlan.AddressRoute + "/{manufacturer}/{**number}\", ([FromServices] §CTX context, string manufacturer, string number) => ByManufacturerAsync(context, manufacturer, number))§AUTH;\n";

    private const string CodeText = """
    /// <summary> The manufacturer code and catalog number pair is held by one product only: both are trimmed, and a pair another row holds (compared without regard to case) is refused (409). </summary>
    public static async Task<IResult?> CheckManufacturerNumberAsync(§CTX context, §T row)
    {
        row.§MAKER = (row.§MAKER ?? "").Trim();
        row.§NUMBER = (row.§NUMBER ?? "").Trim();
        string maker = row.§MAKER.ToLower(), number = row.§NUMBER.ToLower();
        bool taken = await context.Set<§T>().AsNoTracking().IgnoreQueryFilters().AnyAsync(x => §SAMETENANTx.§KEY != row.§KEY && x.§MAKER.ToLower() == maker && x.§NUMBER.ToLower() == number);
        return taken ? Results.Problem(statusCode: 409, title: "§TAKEN_TITLE", type: "§TAKEN_TYPE", detail: "§W_TAKEN") : null;
    }

    /// <summary> The products that have this number: the catalog number, one of the product's other numbers, or an old or alternate number (of this manufacturer, when one is given); at most §LIMIT. </summary>
    public static async Task<IResult> ByNumberAsync(§CTX context, string? value, string? manufacturer)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Results.Problem(statusCode: 400, title: "§W_VALUE");
        string wanted = value.Trim().ToLower();
        var products = context.Set<§T>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(manufacturer))
        {
            string maker = manufacturer.Trim().ToLower();
            products = products.Where(p => p.§MAKER.ToLower() == maker);
        }
§ALTERNATES        return Results.Ok(await products.Where(p => §ANY).OrderBy(p => p.§MAKER).ThenBy(p => p.§NUMBER).Take(§LIMIT).ToListAsync());
    }

    /// <summary> The address of a product: the manufacturer code and catalog number. An old or alternate number of a product of that manufacturer is redirected to the current pair. </summary>
    public static async Task<IResult> ByManufacturerAsync(§CTX context, string manufacturer, string number)
    {
        string maker = manufacturer.Trim().ToLower(), wanted = number.Replace("%2F", "/", StringComparison.OrdinalIgnoreCase).Trim().ToLower();
        var ofMaker = context.Set<§T>().AsNoTracking().Where(p => p.§MAKER.ToLower() == maker);
        if (await ofMaker.Where(p => p.§NUMBER.ToLower() == wanted).FirstOrDefaultAsync() is { } current)
            return Results.Ok(current);
§REDIRECT        return Results.Problem(statusCode: 404, title: "§UNKNOWN_TITLE", type: "§UNKNOWN_TYPE", detail: "§W_UNKNOWN");
    }


""";

    // an old number that two products carry names neither of them
    private const string RedirectText = """
§ALTERNATES        var held = await ofMaker.Where(p => §OLD).Take(2).ToListAsync();
        if (held.Count == 1)
            return Results.Redirect($"§ROUTE/§ADDRESS/{Uri.EscapeDataString(held[0].§MAKER)}/{Uri.EscapeDataString(held[0].§NUMBER)}", permanent: false, preserveMethod: true);

""";
}
