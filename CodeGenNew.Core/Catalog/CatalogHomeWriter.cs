namespace CodeGenNew.Core.Catalog;

/// <summary> The C# of the home routes (<see cref="CatalogShape.Home"/>, with <c>StorefrontHome</c>): <c>GET categories/menu</c>, <c>GET manufacturers</c> and <c>GET featured</c>.
/// They are written into the product table's <c>&lt;Table&gt;Shape</c> class after the catalog routes. </summary>
public static class CatalogHomeWriter
{
    private const string BadLetterProblem = "RowShapeProblems.Problem(400, \"" + CatalogHomeWords.BadLetterType + "\", \"" + CatalogHomeWords.BadLetterTitle + "\", \"" + CatalogHomeWords.BadLetter + "\")";

    public static string MapLines(CatalogShape s)
    {
        var home = s.Home!;
        string lines = "";
        if (home.Menu)
            lines += $"        app.MapGet(\"§R/{CatalogPlan.CategoriesRoute}/{CatalogHomeWords.MenuRoute}\", ([FromServices] §CTX context) => MenuAsync(context))§AUTH;\n";
        if (home.Manufacturers)
            lines += $"        app.MapGet(\"§R/{CatalogHomeWords.ManufacturersRoute}\", ([FromServices] §CTX context, [FromQuery(Name = \"q\")] string? q, [FromQuery(Name = \"{CatalogHomeWords.LetterParameter}\")] string? letter) => ManufacturersAsync(context, q, letter))§AUTH;\n";
        if (home.Strips)
            lines += $"        app.MapGet(\"§R/{CatalogHomeWords.FeaturedRoute}\", ([FromServices] §CTX context{(s.Branch is null ? "" : ", HttpContext http")}) => FeaturedAsync(context{(s.Branch is null ? "" : ", http")}))§AUTH;\n";
        return lines;
    }

    public static string Code(CatalogShape s, string contextType) => Core(s, contextType) + Wrappers(s, contextType);

    /// <summary> The records and the reads, shared by the routes and the tests. </summary>
    public static string Core(CatalogShape s, string contextType)
    {
        var home = s.Home!;
        string text = "";
        if (home.Menu)
            text += MenuCore(s, contextType);
        if (home.Manufacturers)
            text += ManufacturersCore(s, contextType);
        if (home.Strips)
            text += FeaturedCore(s, contextType);
        return text;
    }

    private static string MenuCore(CatalogShape s, string contextType)
    {
        var c = s.Category!;
        string key = c.Key.CSharpBase(), tree = c.Table.TableName, product = s.Product.TableName, fk = c.ProductColumn.CSharpName();
        string id = c.Key.CSharpName(), parent = c.Parent.CSharpName(), name = c.Name.CSharpName();
        string grouped = c.ProductColumn.IsNullable ? $"x.{fk}" : $"(({key}?)x.{fk})";
        return $$"""
    /// <summary> One top category of the menu: the key, the name, the number of products in it and under it, and its own children. </summary>
    public sealed record MenuEntry({{key}} Id, string? Name, int Count, List<CategoryChip> Children);

    /// <summary> The top categories, each with the categories directly under it and the number of products under each. </summary>
    public static async Task<List<MenuEntry>> MenuCoreAsync({{contextType}} context)
    {
        var rows = await context.Set<{{tree}}>().AsNoTracking().Select(c => new { Id = c.{{id}}, Parent = c.{{parent}}, Name = c.{{name}} }).ToListAsync();
        var counted = new Dictionary<{{key}}, int>();
        foreach (var group in await context.Set<{{product}}>().AsNoTracking().GroupBy(x => {{grouped}}).Select(g => new { g.Key, Count = g.Count() }).ToListAsync())
            if (group.Key is { } owner)
                counted[owner] = group.Count;
        var children = rows.ToLookup(r => r.Parent);
        int Under({{key}} id, int depth = 0) => counted.GetValueOrDefault(id) + (depth > 64 ? 0 : children[id].Sum(r => Under(r.Id, depth + 1)));
        return children[null].OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => new MenuEntry(r.Id, r.Name, Under(r.Id), children[r.Id].OrderBy(k => k.Name, StringComparer.OrdinalIgnoreCase).Select(k => new CategoryChip(k.Id, k.Name, Under(k.Id))).ToList())).ToList();
    }


""";
    }

