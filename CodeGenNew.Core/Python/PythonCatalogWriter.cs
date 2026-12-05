using CodeGenNew.Core.Catalog;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="CatalogWriter"/> (<c>FacetTables</c>): the product table's router gets <c>GET facets</c> and <c>GET narrow</c>. Several values of one attribute are alternatives, different attributes all have to match,
/// a range keeps the products with a number of that attribute between its ends, and an attribute is counted without its own filter, so the other values of the attribute that was chosen stay on the list.
/// The keyword is read in the product's text columns and in the attribute values; it lowers both sides, so the answer does not depend on the collation (with <c>FacetFullText</c> on SQL Server it is a CONTAINS condition). </summary>
public static class PythonCatalogWriter
{
    /// <summary> The Python names the facet routes of a product table need. </summary>
    public sealed record Names(PythonTable Product, PythonTable Attributes, string Key, string AProduct, string AName, string AValue, string? ANumber, bool FullText, IReadOnlyList<string> Search, string? Title, string? Code, string? Detail, bool Compare = false, bool IntegerKey = true, bool Controls = false, string? Maker = null, PythonCatalogCategory.Names? Category = null, PythonCatalogStock.Names? Stock = null, PageNames? Page = null, PythonCatalogHome.Names? Home = null, PythonCatalogAvailability.Names? Availability = null)
    {
        /// <summary> The tables whose model the routes read. </summary>
        public IEnumerable<PythonTable> Related => new[] { Attributes, Category?.Table, Stock?.Level, Page?.Trail?.Table, Page?.Documents?.Table, Home?.Popular?.Table }.OfType<PythonTable>().Where(t => t.Class != Product.Class);
    }

    /// <summary> The Python names of the product page: the manufacturer, UPC and picture fields and the category tree of the path. </summary>
    public sealed record PageNames(string? Maker, string? Upc, string? Picture, PythonCatalogCategory.Names? Trail, DocumentNames? Documents = null);

    /// <summary> The Python names of the documents table. </summary>
    public sealed record DocumentNames(PythonTable Table, string Key, string Product, string Name, string Url, string? Kind);

    /// <summary> The sqlalchemy words the routes need. </summary>
    public static string[] SqlAlchemyWords => ["func", "or_"];

    public static Names? NamesFor(CatalogShape? shape, PythonTable product, ProjectSettings project)
    {
        if (shape is null)
            return null;
        var attributes = PythonTable.Of(shape.Attributes, project);
        string? Of(ColumnModel? c) => c is null ? null : product.FieldOf(c).Name;
        return new Names(product, attributes, product.FieldOf(shape.Key).Name, attributes.FieldOf(shape.AttributeProduct).Name, attributes.FieldOf(shape.AttributeName).Name, attributes.FieldOf(shape.AttributeValue).Name,
            shape.AttributeNumber is null ? null : attributes.FieldOf(shape.AttributeNumber).Name, shape.FullText, shape.SearchColumns.Select(c => product.FieldOf(c).Name).ToList(), Of(shape.Title), Of(shape.Code), Of(shape.Detail), shape.Compare, shape.Key.IsIntegerColumn, shape.Controls, Of(shape.Maker), PythonCatalogCategory.NamesFor(shape, product, project), PythonCatalogStock.NamesFor(shape, product, project),
            shape.Page is { } page ? new PageNames(Of(shape.Maker), Of(page.Upc), Of(page.Picture), page.Trail is { } trail ? PythonCatalogCategory.NamesOf(trail, product, project) : null, page.Documents is { } docs ? DocumentNamesOf(docs, project) : null) : null, PythonCatalogHome.NamesFor(shape, product, project), PythonCatalogAvailability.NamesFor(shape, product));
    }

    public static string Helper(Names n)
    {
        string text = n.FullText ? FullTextText + HelperText : HelperText;
        if (n.Stock is not null)
            text = PythonCatalogStock.Helper(text, n.Stock);
        if (n.Controls && n.Maker is not null)
            text = PythonCatalogMaker.Helper(text, n.Maker);
        if (n.Availability is not null)
            text = PythonCatalogAvailability.Helper(text, n.Availability, n.Stock);
        return Fill(n.Category is null ? text : PythonCatalogCategory.Helper(text, "§PRODUCT", n.Category), n);
    }

