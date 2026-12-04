using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust counterpart of <see cref="CatalogCategoryWriter"/>: <c>GET categories</c> and the <c>category=</c> of <c>facets</c> and <c>narrow</c>. The pieces are written into the facet text by <see cref="RustCatalogWriter"/>. </summary>
public static class RustCatalogCategory
{
    public sealed record Pieces(string Field, string Init, string Arm, string Where, string Functions, string RouteLine);

    public static Pieces? For(CatalogShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        if (s.Category is not { } c)
            return null;
        var tree = RustTable.Of(c.Table, project);
        string key = tree.Key.Type;
        string Q(ColumnModel column) => di.Quote(column.DbName);
        string big(string expression) => $"CAST({expression} AS {(di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT")})";
        string fk = $"{product.Table}.{Q(c.ProductColumn)}";
        string rowsSql = RustTable.Raw($"SELECT {tree.Table}.{Q(c.Key)}, {tree.Table}.{Q(c.Parent)} FROM {tree.Table}");
        string namedSql = RustTable.Raw($"SELECT {tree.Table}.{Q(c.Key)}, {tree.Table}.{Q(c.Parent)}, {tree.Table}.{Q(c.Name)} FROM {tree.Table}");
        string countsSql = RustTable.Raw($"SELECT {fk}, {big("COUNT(*)")} FROM {product.Table} WHERE {fk} IS NOT NULL GROUP BY {fk}");
        string field = $"\n    category: Option<String>,\n    within: Option<Vec<{key}>>,";
        string init = ", category: None, within: None";
        string arm = "\n            \"category\" => query.category = Some(value.trim().to_string()),";
        string where = $$"""
    if let Some(within) = &query.within {
        builder.push({{RustTable.Raw($" AND {fk} IN (")}});
        let mut list = builder.separated(", ");
        for category in within {
            list.push_bind(*category);
        }
        list.push_unseparated(")");
    }

""";
        string functions = $$"""

/// Reads the categories to stay in: the chosen category and every category under it.
async fn catalog_within(pool: &Pool, mut query: CatalogQuery) -> ApiResult<CatalogQuery> {
    let Some(category) = query.category.clone().filter(|text| !text.is_empty()) else { return Ok(query) };
    let root: {{key}} = category.parse().map_err(|_| catalog_bad_filter())?;
    let rows = sqlx::query_as::<Db, ({{key}}, Option<{{key}}>)>({{rowsSql}}).fetch_all(pool).await?;
    let mut keys = vec![root];
    let mut at = 0;
    while at < keys.len() {
        let current = keys[at];
        for (child, parent) in &rows {
            if *parent == Some(current) && !keys.contains(child) {
                keys.push(*child);
            }
        }
        at += 1;
    }
    query.within = Some(keys);
    Ok(query)
}

fn catalog_under(key: {{key}}, rows: &[({{key}}, Option<{{key}}>, Option<String>)], counts: &[({{key}}, i64)], depth: u32) -> i64 {
    let own = counts.iter().find(|(id, _)| *id == key).map(|(_, count)| *count).unwrap_or(0);
    if depth > 64 {
        return own;
    }
    own + rows.iter().filter(|(_, up, _)| *up == Some(key)).map(|(id, _, _)| catalog_under(*id, rows, counts, depth + 1)).sum::<i64>()
}

/// The categories under a category (the top ones when none is given) with the number of products under each, and the categories above it.
async fn catalog_categories(State(pool): State<Pool>, Query(pairs): Query<Vec<(String, String)>>) -> ApiResult<Json<serde_json::Value>> {
    let mut parent: Option<{{key}}> = None;
    for (name, value) in pairs {
        if name == "parent" && !value.trim().is_empty() {
            parent = Some(value.trim().parse().map_err(|_| catalog_bad_filter())?);
        }
    }
    let rows = sqlx::query_as::<Db, ({{key}}, Option<{{key}}>, Option<String>)>({{namedSql}}).fetch_all(&pool).await?;
    let counts = sqlx::query_as::<Db, ({{key}}, i64)>({{countsSql}}).fetch_all(&pool).await?;
    let mut children: Vec<&({{key}}, Option<{{key}}>, Option<String>)> = rows.iter().filter(|(_, up, _)| *up == parent).collect();
    children.sort_by(|left, right| left.2.clone().unwrap_or_default().to_lowercase().cmp(&right.2.clone().unwrap_or_default().to_lowercase()).then(left.0.cmp(&right.0)));
    let chips: Vec<serde_json::Value> = children.iter().map(|(id, _, name)| serde_json::json!({ "id": id, "name": name, "count": catalog_under(*id, &rows, &counts, 0) })).collect();
    let mut trail: Vec<serde_json::Value> = Vec::new();
    let mut at = parent;
    while let Some(current) = at {
        if trail.len() >= 64 {
            break;
        }
        match rows.iter().find(|(id, _, _)| *id == current) {
            Some((id, up, name)) => {
                trail.insert(0, serde_json::json!({ "id": id, "name": name }));
                at = *up;
            }
            None => break,
        }
    }
    Ok(Json(serde_json::json!({ "trail": trail, "children": chips })))
}
""";
        return new Pieces(field, init, arm, where, functions, $"categories");
    }
}
