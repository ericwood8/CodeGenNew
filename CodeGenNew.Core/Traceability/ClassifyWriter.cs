namespace CodeGenNew.Core.Traceability;

/// <summary> The C# of <c>RelationTables</c> and <c>ClassificationTables</c>, written into the context file by <see cref="TraceWriter.Context"/> (the API and the WinUI3 app share it): a <c>&lt;Relation&gt;Rules</c> class
/// with the check of a related item row and a <c>&lt;Category&gt;Classified</c> class that answers the items in the category with a code and in every category under it. </summary>
public static class ClassifyWriter
{
    public static string RulesClass(RelationShape s) => s.Table.TableName + "Rules";

    public static string ClassifiedClass(ClassifyShape s) => s.Category.TableName + "Classified";

    public static string MapLines(ClassifyShape s, string contextType) =>
        $"        app.MapGet(\"§R/{ClassifyPlan.ClassifiedRoute}\", ([FromServices] {contextType} context, [FromQuery(Name = \"code\")] string? code, [FromQuery(Name = \"scheme\")] string? scheme) => ClassifiedItemsAsync(context, code, scheme))§AUTH;\n";

    /// <summary> The member of the category table's <c>&lt;Table&gt;Shape</c> class. </summary>
    public static string Code(ClassifyShape s, string contextType) => TemplateText.FillAll("""
    /// <summary> The items in the category with a commodity code and in every category under it. </summary>
    public static async Task<IResult> ClassifiedItemsAsync(§CTX context, string? code, string? scheme) =>
        string.IsNullOrWhiteSpace(code) ? RowShapeProblems.Problem(400, "§W_TYPE", "§W_TITLE", "§W_NEEDS")
            : await §NAME.ClassifiedAsync(context, code, string.IsNullOrWhiteSpace(scheme) ? null : scheme.Trim()) is { } found ? Results.Ok(found) : RowShapeProblems.Problem(404, "§W_TYPE", "§W_TITLE", "§W_NONE");


""", ("§CTX", contextType), ("§NAME", ClassifiedClass(s)), ("§W_TYPE", ClassifyWords.InvalidType), ("§W_TITLE", ClassifyWords.InvalidTitle), ("§W_NEEDS", ClassifyWords.NeedsCode), ("§W_NONE", ClassifyWords.NoCode));

    public static string Relation(RelationShape s, string contextType)
    {
        string type = s.Type is null ? "" : $" && x.{s.Type.CSharpName()} == row.{s.Type.CSharpName()}";
        return TemplateText.FillAll("""
/// <summary> The rules of RelationTables for §T (the same text serves the API and the desktop app). </summary>
public static class §NAME
{
    /// <summary> An item is not related to itself, and a pair and kind of relation is recorded once. </summary>
    public static async Task<TraceRefusal?> CheckAsync(§CTX context, §T row)
    {
        if (row.§ITEM == row.§REL)
            return new TraceRefusal(400, "§W_SELFTYPE", "§W_SELFTITLE", "§W_SELF");
        bool taken = await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§ITEM == row.§ITEM && x.§REL == row.§REL§TYPE && x.§K != row.§K);
        return taken ? new TraceRefusal(409, "§W_TAKENTYPE", "§W_TAKENTITLE", "§W_TAKEN") : null;
    }
}

""", ("§CTX", contextType), ("§NAME", RulesClass(s)), ("§T", s.Table.TableName), ("§ITEM", s.Item.CSharpName()), ("§REL", s.Related.CSharpName()), ("§K", s.Key.CSharpName()), ("§TYPE", type),
            ("§W_SELFTYPE", ClassifyWords.SelfType), ("§W_SELFTITLE", ClassifyWords.SelfTitle), ("§W_SELF", ClassifyWords.Self), ("§W_TAKENTYPE", ClassifyWords.TakenType), ("§W_TAKENTITLE", ClassifyWords.TakenTitle),
            ("§W_TAKEN", ClassifyWords.Taken));
    }

    public static string Classified(ClassifyShape s, string contextType)
    {
        string nameSelect = s.Name is null ? "(string?)null" : "x." + s.Name.CSharpName();
        string scheme = s.SchemeKey is null || s.SchemeTable is null || s.SchemeId is null || s.SchemeCode is null ? "" : TemplateText.FillAll(
            """
        if (scheme is not null)
            found = found.Where(x => context.Set<§ST>().Any(y => y.§SID == x.§SK && y.§SC == scheme));
""", ("§ST", s.SchemeTable.TableName), ("§SID", s.SchemeId.CSharpName()), ("§SK", s.SchemeKey.CSharpName()), ("§SC", s.SchemeCode.CSharpName()));
        string walk = s.Parent is null ? "" : TemplateText.FillAll("""
        var level = ids.ToList();
        for (int step = 0; step < 1000 && level.Count > 0; step++)
        {
            level = await context.Set<§C>().AsNoTracking().Where(x => x.§P != null && level.Contains(x.§P.Value)).Select(x => x.§K).ToListAsync();
            level = level.Where(id => !ids.Contains(id)).ToList();
            ids.AddRange(level);
        }
""", ("§C", s.Category.TableName), ("§P", s.Parent.CSharpName()), ("§K", s.Key.CSharpName()));
        return TemplateText.FillAll("""
/// <summary> The rules of ClassificationTables for §C (the same text serves the API and the desktop app): the items in the category with a commodity code and in every category under it. </summary>
public static class §NAME
{
    public sealed record ClassifiedAnswer(string Code, string? Name, int Categories, List<long> Items, string Summary);

    public static async Task<ClassifiedAnswer?> ClassifiedAsync(§CTX context, string code, string? scheme)
    {
        code = code.Trim();
        var found = context.Set<§C>().AsNoTracking().Where(x => x.§CODE == code);
§SCHEME        var roots = await found.Select(x => new { Id = x.§K, Name = §NAMESELECT }).ToListAsync();
        if (roots.Count == 0)
            return null;
        var ids = roots.Select(x => x.Id).ToList();
§WALK        var items = await context.Set<§L>().AsNoTracking().Where(x => ids.Contains(x.§LC)).Select(x => (long)x.§LI).Distinct().OrderBy(x => x).ToListAsync();
        string name = roots[0].Name is { Length: > 0 } text ? $" ({text})" : "";
        string list = items.Count == 0 ? "" : ": " + string.Join(", ", items.Take(20)) + (items.Count > 20 ? ", ..." : "");
        string summary = $"Code {code}{name}: {ids.Count} categor{(ids.Count == 1 ? "y" : "ies")} with the ones under it, {items.Count} item(s){list}";
        return new ClassifiedAnswer(code, roots[0].Name, ids.Count, items, summary);
    }
}

""", ("§CTX", contextType), ("§NAME", ClassifiedClass(s)), ("§C", s.Category.TableName), ("§CODE", s.Code.CSharpName()), ("§K", s.Key.CSharpName()), ("§NAMESELECT", nameSelect), ("§SCHEME", scheme),
            ("§WALK", walk), ("§L", s.Link.TableName), ("§LC", s.LinkCategory.CSharpName()), ("§LI", s.LinkItem.CSharpName()));
    }
}
