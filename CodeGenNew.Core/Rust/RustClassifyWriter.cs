using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="ClassifyWriter"/> (<c>RelationTables</c> and <c>ClassificationTables</c>): the check of a related item save and the route classified of the category table. The words are <see cref="ClassifyWords"/>. </summary>
public static class RustClassifyWriter
{
    public sealed record RelationNames(RelationShape Shape, RustTable Table, DialectInfo Dialect);

    public sealed record CategoryNames(ClassifyShape Shape, RustTable Category, RustTable Link, RustTable? Scheme, DialectInfo Dialect);

    public static RelationNames? RelationFor(RelationShape? shape, ProjectSettings project, DialectInfo dialect) => shape is null ? null : new RelationNames(shape, RustTable.Of(shape.Table, project), dialect);

    public static CategoryNames? CategoryFor(ClassifyShape? shape, ProjectSettings project, DialectInfo dialect) =>
        shape is null ? null : new CategoryNames(shape, RustTable.Of(shape.Category, project), RustTable.Of(shape.Link, project), shape.SchemeTable is null ? null : RustTable.Of(shape.SchemeTable, project), dialect);

    public static string CategoryRouteLine(string route, string readLayer) => $"        .route(\"{route}/{ClassifyPlan.ClassifiedRoute}\", get(classified_items){readLayer})\n";

    public const string RelationCreateLine = "    check_relation(&pool, None, &row).await?;";

    public const string RelationUpdateLine = "    check_relation(&pool, Some(id), &row).await?;";

