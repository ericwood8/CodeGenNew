using CodeGenNew.Core.Suggest;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="SuggestWriter"/> (<c>SuggestTables</c>): the product table's router gets <c>GET suggest</c>, which answers a few products, categories and manufacturers whose lowered text contains the lowered term. </summary>
public static class PythonSuggestWriter
{
    public sealed record Names(PythonTable Product, PythonTable? Category, string Key, string Title, string? Code, string? Picture, string? CategoryKey, string? CategoryName, string? Maker)
    {
        public IEnumerable<PythonTable> Related => Category is null || Category.Class == Product.Class ? [] : [Category];
    }

    public static string[] SqlAlchemyWords => ["func", "or_"];

    public static Names? NamesFor(SuggestShape? shape, PythonTable product, ProjectSettings project)
    {
        if (shape is null)
            return null;
        var category = shape.Category is null ? null : PythonTable.Of(shape.Category, project);
        string? Of(ColumnModel? c) => c is null ? null : product.FieldOf(c).Name;
        return new Names(product, category, product.FieldOf(shape.Key).Name, product.FieldOf(shape.Title).Name, Of(shape.Code), Of(shape.Picture),
            category is null ? null : category.FieldOf(shape.CategoryKey!).Name, category is null ? null : category.FieldOf(shape.CategoryName!).Name, Of(shape.Maker));
    }

    public static string Routes(Names n, string route, string readDepends, string userParameter)
    {
        string p = n.Product.Class;
        string pick(string? field, string json) => field is null ? $"\"{json}\": None" : $"\"{json}\": row.{field}";
        string Like(string cls, string field) => $"func.lower({cls}.{field}).contains(text, autoescape=True)";
        var hits = new[] { n.Title, n.Code }.Where(f => f is not null).Select(f => Like(p, f!)).ToList();
        var columns = new List<string> { $"{p}.{n.Key}", $"{p}.{n.Title}" };
        foreach (string? f in new[] { n.Code, n.Picture })
            if (f is not null)
                columns.Add($"{p}.{f}");
        string categories = n.Category is null ? "[]"
            : $"[{{\"id\": row.{n.CategoryKey}, \"name\": row.{n.CategoryName}}} for row in session.execute(select({n.Category.Class}.{n.CategoryKey}, {n.Category.Class}.{n.CategoryName}).where({Like(n.Category.Class, n.CategoryName!)}).order_by({n.Category.Class}.{n.CategoryName}).limit(take)).all()]";
        string makers = n.Maker is null ? "[]"
            : $"[value for (value,) in session.execute(select({p}.{n.Maker}).where({Like(p, n.Maker)}).distinct().order_by({p}.{n.Maker}).limit(take)).all()]";
        return TemplateText.FillAll(RouteText, [
            ("§ROUTE", route), ("§SUGGEST", SuggestWords.Route), ("§READ", readDepends), ("§USER", userParameter), ("§PRODUCT", p), ("§KEY", n.Key), ("§TITLE", n.Title),
            ("§COLUMNS", string.Join(", ", columns)), ("§HITS", string.Join(", ", hits)),
            ("§ITEM", $"{{\"id\": row.{n.Key}, {pick(n.Title, "title")}, {pick(n.Code, "code")}, {pick(n.Picture, "picture")}}}"),
            ("§CATEGORIES", categories), ("§MANUFACTURERS", makers),
            ("§MAXLENGTH", SuggestWords.MaxTermLength.ToString()), ("§DEFAULT", SuggestWords.DefaultLimit.ToString()), ("§MAXLIMIT", SuggestWords.MaxLimit.ToString()),
            ("§TERM", SuggestWords.TermParameter), ("§LIMIT", SuggestWords.LimitParameter),
        ]);
    }

    private const string RouteText = """"
@router.get("§ROUTE/§SUGGEST"§READ)
def suggest(term: str | None = Query(None, alias="§TERM"), limit: int | None = Query(None, alias="§LIMIT"), session: Session = Depends(get_session)§USER):
    """A few products, categories and manufacturers whose text contains the term, for a search box that offers them while the buyer types."""
    text = (term or "").strip().lower()[:§MAXLENGTH]
    take = min(max(§DEFAULT if limit is None else limit, 1), §MAXLIMIT)
    if not text:
        return {"products": [], "categories": [], "manufacturers": []}
    rows = session.execute(select(§COLUMNS).where(or_(§HITS)).order_by(§PRODUCT.§TITLE, §PRODUCT.§KEY).limit(take)).all()
    return {"products": [§ITEM for row in rows], "categories": §CATEGORIES, "manufacturers": §MANUFACTURERS}
"""";
}
