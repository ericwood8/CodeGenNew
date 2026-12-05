using CodeGenNew.Core.Catalog;

namespace CodeGenNew.Core.Python;

/// <summary> The Python counterpart of the availability sentence of <c>GET narrow</c> (<c>AvailabilityBadges</c>): the helper that reads what is available for a page of products in one query, and the change of the route that adds <c>availability</c> to every row. The rule is <see cref="CatalogAvailability"/>. </summary>
public static class PythonCatalogAvailability
{
    /// <summary> <c>Lead</c> is the product's lead time field (null when it has none); the stock comes from <see cref="PythonCatalogStock.Names"/>. </summary>
    public sealed record Names(string? Lead, string? Minimum = null, bool Quantity = false, string Class = "", string Key = "", bool Branch = false);

    public static Names? NamesFor(CatalogShape shape, PythonTable product) =>
        shape.Availability ? new Names(shape.Lead is null ? null : product.FieldOf(shape.Lead).Name, shape.Minimum is null ? null : product.FieldOf(shape.Minimum).Name, shape.ShowQuantity, product.Class, product.FieldOf(shape.Key).Name, shape.Branch is not null) : null;

    public static string Helper(string helper, Names n, PythonCatalogStock.Names? stock)
    {
        string text = CatalogAvailability.Python(n.Quantity) + "\n\n\n";
        if (stock is { } s)
        {
            string l = s.Level.Class;
            text += $$""""
def catalog_available(session, keys):
    """What is available for each of the products: on hand less reserved over its stock rows."""
    if not keys:
        return {}
    rows = session.execute(select({{l}}.{{s.Item}}, func.coalesce(func.sum({{l}}.{{s.OnHand}} - {{l}}.{{s.Reserved}}), 0)).where({{l}}.{{s.Item}}.in_(keys)).group_by({{l}}.{{s.Item}})).all()
    return {key: available for key, available in rows}
"""";
        }
        text += Many(n, stock is not null);
        return helper.Replace("\r\n", "\n") + "\n\n" + text;
    }

    /// <summary> The function that gives the sentence of each of a few products at once, for the strips of the home page and the lines of a cart. </summary>
    private static string Many(Names n, bool stock)
    {
        var columns = new List<string> { $"{n.Class}.{n.Key}" };
        if (n.Lead is not null)
            columns.Add($"{n.Class}.{n.Lead}");
        if (n.Minimum is not null)
            columns.Add($"{n.Class}.{n.Minimum}");
        string lead = n.Lead is null ? "None" : "row[1]", minimum = n.Minimum is null ? "None" : $"row[{(n.Lead is null ? 1 : 2)}]";
        string available = stock ? "    available = catalog_available(session, keys)\n" : "";
        return $$""""


def catalog_availability(session, keys):
    """The availability sentence of each of the products, by key."""
    if not keys:
        return {}
{{available}}    rows = session.execute(select({{string.Join(", ", columns)}}).where({{n.Class}}.{{n.Key}}.in_(keys))).all()
    return {row[0]: availability_text({{(stock ? "available.get(row[0])" : "None")}}, {{lead}}, {{minimum}}) for row in rows}
"""";
    }

    public static string Routes(string routes, Names n, bool stock)
    {
        routes = routes.Replace("\r\n", "\n");
        string from = "    return {\"total\": total, \"page\": number, \"pageSize\": size, \"items\": [§ITEM for row in rows]}";
        if (routes.IndexOf(from, StringComparison.Ordinal) < 0)
            throw new InvalidOperationException("The Python catalog text has no narrow answer to change for the availability.");
        string available = stock ? "    available = catalog_available(session, [row.§KEY for row in rows])\n" : "";
        string seen = stock ? "available.get(row.§KEY)" : "None";
        string lead = n.Lead is null ? "None" : "row." + n.Lead;
        string sentence = $"availability_text({seen}, {lead}, {(n.Minimum is null ? "None" : "row." + n.Minimum)})";
        if (n.Branch)
        {
            string signature = "§SORTPARAM, session: Session = Depends(get_session)§USER):\n    \"\"\"The page of products that match the keyword and the filters, in key order.\"\"\"";
            if (routes.IndexOf(signature, StringComparison.Ordinal) < 0)
                throw new InvalidOperationException("The Python catalog text has no narrow route to give the host name to.");
            routes = routes.Replace(signature, signature.Replace("§SORTPARAM, session", "§SORTPARAM, request: Request, session"));
            available += "    shows = availability_on(request.url.hostname)\n";
            sentence = $"({sentence} if shows else None)";
        }
        return routes.Replace(from, available + $"    return {{\"total\": total, \"page\": number, \"pageSize\": size, \"items\": [{{**§ITEM, \"availability\": {sentence}}} for row in rows]}}");
    }
}
