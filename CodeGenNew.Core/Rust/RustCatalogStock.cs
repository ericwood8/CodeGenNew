using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust counterpart of <see cref="CatalogStockWriter"/>: the Stock Indicator facet, chosen with <c>filter=Stock Indicator:In stock</c>. The facet text is written first, and these changes are made on it. </summary>
public static class RustCatalogStock
{
    /// <summary> The facet text with the stock condition, the group of the stock states and the function that writes the condition. </summary>
    public static string Apply(string text, CatalogShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        var stock = s.Stock!;
        var level = RustTable.Of(stock.Level, project);
        string Q(ColumnModel column) => di.Quote(column.DbName);
        string key = $"{product.Table}.{Q(s.Key)}";
        string available = $"(SELECT COALESCE(SUM(lvl.{Q(stock.OnHand)} - lvl.{Q(stock.Reserved)}), 0) FROM {level.Table} AS lvl WHERE lvl.{Q(stock.Item)} = {key})";
        string reorder = stock.Reorder is null ? "0" : $"(SELECT COALESCE(SUM(lvl.{Q(stock.Reorder)}), 0) FROM {level.Table} AS lvl WHERE lvl.{Q(stock.Item)} = {key})";
        string name = CatalogWords.StockName.ToLowerInvariant();
        string big(string expression) => $"CAST({expression} AS {(di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT")})";
        text = Once(text, "        builder.push(§SQL_FILTER_OPEN).push_bind(name.clone()).push(§SQL_FILTER_VALUES);",
            $"        if name.to_lowercase() == \"{name}\" {{\n            catalog_stock(builder, values);\n            continue;\n        }}\n        builder.push(§SQL_FILTER_OPEN).push_bind(name.clone()).push(§SQL_FILTER_VALUES);");
        text = Once(text, ".map(|(name, _)| name).chain(", $".map(|(name, _)| name).filter(|name| name.to_lowercase() != \"{name}\").chain(");
        text = Once(text, "    Ok(Json(serde_json::json!({ \"total\": total, \"facets\": groups })))", $$"""
    let stock_picked: Vec<String> = query.filters.iter().find(|(chosen, _)| chosen.to_lowercase() == "{{name}}").map(|(_, values)| values.clone()).unwrap_or_default();
    let mut stock_values: Vec<serde_json::Value> = Vec::new();
    for label in ["{{CatalogWords.StockIn}}", "{{CatalogWords.StockLow}}", "{{CatalogWords.StockOut}}"] {
        let mut counted = sqlx::QueryBuilder::<Db>::new(§SQL_COUNT);
        catalog_where(&mut counted, &query, Some("{{CatalogWords.StockName}}"));
        catalog_stock(&mut counted, &[label.to_string()]);
        let stock_count: i64 = counted.build_query_scalar::<i64>().fetch_one(&pool).await?;
        let selected = stock_picked.iter().any(|value| value == label);
        if stock_count > 0 || selected {
            stock_values.push(serde_json::json!({ "value": label, "count": stock_count, "selected": selected }));
        }
    }
    if !stock_values.is_empty() {
        groups.push(serde_json::json!({ "name": "{{CatalogWords.StockName}}", "values": stock_values, "min": null, "max": null, "selectedMin": null, "selectedMax": null }));
    }
    Ok(Json(serde_json::json!({ "total": total, "facets": groups })))
""".TrimEnd('\n'));
        return text + $$"""

/// Writes the condition of the products whose stock is in one of the states of the Stock Indicator: in stock (more available than the reorder level), low stock (available, but no more than the reorder level) or out of stock.
fn catalog_stock(builder: &mut sqlx::QueryBuilder<Db>, states: &[String]) {
    let mut parts: Vec<&str> = Vec::new();
    if states.iter().any(|state| state == "{{CatalogWords.StockIn}}") {
        parts.push({{RustTable.Raw($"({available} > 0 AND ({reorder} <= 0 OR {available} > {reorder}))")}});
    }
    if states.iter().any(|state| state == "{{CatalogWords.StockLow}}") {
        parts.push({{RustTable.Raw($"({available} > 0 AND {reorder} > 0 AND {available} <= {reorder})")}});
    }
    if states.iter().any(|state| state == "{{CatalogWords.StockOut}}") {
        parts.push({{RustTable.Raw($"({available} <= 0)")}});
    }
    if parts.is_empty() {
        builder.push(" AND 1 = 0");
    } else {
        builder.push(" AND (").push(parts.join(" OR ")).push(")");
    }
}
""";
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The Rust catalog text has no single \"{from}\" to change for the stock.");
        return text.Replace(from, to);
    }
}
