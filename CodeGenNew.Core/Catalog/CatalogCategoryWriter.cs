namespace CodeGenNew.Core.Catalog;

/// <summary> The C# of the category chips (<see cref="CatalogShape.Category"/>, with <c>FacetListControls</c>): <c>GET categories?parent=</c> answers the children of a category with the number of products under each, and the ancestors of the parent;
/// <c>facets</c> and <c>narrow</c> take <c>category=</c> and keep the products of that category and of every category under it. The text of the engine and of the two answers is written first, and these changes are made on it. </summary>
public static class CatalogCategoryWriter
{
    private const string BadFilterProblem = "RowShapeProblems.Problem(400, \"" + CatalogWords.BadFilterType + "\", \"" + CatalogWords.BadFilterTitle + "\", \"" + CatalogWords.BadFilter + "\")";

    public static string MapLines(CatalogShape s) => $$"""
        app.MapGet("§R/{{CatalogPlan.CategoriesRoute}}", ([FromServices] §CTX context, [FromQuery(Name = "parent")] string? parent) => CategoriesAsync(context, parent))§AUTH;

""";

    /// <summary> The engine with the category filter: <c>Matching</c> and the two reads take the keys of the categories to stay in. </summary>
    public static string Engine(string engine, CatalogShape s)
    {
        engine = engine.Replace("\r\n", "\n");
        var c = s.Category!;
        string key = c.Key.CSharpBase(), fk = c.ProductColumn.CSharpName();
        string condition = c.ProductColumn.IsNullable ? $"x.{fk} != null && within.Contains(x.{fk}.Value)" : $"within.Contains(x.{fk})";
        engine = Once(engine, "string? except)", $"string? except, List<{key}>? within = null)");
        engine = Once(engine, $"IQueryable<{s.Product.TableName}> products = context.Set<{s.Product.TableName}>().AsNoTracking();\n", $"IQueryable<{s.Product.TableName}> products = context.Set<{s.Product.TableName}>().AsNoTracking();\n        if (within is not null)\n            products = products.Where(x => {condition});\n");
        engine = engine.Replace("ranges, null)", "ranges, null, within)").Replace("ranges, name)", "ranges, name, within)");
        engine = Once(engine, "string? searchText = null)", $"string? searchText = null, List<{key}>? within = null)");
        engine = Once(engine, "int size, string? sort = null)", $"int size, string? sort = null, List<{key}>? within = null)");
        return engine;
    }

    /// <summary> The two wrappers with <c>category=</c>. </summary>
    public static string Wrappers(string wrappers, CatalogShape s)
    {
        string key = s.Category!.Key.CSharpBase();
        string read = $$"""
        List<{{key}}>? within = null;
        if (!string.IsNullOrEmpty(category))
        {
            if (!{{key}}.TryParse(category, out var categoryKey))
                return {{BadFilterProblem}};
            within = await CategoryKeysAsync(context, categoryKey);
        }

""";
        wrappers = Once(wrappers, "string? facetSearch = null)", "string? facetSearch = null, string? category = null)");
        wrappers = Once(wrappers, "        var (total, groups) = await FacetsCoreAsync(", read + "        var (total, groups) = await FacetsCoreAsync(");
        wrappers = Once(wrappers, ", all, searchName, searchText);", ", all, searchName, searchText, within);");
        wrappers = Once(wrappers, "string? sort = null)", "string? sort = null, string? category = null)");
        wrappers = Once(wrappers, "        var (total, items) = await NarrowCoreAsync(", read + "        var (total, items) = await NarrowCoreAsync(");
        wrappers = Once(wrappers, ", number, size, sort);", ", number, size, sort, within);");
        return wrappers;
    }

    public static string Code(CatalogShape s, string contextType) => Core(s, contextType) + Wrapper(s, contextType);

    /// <summary> The records and the reads of the chips, shared by the route and the WinUI3 list. </summary>
    public static string Core(CatalogShape s, string contextType)
    {
        var c = s.Category!;
        string key = c.Key.CSharpBase(), tree = c.Table.TableName, product = s.Product.TableName, fk = c.ProductColumn.CSharpName();
        string id = c.Key.CSharpName(), parent = c.Parent.CSharpName(), name = c.Name.CSharpName();
        string grouped = c.ProductColumn.IsNullable ? $"x.{fk}" : $"(({key}?)x.{fk})";
        return $$"""
    /// <summary> One category under the chosen one: the key, the name and the number of products in it and under it. </summary>
    public sealed record CategoryChip({{key}} Id, string? Name, int Count);

    /// <summary> One category on the way from the top to the chosen one. </summary>
    public sealed record CategoryStep({{key}} Id, string? Name);

    /// <summary> The key of a category and the keys of every category under it. </summary>
    private static async Task<List<{{key}}>> CategoryKeysAsync({{contextType}} context, {{key}} root)
    {
        var rows = await context.Set<{{tree}}>().AsNoTracking().Select(c => new { Id = c.{{id}}, Parent = c.{{parent}} }).ToListAsync();
        var keys = new List<{{key}}> { root };
        for (int at = 0; at < keys.Count; at++)
        {
            var current = keys[at];
            foreach (var child in rows.Where(r => r.Parent == current))
                if (!keys.Contains(child.Id))
                    keys.Add(child.Id);
        }
        return keys;
    }

    /// <summary> The categories under a category (the top ones when none is given) with the number of products under each, and the categories above it. </summary>
    public static async Task<(List<CategoryStep> Trail, List<CategoryChip> Chips)> CategoriesCoreAsync({{contextType}} context, {{key}}? parentKey)
    {
        var rows = await context.Set<{{tree}}>().AsNoTracking().Select(c => new { Id = c.{{id}}, Parent = c.{{parent}}, Name = c.{{name}} }).ToListAsync();
        var counted = new Dictionary<{{key}}, int>();
        foreach (var group in await context.Set<{{product}}>().AsNoTracking().GroupBy(x => {{grouped}}).Select(g => new { g.Key, Count = g.Count() }).ToListAsync())
            if (group.Key is { } owner)
                counted[owner] = group.Count;
        var children = rows.ToLookup(r => r.Parent);
        int Under({{key}} id, int depth = 0) => counted.GetValueOrDefault(id) + (depth > 64 ? 0 : children[id].Sum(r => Under(r.Id, depth + 1)));
        var chips = children[parentKey].OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Select(r => new CategoryChip(r.Id, r.Name, Under(r.Id))).ToList();
        var trail = new List<CategoryStep>();
        for (var at = parentKey; at is not null && trail.Count < 64;)
        {
            var row = rows.FirstOrDefault(r => r.Id == at);
            if (row is null)
                break;
            trail.Insert(0, new CategoryStep(row.Id, row.Name));
            at = row.Parent;
        }
        return (trail, chips);
    }


""";
    }

    private static string Wrapper(CatalogShape s, string contextType)
    {
        string key = s.Category!.Key.CSharpBase();
        return $$"""
    /// <summary> The categories under a category (the top ones when none is given) with the number of products under each, and the categories above it. </summary>
    public static async Task<IResult> CategoriesAsync({{contextType}} context, string? parent)
    {
        {{key}}? parentKey = null;
        if (!string.IsNullOrEmpty(parent))
        {
            if (!{{key}}.TryParse(parent, out var parsed))
                return {{BadFilterProblem}};
            parentKey = parsed;
        }
        var (trail, chips) = await CategoriesCoreAsync(context, parentKey);
        return Results.Ok(new { trail, children = chips });
    }


""";
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The catalog text has no single \"{from}\" to change for the categories.");
        return text.Replace(from, to);
    }
}
