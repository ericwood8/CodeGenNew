using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Suggest;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="SuggestWriter"/> (<c>SuggestTables</c>): the product table's router gets <c>GET suggest</c>. The lowered term is matched with LIKE against the lowered text, so the answer does not depend on the collation. </summary>
public static class RustSuggestWriter
{
    public static string RouteLine(string route, string layer) => $"        .route(\"{route}/{SuggestWords.Route}\", get(suggest){layer})\n";

    public static string Code(SuggestShape s, RustTable product, ProjectSettings project, DialectInfo di)
    {
        string Q(ColumnModel c) => di.Quote(c.DbName);
        string nothing = di.Dialect switch { SqlDialect.PostgreSql => "CAST(NULL AS TEXT)", SqlDialect.MySql => "CAST(NULL AS CHAR)", _ => "NULL" };
        string pick(ColumnModel? c) => c is null ? nothing : $"{product.Table}.{Q(c)}";
        string key = $"{product.Table}.{Q(s.Key)}", title = $"{product.Table}.{Q(s.Title)}";
        var columns = new[] { s.Title, s.Code }.Where(c => c is not null).Select(c => RustNames.Str($"{product.Table}.{Q(c!)}")).ToList();
        string categories = "let categories: Vec<serde_json::Value> = Vec::new();";
        if (s.Category is not null)
        {
            var category = RustTable.Of(s.Category, project);
            string categoryKey = $"{category.Table}.{Q(s.CategoryKey!)}", categoryName = $"{category.Table}.{Q(s.CategoryName!)}";
            categories = TemplateText.FillAll(CategoryText, [
                ("§SQL_CATEGORIES", RustTable.Raw($"SELECT {categoryKey}, {categoryName} FROM {category.Table} WHERE LOWER({categoryName}) LIKE ")),
                ("§SQL_CATEGORY_ORDER", RustTable.Raw($" ESCAPE '!' ORDER BY {categoryName} LIMIT ")), ("§CKT", category.Key.Type)]);
        }
        string makers = "let manufacturers: Vec<String> = Vec::new();";
        if (s.Maker is not null)
        {
            string maker = $"{product.Table}.{Q(s.Maker)}";
            makers = TemplateText.FillAll(MakerText, [
                ("§SQL_MAKERS", RustTable.Raw($"SELECT DISTINCT {maker} FROM {product.Table} WHERE LOWER({maker}) LIKE ")),
                ("§SQL_MAKER_ORDER", RustTable.Raw($" ESCAPE '!' ORDER BY {maker} LIMIT "))]);
        }
        return TemplateText.FillAll(CodeText, [
            ("§COLUMNS", string.Join(", ", columns)), ("§KT", product.Key.Type), ("§CATEGORIES", categories), ("§MANUFACTURERS", makers),
            ("§SQL_PRODUCTS", RustTable.Raw($"SELECT {key}, {title}, {pick(s.Code)}, {pick(s.Picture)} FROM {product.Table} WHERE (1 = 0")),
            ("§SQL_PRODUCT_ORDER", RustTable.Raw($") ORDER BY {title}, {key} LIMIT ")),
            ("§TERM", SuggestWords.TermParameter), ("§LIMIT", SuggestWords.LimitParameter),
            ("§MAXLENGTH", SuggestWords.MaxTermLength.ToString()), ("§DEFAULT", SuggestWords.DefaultLimit.ToString()), ("§MAXLIMIT", SuggestWords.MaxLimit.ToString()),
        ]);
    }

    private const string CategoryText = """"
    let mut builder = sqlx::QueryBuilder::<Db>::new(§SQL_CATEGORIES);
    builder.push_bind(like.clone()).push(§SQL_CATEGORY_ORDER).push_bind(take);
    let categories: Vec<serde_json::Value> = builder.build_query_as::<(§CKT, Option<String>)>().fetch_all(&pool).await?
        .into_iter().map(|(id, name)| serde_json::json!({ "id": id, "name": name })).collect();
"""";

    private const string MakerText = """"
    let mut builder = sqlx::QueryBuilder::<Db>::new(§SQL_MAKERS);
    builder.push_bind(like.clone()).push(§SQL_MAKER_ORDER).push_bind(take);
    let manufacturers: Vec<String> = builder.build_query_as::<(Option<String>,)>().fetch_all(&pool).await?.into_iter().filter_map(|(name,)| name).collect();
"""";

    private const string CodeText = """"
/// A few products, categories and manufacturers whose text contains the term, for a search box that offers them while the buyer types.
async fn suggest(State(pool): State<Pool>, Query(pairs): Query<Vec<(String, String)>>) -> ApiResult<Json<serde_json::Value>> {
    let mut text = String::new();
    let mut take: i64 = §DEFAULT;
    for (name, value) in pairs {
        match name.as_str() {
            "§TERM" => text = value.trim().to_lowercase().chars().take(§MAXLENGTH).collect(),
            "§LIMIT" => take = value.parse().unwrap_or(§DEFAULT),
            _ => {}
        }
    }
    let take = take.clamp(1, §MAXLIMIT);
    if text.is_empty() {
        return Ok(Json(serde_json::json!({ "products": [], "categories": [], "manufacturers": [] })));
    }
    let like = format!("%{}%", text.replace('!', "!!").replace('%', "!%").replace('_', "!_"));
    let mut builder = sqlx::QueryBuilder::<Db>::new(§SQL_PRODUCTS);
    let columns: &[&str] = &[§COLUMNS];
    for column in columns {
        builder.push(" OR LOWER(").push(*column).push(") LIKE ").push_bind(like.clone()).push(" ESCAPE '!'");
    }
    builder.push(§SQL_PRODUCT_ORDER).push_bind(take);
    let products: Vec<serde_json::Value> = builder.build_query_as::<(§KT, Option<String>, Option<String>, Option<String>)>().fetch_all(&pool).await?
        .into_iter().map(|(id, title, code, picture)| serde_json::json!({ "id": id, "title": title, "code": code, "picture": picture })).collect();
§CATEGORIES
§MANUFACTURERS
    Ok(Json(serde_json::json!({ "products": products, "categories": categories, "manufacturers": manufacturers })))
}
"""";
}