    public static string Routes(Names n, string route, string readDepends, string userParameter) =>
        Fill((n.Category is null ? StockRoutes(n, RouteText) : PythonCatalogCategory.Routes(StockRoutes(n, RouteText), n.Category, "§PRODUCT")) + (n.Compare ? CompareText : "") + (n.Page is null ? "" : PageText(n)) + (n.Home is null ? "" : PythonCatalogHome.Routes(n)), n, ("§ROUTE", route), ("§READ", readDepends), ("§USER", userParameter), ("§FACETSROUTE", CatalogPlan.FacetsRoute), ("§NARROWROUTE", CatalogPlan.NarrowRoute),
            ("§COMPARE", CatalogPlan.CompareRoute), ("§FACETPARAMS", n.Controls ? ", all_names: list[str] | None = Query(None, alias=\"all\"), facet_search: str | None = Query(None, alias=\"facetSearch\")" : ""), ("§FACETPRE", FacetPre(n)), ("§LOOPPRE", FacetLoopPre(n)), ("§EXTRA", n.Controls ? ", *extra" : ""), ("§LIMITHERE", n.Controls ? "limit_here" : "value_limit"), ("§SORTPARAM", n.Controls ? ", sort: str | None = Query(None)" : ""), ("§SORTCODE", SortCode(n)), ("§ORDERBY", n.Controls ? "*order" : $"{n.Product.Class}.{n.Key}"), ("§KEYCAST", n.IntegerKey ? "int" : "str"), ("§MINCOMPARE", CatalogPlan.MinCompare.ToString()), ("§MAXCOMPARE", CatalogPlan.MaxCompare.ToString()),
            ("§BADCOMPARETITLE", CatalogWords.BadCompareTitle), ("§BADCOMPARETYPE", CatalogWords.BadCompareType), ("§W_BADCOMPARE", CatalogWords.BadCompare),
            ("§CTITLE", n.Title is null ? "None" : $"row.{n.Title}"), ("§CCODE", n.Code is null ? "None" : $"row.{n.Code}"),
            ("§CCOLUMNS", string.Join(", ", new[] { $"{n.Product.Class}.{n.Key}", n.Title is null ? null : $"{n.Product.Class}.{n.Title}", n.Code is null ? null : $"{n.Product.Class}.{n.Code}" }.Where(c => c is not null))));

    private static DocumentNames DocumentNamesOf(CatalogDocuments d, ProjectSettings project)
    {
        var table = PythonTable.Of(d.Table, project);
        return new DocumentNames(table, table.FieldOf(d.Key).Name, table.FieldOf(d.Product).Name, table.FieldOf(d.Name).Name, table.FieldOf(d.Url).Name, d.Kind is null ? null : table.FieldOf(d.Kind).Name);
    }

