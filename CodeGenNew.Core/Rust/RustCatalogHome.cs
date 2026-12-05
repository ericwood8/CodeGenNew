using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust counterpart of <see cref="CatalogHomeWriter"/>: <c>GET categories/menu</c>, <c>GET manufacturers</c> and <c>GET featured</c>. The menu reads the category functions of <see cref="RustCatalogCategory"/>. </summary>
public static class RustCatalogHome
{
    public static string RouteLines(string route, string layer, CatalogHome home) =>
        (home.Menu ? $"        .route(\"{route}/{CatalogPlan.CategoriesRoute}/{CatalogHomeWords.MenuRoute}\", get(catalog_menu){layer})\n" : "")
        + (home.Manufacturers ? $"        .route(\"{route}/{CatalogHomeWords.ManufacturersRoute}\", get(catalog_manufacturers){layer})\n" : "")
        + (home.Strips ? $"        .route(\"{route}/{CatalogHomeWords.FeaturedRoute}\", get(catalog_featured){layer})\n" : "");

    public static string Code(CatalogShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        var home = s.Home!;
        string text = "";
        if (home.Menu && s.Category is { } c)
            text += Menu(c, project, product, di);
        if (home.Manufacturers && s.Maker is not null)
            text += Manufacturers(s, product, di);
        if (home.Strips)
            text += Featured(s, product, project, di);
        return text;
    }

