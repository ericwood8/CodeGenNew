using CodeGenNew.Core.Catalog;

namespace CodeGenNew.Core.Python;

/// <summary> The Python counterpart of <see cref="CatalogHomeWriter"/>: <c>GET categories/menu</c>, <c>GET manufacturers</c> and <c>GET featured</c> of the product table's router. </summary>
public static class PythonCatalogHome
{
    /// <summary> The Python names of the home routes. </summary>
    public sealed record Names(bool Menu, bool Manufacturers, string? FeaturedProduct, string? FeaturedCategory, PopularNames? Popular, string? Picture, IReadOnlyList<(string Heading, string? Flag)>? Named = null)
    {
        public bool Strips => FeaturedProduct is not null || FeaturedCategory is not null || Popular is not null || HasNamed;

        public bool HasNamed => Named is { Count: > 0 };
    }

    public sealed record PopularNames(PythonTable Table, string Product, string Quantity);

    public static Names? NamesFor(CatalogShape shape, PythonTable product, ProjectSettings project)
    {
        if (shape.Home is not { } home)
            return null;
        string? Of(ColumnModel? c) => c is null ? null : product.FieldOf(c).Name;
        PopularNames? popular = null;
        if (home.Popular is { } p)
        {
            var table = PythonTable.Of(p.Table, project);
            popular = new PopularNames(table, table.FieldOf(p.Product).Name, table.FieldOf(p.Quantity).Name);
        }
        string? categoryFlag = home.FeaturedCategory is { } flag && shape.Category is { } c ? PythonTable.Of(c.Table, project).FieldOf(flag).Name : null;
        return new Names(home.Menu, home.Manufacturers, Of(home.FeaturedProduct), categoryFlag, popular, Of(home.Picture), home.Named?.Select(strip => (strip.Heading, Of(strip.Flag))).ToList());
    }

    private static string BadLetter => $"raise ApiError(400, \"{CatalogHomeWords.BadLetterTitle}\", problem_type=\"{CatalogHomeWords.BadLetterType}\", detail=\"{CatalogHomeWords.BadLetter}\")";

    /// <summary> The routes text, with the tokens the catalog routes use (<c>§ROUTE</c>, <c>§READ</c>, <c>§USER</c>). </summary>
    public static string Routes(PythonCatalogWriter.Names n)
    {
        var h = n.Home!;
        string text = "";
        if (h.Menu && n.Category is { } c)
            text += MenuText(n, c);
        if (h.Manufacturers && n.Maker is not null)
            text += ManufacturersText(n);
        if (h.Strips)
            text += FeaturedText(n, h);
        return text;
    }

    private static string MenuText(PythonCatalogWriter.Names n, PythonCatalogCategory.Names c)
    {
        string t = c.Table.Class, p = n.Product.Class;
        return $$""""


@router.get("§ROUTE/{{CatalogPlan.CategoriesRoute}}/{{CatalogHomeWords.MenuRoute}}"§READ)
def catalog_menu(session: Session = Depends(get_session)§USER):
    """The top categories, each with the categories directly under it and the number of products under each."""
    rows = session.execute(select({{t}}.{{c.Key}}, {{t}}.{{c.Parent}}, {{t}}.{{c.Name}})).all()
    counts = {key: count for key, count in session.execute(select({{p}}.{{c.ProductField}}, func.count()).where({{p}}.{{c.ProductField}}.is_not(None)).group_by({{p}}.{{c.ProductField}})).all()}
    children: dict = {}
    for key, up, name in rows:
        children.setdefault(up, []).append((key, name))

    def under(key, depth=0):
        return counts.get(key, 0) + (0 if depth > 64 else sum(under(child, depth + 1) for child, _ in children.get(key, [])))

    def ordered(up):
        return sorted(children.get(up, []), key=lambda item: ((item[1] or "").lower(), item[0]))

    return {"categories": [{"id": key, "name": name, "count": under(key), "children": [{"id": child, "name": label, "count": under(child)} for child, label in ordered(key)]} for key, name in ordered(None)]}
"""";
    }

    private static string ManufacturersText(PythonCatalogWriter.Names n)
    {
        string p = n.Product.Class, maker = n.Maker!;
        return $$""""


@router.get("§ROUTE/{{CatalogHomeWords.ManufacturersRoute}}"§READ)
def catalog_manufacturers(q: str | None = Query(None), {{CatalogHomeWords.LetterParameter}}: str | None = Query(None), session: Session = Depends(get_session)§USER):
    """The manufacturers with the number of products of each, and the letters that have one; letter keeps one letter and q the names that have the text."""
    if {{CatalogHomeWords.LetterParameter}} and len({{CatalogHomeWords.LetterParameter}}) != 1:
        {{BadLetter}}
    rows = session.execute(select({{p}}.{{maker}}, func.count()).where({{p}}.{{maker}}.is_not(None), {{p}}.{{maker}} != "").group_by({{p}}.{{maker}})).all()
    names = sorted(({"name": name.strip(), "count": count} for name, count in rows), key=lambda item: (item["name"].lower(), item["name"]))

    def first(name):
        initial = name.strip()[:1].upper()
        return initial if len(initial) == 1 and initial.isalpha() else "{{CatalogHomeWords.OtherLetter}}"

    letters = sorted({first(item["name"]) for item in names}, key=lambda letter: (letter == "{{CatalogHomeWords.OtherLetter}}", letter))
    term = (q or "").strip().lower()
    items = [item for item in names if (not {{CatalogHomeWords.LetterParameter}} or first(item["name"]) == {{CatalogHomeWords.LetterParameter}}.upper()) and (not term or term in item["name"].lower())]
    return {"letters": letters, "items": items}
"""";
    }