    private static string PageText(Names n)
    {
        string p = n.Product.Class, a = n.Attributes.Class;
        var g = n.Page!;
        string Field(string? field, string json) => field is null ? $"\"{json}\": None" : $"\"{json}\": row.{field}";
        var columns = new List<string> { $"{p}.{n.Key}" };
        foreach (string? f in new[] { n.Title, n.Code, g.Maker, g.Upc, g.Picture, n.Detail })
            if (f is not null && !columns.Contains($"{p}.{f}"))
                columns.Add($"{p}.{f}");
        string trailRead = "    trail = []\n";
        if (g.Trail is { } t)
        {
            columns.Add($"{p}.{t.ProductField}");
            string c = t.Table.Class;
            trailRead = $"    trail = []\n    at = row.{t.ProductField}\n    if at is not None:\n        tree = {{key: (up, name) for key, up, name in session.execute(select({c}.{t.Key}, {c}.{t.Parent}, {c}.{t.Name})).all()}}\n"
                + "        while at is not None and at in tree and len(trail) < 64:\n            up, name = tree[at]\n            trail.insert(0, {\"id\": at, \"name\": name})\n            at = up\n";
        }
        string documents = "    documents = []\n";
        if (g.Documents is { } d)
        {
            string dt = d.Table.Class;
            string kind = d.Kind is null ? "None" : $"{dt}.{d.Kind}";
            string order = d.Kind is null ? $"{dt}.{d.Name}, {dt}.{d.Key}" : $"{dt}.{d.Kind}, {dt}.{d.Name}, {dt}.{d.Key}";
            documents = $"    documents = [{{\"id\": key, \"name\": name, \"kind\": kind, \"url\": url}} for key, name, kind, url in session.execute(select({dt}.{d.Key}, {dt}.{d.Name}, {kind}, {dt}.{d.Url}).where({dt}.{d.Product} == id).order_by({order})).all()]\n";
        }
        return $$$""""


@router.get("§ROUTE/{id}/{{{CatalogPlan.PageRoute}}}"§READ)
def catalog_page(id: §KEYCAST, session: Session = Depends(get_session)§USER):
    """The page of one product: its fields, the category path from the top and the values of each attribute; 404 when there is no such product."""
    row = session.execute(select({{{string.Join(", ", columns)}}}).where({{{p}}}.{{{n.Key}}} == id)).first()
    if row is None:
        raise ApiError(404, "Not found.")
{{{trailRead}}}    attributes = session.execute(select({{{a}}}.{{{n.AName}}}, {{{a}}}.{{{n.AValue}}}).where({{{a}}}.{{{n.AProduct}}} == id, {{{a}}}.{{{n.AValue}}}.is_not(None))).all()
    names = sorted({name for name, _ in attributes}, key=lambda text: (text.lower(), text))
    product = {"id": row.{{{n.Key}}}, {{{Field(n.Title, "title")}}}, {{{Field(n.Code, "code")}}}, {{{Field(g.Maker, "maker")}}}, {{{Field(g.Upc, "upc")}}}, {{{Field(g.Picture, "picture")}}}, {{{Field(n.Detail, "detail")}}}}
{{{documents}}}    return {"product": product, "trail": trail, "documents": documents, "attributes": [{"name": name, "values": sorted({value for other, value in attributes if other == name})} for name in names]}
"""";
    }

    private static string StockRoutes(Names n, string routes)
    {
        routes = n.Stock is null ? routes : PythonCatalogStock.Routes(routes, "§PRODUCT", n.Category is not null);
        routes = n.Availability is null ? routes : PythonCatalogAvailability.Routes(routes, n.Availability, n.Stock is not null);
        return n.Controls && n.Maker is not null ? PythonCatalogMaker.Routes(routes, "§PRODUCT", n.Maker, n.Category is not null) : routes;
    }

    private static string FacetPre(Names n)
    {
        if (!n.Controls)
            return "";
        return "\n    search_name, colon, search_text = (facet_search or \"\").partition(\":\")\n"
            + "    if facet_search and (not search_name.strip() or not colon):\n"
            + $"        raise ApiError(400, \"{CatalogWords.BadFilterTitle}\", problem_type=\"{CatalogWords.BadFilterType}\", detail=\"{CatalogWords.BadFilter}\")\n"
            + "    all_lower = [item.lower() for item in all_names or []]\n"
            + "    search_text = search_text.strip().lower()";
    }

    private static string FacetLoopPre(Names n)
    {
        if (!n.Controls)
            return "";
        string a = n.Attributes.Class;
        return $"        extra = [func.lower({a}.{n.AValue}).contains(search_text, autoescape=True)] if search_text and search_name.strip().lower() == name.lower() else []\n"
            + "        limit_here = 100 if name.lower() in all_lower else value_limit\n";
    }

    private static string SortCode(Names n)
    {
        if (!n.Controls)
            return "";
        string p = n.Product.Class;
        var orders = new List<string>();
        foreach (var (word, column) in new[] { ("name", n.Title), ("code", n.Code), ("maker", n.Maker) })
            if (column is not null)
            {
                orders.Add($"\"{word}\": [{p}.{column}, {p}.{n.Key}]");
                orders.Add($"\"-{word}\": [{p}.{column}.desc(), {p}.{n.Key}]");
            }
        return $"    orders = {{{string.Join(", ", orders)}}}\n"
            + "    if sort is not None and sort != \"relevance\" and sort not in orders:\n"
            + $"        raise ApiError(400, \"{CatalogWords.BadSortTitle}\", problem_type=\"{CatalogWords.BadSortType}\", detail=\"{CatalogWords.BadSort}\")\n"
            + $"    order = orders.get(sort or \"\", [{p}.{n.Key}])\n";
    }

