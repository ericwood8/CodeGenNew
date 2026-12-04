namespace CodeGenNew.Core.Suggest;

/// <summary> The C# of <c>GET suggest</c> (<see cref="SuggestPlan"/>), written into the product table's <c>&lt;Table&gt;Shape</c> class by <see cref="Api.RowShapeWriter"/>: a few products, categories and manufacturers whose text contains the term. </summary>
public static class SuggestWriter
{
    public static string MapLines() =>
        "        app.MapGet(\"§R/" + SuggestWords.Route + "\", ([FromServices] §CTX context, [FromQuery(Name = \"" + SuggestWords.TermParameter + "\")] string? term, [FromQuery(Name = \"" + SuggestWords.LimitParameter + "\")] int? limit) => SuggestAsync(context, term, limit))§AUTH;\n";

    private static string Contains(ColumnModel c) => c.IsNullable ? $"(x.{c.CSharpName()} != null && x.{c.CSharpName()}!.ToLower().Contains(text))" : $"x.{c.CSharpName()}.ToLower().Contains(text)";

    public static string Code(SuggestShape s, string contextType) => Core(s, contextType) + Wrapper(s, contextType);

    /// <summary> The records and the read of the suggestions, shared by the route and the WinUI3 list. <c>text</c> is lower case and not empty. </summary>
    public static string Core(SuggestShape s, string contextType)
    {
        string product = s.Product.TableName, key = s.Key.CSharpName();
        string Pick(ColumnModel? c) => c is null ? "(string?)null" : "x." + c.CSharpName();
        var hits = new[] { s.Title, s.Code }.Where(c => c is not null).Select(c => Contains(c!)).ToList();
        string categoryType, categoryCode = "", categories = "new List<SuggestCategory>()";
        if (s.Category is not null)
        {
            string categoryKey = s.CategoryKey!.CSharpName(), name = s.CategoryName!.CSharpName();
            categoryType = $"    /// <summary> One category: the key and the name. </summary>\n    public sealed record SuggestCategory({s.CategoryKey!.CSharpBase()} Id, string? Name);\n\n";
            string nameHit = s.CategoryName!.IsNullable ? $"(x.{name} != null && x.{name}!.ToLower().Contains(text))" : $"x.{name}.ToLower().Contains(text)";
            categoryCode = $"        var categories = await context.Set<{s.Category.TableName}>().AsNoTracking().Where(x => {nameHit}).OrderBy(x => x.{name}).Take(take)\n            .Select(x => new SuggestCategory(x.{categoryKey}, x.{name})).ToListAsync();\n";
            categories = "categories";
        }
        else
            categoryType = "    /// <summary> One category: the key and the name. </summary>\n    public sealed record SuggestCategory(int Id, string? Name);\n\n";
        string makers = "new List<string>()", makerCode = "";
        if (s.Maker is not null)
        {
            string maker = s.Maker.CSharpName();
            makerCode = $"        var manufacturers = await context.Set<{product}>().AsNoTracking().Where(x => {Contains(s.Maker)}).Select(x => x.{maker}{(s.Maker.IsNullable ? "!" : "")}).Distinct().OrderBy(m => m).Take(take).ToListAsync();\n";
            makers = "manufacturers";
        }
        return $$"""
    /// <summary> One product: the key, a title, a catalog number and a picture. </summary>
    public sealed record SuggestProduct({{s.Key.CSharpBase()}} Id, string? Title, string? Code, string? Picture);

{{categoryType}}    /// <summary> At most <paramref name="take"/> products, categories and manufacturers whose lower case text contains <paramref name="text"/>. </summary>
    public static async Task<(List<SuggestProduct> Products, List<SuggestCategory> Categories, List<string> Manufacturers)> SuggestCoreAsync({{contextType}} context, string text, int take)
    {
        var products = await context.Set<{{product}}>().AsNoTracking().Where(x => {{string.Join(" || ", hits)}}).OrderBy(x => x.{{s.Title.CSharpName()}}).ThenBy(x => x.{{key}}).Take(take)
            .Select(x => new SuggestProduct(x.{{key}}, {{Pick(s.Title)}}, {{Pick(s.Code)}}, {{Pick(s.Picture)}})).ToListAsync();
{{categoryCode}}{{makerCode}}        return (products, {{categories}}, {{makers}});
    }


""";
    }

    private static string Wrapper(SuggestShape s, string contextType) => $$"""
    /// <summary> A few products, categories and manufacturers whose text contains the term, for a search box that offers them while the buyer types. </summary>
    public static async Task<IResult> SuggestAsync({{contextType}} context, string? term, int? limit)
    {
        string text = (term ?? "").Trim().ToLower();
        if (text.Length > {{SuggestWords.MaxTermLength}})
            text = text[..{{SuggestWords.MaxTermLength}}];
        int take = Math.Clamp(limit ?? {{SuggestWords.DefaultLimit}}, 1, {{SuggestWords.MaxLimit}});
        if (text.Length == 0)
            return Results.Ok(new { {{SuggestWords.Products}} = Array.Empty<SuggestProduct>(), {{SuggestWords.Categories}} = Array.Empty<SuggestCategory>(), {{SuggestWords.Manufacturers}} = Array.Empty<string>() });
        var (products, categories, manufacturers) = await SuggestCoreAsync(context, text, take);
        return Results.Ok(new { {{SuggestWords.Products}} = products, {{SuggestWords.Categories}} = categories, {{SuggestWords.Manufacturers}} = manufacturers });
    }


""";
}
