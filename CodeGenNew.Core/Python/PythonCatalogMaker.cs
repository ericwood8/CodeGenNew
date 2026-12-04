using CodeGenNew.Core.Catalog;

namespace CodeGenNew.Core.Python;

/// <summary> The Python counterpart of <see cref="CatalogMakerWriter"/>: the Manufacturer facet, chosen with <c>filter=Manufacturer:Southwire</c>. The helper and the routes are written first, and these changes are made on their text. </summary>
public static class PythonCatalogMaker
{
    private static string Maker => CatalogMakerWriter.Name.ToLowerInvariant();

    public static string Helper(string helper, string maker)
    {
        helper = helper.Replace("\r\n", "\n");
        return Once(helper, "        query = query.where(§PRODUCT.§KEY.in_(select(§ATTR.§APRODUCT).where(§ATTR.§ANAME == name, §ATTR.§AVALUE.in_(values))))",
            $"        if name.lower() == \"{Maker}\":\n            query = query.where(§PRODUCT.{maker}.in_(values))\n            continue\n        query = query.where(§PRODUCT.§KEY.in_(select(§ATTR.§APRODUCT).where(§ATTR.§ANAME == name, §ATTR.§AVALUE.in_(values))))");
    }

    public static string Routes(string routes, string product, string maker, bool within)
    {
        routes = routes.Replace("\r\n", "\n");
        routes = Once(routes, "    for name in [*chosen, *(b[0] for b in bounds)]:", $"    for name in [*(chosen_name for chosen_name in chosen if chosen_name.lower() != \"{Maker}\"), *(b[0] for b in bounds)]:");
        return Once(routes, "    return {\"total\": session.scalar(select(func.count()).select_from(catalog_matching(q, chosen, bounds).subquery())), \"facets\": groups}",
            $$""""
    maker_scope = catalog_matching(q, chosen, bounds, "{{CatalogMakerWriter.Name}}"{{(within ? ", within" : "")}})
    maker_picked = next((values for chosen_name, values in chosen.items() if chosen_name.lower() == "{{Maker}}"), [])
    maker_count = func.count()
    maker_rows = session.execute(select({{product}}.{{maker}}, maker_count).where({{product}}.{{maker}}.is_not(None), {{product}}.§KEY.in_(maker_scope)).group_by({{product}}.{{maker}}).order_by(maker_count.desc(), {{product}}.{{maker}}).limit(value_limit)).all()
    maker_values = [{"value": value, "count": count, "selected": value in maker_picked} for value, count in maker_rows]
    for value in maker_picked:
        if not any(item["value"] == value for item in maker_values):
            maker_values.append({"value": value, "count": 0, "selected": True})
    if maker_values:
        groups.append({"name": "{{CatalogMakerWriter.Name}}", "values": maker_values, "min": None, "max": None, "selectedMin": None, "selectedMax": None})
    return {"total": session.scalar(select(func.count()).select_from(catalog_matching(q, chosen, bounds).subquery())), "facets": groups}
"""");
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The Python catalog text has no single \"{from}\" to change for the manufacturer.");
        return text.Replace(from, to);
    }
}
