using CodeGenNew.Core.Catalog;

namespace CodeGenNew.Core.Python;

/// <summary> The Python counterpart of <see cref="CatalogStockWriter"/>: the Stock Indicator facet, chosen with <c>filter=Stock Indicator:In stock</c>. The helper and the routes are written first, and these changes are made on their text. </summary>
public static class PythonCatalogStock
{
    public sealed record Names(PythonTable Level, string Item, string OnHand, string Reserved, string? Reorder);

    public static Names? NamesFor(CatalogShape shape, PythonTable product, ProjectSettings project)
    {
        if (shape.Stock is not { } stock)
            return null;
        var level = PythonTable.Of(stock.Level, project);
        return new Names(level, level.FieldOf(stock.Item).Name, level.FieldOf(stock.OnHand).Name, level.FieldOf(stock.Reserved).Name, stock.Reorder is null ? null : level.FieldOf(stock.Reorder).Name);
    }

    private static string Stock => CatalogWords.StockName.ToLowerInvariant();

    public static string Helper(string helper, Names n)
    {
        helper = helper.Replace("\r\n", "\n");
        helper = Once(helper, "            continue\n        query = query.where(§PRODUCT.§KEY.in_(select(§ATTR.§APRODUCT)",
            $"            continue\n        if name.lower() == \"{Stock}\":\n            query = query.where(catalog_stock(values))\n            continue\n        query = query.where(§PRODUCT.§KEY.in_(select(§ATTR.§APRODUCT)");
        string l = n.Level.Class;
        string reorder = n.Reorder is null ? "func.coalesce(0, 0)" : $"select(func.coalesce(func.sum({l}.{n.Reorder}), 0)).where({l}.{n.Item} == §PRODUCT.§KEY).scalar_subquery()";
        return helper + $$""""


def catalog_stock(states):
    """The products whose stock is in one of the states of the Stock Indicator: in stock (more available than the reorder level), low stock (available, but no more than the reorder level) or out of stock."""
    available = select(func.coalesce(func.sum({{l}}.{{n.OnHand}} - {{l}}.{{n.Reserved}}), 0)).where({{l}}.{{n.Item}} == §PRODUCT.§KEY).scalar_subquery()
    reorder = {{reorder}}
    parts = []
    if "{{CatalogWords.StockIn}}" in states:
        parts.append((available > 0) & ((reorder <= 0) | (available > reorder)))
    if "{{CatalogWords.StockLow}}" in states:
        parts.append((available > 0) & (reorder > 0) & (available <= reorder))
    if "{{CatalogWords.StockOut}}" in states:
        parts.append(available <= 0)
    if not parts:
        return (available > 0) & (available < 0)
    return or_(*parts)

"""";
    }

    public static string Routes(string routes, string product, bool within)
    {
        routes = routes.Replace("\r\n", "\n");
        routes = Once(routes, "        if not any(shown.lower() == name.lower() for shown in names):", $"        if name.lower() != \"{Stock}\" and not any(shown.lower() == name.lower() for shown in names):");
        string scope = within ? ", within" : "";
        return Once(routes, "    return {\"total\": session.scalar(select(func.count()).select_from(catalog_matching(q, chosen, bounds).subquery())), \"facets\": groups}",
            $$""""
    stock_scope = catalog_matching(q, chosen, bounds, "{{CatalogWords.StockName}}"{{(within ? ", within" : "")}})
    stock_picked = next((values for chosen_name, values in chosen.items() if chosen_name.lower() == "{{Stock}}"), [])
    stock_values = []
    for label in ("{{CatalogWords.StockIn}}", "{{CatalogWords.StockLow}}", "{{CatalogWords.StockOut}}"):
        stock_count = session.scalar(select(func.count()).select_from({{product}}).where({{product}}.§KEY.in_(stock_scope), catalog_stock([label])))
        if stock_count or label in stock_picked:
            stock_values.append({"value": label, "count": stock_count, "selected": label in stock_picked})
    if stock_values:
        groups.append({"name": "{{CatalogWords.StockName}}", "values": stock_values, "min": None, "max": None, "selectedMin": None, "selectedMax": None})
    return {"total": session.scalar(select(func.count()).select_from(catalog_matching(q, chosen, bounds).subquery())), "facets": groups}
"""");
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The Python catalog text has no single \"{from}\" to change for the stock.");
        return text.Replace(from, to);
    }
}
