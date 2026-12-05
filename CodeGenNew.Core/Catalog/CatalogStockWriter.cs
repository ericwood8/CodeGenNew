namespace CodeGenNew.Core.Catalog;

/// <summary> The C# of the Stock Indicator facet (<see cref="CatalogShape.Stock"/>, with <c>FacetListControls</c> on a product table that is the item table of <c>StockTables</c>): a facet group whose values are "In stock" (more available than the reorder level,
/// or anything available when there is none), "Low stock" (available, but no more than the reorder level) and "Out of stock" (nothing available), counted like any other facet and chosen with <c>filter=Stock Indicator:In stock</c>.
/// Available is the sum of what is on hand less what is reserved over the stock rows of the product. The text of the engine is written first, and these changes are made on it. </summary>
public static class CatalogStockWriter
{
    public static string Engine(string engine, CatalogShape s, string contextType)
    {
        engine = engine.Replace("\r\n", "\n");
        var stock = s.Stock!;
        string product = s.Product.TableName, level = stock.Level.TableName, key = s.Key.CSharpName(), item = stock.Item.CSharpName();
        string Num(ColumnModel c) => $"((decimal?)l.{c.CSharpName()} ?? 0m)";
        string available = $"context.Set<{level}>().Where(l => l.{item} == x.{key}).Sum(l => {Num(stock.OnHand)} - {Num(stock.Reserved)})";
        string reorder = stock.Reorder is null ? "0m" : $"context.Set<{level}>().Where(l => l.{item} == x.{key}).Sum(l => {Num(stock.Reorder)})";
        string within = s.Category is null ? "" : ", within";
        string name = $"\"{CatalogWords.StockName}\"";
        engine = Once(engine, "            string attribute = name;\n            string[] chosen = values;",
            $"            if (string.Equals(name, {name}, StringComparison.OrdinalIgnoreCase))\n            {{\n                products = StockOnly(context, products, values);\n                continue;\n            }}\n            string attribute = name;\n            string[] chosen = values;");
        engine = Once(engine, "foreach (string chosenName in filters.Select(f => f.Name).Concat(", $"foreach (string chosenName in filters.Select(f => f.Name).Where(n => !string.Equals(n, {name}, StringComparison.OrdinalIgnoreCase)).Concat(");
        string group = $$"""
        {
            var scope = Matching(context, q, filters, ranges, {{name}}{{within}});
            var picked = filters.FirstOrDefault(f => string.Equals(f.Name, {{name}}, StringComparison.OrdinalIgnoreCase)).Values ?? [];
            var stockValues = new List<FacetValue>();
            foreach (string label in new[] { "{{CatalogWords.StockIn}}", "{{CatalogWords.StockLow}}", "{{CatalogWords.StockOut}}" })
            {
                int count = await StockOnly(context, scope, [label]).CountAsync();
                if (count > 0 || picked.Contains(label))
                    stockValues.Add(new FacetValue(label, count, picked.Contains(label)));
            }
            if (stockValues.Count > 0)
                groups.Add(new FacetGroup({{name}}, stockValues, null, null, null, null));
        }
        return (await Matching(
""";
        engine = Once(engine, "        return (await Matching(", group.TrimEnd('\n'));
        string helper = $$"""
    /// <summary> The products whose stock is in one of the states of the Stock Indicator. </summary>
    private static IQueryable<{{product}}> StockOnly({{contextType}} context, IQueryable<{{product}}> products, string[] states)
    {
        bool inStock = states.Contains("{{CatalogWords.StockIn}}"), low = states.Contains("{{CatalogWords.StockLow}}"), none = states.Contains("{{CatalogWords.StockOut}}");
        return products.Where(x => (inStock && {{available}} > 0m && ({{reorder}} <= 0m || {{available}} > {{reorder}}))
            || (low && {{available}} > 0m && {{reorder}} > 0m && {{available}} <= {{reorder}})
            || (none && {{available}} <= 0m));
    }


""";
        return Once(engine, "    /// <summary> The attributes of the matching products (the most common first) with their values and counts; an attribute is counted without its own filter. </summary>", helper + "    /// <summary> The attributes of the matching products (the most common first) with their values and counts; an attribute is counted without its own filter. </summary>");
    }

    /// <summary> The C# expression of what is available for the product <c>x</c>: on hand less reserved over its stock rows. </summary>
    public static string AvailableExpression(CatalogShape s)
    {
        var stock = s.Stock!;
        string Num(ColumnModel c) => $"((decimal?)l.{c.CSharpName()} ?? 0m)";
        return $"context.Set<{stock.Level.TableName}>().Where(l => l.{stock.Item.CSharpName()} == x.{s.Key.CSharpName()}).Sum(l => {Num(stock.OnHand)} - {Num(stock.Reserved)})";
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The catalog text has no single \"{from}\" to change for the stock.");
        return text.Replace(from, to);
    }
}