    private static string Text(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Fill(string text, DialectInfo dialect, params (string Token, string Value)[] more)
    {
        var words = new (string, string)[]
        {
            ("§BIG", dialect.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT"), ("§TXT", dialect.Dialect == SqlDialect.MySql ? "CHAR" : "TEXT"),
            ("§SELF_TYPE", Text(ClassifyWords.SelfType)), ("§SELF_TITLE", Text(ClassifyWords.SelfTitle)), ("§SELF_TEXT", Text(ClassifyWords.Self)),
            ("§TAKEN_TYPE", Text(ClassifyWords.TakenType)), ("§TAKEN_TITLE", Text(ClassifyWords.TakenTitle)), ("§TAKEN_TEXT", Text(ClassifyWords.Taken)),
            ("§BAD_TYPE", Text(ClassifyWords.InvalidType)), ("§BAD_TITLE", Text(ClassifyWords.InvalidTitle)), ("§W_NEEDS", Text(ClassifyWords.NeedsCode)), ("§W_NONE", Text(ClassifyWords.NoCode)),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. more, .. words]);
    }

    private static string Q(DialectInfo dialect, ColumnModel? column) => column is null ? "" : dialect.Quote(column.DbName);

    public static string RelationCode(RelationNames n)
    {
        var s = n.Shape;
        var d = n.Dialect;
        string type = s.Type is null ? "" : $"    builder.push(r#\" AND {Q(d, s.Type)} = \"#);\n    builder.push_bind(row.{n.Table.FieldOf(s.Type).Name}.clone());\n";
        return Fill("""
/// An item is not related to itself (400), and a pair and kind of relation is recorded once (409).
async fn check_relation(pool: &Pool, row_id: Option<§KT>, row: &§STRUCT) -> ApiResult<()> {
    if row.§ITEMF == row.§RELF {
        return Err(ApiError::Rejected(400, §SELF_TYPE, §SELF_TITLE, §SELF_TEXT.to_string()));
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §Q_KEY FROM §TABLE WHERE §Q_ITEM = "#);
    builder.push_bind(row.§ITEMF);
    builder.push(r#" AND §Q_REL = "#);
    builder.push_bind(row.§RELF);
§TYPE    if builder.build_query_as::<(§KT,)>().fetch_all(pool).await?.into_iter().any(|found| Some(found.0) != row_id) {
        return Err(ApiError::Rejected(409, §TAKEN_TYPE, §TAKEN_TITLE, §TAKEN_TEXT.to_string()));
    }
    Ok(())
}
""", d, ("§KT", n.Table.FieldOf(s.Key).BaseType), ("§STRUCT", n.Table.Struct), ("§TABLE", n.Table.Table), ("§Q_KEY", Q(d, s.Key)), ("§Q_ITEM", Q(d, s.Item)), ("§Q_REL", Q(d, s.Related)),
            ("§ITEMF", n.Table.FieldOf(s.Item).Name), ("§RELF", n.Table.FieldOf(s.Related).Name), ("§TYPE", type));
    }

    public static string CategoryCode(CategoryNames n)
    {
        var s = n.Shape;
        var d = n.Dialect;
        string name = s.Name is null ? "CAST(NULL AS §TXT)" : $"CAST({Q(d, s.Name)} AS §TXT)";
        string scheme = n.Scheme is null || s.SchemeKey is null || s.SchemeId is null || s.SchemeCode is null ? "" :
            $"    if let Some(scheme) = query.scheme.map(|text| text.trim().to_string()).filter(|text| !text.is_empty()) {{\n        builder.push(r#\" AND {Q(d, s.SchemeKey)} IN (SELECT {Q(d, s.SchemeId)} FROM {n.Scheme.Table} WHERE {Q(d, s.SchemeCode)} = \"#);\n        builder.push_bind(scheme);\n        builder.push(\")\");\n    }}\n";
        string walk = s.Parent is null ? "" : $$"""
    let mut level = ids.clone();
    while !level.is_empty() {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{Q(d, s.Key)}} AS {{(d.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT")}}) FROM {{n.Category.Table}} WHERE {{Q(d, s.Parent)}} IN ("#);
        let mut separated = builder.separated(", ");
        for id in &level {
            separated.push_bind(*id);
        }
        separated.push_unseparated(")");
        level = builder.build_query_as::<(i64,)>().fetch_all(&pool).await?.into_iter().map(|row| row.0).filter(|key| !ids.contains(key)).collect();
        ids.extend(level.clone());
    }

""";
        return Fill("""
#[derive(serde::Deserialize)]
struct ClassifiedQuery {
    code: Option<String>,
    scheme: Option<String>,
}

/// The items in the category with a commodity code and in every category under it.
async fn classified_items(State(pool): State<Pool>, axum::extract::Query(query): axum::extract::Query<ClassifiedQuery>) -> ApiResult<Json<serde_json::Value>> {
    let Some(code) = query.code.clone().map(|text| text.trim().to_string()).filter(|text| !text.is_empty()) else {
        return Err(ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, §W_NEEDS.to_string()));
    };
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_KEY AS §BIG), §NAME FROM §CATEGORY WHERE §Q_CODE = "#);
    builder.push_bind(code.clone());
§SCHEME    let roots = builder.build_query_as::<(i64, Option<String>)>().fetch_all(&pool).await?;
    if roots.is_empty() {
        return Err(ApiError::Rejected(404, §BAD_TYPE, §BAD_TITLE, §W_NONE.to_string()));
    }
    let mut ids: Vec<i64> = roots.iter().map(|row| row.0).collect();
§WALK    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT DISTINCT CAST(§Q_LI AS §BIG) FROM §LINK WHERE §Q_LC IN ("#);
    let mut separated = builder.separated(", ");
    for id in &ids {
        separated.push_bind(*id);
    }
    separated.push_unseparated(")");
    builder.push(r#" ORDER BY 1"#);
    let items: Vec<i64> = builder.build_query_as::<(i64,)>().fetch_all(&pool).await?.into_iter().map(|row| row.0).collect();
    let label = roots[0].1.clone();
    let shown = label.as_deref().filter(|text| !text.is_empty()).map(|text| format!(" ({text})")).unwrap_or_default();
    let listed = if items.is_empty() { String::new() } else { format!(": {}{}", items.iter().take(20).map(|item| item.to_string()).collect::<Vec<_>>().join(", "), if items.len() > 20 { ", ..." } else { "" }) };
    let summary = format!("Code {code}{shown}: {} categor{} with the ones under it, {} item(s){listed}", ids.len(), if ids.len() == 1 { "y" } else { "ies" }, items.len());
    Ok(Json(serde_json::json!({ "code": code, "name": label, "categories": ids.len(), "items": items, "summary": summary })))
}
""", d, ("§Q_KEY", Q(d, s.Key)), ("§Q_CODE", Q(d, s.Code)), ("§NAME", name.Replace("§TXT", d.Dialect == SqlDialect.MySql ? "CHAR" : "TEXT")), ("§CATEGORY", n.Category.Table), ("§SCHEME", scheme), ("§WALK", walk),
            ("§Q_LI", Q(d, s.LinkItem)), ("§Q_LC", Q(d, s.LinkCategory)), ("§LINK", n.Link.Table));
    }
}