    private const string CompareText = """"


@router.get("§ROUTE/§COMPARE"§READ)
def catalog_compare(ids: list[str] | None = Query(None), session: Session = Depends(get_session)§USER):
    """Two to six products side by side: one row for each attribute name any of them has, with the value of each product and whether they differ."""
    keys = []
    for raw in ids or []:
        for part in raw.split(","):
            part = part.strip()
            if not part:
                continue
            try:
                key = §KEYCAST(part)
            except ValueError:
                raise ApiError(400, "§BADCOMPARETITLE", problem_type="§BADCOMPARETYPE", detail="§W_BADCOMPARE")
            if key not in keys:
                keys.append(key)
    if len(keys) < §MINCOMPARE or len(keys) > §MAXCOMPARE:
        raise ApiError(400, "§BADCOMPARETITLE", problem_type="§BADCOMPARETYPE", detail="§W_BADCOMPARE")
    found = {row.§KEY: row for row in session.execute(select(§CCOLUMNS).where(§PRODUCT.§KEY.in_(keys))).all()}
    order = [key for key in keys if key in found]
    products = [{"id": key, "title": §CTITLE, "code": §CCODE} for key in order for row in [found[key]]]
    attributes = session.execute(select(§ATTR.§APRODUCT, §ATTR.§ANAME, §ATTR.§AVALUE).where(§ATTR.§APRODUCT.in_(order))).all()
    rows = []
    for name in sorted({attribute[1] for attribute in attributes}, key=lambda text: (text.lower(), text)):
        values = []
        for key in order:
            mine = sorted({attribute[2] for attribute in attributes if attribute[1] == name and attribute[0] == key and attribute[2] is not None})
            values.append(", ".join(mine) if mine else None)
        rows.append({"name": name, "values": values, "differs": len(set(values)) > 1})
    return {"products": products, "attributes": rows}
"""";

    private static string Fill(string text, Names n, params (string Token, string Value)[] more)
    {
        string p = n.Product.Class, a = n.Attributes.Class;
        string pick(string? field, string json) => field is null ? $"\"{json}\": None" : $"\"{json}\": row.{field}";
        var columns = new List<string> { $"{p}.{n.Key}" };
        foreach (string? f in new[] { n.Title, n.Code, n.Detail, n.Availability?.Lead, n.Availability?.Minimum })
            if (f is not null && !columns.Contains($"{p}.{f}"))
                columns.Add($"{p}.{f}");
        var hits = n.Search.Select(f => n.FullText ? $"func.contains({p}.{f}, fts)" : $"func.lower({p}.{f}).contains(term, autoescape=True)").ToList();
        hits.Add(n.FullText
            ? $"{p}.{n.Key}.in_(select({a}.{n.AProduct}).where(func.contains({a}.{n.AValue}, fts)))"
            : $"{p}.{n.Key}.in_(select({a}.{n.AProduct}).where(func.lower({a}.{n.AValue}).contains(term, autoescape=True)))");
        string number = n.ANumber is null ? "" : $"""

    for name, low, high in bounds:
        if except_name is not None and name.lower() == except_name.lower():
            continue
        numbers = select({a}.{n.AProduct}).where({a}.{n.AName} == name, {a}.{n.ANumber}.is_not(None))
        if low is not None:
            numbers = numbers.where({a}.{n.ANumber} >= low)
        if high is not None:
            numbers = numbers.where({a}.{n.ANumber} <= high)
        query = query.where({p}.{n.Key}.in_(numbers))
""";
        string bounds = n.ANumber is null ? "low, high = None, None" : $"low, high = session.execute(select(func.min({a}.{n.ANumber}), func.max({a}.{n.ANumber})).where({a}.{n.AName} == name, {a}.{n.ANumber}.is_not(None), {a}.{n.AProduct}.in_(catalog_matching(q, chosen, bounds, name)))).one()";
        var values = new List<(string, string)>
        {
            ("§PRODUCT", p), ("§ATTR", a), ("§KEY", n.Key), ("§APRODUCT", n.AProduct), ("§ANAME", n.AName), ("§AVALUE", n.AValue),
            ("§SEARCHTERM", n.FullText ? "fts = catalog_full_text(text)" : "term = (text or \"\").strip().lower()"), ("§SEARCHIF", n.FullText ? "if fts:" : "if term:"),
            ("§SEARCH", string.Join(", ", hits)), ("§NUMBER", number), ("§BOUNDS", bounds),
            ("§COLUMNS", string.Join(", ", columns)),
            ("§ITEM", $"{{\"id\": row.{n.Key}, {pick(n.Title, "title")}, {pick(n.Code, "code")}, {pick(n.Detail, "detail")}}}"),
            ("§MAXFACETS", CatalogPlan.MaxFacets.ToString()), ("§MAXVALUES", CatalogPlan.MaxValues.ToString()), ("§PAGESIZE", CatalogPlan.DefaultPageSize), ("§MAXPAGE", CatalogPlan.MaxPageSize.ToString()),
            ("§BADFILTERTITLE", CatalogWords.BadFilterTitle), ("§BADFILTERTYPE", CatalogWords.BadFilterType), ("§W_BADFILTER", CatalogWords.BadFilter),
            ("§BADPAGETITLE", CatalogWords.BadPageTitle), ("§BADPAGETYPE", CatalogWords.BadPageType), ("§W_BADPAGE", CatalogWords.BadPage),
        };
        values.AddRange(more);
        return TemplateText.Fill(text, [.. values]);
    }

