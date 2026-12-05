using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust counterpart of <see cref="CatalogStockWriter"/>: the Stock Indicator facet, chosen with <c>filter=Stock Indicator:In stock</c>. The facet text is written first, and these changes are made on it. </summary>
public static class RustCatalogStock
{
    /// <summary> The SQL of what is available for the product row: on hand less reserved over its stock rows. </summary>
    public static string AvailableSql(CatalogShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        var stock = s.Stock!;
        var level = RustTable.Of(stock.Level, project);
        return $"(SELECT COALESCE(SUM(lvl.{di.Quote(stock.OnHand.DbName)} - lvl.{di.Quote(stock.Reserved.DbName)}), 0) FROM {level.Table} AS lvl WHERE lvl.{di.Quote(stock.Item.DbName)} = {product.Table}.{di.Quote(s.Key.DbName)})";
    }

    /// <summary> The three values the availability sentence is made of, as columns of a query over the product row: what is available, the lead time in days and the order minimum. They are read as <c>f64, Option&lt;i64&gt;, Option&lt;f64&gt;</c>. </summary>
    public static string AvailabilityColumns(CatalogShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        string real = di.Dialect switch { SqlDialect.PostgreSql => "DOUBLE PRECISION", SqlDialect.MySql => "DOUBLE", _ => "REAL" };
        string whole = di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT";
        string Pick(ColumnModel c) => $"{product.Table}.{di.Quote(c.DbName)}";
        return $", CAST({(s.Stock is null ? "0" : AvailableSql(s, product, project, di))} AS {real}), CAST({(s.Lead is null ? "NULL" : Pick(s.Lead))} AS {whole}), CAST({(s.Minimum is null ? "NULL" : Pick(s.Minimum))} AS {real})";
    }

    /// <summary> The Rust function that gives the sentence of each of a few products at once, by key: the cart lines call it. </summary>
    public static string AvailabilityLookup(CatalogShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        string key = $"{product.Table}.{di.Quote(s.Key.DbName)}";
        string whole = di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT";
        string sql = RustTable.Raw($"SELECT CAST({key} AS {whole}){AvailabilityColumns(s, product, project, di)} FROM {product.Table} WHERE {key} IN (");
        return $$"""

/// The availability sentence of each of the products, by key.
pub async fn catalog_availability(pool: &Pool, ids: &[i64]) -> ApiResult<std::collections::HashMap<i64, String>> {
    let mut found = std::collections::HashMap::new();
    if ids.is_empty() {
        return Ok(found);
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new({{sql}});
    let mut list = builder.separated(", ");
    for id in ids {
        list.push_bind(*id);
    }
    list.push_unseparated(")");
    for (id, available, lead, minimum) in builder.build_query_as::<(i64, f64, Option<i64>, Option<f64>)>().fetch_all(pool).await? {
        found.insert(id, availability_text(Some(available), lead, minimum));
    }
    Ok(found)
}

""";
    }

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
