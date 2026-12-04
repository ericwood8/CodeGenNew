namespace CodeGenNew.Core.Catalog;

/// <summary> The C# of the Manufacturer facet (<see cref="CatalogShape.Maker"/>, with <c>FacetListControls</c>): a facet group whose values are the manufacturers of the matching products with their counts, chosen with
/// <c>filter=Manufacturer:Southwire</c> and kept to the products of exactly that manufacturer. The manufacturers page of the storefront home links to it. The text of the engine is written first, and these changes are made on it. </summary>
public static class CatalogMakerWriter
{
    public static string Name => CatalogListScreens.MakerCaption;

    public static string Engine(string engine, CatalogShape s)
    {
        engine = engine.Replace("\r\n", "\n");
        var makerColumn = s.Maker!;
        string maker = makerColumn.CSharpName();
        string within = s.Category is null ? "" : ", within";
        string name = $"\"{Name}\"";
        string chosen = makerColumn.IsNullable ? "products.Where(x => x.{0} != null && values.Contains(x.{0}!))" : "products.Where(x => values.Contains(x.{0}))";
        engine = Once(engine, "            string attribute = name;\n            string[] chosen = values;",
            $"            if (string.Equals(name, {name}, StringComparison.OrdinalIgnoreCase))\n            {{\n                products = {string.Format(chosen, maker)};\n                continue;\n            }}\n            string attribute = name;\n            string[] chosen = values;");
        engine = Once(engine, "foreach (string chosenName in filters.Select(f => f.Name)", $"foreach (string chosenName in filters.Select(f => f.Name).Where(n => !string.Equals(n, {name}, StringComparison.OrdinalIgnoreCase))");
        string nullGuard = makerColumn.IsNullable ? $".Where(x => x.{maker} != null)" : "";
        string group = $$"""
        {
            var makerScope = Matching(context, q, filters, ranges, {{name}}{{within}});
            var makerPicked = filters.FirstOrDefault(f => string.Equals(f.Name, {{name}}, StringComparison.OrdinalIgnoreCase)).Values ?? [];
            var makers = await makerScope{{nullGuard}}.GroupBy(x => x.{{maker}}).Select(g => new { Value = g.Key, Count = g.Count() })
                .OrderByDescending(v => v.Count).ThenBy(v => v.Value).Take(valueLimit).ToListAsync();
            var makerValues = makers.Select(v => new FacetValue(v.Value!, v.Count, makerPicked.Contains(v.Value!))).ToList();
            foreach (string picked in makerPicked)
                if (!makerValues.Any(v => v.Value == picked))
                    makerValues.Add(new FacetValue(picked, 0, true));
            if (makerValues.Count > 0)
                groups.Add(new FacetGroup({{name}}, makerValues, null, null, null, null));
        }
        return (await Matching(
""";
        return Once(engine, "        return (await Matching(", group.TrimEnd('\n'));
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The catalog text has no single \"{from}\" to change for the manufacturer.");
        return text.Replace(from, to);
    }
}