    private const string FullTextText = """"
def catalog_full_text(text: str | None) -> str | None:
    """The text as a CONTAINS condition: each word as a prefix, all of them required."""
    words = [word.replace('"', "").replace("*", "") for word in (text or "").split()]
    words = [word for word in words if word]
    return " AND ".join(f'"{word}*"' for word in words) if words else None


"""";

    private const string HelperText = """"
def catalog_number(text: str) -> Decimal | None:
    """A number of a range, or None when the end is left empty; anything else is a bad filter."""
    if not text:
        return None
    if not re.fullmatch(r"[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?", text):
        raise ApiError(400, "§BADFILTERTITLE", problem_type="§BADFILTERTYPE", detail="§W_BADFILTER")
    return Decimal(text)


def catalog_filters(filters: list[str] | None, ranges: list[str] | None = None):
    """The chosen values by attribute name (each is written Name:Value) and the chosen ranges (each is written Name:Min:Max): several values of one attribute are alternatives, different attributes all have to match."""
    chosen: dict[str, list[str]] = {}
    spelled: dict[str, str] = {}
    for raw in filters or []:
        name, colon, value = raw.partition(":")
        name, value = name.strip(), value.strip()
        if not colon or not name or not value:
            raise ApiError(400, "§BADFILTERTITLE", problem_type="§BADFILTERTYPE", detail="§W_BADFILTER")
        values = chosen.setdefault(spelled.setdefault(name.lower(), name), [])
        if value not in values:
            values.append(value)
    bounds: list[tuple[str, Decimal | None, Decimal | None]] = []
    for raw in ranges or []:
        head, _, high = raw.rpartition(":")
        name, _, low = head.rpartition(":")
        name, low, high = name.strip(), low.strip(), high.strip()
        if not name or (not low and not high):
            raise ApiError(400, "§BADFILTERTITLE", problem_type="§BADFILTERTYPE", detail="§W_BADFILTER")
        bounds.append((name, catalog_number(low), catalog_number(high)))
    return chosen, bounds


def catalog_matching(text: str | None, chosen: dict[str, list[str]], bounds: list, except_name: str | None = None):
    """The keys of the products that match the keyword (in the product's text columns and in the attribute values) and every chosen attribute but the one named in except_name."""
    query = select(§PRODUCT.§KEY)
    §SEARCHTERM
    §SEARCHIF
        query = query.where(or_(§SEARCH))
    for name, values in chosen.items():
        if except_name is not None and name.lower() == except_name.lower():
            continue
        query = query.where(§PRODUCT.§KEY.in_(select(§ATTR.§APRODUCT).where(§ATTR.§ANAME == name, §ATTR.§AVALUE.in_(values))))§NUMBER
    return query
"""";

    private const string RouteText = """"
@router.get("§ROUTE/§FACETSROUTE"§READ)
def catalog_facets(q: str | None = Query(None), filters: list[str] | None = Query(None, alias="filter"), ranges: list[str] | None = Query(None, alias="range"), max_facets: int | None = Query(None, alias="maxFacets"), max_values: int | None = Query(None, alias="maxValues")§FACETPARAMS, session: Session = Depends(get_session)§USER):
    """The attributes of the products that match the keyword and the filters (the most common first), each with its values and the number of products that carry them, and the lowest and highest number it has. An attribute is counted without its own filter."""
    chosen, bounds = catalog_filters(filters, ranges)
    facet_limit = min(max(§MAXFACETS if max_facets is None else max_facets, 1), 50)
    value_limit = min(max(§MAXVALUES if max_values is None else max_values, 1), 100)§FACETPRE
    products = func.count(func.distinct(§ATTR.§APRODUCT))
    names = [row[0] for row in session.execute(select(§ATTR.§ANAME, products).where(§ATTR.§APRODUCT.in_(catalog_matching(q, chosen, bounds))).group_by(§ATTR.§ANAME).order_by(products.desc(), §ATTR.§ANAME).limit(facet_limit)).all()]
    for name in [*chosen, *(b[0] for b in bounds)]:
        if not any(shown.lower() == name.lower() for shown in names):
            names.append(name)
    groups = []
    for name in names:
        selected = next((values for chosen_name, values in chosen.items() if chosen_name.lower() == name.lower()), [])
        picked = next((b for b in bounds if b[0].lower() == name.lower()), None)
        counted = func.count(func.distinct(§ATTR.§APRODUCT))
§LOOPPRE        rows = session.execute(select(§ATTR.§AVALUE, counted).where(§ATTR.§ANAME == name, §ATTR.§AVALUE.is_not(None), §ATTR.§APRODUCT.in_(catalog_matching(q, chosen, bounds, name))§EXTRA).group_by(§ATTR.§AVALUE).order_by(counted.desc(), §ATTR.§AVALUE).limit(§LIMITHERE)).all()
        values = [{"value": value, "count": count, "selected": value in selected} for value, count in rows]
        for value in selected:
            if not any(item["value"] == value for item in values):
                values.append({"value": value, "count": 0, "selected": True})
        §BOUNDS
        groups.append({"name": name, "values": values, "min": low, "max": high, "selectedMin": picked[1] if picked else None, "selectedMax": picked[2] if picked else None})
    return {"total": session.scalar(select(func.count()).select_from(catalog_matching(q, chosen, bounds).subquery())), "facets": groups}


@router.get("§ROUTE/§NARROWROUTE"§READ)
def catalog_narrow(q: str | None = Query(None), filters: list[str] | None = Query(None, alias="filter"), ranges: list[str] | None = Query(None, alias="range"), page: int | None = Query(None), page_size: int | None = Query(None, alias="pageSize")§SORTPARAM, session: Session = Depends(get_session)§USER):
    """The page of products that match the keyword and the filters, in key order."""
    chosen, bounds = catalog_filters(filters, ranges)
    if (page is not None and page < 1) or (page_size is not None and page_size < 1):
        raise ApiError(400, "§BADPAGETITLE", problem_type="§BADPAGETYPE", detail="§W_BADPAGE")
§SORTCODE    size = min(§PAGESIZE if page_size is None else page_size, §MAXPAGE)
    number = 1 if page is None else page
    matching = catalog_matching(q, chosen, bounds)
    total = session.scalar(select(func.count()).select_from(matching.subquery()))
    rows = session.execute(select(§COLUMNS).where(§PRODUCT.§KEY.in_(matching)).order_by(§ORDERBY).offset((number - 1) * size).limit(size)).all()
    return {"total": total, "page": number, "pageSize": size, "items": [§ITEM for row in rows]}
"""";
}
