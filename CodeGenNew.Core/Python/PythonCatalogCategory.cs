using CodeGenNew.Core.Catalog;

namespace CodeGenNew.Core.Python;

/// <summary> The Python counterpart of <see cref="CatalogCategoryWriter"/>: <c>GET categories</c> and the <c>category=</c> of <c>facets</c> and <c>narrow</c>. The helper and the routes are written first, and these changes are made on their text. </summary>
public static class PythonCatalogCategory
{
    /// <summary> The Python names of the category tree. </summary>
    public sealed record Names(PythonTable Table, string Key, string Parent, string Name, string ProductField);

    public static Names? NamesFor(CatalogShape shape, PythonTable product, ProjectSettings project)
    {
        return shape.Category is { } c ? NamesOf(c, product, project) : null;
    }

    public static Names NamesOf(CatalogCategory c, PythonTable product, ProjectSettings project)
    {
        var table = PythonTable.Of(c.Table, project);
        return new Names(table, table.FieldOf(c.Key).Name, table.FieldOf(c.Parent).Name, table.FieldOf(c.Name).Name, product.FieldOf(c.ProductColumn).Name);
    }

    private static string Bad => $"raise ApiError(400, \"{CatalogWords.BadFilterTitle}\", problem_type=\"{CatalogWords.BadFilterType}\", detail=\"{CatalogWords.BadFilter}\")";

    /// <summary> The helper text with the category filter in <c>catalog_matching</c> and the function that finds the keys under a category. </summary>
    public static string Helper(string helper, string product, Names n)
    {
        helper = helper.Replace("\r\n", "\n");
        helper = Once(helper, "except_name: str | None = None):", "except_name: str | None = None, within=None):");
        helper = Once(helper, $"    query = select({product}.§KEY)\n", $"    query = select({product}.§KEY)\n    if within is not None:\n        query = query.where({product}.{n.ProductField}.in_(within))\n");
        return helper + $$""""


def catalog_category_keys(session: Session, category: str | None):
    """The key of a category and the keys of every category under it, or None when no category is chosen."""
    if not category:
        return None
    try:
        root = int(category)
    except ValueError:
        {{Bad}}
    rows = session.execute(select({{n.Table.Class}}.{{n.Key}}, {{n.Table.Class}}.{{n.Parent}})).all()
    keys = [root]
    for key in keys:
        for child, up in rows:
            if up == key and child not in keys:
                keys.append(child)
    return keys

"""";
    }

    /// <summary> The routes text with <c>category</c> on <c>facets</c> and <c>narrow</c>, and the categories route. </summary>
    public static string Routes(string routes, Names n, string product)
    {
        routes = routes.Replace("\r\n", "\n");
        routes = Once(routes, "§FACETPARAMS, session:", "§FACETPARAMS, category: str | None = Query(None), session:");
        routes = Once(routes, "§SORTPARAM, session:", "§SORTPARAM, category: str | None = Query(None), session:");
        routes = routes.Replace("    chosen, bounds = catalog_filters(filters, ranges)\n", "    chosen, bounds = catalog_filters(filters, ranges)\n    within = catalog_category_keys(session, category)\n");
        routes = routes.Replace("catalog_matching(q, chosen, bounds)", "catalog_matching(q, chosen, bounds, None, within)").Replace("catalog_matching(q, chosen, bounds, name)", "catalog_matching(q, chosen, bounds, name, within)");
        string t = n.Table.Class;
        return routes + $$""""


@router.get("§ROUTE/{{CatalogPlan.CategoriesRoute}}"§READ)
def catalog_categories(parent: str | None = Query(None), session: Session = Depends(get_session)§USER):
    """The categories under a category (the top ones when none is given) with the number of products under each, and the categories above it."""
    parent_key = None
    if parent:
        try:
            parent_key = int(parent)
        except ValueError:
            {{Bad}}
    rows = session.execute(select({{t}}.{{n.Key}}, {{t}}.{{n.Parent}}, {{t}}.{{n.Name}})).all()
    counts = {key: count for key, count in session.execute(select({{product}}.{{n.ProductField}}, func.count()).where({{product}}.{{n.ProductField}}.is_not(None)).group_by({{product}}.{{n.ProductField}})).all()}
    children: dict = {}
    for key, up, name in rows:
        children.setdefault(up, []).append((key, name))

    def under(key, depth=0):
        return counts.get(key, 0) + (0 if depth > 64 else sum(under(child, depth + 1) for child, _ in children.get(key, [])))

    chips = [{"id": key, "name": name, "count": under(key)} for key, name in sorted(children.get(parent_key, []), key=lambda item: ((item[1] or "").lower(), item[0]))]
    above = {key: (up, name) for key, up, name in rows}
    trail = []
    at = parent_key
    while at is not None and at in above and len(trail) < 64:
        up, name = above[at]
        trail.insert(0, {"id": at, "name": name})
        at = up
    return {"trail": trail, "children": chips}
"""";
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The Python catalog text has no single \"{from}\" to change for the categories.");
        return text.Replace(from, to);
    }
}
