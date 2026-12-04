using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust counterpart of <see cref="CatalogMakerWriter"/>: the Manufacturer facet, chosen with <c>filter=Manufacturer:Southwire</c>. The facet text is written first, and these changes are made on it. </summary>
public static class RustCatalogMaker
{
    public static string Apply(string text, CatalogShape s, RustTable product, DialectInfo di)
    {
        string column = $"{product.Table}.{di.Quote(s.Maker!.DbName)}";
        string name = CatalogMakerWriter.Name.ToLowerInvariant();
        string big = $"CAST(COUNT(*) AS {(di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT")})";
        text = Once(text, "        builder.push(§SQL_FILTER_OPEN).push_bind(name.clone()).push(§SQL_FILTER_VALUES);",
            $$"""
        if name.to_lowercase() == "{{name}}" {
            builder.push({{RustTable.Raw($" AND {column} IN (")}});
            let mut list = builder.separated(", ");
            for value in values {
                list.push_bind(value.clone());
            }
            list.push_unseparated(")");
            continue;
        }
        builder.push(§SQL_FILTER_OPEN).push_bind(name.clone()).push(§SQL_FILTER_VALUES);
""".TrimEnd('\n'));
        text = Once(text, "for name in query.filters.iter().map(|(name, _)| name)", $"for name in query.filters.iter().map(|(name, _)| name).filter(|name| name.to_lowercase() != \"{name}\")");
        return Once(text, "    Ok(Json(serde_json::json!({ \"total\": total, \"facets\": groups })))", $$"""
    let maker_picked: Vec<String> = query.filters.iter().find(|(chosen, _)| chosen.to_lowercase() == "{{name}}").map(|(_, values)| values.clone()).unwrap_or_default();
    let mut maker_builder = sqlx::QueryBuilder::<Db>::new({{RustTable.Raw($"SELECT {column}, {big} FROM {product.Table} WHERE {column} IS NOT NULL")}});
    catalog_where(&mut maker_builder, &query, Some("{{CatalogMakerWriter.Name}}"));
    maker_builder.push({{RustTable.Raw($" GROUP BY {column} ORDER BY {big} DESC, {column} LIMIT ")}}).push_bind(value_limit);
    let maker_counted = maker_builder.build_query_as::<(String, i64)>().fetch_all(&pool).await?;
    let mut maker_values: Vec<serde_json::Value> = maker_counted.iter().map(|(value, count)| serde_json::json!({ "value": value, "count": count, "selected": maker_picked.contains(value) })).collect();
    for value in &maker_picked {
        if !maker_counted.iter().any(|(shown, _)| shown == value) {
            maker_values.push(serde_json::json!({ "value": value, "count": 0, "selected": true }));
        }
    }
    if !maker_values.is_empty() {
        groups.push(serde_json::json!({ "name": "{{CatalogMakerWriter.Name}}", "values": maker_values, "min": null, "max": null, "selectedMin": null, "selectedMax": null }));
    }
    Ok(Json(serde_json::json!({ "total": total, "facets": groups })))
""".TrimEnd('\n'));
    }

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The Rust catalog text has no single \"{from}\" to change for the manufacturer.");
        return text.Replace(from, to);
    }
}