    private static string Menu(CatalogCategory c, ProjectSettings project, RustTable product, DialectInfo di)
    {
        var tree = RustTable.Of(c.Table, project);
        string key = tree.Key.Type;
        string Q(ColumnModel column) => di.Quote(column.DbName);
        string big(string expression) => $"CAST({expression} AS {(di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT")})";
        string fk = $"{product.Table}.{Q(c.ProductColumn)}";
        string namedSql = RustTable.Raw($"SELECT {tree.Table}.{Q(c.Key)}, {tree.Table}.{Q(c.Parent)}, {tree.Table}.{Q(c.Name)} FROM {tree.Table}");
        string countsSql = RustTable.Raw($"SELECT {fk}, {big("COUNT(*)")} FROM {product.Table} WHERE {fk} IS NOT NULL GROUP BY {fk}");
        return $$"""

/// The top categories, each with the categories directly under it and the number of products under each.
async fn catalog_menu(State(pool): State<Pool>) -> ApiResult<Json<serde_json::Value>> {
    let rows = sqlx::query_as::<Db, ({{key}}, Option<{{key}}>, Option<String>)>({{namedSql}}).fetch_all(&pool).await?;
    let counts = sqlx::query_as::<Db, ({{key}}, i64)>({{countsSql}}).fetch_all(&pool).await?;
    let ordered = |up: Option<{{key}}>| {
        let mut list: Vec<&({{key}}, Option<{{key}}>, Option<String>)> = rows.iter().filter(|(_, parent, _)| *parent == up).collect();
        list.sort_by(|left, right| left.2.clone().unwrap_or_default().to_lowercase().cmp(&right.2.clone().unwrap_or_default().to_lowercase()).then(left.0.cmp(&right.0)));
        list
    };
    let categories: Vec<serde_json::Value> = ordered(None).iter().map(|(id, _, name)| {
        let children: Vec<serde_json::Value> = ordered(Some(*id)).iter().map(|(child, _, label)| serde_json::json!({ "id": child, "name": label, "count": catalog_under(*child, &rows, &counts, 0) })).collect();
        serde_json::json!({ "id": id, "name": name, "count": catalog_under(*id, &rows, &counts, 0), "children": children })
    }).collect();
    Ok(Json(serde_json::json!({ "categories": categories })))
}
""";
    }

    private static string Manufacturers(CatalogShape s, RustTable product, DialectInfo di)
    {
        string maker = $"{product.Table}.{di.Quote(s.Maker!.DbName)}";
        string bigCount = $"CAST(COUNT(*) AS {(di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT")})";
        string sql = RustTable.Raw($"SELECT {maker}, {bigCount} FROM {product.Table} WHERE {maker} IS NOT NULL AND {maker} <> '' GROUP BY {maker}");
        return $$"""

/// The letter of the letter bar for a name: the first letter in capitals, or # for a name that starts with something else.
fn catalog_letter(name: &str) -> String {
    let first: String = name.trim().chars().next().map(|initial| initial.to_uppercase().collect()).unwrap_or_default();
    if first.chars().count() == 1 && first.chars().all(char::is_alphabetic) { first } else { "{{CatalogHomeWords.OtherLetter}}".to_string() }
}

/// The manufacturers with the number of products of each, and the letters that have one; letter keeps one letter and q the names that have the text.
async fn catalog_manufacturers(State(pool): State<Pool>, Query(pairs): Query<Vec<(String, String)>>) -> ApiResult<Json<serde_json::Value>> {
    let mut term = String::new();
    let mut letter = String::new();
    for (name, value) in pairs {
        match name.as_str() {
            "q" => term = value.trim().to_lowercase(),
            "{{CatalogHomeWords.LetterParameter}}" => letter = value,
            _ => {}
        }
    }
    if !letter.is_empty() && letter.chars().count() != 1 {
        return Err(ApiError::Rejected(400, "{{CatalogHomeWords.BadLetterType}}", "{{CatalogHomeWords.BadLetterTitle}}", "{{CatalogHomeWords.BadLetter}}".into()));
    }
    let rows = sqlx::query_as::<Db, (String, i64)>({{sql}}).fetch_all(&pool).await?;
    let mut names: Vec<(String, i64)> = rows.into_iter().map(|(name, count)| (name.trim().to_string(), count)).collect();
    names.sort_by(|left, right| left.0.to_lowercase().cmp(&right.0.to_lowercase()).then_with(|| left.0.cmp(&right.0)));
    let mut letters: Vec<String> = names.iter().map(|(name, _)| catalog_letter(name)).collect();
    letters.sort_by(|left, right| (left == "{{CatalogHomeWords.OtherLetter}}").cmp(&(right == "{{CatalogHomeWords.OtherLetter}}")).then_with(|| left.cmp(right)));
    letters.dedup();
    let items: Vec<serde_json::Value> = names.iter()
        .filter(|(name, _)| (letter.is_empty() || catalog_letter(name) == letter.to_uppercase()) && (term.is_empty() || name.to_lowercase().contains(&term)))
        .map(|(name, count)| serde_json::json!({ "name": name, "count": count })).collect();
    Ok(Json(serde_json::json!({ "letters": letters, "items": items })))
}
""";
    }

    private static string Featured(CatalogShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        var home = s.Home!;
        string Q(ColumnModel c) => di.Quote(c.DbName);
        string nothing = di.Dialect switch { SqlDialect.PostgreSql => "CAST(NULL AS TEXT)", SqlDialect.MySql => "CAST(NULL AS CHAR)", _ => "NULL" };
        string pick(ColumnModel? c) => c is null ? nothing : $"{product.Table}.{Q(c)}";
        string key = $"{product.Table}.{Q(s.Key)}", kt = product.Key.Type;
        string tuple = $"({kt}, Option<String>, Option<String>, Option<String>, Option<String>{(s.Availability ? ", f64, Option<i64>, Option<f64>" : "")})";
        string columns = $"{key}, {pick(s.Title)}, {pick(s.Code)}, {pick(s.Maker)}, {pick(home.Picture)}{(s.Availability ? RustCatalogStock.AvailabilityColumns(s, product, project, di) : "")}";
        bool branch = s.Availability && s.Branch is not null;
        string sentence = s.Availability ? ", \"availability\": " + (branch ? "if shows { Some(availability_text(Some(row.5), row.6, row.7)) } else { None }" : "availability_text(Some(row.5), row.6, row.7)") : "";
        string tileCall = branch ? "|row| catalog_tile(row, shows)" : "catalog_tile";
        string featured = "    let featured: Vec<serde_json::Value> = Vec::new();\n";
        if (home.FeaturedProduct is { } flag)
            featured = $$"""
    let mut builder = sqlx::QueryBuilder::<Db>::new({{RustTable.Raw($"SELECT {columns} FROM {product.Table} WHERE {product.Table}.{Q(flag)} = ")}});
    builder.push_bind(true).push({{RustTable.Raw($" ORDER BY {key} LIMIT {CatalogHomeWords.StripSize}")}});
    let featured: Vec<serde_json::Value> = builder.build_query_as::<{{tuple}}>().fetch_all(&pool).await?.iter().map({{tileCall}}).collect();

""";
        string popular = "    let popular: Vec<serde_json::Value> = Vec::new();\n";
        if (home.Popular is { } p)
        {
            var lines = RustTable.Of(p.Table, project);
            string lp = $"{lines.Table}.{Q(p.Product)}", lq = $"{lines.Table}.{Q(p.Quantity)}";
            string topSql = RustTable.Raw($"SELECT {lp} FROM {lines.Table} WHERE {lp} IS NOT NULL GROUP BY {lp} ORDER BY SUM({lq}) DESC, {lp} LIMIT {CatalogHomeWords.StripSize}");
            popular = $$"""
    let top: Vec<({{kt}},)> = sqlx::query_as::<Db, ({{kt}},)>({{topSql}}).fetch_all(&pool).await?;
    let mut popular: Vec<serde_json::Value> = Vec::new();
    if !top.is_empty() {
        let mut builder = sqlx::QueryBuilder::<Db>::new({{RustTable.Raw($"SELECT {columns} FROM {product.Table} WHERE {key} IN (")}});
        let mut list = builder.separated(", ");
        for (id,) in &top {
            list.push_bind(id.clone());
        }
        list.push_unseparated(")");
        let found = builder.build_query_as::<{{tuple}}>().fetch_all(&pool).await?;
        popular = top.iter().filter_map(|(id,)| found.iter().find(|row| row.0 == *id)).map({{tileCall}}).collect();
    }

""";
        }
        string categories = "    let categories: Vec<serde_json::Value> = Vec::new();\n";
        if (home.FeaturedCategory is { } cflag && s.Category is { } c)
        {
            var tree = RustTable.Of(c.Table, project);
            string sql = RustTable.Raw($"SELECT {tree.Table}.{Q(c.Key)}, {tree.Table}.{Q(c.Name)} FROM {tree.Table} WHERE {tree.Table}.{Q(cflag)} = ");
            string tail = RustTable.Raw($" ORDER BY {tree.Table}.{Q(c.Name)}, {tree.Table}.{Q(c.Key)} LIMIT {CatalogHomeWords.StripSize}");
            categories = $$"""
    let mut builder = sqlx::QueryBuilder::<Db>::new({{sql}});
    builder.push_bind(true).push({{tail}});
    let categories: Vec<serde_json::Value> = builder.build_query_as::<({{tree.Key.Type}}, Option<String>)>().fetch_all(&pool).await?
        .into_iter().map(|(id, name)| serde_json::json!({ "id": id, "name": name })).collect();

""";
        }
        string strips = "";
        if (home.HasNamed)
        {
            strips = "    let mut strips: Vec<serde_json::Value> = Vec::new();\n";
            foreach (var strip in home.Named!)
            {
                string heading = "\"" + strip.Heading.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
                if (strip.Flag is null)
                    strips += $"    strips.push(serde_json::json!({{ \"name\": {heading}, \"products\": popular.clone() }}));\n";
                else
                    strips += $$"""
    let mut builder = sqlx::QueryBuilder::<Db>::new({{RustTable.Raw($"SELECT {columns} FROM {product.Table} WHERE {product.Table}.{Q(strip.Flag)} = ")}});
    builder.push_bind(true).push({{RustTable.Raw($" ORDER BY {key} LIMIT {CatalogHomeWords.StripSize}")}});
    let tiles: Vec<serde_json::Value> = builder.build_query_as::<{{tuple}}>().fetch_all(&pool).await?.iter().map({{tileCall}}).collect();
    strips.push(serde_json::json!({ "name": {{heading}}, "products": tiles }));

""";
            }
        }
        return $$"""

fn catalog_tile(row: &{{tuple}}{{(branch ? ", shows: bool" : "")}}) -> serde_json::Value {
    serde_json::json!({ "id": row.0, "title": row.1, "code": row.2, "maker": row.3, "picture": row.4{{sentence}} })
}

/// The strips of the home page: the featured products, the popular products (the most quantity on the lines) and the featured categories.
async fn catalog_featured(State(pool): State<Pool>{{(branch ? ", headers: axum::http::HeaderMap" : "")}}) -> ApiResult<Json<serde_json::Value>> {
{{(branch ? "    let shows = crate::tenancy::availability_on(&pool, &headers).await?;\n" : "")}}{{featured}}{{popular}}{{categories}}{{strips}}    Ok(Json(serde_json::json!({ "products": featured, "popular": popular, "categories": categories{{(home.HasNamed ? ", \"strips\": strips" : "")}} })))
}
""";
    }
}