    private static string ManufacturersCore(CatalogShape s, string contextType)
    {
        string product = s.Product.TableName, maker = s.Maker!.CSharpName();
        string present = s.Maker!.IsNullable ? $"x.{maker} != null && x.{maker} != \"\"" : $"x.{maker} != \"\"";
        return $$"""
    /// <summary> One manufacturer and the number of products it has. </summary>
    public sealed record MakerEntry(string Name, int Count);

    /// <summary> The first letter of a name for the letter bar: the letter in capitals, or # for a name that starts with something else. </summary>
    public static string MakerLetter(string name)
    {
        string first = name.Trim().Length == 0 ? "" : name.Trim()[..1].ToUpperInvariant();
        return first.Length == 1 && char.IsLetter(first[0]) ? first : "{{CatalogHomeWords.OtherLetter}}";
    }

    /// <summary> The letters that have a manufacturer and the manufacturers of the letter chosen (all when none) whose name has the text, in name order. </summary>
    public static async Task<(List<string> Letters, List<MakerEntry> Items)> ManufacturersCoreAsync({{contextType}} context, string? q, string? letter)
    {
        var groups = await context.Set<{{product}}>().AsNoTracking().Where(x => {{present}}).GroupBy(x => x.{{maker}}).Select(g => new { Name = g.Key, Count = g.Count() }).ToListAsync();
        var all = groups.Select(g => new MakerEntry(g.Name!.Trim(), g.Count)).OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Name, StringComparer.Ordinal).ToList();
        var letters = all.Select(m => MakerLetter(m.Name)).Distinct().OrderBy(l => l == "{{CatalogHomeWords.OtherLetter}}" ? 1 : 0).ThenBy(l => l, StringComparer.Ordinal).ToList();
        string term = (q ?? "").Trim();
        var items = all.Where(m => (string.IsNullOrEmpty(letter) || MakerLetter(m.Name) == letter.ToUpperInvariant()) && (term.Length == 0 || m.Name.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        return (letters, items);
    }


""";
    }

    private static string FeaturedCore(CatalogShape s, string contextType)
    {
        var home = s.Home!;
        string product = s.Product.TableName, key = s.Key.CSharpName(), keyType = s.Key.CSharpBase();
        string Pick(ColumnModel? c) => c is null ? "(string?)null" : "x." + c.CSharpName();
        string text = $$"""
    /// <summary> One tile of a strip. </summary>
    public sealed record HomeTile({{keyType}} Id, string? Title, string? Code, string? Maker, string? Picture{{(s.Availability ? ", string? Availability = null" : "")}});

    private static IQueryable<HomeTile> HomeTiles(IQueryable<{{product}}> products) =>
        products.Select(x => new HomeTile(x.{{key}}, {{Pick(s.Title)}}, {{Pick(s.Code)}}, {{Pick(s.Maker)}}, {{Pick(home.Picture)}}));

""";
        if (s.Availability)
            text += $$"""
    /// <summary> The tiles with the availability sentence of each product, read in one query. </summary>
    private static async Task<List<HomeTile>> WithAvailabilityAsync({{contextType}} context, List<HomeTile> tiles)
    {
        var sentences = await AvailabilityByKeyAsync(context, tiles.Select(t => t.Id));
        return tiles.Select(t => sentences.TryGetValue(t.Id, out var sentence) ? t with { Availability = sentence } : t).ToList();
    }

""";
        string featured = "        var featured = new List<HomeTile>();\n";
        if (home.FeaturedProduct is { } flag)
            featured = $"        var featured = await HomeTiles(context.Set<{product}>().AsNoTracking().Where(x => x.{flag.CSharpName()} == true).OrderBy(x => x.{key}).Take({CatalogHomeWords.StripSize})).ToListAsync();\n";
        string popular = "        var popular = new List<HomeTile>();\n";
        if (home.Popular is { } p)
        {
            string line = p.Table.TableName, lp = p.Product.CSharpName(), lq = p.Quantity.CSharpName();
            string idOf = p.Product.IsNullable ? $"l.{lp}!.Value" : $"l.{lp}";
            string present = p.Product.IsNullable ? $".Where(l => l.{lp} != null)" : "";
            popular = $$"""
        var top = await context.Set<{{line}}>().AsNoTracking(){{present}}.GroupBy(l => {{idOf}}).Select(g => new { Id = g.Key, Total = g.Sum(l => (double?)l.{{lq}}) })
            .OrderByDescending(g => g.Total).ThenBy(g => g.Id).Take({{CatalogHomeWords.StripSize}}).ToListAsync();
        var topKeys = top.Select(t => t.Id).ToList();
        var found = await HomeTiles(context.Set<{{product}}>().AsNoTracking().Where(x => topKeys.Contains(x.{{key}}))).ToListAsync();
        var popular = topKeys.Select(k => found.FirstOrDefault(f => f.Id == k)).OfType<HomeTile>().ToList();

""";
        }
        string categories = "        var categories = new List<HomeCategory>();\n";
        string categoryType = "";
        if (home.FeaturedCategory is { } cflag && s.Category is { } c)
        {
            string tree = c.Table.TableName, id = c.Key.CSharpName(), name = c.Name.CSharpName();
            categoryType = $"    /// <summary> One featured category. </summary>\n    public sealed record HomeCategory({c.Key.CSharpBase()} Id, string? Name);\n\n";
            categories = $"        var categories = await context.Set<{tree}>().AsNoTracking().Where(x => x.{cflag.CSharpName()} == true).OrderBy(x => x.{name}).ThenBy(x => x.{id}).Take({CatalogHomeWords.StripSize}).Select(x => new HomeCategory(x.{id}, x.{name})).ToListAsync();\n";
        }
        else
            categoryType = "    /// <summary> One featured category. </summary>\n    public sealed record HomeCategory(int Id, string? Name);\n\n";
        return categoryType + text + (home.HasNamed ? StripsCore(s, contextType) : "") + $$"""
    /// <summary> The featured products, the popular products (the most quantity on the lines) and the featured categories. </summary>
    public static async Task<(List<HomeTile> Products, List<HomeTile> Popular, List<HomeCategory> Categories)> FeaturedCoreAsync({{contextType}} context)
    {
{{featured}}{{popular}}{{categories}}{{(s.Availability ? "        featured = await WithAvailabilityAsync(context, featured);\n        popular = await WithAvailabilityAsync(context, popular);\n" : "")}}        return (featured, popular, categories);
    }


""";
    }

