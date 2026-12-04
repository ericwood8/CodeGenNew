namespace CodeGenNew.Core.Catalog;

/// <summary> The C# of <c>GET {id}/page</c> (<see cref="CatalogShape.Page"/>, with <c>ProductPage</c>): the product's fields, the category path from the top and one row for each attribute name with the values the product has.
/// It is written into the product table's <c>&lt;Table&gt;Shape</c> class after the catalog routes. </summary>
public static class CatalogPageWriter
{
    public static string MapLines(CatalogShape s) =>
        "        app.MapGet(\"§R/{id}/" + CatalogPlan.PageRoute + "\", ([FromServices] §CTX context, " + s.Key.CSharpBase() + " id) => PageAsync(context, id))§AUTH;\n";

    public static string Code(CatalogShape s, string contextType) => Core(s, contextType) + Wrapper(s, contextType);

    /// <summary> The records and the read of one page, shared by the route and the tests. Null when the product does not exist. </summary>
    public static string Core(CatalogShape s, string contextType)
    {
        var page = s.Page!;
        string product = s.Product.TableName, attr = s.Attributes.TableName;
        string key = s.Key.CSharpName(), keyType = s.Key.CSharpBase();
        string aProduct = s.AttributeProduct.CSharpName(), aName = s.AttributeName.CSharpName(), aValue = s.AttributeValue.CSharpName();
        string Pick(ColumnModel? c) => c is null ? "(string?)null" : "x." + c.CSharpName();
        string trailType = "", trailCode = "", trailRead = "";
        string documentCode = "        var documents = new List<PageDocument>();\n";
        if (page.Documents is { } d)
        {
            string doc = d.Table.TableName, dKey = d.Key.CSharpName(), dProduct = d.Product.CSharpName(), dName = d.Name.CSharpName(), dUrl = d.Url.CSharpName();
            string dKind = d.Kind is null ? "(string?)null" : "x." + d.Kind.CSharpName();
            string order = d.Kind is null ? $"x.{dName}" : $"x.{d.Kind.CSharpName()}).ThenBy(x => x.{dName}";
            documentCode = $"        var documents = await context.Set<{doc}>().AsNoTracking().Where(x => x.{dProduct} == id).OrderBy(x => {order}).ThenBy(x => x.{dKey})\n            .Select(x => new PageDocument(x.{dKey}, x.{dName}, {dKind}, x.{dUrl})).ToListAsync();\n";
        }
        if (page.Trail is { } c)
        {
            string tree = c.Table.TableName, id = c.Key.CSharpName(), parent = c.Parent.CSharpName(), name = c.Name.CSharpName(), fk = c.ProductColumn.CSharpName(), treeKey = c.Key.CSharpBase();
            trailType = $"    /// <summary> One category on the way from the top to the category of the product. </summary>\n    public sealed record PageStep({treeKey} Id, string? Name);\n\n";
            trailRead = $"        {treeKey}? category = await context.Set<{product}>().AsNoTracking().Where(x => x.{key} == id).Select(x => ({treeKey}?)x.{fk}).FirstOrDefaultAsync();\n";
            trailCode = $$"""
        var trail = new List<PageStep>();
        if (category is not null)
        {
            var tree = await context.Set<{{tree}}>().AsNoTracking().Select(c => new { Id = c.{{id}}, Parent = c.{{parent}}, Name = c.{{name}} }).ToListAsync();
            for (var at = category; at is not null && trail.Count < 64;)
            {
                var row = tree.FirstOrDefault(r => r.Id == at);
                if (row is null)
                    break;
                trail.Insert(0, new PageStep(row.Id, row.Name));
                at = row.Parent;
            }
        }

""";
        }
        else
            trailType = "    /// <summary> One category on the way from the top to the category of the product. </summary>\n    public sealed record PageStep(int Id, string? Name);\n\n";
        return $$"""
    /// <summary> The fields of a product page. </summary>
    public sealed record PageProduct({{keyType}} Id, string? Title, string? Code, string? Maker, string? Upc, string? Picture, string? Detail);

    /// <summary> One document of a product: the key, a name, a kind and a link. </summary>
    public sealed record PageDocument({{(page.Documents is null ? "int" : page.Documents.Key.CSharpBase())}} Id, string? Name, string? Kind, string? Url);

    /// <summary> One attribute of a product: the name and the values the product has for it. </summary>
    public sealed record PageAttribute(string Name, List<string> Values);

{{trailType}}    /// <summary> Everything a product page shows. </summary>
    public sealed record PageView(PageProduct Product, List<PageStep> Trail, List<PageAttribute> Attributes, List<PageDocument> Documents);

    /// <summary> The product, the categories from the top to its own and one row for each attribute name it has; null when there is no such product. </summary>
    public static async Task<PageView?> PageCoreAsync({{contextType}} context, {{keyType}} id)
    {
        var found = await context.Set<{{product}}>().AsNoTracking().Where(x => x.{{key}} == id)
            .Select(x => new PageProduct(x.{{key}}, {{Pick(s.Title)}}, {{Pick(s.Code)}}, {{Pick(s.Maker)}}, {{Pick(page.Upc)}}, {{Pick(page.Picture)}}, {{Pick(s.Detail)}})).FirstOrDefaultAsync();
        if (found is null)
            return null;
{{trailRead}}{{(page.Trail is null ? "        var trail = new List<PageStep>();\n" : trailCode)}}        var rows = await context.Set<{{attr}}>().AsNoTracking().Where(a => a.{{aProduct}} == id && a.{{aValue}} != null).Select(a => new { Name = a.{{aName}}, Value = a.{{aValue}} }).ToListAsync();
        var attributes = rows.GroupBy(a => a.Name).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new PageAttribute(g.Key, g.Select(a => a.Value!).Distinct().OrderBy(v => v, StringComparer.Ordinal).ToList())).ToList();
{{documentCode}}        return new PageView(found, trail, attributes, documents);
    }


""";
    }

    private static string Wrapper(CatalogShape s, string contextType) => $$"""
    /// <summary> The page of one product: its fields, the category path from the top and the values of each attribute; 404 when there is no such product. </summary>
    public static async Task<IResult> PageAsync({{contextType}} context, {{s.Key.CSharpBase()}} id)
    {
        var view = await PageCoreAsync(context, id);
        return view is null ? Results.NotFound() : Results.Ok(view);
    }


""";
}