    private static string FeaturedText(PythonCatalogWriter.Names n, Names h)
    {
        string p = n.Product.Class;
        var columns = new List<string> { $"{p}.{n.Key}" };
        foreach (string? f in new[] { n.Title, n.Code, n.Maker, h.Picture })
            if (f is not null && !columns.Contains($"{p}.{f}"))
                columns.Add($"{p}.{f}");
        string Field(string? field, string json) => field is null ? $"\"{json}\": None" : $"\"{json}\": row.{field}";
        string select = string.Join(", ", columns);
        string featured = "    featured = []\n";
        if (h.FeaturedProduct is { } flag)
            featured = $"    featured = [tile(row) for row in session.execute(select({select}).where({p}.{flag} == True).order_by({p}.{n.Key}).limit({CatalogHomeWords.StripSize})).all()]  # noqa: E712\n";
        string popular = "    popular = []\n";
        if (h.Popular is { } l)
        {
            string lt = l.Table.Class;
            popular = $$"""
    totals = session.execute(select({{lt}}.{{l.Product}}, func.sum({{lt}}.{{l.Quantity}}).label("total")).where({{lt}}.{{l.Product}}.is_not(None)).group_by({{lt}}.{{l.Product}}).order_by(func.sum({{lt}}.{{l.Quantity}}).desc(), {{lt}}.{{l.Product}}).limit({{CatalogHomeWords.StripSize}})).all()
    ids = [total[0] for total in totals]
    found = {row.{{n.Key}}: tile(row) for row in session.execute(select({{select}}).where({{p}}.{{n.Key}}.in_(ids))).all()} if ids else {}
    popular = [found[key] for key in ids if key in found]

""";
        }
        string categories = "    categories = []\n";
        if (h.FeaturedCategory is { } cflag && n.Category is { } c)
        {
            string t = c.Table.Class;
            categories = $"    categories = [{{\"id\": key, \"name\": name}} for key, name in session.execute(select({t}.{c.Key}, {t}.{c.Name}).where({t}.{cflag} == True).order_by({t}.{c.Name}, {t}.{c.Key}).limit({CatalogHomeWords.StripSize})).all()]  # noqa: E712\n";
        }
        string strips = "";
        if (h.HasNamed)
        {
            strips = "    strips = []\n";
            foreach (var (heading, stripFlag) in h.Named!)
                strips += stripFlag is null
                    ? $"    strips.append({{\"name\": {PythonNames.Str(heading)}, \"products\": list(popular)}})\n"
                    : $"    strips.append({{\"name\": {PythonNames.Str(heading)}, \"products\": [tile(row) for row in session.execute(select({select}).where({p}.{stripFlag} == True).order_by({p}.{n.Key}).limit({CatalogHomeWords.StripSize})).all()]}})  # noqa: E712\n";
        }
        string every = h.HasNamed ? "featured + popular + [tile for strip in strips for tile in strip[\"products\"]]" : "featured + popular";
        string shown = n.Availability is null ? "" : "    named = catalog_availability(session, [tile[\"id\"] for tile in " + every + "])" + (n.Availability.Branch ? " if availability_on(request.url.hostname) else {}" : "") + "\n    for tile in " + every + ":\n        tile[\"availability\"] = named.get(tile[\"id\"])\n";
        return $$$""""


@router.get("§ROUTE/{{{CatalogHomeWords.FeaturedRoute}}}"§READ)
def catalog_featured({{{(n.Availability?.Branch == true ? "request: Request, " : "")}}}session: Session = Depends(get_session)§USER):
    """The strips of the home page: the featured products, the popular products (the most quantity on the lines) and the featured categories."""

    def tile(row):
        return {"id": row.{{{n.Key}}}, {{{Field(n.Title, "title")}}}, {{{Field(n.Code, "code")}}}, {{{Field(n.Maker, "maker")}}}, {{{Field(h.Picture, "picture")}}}}

{{{featured}}}{{{popular}}}{{{categories}}}{{{strips}}}{{{shown}}}    return {"products": featured, "popular": popular, "categories": categories{{{(h.HasNamed ? ", \"strips\": strips" : "")}}}}
"""";
    }
}