    private static string StripsCore(CatalogShape s, string contextType)
    {
        var home = s.Home!;
        string product = s.Product.TableName, key = s.Key.CSharpName();
        var entries = new System.Text.StringBuilder();
        foreach (var strip in home.Named!)
        {
            string tiles = strip.Flag is { } flag
                ? $"await HomeTiles(context.Set<{product}>().AsNoTracking().Where(x => x.{flag.CSharpName()} == true).OrderBy(x => x.{key}).Take({CatalogHomeWords.StripSize})).ToListAsync()"
                : "(await FeaturedCoreAsync(context)).Popular";
            entries.Append($"        strips.Add(new HomeStrip({CSharpText.Quote(strip.Heading)}, await shown({tiles})));\n");
        }
        return $$"""
    /// <summary> One named strip of the home page. </summary>
    public sealed record HomeStrip(string Name, List<HomeTile> Products);

    /// <summary> The strips <c>HomeStrips</c> names, in order. </summary>
    public static async Task<List<HomeStrip>> StripsCoreAsync({{contextType}} context)
    {
        Func<List<HomeTile>, Task<List<HomeTile>>> shown = {{(s.Availability ? "tiles => WithAvailabilityAsync(context, tiles)" : "tiles => Task.FromResult(tiles)")}};
        var strips = new List<HomeStrip>();
{{entries}}        return strips;
    }


""";
    }

    private static string Wrappers(CatalogShape s, string contextType)
    {
        var home = s.Home!;
        string text = "";
        if (home.Menu)
            text += $$"""
    /// <summary> The top categories with the categories under each and the number of products. </summary>
    public static async Task<IResult> MenuAsync({{contextType}} context) => Results.Ok(new { categories = await MenuCoreAsync(context) });


""";
        if (home.Manufacturers)
            text += $$"""
    /// <summary> The manufacturers, with the letters that have one; <c>letter=</c> keeps one letter and <c>q=</c> the names that have the text. </summary>
    public static async Task<IResult> ManufacturersAsync({{contextType}} context, string? q, string? letter)
    {
        if (!string.IsNullOrEmpty(letter) && letter.Length != 1)
            return {{BadLetterProblem}};
        var (letters, items) = await ManufacturersCoreAsync(context, q, letter);
        return Results.Ok(new { letters, items });
    }


""";
        if (home.Strips)
            text += $$"""
    /// <summary> The strips of the home page. </summary>
    public static async Task<IResult> FeaturedAsync({{contextType}} context{{(s.Branch is null ? "" : ", HttpContext http")}})
    {
        var (products, popular, categories) = await FeaturedCoreAsync(context);
{{(home.HasNamed ? "        var strips = await StripsCoreAsync(context);\n" : "")}}{{(s.Branch is null ? "" : "        if (!await AvailabilityOnAsync(context, http))\n        {\n            products = products.Select(t => t with { Availability = null }).ToList();\n            popular = popular.Select(t => t with { Availability = null }).ToList();\n" + (home.HasNamed ? "            strips = strips.Select(t => t with { Products = t.Products.Select(p => p with { Availability = null }).ToList() }).ToList();\n" : "") + "        }\n")}}        return Results.Ok(new { products, popular, categories{{(home.HasNamed ? ", strips" : "")}} });
    }


""";
        return text;
    }
}
