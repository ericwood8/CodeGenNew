using System.Text;
using CodeGenNew.Core.Packing;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="PackingWriter"/> (<c>PackingTables</c>). The unit's route file gets the check of a unit save and the routes rollup, packing-list and packing-check; the content's route
/// file gets the check of a content save. Every number is read as <c>f64</c> (cast in the query) and every whole number with the type the model uses, so the same text serves the three databases. The words are <see cref="PackingWords"/>. </summary>
public static class RustPackingWriter
{
    public sealed record Names(PackingShape Shape, RustTable Unit, RustTable Content, RustTable? Item, RustTable? Line, DialectInfo Dialect, string Real);

    public static Names? NamesFor(PackingShape? shape, ProjectSettings project, DialectInfo dialect)
    {
        if (shape is null)
            return null;
        string real = dialect.Dialect switch { SqlDialect.PostgreSql => "DOUBLE PRECISION", SqlDialect.MySql => "DOUBLE", _ => "REAL" };
        return new Names(shape, RustTable.Of(shape.Unit, project), RustTable.Of(shape.Content, project), shape.Shipped is { } shipped ? RustTable.Of(shipped.Shape.Item, project) : null,
            shape.Shipped?.Shape.Description is not null ? RustTable.Of(shape.Shipped!.Shape.Line, project) : null, dialect, real);
    }

    /// <summary> The route lines of the unit table. </summary>
    public static string RouteLines(Names n, string route, string readLayer)
    {
        string lines = $"        .route(\"{route}/{{id}}/{PackingPlan.RollupRoute}\", get(packing_rollup){readLayer})\n"
            + $"        .route(\"{route}/{PackingPlan.ListRoute}\", get(packing_list){readLayer})\n";
        return n.Shape.Shipped is null ? lines : lines + $"        .route(\"{route}/{PackingPlan.CheckRoute}\", get(packing_check){readLayer})\n";
    }

    public static string CreateLine(bool unitModule) => unitModule ? "    check_packing_unit(&pool, None, &row).await?;" : "    check_packing_content(&pool, None, &row).await?;";

    public static string UpdateLine(bool unitModule) => unitModule ? "    check_packing_unit(&pool, Some(id), &row).await?;" : "    check_packing_content(&pool, Some(id), &row).await?;";

    private static string Text(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Fill(Names n, string text)
    {
        var s = n.Shape;
        string Q(ColumnModel? c) => c is null ? "" : n.Dialect.Quote(c.DbName);
        string Cast(ColumnModel? c) => c is null ? "" : $"CAST({Q(c)} AS {n.Real})";
        string UT(ColumnModel c) => n.Unit.FieldOf(c).BaseType;
        string CT(ColumnModel c) => n.Content.FieldOf(c).BaseType;
        string UF(ColumnModel? c) => c is null ? "None" : n.Unit.FieldOf(c).Name;
        string CF(ColumnModel c) => n.Content.FieldOf(c).Name;
        var shape = s.Shipped?.Shape;
        string flagRead = s.Flag is null ? "false" : s.Forbids ? "row.§U_FLAGF" : "!row.§U_FLAGF";
        return TemplateText.FillAll(text.Replace("\r\n", "\n"),
        [
            ("§BIG", n.Dialect.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT"), ("§KT", UT(s.Key)), ("§CKT", CT(s.ContentKey)), ("§CQT", CT(s.Quantity)), ("§CUT", CT(s.ContentUnit)),
            ("§SHIPT", s.Shipment is null ? "i64" : UT(s.Shipment)), ("§ITEMT", s.ShipmentItem is null ? "i64" : CT(s.ShipmentItem)),
            ("§UNIT_STRUCT", n.Unit.Struct), ("§CONTENT_STRUCT", n.Content.Struct), ("§ROUTE", n.Unit.Route),
            ("§UNIT_TABLE", n.Unit.Table), ("§CONTENT_TABLE", n.Content.Table), ("§ITEM_TABLE", n.Item?.Table ?? ""), ("§LINE_TABLE", n.Line?.Table ?? ""),
            ("§UQ_KEY", Q(s.Key)), ("§UQ_PARENT", Q(s.Parent)), ("§UQ_FLAG", Q(s.Flag)), ("§UQ_SHIPMENT", Q(s.Shipment)),
            ("§CQ_KEY", Q(s.ContentKey)), ("§CQ_UNIT", Q(s.ContentUnit)), ("§CQ_QTY", Q(s.Quantity)), ("§CQ_ITEM", Q(s.ShipmentItem)), ("§CQ_HAZ", Q(s.Hazardous)),
            ("§IQ_KEY", Q(shape?.ItemKey)), ("§IQ_SHIPMENT", Q(shape?.ItemShipment)), ("§IQ_LINE", Q(shape?.ItemLine)), ("§IQ_QTY", Q(shape?.Quantity)),
            ("§LQ_KEY", Q(shape?.LineKey)), ("§LQ_TEXT", Q(shape?.Description)),
            ("§ITEM_KEYT", shape is null || n.Item is null ? "i64" : n.Item.FieldOf(shape.ItemKey).BaseType), ("§ITEM_LINET", shape is null || n.Item is null ? "i64" : n.Item.FieldOf(shape.ItemLine).BaseType),
            ("§ITEM_QTYT", shape is null || n.Item is null ? "i64" : n.Item.FieldOf(shape.Quantity).BaseType),
            ("§LINE_KEYT", shape is null || n.Line is null ? "i64" : n.Line.FieldOf(shape.LineKey).BaseType),
            ("§U_FLAGF", s.Flag is null ? "" : UF(s.Flag)), ("§U_PARENTF", UF(s.Parent)), ("§C_UNITF", CF(s.ContentUnit)), ("§C_QTYF", CF(s.Quantity)),
            ("§C_HAZF", s.Hazardous is null ? "" : CF(s.Hazardous)), ("§C_ITEMF", s.ShipmentItem is null ? "" : CF(s.ShipmentItem)),
            ("§FORBIDS_READ", flagRead.Replace("§U_FLAGF", s.Flag is null ? "" : UF(s.Flag))),
            ("§DIVISOR", s.DimensionDivisor.ToString(System.Globalization.CultureInfo.InvariantCulture) + (s.DimensionDivisor % 1 == 0 ? ".0" : "")),
            ("§HAZ_TYPE", Text(PackingWords.HazardType)), ("§HAZ_TITLE", Text(PackingWords.HazardTitle)), ("§HAZ_TEXT", Text(PackingWords.Hazard)), ("§HAZ_INSIDE", Text(PackingWords.HazardInside)),
            ("§OVER_TYPE", Text(PackingWords.OverType)), ("§OVER_TITLE", Text(PackingWords.OverTitle)), ("§OVER_TEXT", Text(PackingWords.Over)),
            ("§BAD_TYPE", Text(PackingWords.InvalidType)), ("§BAD_TITLE", Text(PackingWords.InvalidTitle)), ("§W_NEEDS_ONLY", Text(PackingWords.NeedsShipmentOnly)), ("§W_NEEDS", Text(PackingWords.NeedsShipment)),
            ("§W_MISSING", Text(PackingWords.UnitMissing)),
            ("§WRONG_TITLE", Text(PackingWords.WrongShipmentTitle)), ("§WRONG_TYPE", Text(PackingWords.WrongShipmentType)), ("§WRONG_TEXT", Text(PackingWords.WrongShipment)),
            ("§BELOW_TITLE", Text(PackingWords.BelowTitle)), ("§BELOW_TYPE", Text(PackingWords.BelowType)), ("§BELOW_TEXT", Text(PackingWords.Below)),
            ("§ITEM_SHIPT", shape is null || n.Item is null ? "i64" : n.Item.FieldOf(shape.ItemShipment).BaseType), ("§W_LIST", PackingWords.Untitled),
        ]);
    }

    private static bool HasHazard(Names n) => n.Shape.Flag is not null && n.Shape.Hazardous is not null;

    // the walk up the units, written in both route files (a content save asks it too)
    private static string Forbids(Names n) => HasHazard(n) ? """"
/// Whether the unit, or a unit it sits inside, is marked not for hazardous goods.
async fn pack_forbids(pool: &Pool, unit: Option<§KT>) -> ApiResult<bool> {
    let mut unit = unit;
    let mut seen: Vec<§KT> = Vec::new();
    while let Some(key) = unit {
        if seen.contains(&key) {
            break;
        }
        seen.push(key);
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §UQ_FLAG, §UQ_PARENT FROM §UNIT_TABLE WHERE §UQ_KEY = "#);
        builder.push_bind(key);
        let Some((flag, parent)) = builder.build_query_as::<(bool, Option<§KT>)>().fetch_optional(pool).await? else { return Ok(false) };
        if §FORBIDS_FLAG {
            return Ok(true);
        }
        unit = parent;
    }
    Ok(false)
}


"""" : "";

    /// <summary> The helpers and the checks of the unit's route file. </summary>
    public static string UnitCode(Names n)
    {
        var s = n.Shape;
        string Q(ColumnModel? c) => c is null ? "" : n.Dialect.Quote(c.DbName);
        // the columns read for a unit, the types they come back as and what a node takes from each
        var columns = new List<(string Select, string Type, string Field)>
        {
            (Q(s.Key), n.Unit.FieldOf(s.Key).BaseType, "key"), (Q(s.Parent), $"Option<{n.Unit.FieldOf(s.Parent).BaseType}>", "parent"),
        };
        void Add(ColumnModel? c, string field, bool number = false, string? type = null)
        {
            if (c is not null)
                columns.Add((number ? $"CAST({Q(c)} AS {n.Real})" : Q(c), type ?? (number ? "Option<f64>" : "Option<String>"), field));
        }
        Add(s.Code, "code"); Add(s.UnitType, "kind"); Add(s.Seal, "seal"); Add(s.Weight, "weight", true); Add(s.Length, "length", true); Add(s.Width, "width", true); Add(s.Height, "height", true);
        Add(s.Shipment, "shipment", false, s.Shipment is null ? null : $"Option<{n.Unit.FieldOf(s.Shipment).BaseType}>");
        string select = "SELECT " + string.Join(", ", columns.Select(c => c.Select)) + " FROM " + n.Unit.Table + " WHERE " + Q(s.Key) + " IN (";
        string tuple = "(" + string.Join(", ", columns.Select(c => c.Type)) + ")";
        string fields = string.Join(", ", columns.Select((c, i) => $"{c.Field}: row.{i}"));
        string absent = string.Join(", ", new[] { "code", "kind", "seal", "weight", "length", "width", "height", "shipment" }.Where(f => columns.All(c => c.Field != f)).Select(f => $"{f}: None"));
        string node = fields + (absent.Length > 0 ? ", " + absent : "");

        // the contents of the units: the unit, the quantity, whether hazardous, the storage temperatures and the shipment item
        var content = new List<(string Select, string Type, string Field)>
        {
            (Q(s.ContentUnit), n.Content.FieldOf(s.ContentUnit).BaseType, "unit"), ($"CAST({Q(s.Quantity)} AS {n.Real})", "f64", "quantity"),
        };
        void Put(ColumnModel? c, string field, string expr, string type)
        {
            if (c is not null)
                content.Add((expr, type, field));
        }
        Put(s.Hazardous, "hazardous", Q(s.Hazardous), "bool");
        Put(s.TempMin, "temp_min", $"CAST({Q(s.TempMin)} AS {n.Real})", "Option<f64>");
        Put(s.TempMax, "temp_max", $"CAST({Q(s.TempMax)} AS {n.Real})", "Option<f64>");
        Put(s.ShipmentItem, "item", Q(s.ShipmentItem), s.ShipmentItem is null ? "" : $"Option<{n.Content.FieldOf(s.ShipmentItem).BaseType}>");
        string contentSelect = "SELECT " + string.Join(", ", content.Select(c => c.Select)) + " FROM " + n.Content.Table + " WHERE " + Q(s.ContentUnit) + " IN (";
        string contentTuple = "(" + string.Join(", ", content.Select(c => c.Type)) + ")";
        string contentFields = string.Join(", ", content.Select((c, i) => $"{c.Field}: row.{i}"));
        string contentAbsent = string.Join(", ", new[] { "hazardous: false", "temp_min: None", "temp_max: None", "item: None" }.Where(f => content.All(c => c.Field != f.Split(':')[0])));
        string contentNode = contentFields + (contentAbsent.Length > 0 ? ", " + contentAbsent : "");

        string text = TemplateText.Fill(UnitText, ("§FORBIDS_FUNCTION", Forbids(n)), ("§HAZARD_CHECK", HasHazard(n) ? HazardUnitCheck : "    let _ = (pool, row_id, row);\n    Ok(())\n"),
            ("§NODE_SELECT", RustTable.Raw(select)), ("§NODE_TUPLE", tuple), ("§NODE_FIELDS", node), ("§CONTENT_SELECT", RustTable.Raw(contentSelect)), ("§CONTENT_TUPLE", contentTuple), ("§CONTENT_NODE", contentNode),
            ("§ROOTS", Roots(n)), ("§LABELS", Labels(n)), ("§CHECK_FN", s.Shipped is null ? "" : CheckFunction));
        text = text.Replace("§FORBIDS_FLAG", s.Forbids ? "flag" : "!flag");
        return Fill(n, text) + (s.Shipped is null ? "" : "");
    }

    private static string Roots(Names n)
    {
        var s = n.Shape;
        if (s.Shipment is null)
            return "    let _ = (pool, shipment);\n    Ok(Vec::new())";
        return """
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §UQ_KEY, §UQ_PARENT FROM §UNIT_TABLE WHERE §UQ_SHIPMENT = "#);
    builder.push_bind(shipment);
    let rows = builder.build_query_as::<(§KT, Option<§KT>)>().fetch_all(pool).await?;
    let keys: Vec<§KT> = rows.iter().map(|row| row.0).collect();
    Ok(rows.into_iter().filter(|(_, parent)| parent.is_none_or(|p| !keys.contains(&p))).map(|(key, _)| key).collect())
""".TrimEnd('\n');
    }

    private static string Labels(Names n)
    {
        if (n.Item is null)
            return "    let _ = (pool, rows);\n    Ok(std::collections::HashMap::new())";
        string texts = n.Line is null
            ? "    let texts: std::collections::HashMap<§LINE_KEYT, String> = std::collections::HashMap::new();\n"
            : """
    let mut texts: std::collections::HashMap<§LINE_KEYT, String> = std::collections::HashMap::new();
    if !items.is_empty() {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §LQ_KEY, §LQ_TEXT FROM §LINE_TABLE WHERE §LQ_KEY IN ("#);
        let mut separated = builder.separated(", ");
        for item in &items {
            separated.push_bind(item.1);
        }
        separated.push_unseparated(")");
        for (key, text) in builder.build_query_as::<(§LINE_KEYT, Option<String>)>().fetch_all(pool).await? {
            texts.insert(key, text.unwrap_or_default());
        }
    }

""";
        return """
    let mut ids: Vec<§ITEMT> = rows.iter().filter_map(|row| row.item).collect();
    ids.sort();
    ids.dedup();
    let mut items: Vec<(§ITEM_KEYT, §ITEM_LINET)> = Vec::new();
    if !ids.is_empty() {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §IQ_KEY, §IQ_LINE FROM §ITEM_TABLE WHERE §IQ_KEY IN ("#);
        let mut separated = builder.separated(", ");
        for id in &ids {
            separated.push_bind(*id);
        }
        separated.push_unseparated(")");
        items = builder.build_query_as::<(§ITEM_KEYT, §ITEM_LINET)>().fetch_all(pool).await?;
    }
""" + texts + """
    Ok(items.into_iter().map(|(key, line)| (key as i64, texts.get(&line).filter(|text| !text.is_empty()).cloned().unwrap_or_else(|| format!("shipment item #{key}")))).collect())
""".TrimEnd('\n');
    }

    private const string HazardUnitCheck = """
    let Some(id) = row_id else { return Ok(()) };
    if !(§FORBIDS_READ || pack_forbids(pool, row.§U_PARENTF).await?) {
        return Ok(());
    }
    let inside: Vec<§KT> = pack_nodes(pool, vec![id]).await?.into_iter().map(|node| node.key).collect();
    if pack_contents(pool, &inside).await?.iter().any(|row| row.hazardous) {
        return Err(ApiError::Rejected(400, §HAZ_TYPE, §HAZ_TITLE, §HAZ_INSIDE.to_string()));
    }
    Ok(())
""";

    private const string CheckFunction = """"

/// What each item of a shipment ships against what the units hold of it.
async fn packing_check(State(pool): State<Pool>, axum::extract::Query(query): axum::extract::Query<PackingCheckQuery>) -> ApiResult<Json<serde_json::Value>> {
    let Some(shipment) = query.shipment else {
        return Err(ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, §W_NEEDS_ONLY.to_string()));
    };
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §IQ_KEY, CAST(§IQ_QTY AS §BIG) FROM §ITEM_TABLE WHERE §IQ_SHIPMENT = "#);
    builder.push_bind(shipment);
    let items = builder.build_query_as::<(§ITEM_KEYT, i64)>().fetch_all(&pool).await?;
    let mut rows = Vec::new();
    for (key, shipped) in items {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§CQ_QTY AS §BIG) FROM §CONTENT_TABLE WHERE §CQ_ITEM = "#);
        builder.push_bind(key);
        let held: i64 = builder.build_query_as::<(i64,)>().fetch_all(&pool).await?.into_iter().map(|row| row.0).sum();
        let status = if held == shipped { "packed" } else if held < shipped { "short" } else { "over" };
        rows.push(serde_json::json!({ "item": key, "shipped": shipped, "packed": held, "difference": shipped - held, "status": status }));
    }
    let complete = rows.iter().all(|row| row["status"] == "packed");
    Ok(Json(serde_json::json!({ "shipment": shipment, "complete": complete, "items": rows })))
}

#[derive(serde::Deserialize)]
struct PackingCheckQuery {
    shipment: Option<§SHIPT>,
}
"""";

    private const string UnitText = """"
§FORBIDS_FUNCTION/// A unit that holds hazardous goods, directly or in a unit inside it, cannot be marked not for hazardous goods or moved into a unit that is (400).
async fn check_packing_unit(pool: &Pool, row_id: Option<§KT>, row: &§UNIT_STRUCT) -> ApiResult<()> {
§HAZARD_CHECK}

#[allow(dead_code)]
struct PackNode {
    key: §KT,
    parent: Option<§KT>,
    code: Option<String>,
    kind: Option<String>,
    seal: Option<String>,
    weight: Option<f64>,
    length: Option<f64>,
    width: Option<f64>,
    height: Option<f64>,
    shipment: Option<§SHIPT>,
}

#[allow(dead_code)]
struct PackContent {
    unit: §CUT,
    quantity: f64,
    hazardous: bool,
    temp_min: Option<f64>,
    temp_max: Option<f64>,
    item: Option<§ITEMT>,
}

/// The units of the roots and every unit inside them, level by level.
async fn pack_nodes(pool: &Pool, roots: Vec<§KT>) -> ApiResult<Vec<PackNode>> {
    let mut nodes: Vec<PackNode> = Vec::new();
    let mut level = roots;
    while !level.is_empty() {
        let mut builder = sqlx::QueryBuilder::<Db>::new(§NODE_SELECT);
        let mut separated = builder.separated(", ");
        for key in &level {
            separated.push_bind(*key);
        }
        separated.push_unseparated(")");
        for row in builder.build_query_as::<§NODE_TUPLE>().fetch_all(pool).await? {
            if !nodes.iter().any(|node| node.key == row.0) {
                nodes.push(PackNode { §NODE_FIELDS });
            }
        }
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §UQ_KEY FROM §UNIT_TABLE WHERE §UQ_PARENT IN ("#);
        let mut separated = builder.separated(", ");
        for node in &nodes {
            separated.push_bind(node.key);
        }
        separated.push_unseparated(")");
        level = builder.build_query_as::<(§KT,)>().fetch_all(pool).await?.into_iter().map(|row| row.0).filter(|key| !nodes.iter().any(|node| node.key == *key)).collect();
    }
    Ok(nodes)
}

async fn pack_contents(pool: &Pool, units: &[§KT]) -> ApiResult<Vec<PackContent>> {
    if units.is_empty() {
        return Ok(Vec::new());
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new(§CONTENT_SELECT);
    let mut separated = builder.separated(", ");
    for key in units {
        separated.push_bind(*key);
    }
    separated.push_unseparated(")");
    Ok(builder.build_query_as::<§CONTENT_TUPLE>().fetch_all(pool).await?.into_iter().map(|row| PackContent { §CONTENT_NODE }).collect())
}

fn pack_volume(node: &PackNode) -> Option<f64> {
    Some(node.length? * node.width? * node.height? / §DIVISOR)
}

async fn pack_roots(pool: &Pool, shipment: §SHIPT) -> ApiResult<Vec<§KT>> {
§ROOTS
}

async fn pack_labels(pool: &Pool, rows: &[PackContent]) -> ApiResult<std::collections::HashMap<i64, String>> {
§LABELS
}

fn pack_html(value: &str) -> String {
    value.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;").replace('"', "&quot;").replace('\'', "&#39;")
}

/// What a unit holds with everything inside it: weight, volume, counts, hazardous goods and the storage temperatures all the goods allow.
async fn packing_rollup(State(pool): State<Pool>, Path(id): Path<§KT>) -> ApiResult<Json<serde_json::Value>> {
    let nodes = pack_nodes(&pool, vec![id]).await?;
    let Some(root) = nodes.iter().find(|node| node.key == id) else {
        return Err(ApiError::Rejected(404, §BAD_TYPE, §BAD_TITLE, §W_MISSING.to_string()));
    };
    let keys: Vec<§KT> = nodes.iter().map(|node| node.key).collect();
    let rows = pack_contents(&pool, &keys).await?;
    let weight: f64 = nodes.iter().map(|node| node.weight.unwrap_or(0.0)).sum();
    let volume = pack_volume(root);
    let contained: f64 = nodes.iter().filter(|node| node.parent == Some(id)).map(|node| pack_volume(node).unwrap_or(0.0)).sum();
    let low = rows.iter().filter_map(|row| row.temp_min).fold(None, |best: Option<f64>, value| Some(best.map_or(value, |b| b.max(value))));
    let high = rows.iter().filter_map(|row| row.temp_max).fold(None, |best: Option<f64>, value| Some(best.map_or(value, |b| b.min(value))));
    Ok(Json(serde_json::json!({
        "unit": id, "code": root.code, "weight": weight, "ownWeight": root.weight.unwrap_or(0.0), "volume": volume, "containedVolume": contained,
        "fits": volume.is_none_or(|v| contained <= v + 1e-9), "units": nodes.len(), "rows": rows.len(), "quantity": rows.iter().map(|row| row.quantity).sum::<f64>(),
        "hazardous": rows.iter().any(|row| row.hazardous), "temperatureMin": low, "temperatureMax": high,
        "temperatureClash": matches!((low, high), (Some(a), Some(b)) if a > b)
    })))
}

#[derive(serde::Deserialize)]
struct PackingListQuery {
    shipment: Option<§SHIPT>,
    unit: Option<§KT>,
}

fn pack_write(key: §KT, nodes: &[PackNode], rows: &[PackContent], labels: &std::collections::HashMap<i64, String>, written: &mut Vec<§KT>, page: &mut String) {
    let Some(node) = nodes.iter().find(|node| node.key == key) else { return };
    if written.contains(&key) {
        return;
    }
    written.push(key);
    page.push_str(&format!("<li><span class=\"u\">{}</span>", pack_html(&node.code.clone().unwrap_or_else(|| format!("#{key}")))));
    if let Some(kind) = node.kind.as_deref().filter(|kind| !kind.is_empty()) {
        page.push_str(&format!(" {}", pack_html(kind)));
    }
    if let Some(seal) = node.seal.as_deref().filter(|seal| !seal.is_empty()) {
        page.push_str(&format!(", seal {}", pack_html(seal)));
    }
    if let Some(weight) = node.weight {
        page.push_str(&format!(", {weight} kg"));
    }
    let held: Vec<&PackContent> = rows.iter().filter(|row| row.unit == key).collect();
    let children: Vec<&PackNode> = nodes.iter().filter(|child| child.parent == Some(key)).collect();
    if !held.is_empty() || !children.is_empty() {
        page.push_str("<ul>");
        for row in held {
            let label = row.item.and_then(|item| labels.get(&(item as i64))).map(|text| pack_html(text)).unwrap_or_else(|| "item".to_string());
            page.push_str(&format!("<li>{} × {label}{}</li>", row.quantity, if row.hazardous { " <span class=\"h\">(hazardous)</span>" } else { "" }));
        }
        for child in children {
            pack_write(child.key, nodes, rows, labels, written, page);
        }
        page.push_str("</ul>");
    }
    page.push_str("</li>");
}

/// The units of a shipment (or one unit and what is inside it) as a page to print.
async fn packing_list(State(pool): State<Pool>, axum::extract::Query(query): axum::extract::Query<PackingListQuery>) -> ApiResult<axum::response::Html<String>> {
    let roots = match (query.unit, query.shipment) {
        (Some(unit), _) => vec![unit],
        (None, Some(shipment)) => pack_roots(&pool, shipment).await?,
        _ => return Err(ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, §W_NEEDS.to_string())),
    };
    let nodes = pack_nodes(&pool, roots.clone()).await?;
    let keys: Vec<§KT> = nodes.iter().map(|node| node.key).collect();
    let rows = pack_contents(&pool, &keys).await?;
    let labels = pack_labels(&pool, &rows).await?;
    let mut page = String::from("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>§W_LIST</title><style>body{font-family:sans-serif;margin:24px}ul{list-style:none;padding-left:22px}li{margin:4px 0}.u{font-weight:bold}.h{color:#b00020}</style></head><body><h1>§W_LIST</h1><ul>");
    let mut written = Vec::new();
    for root in roots {
        pack_write(root, &nodes, &rows, &labels, &mut written, &mut page);
    }
    page.push_str("</ul></body></html>\n");
    Ok(axum::response::Html(page))
}
§CHECK_FN
"""";

    /// <summary> The helpers and the check of the content's route file. </summary>
    public static string ContentCode(Names n)
    {
        var s = n.Shape;
        string Q(ColumnModel? c) => c is null ? "" : n.Dialect.Quote(c.DbName);
        string hazard = HasHazard(n) ? """
    if row.§C_HAZF && pack_forbids(pool, Some(row.§C_UNITF)).await? {
        return Err(ApiError::Rejected(400, §HAZ_TYPE, §HAZ_TITLE, §HAZ_TEXT.to_string()));
    }

""" : "";
        string over = "";
        if (s.Shipped is not null && s.ShipmentItem is not null)
        {
            string item = n.Content.FieldOf(s.ShipmentItem).IsOption ? "row.§C_ITEMF" : "Some(row.§C_ITEMF)";
            over = $$"""
    if let Some(item) = {{item}} {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§IQ_QTY AS §BIG) FROM §ITEM_TABLE WHERE §IQ_KEY = "#);
        builder.push_bind(item);
        if let Some((limit,)) = builder.build_query_as::<(i64,)>().fetch_optional(pool).await? {
            let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§CQ_QTY AS §BIG), §CQ_KEY FROM §CONTENT_TABLE WHERE §CQ_ITEM = "#);
            builder.push_bind(item);
            let others: i64 = builder.build_query_as::<(i64, §CKT)>().fetch_all(pool).await?.into_iter().filter(|(_, key)| Some(*key) != row_id).map(|(quantity, _)| quantity).sum();
            if others + row.§C_QTYF as i64 > limit {
                return Err(ApiError::Rejected(400, §OVER_TYPE, §OVER_TITLE, §OVER_TEXT.to_string()));
            }
        }
    }

""";
        }
        string wrong = s.Shipment is null || s.Shipped is null || s.ShipmentItem is null ? "" : """
    if let Some(item) = §ITEM_VALUE {
        if let Some(unit_side) = pack_unit_shipment(pool, row.§C_UNITF).await? {
            let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §IQ_SHIPMENT FROM §ITEM_TABLE WHERE §IQ_KEY = "#);
            builder.push_bind(item);
            if let Some((item_side,)) = builder.build_query_as::<(§ITEM_SHIPT,)>().fetch_optional(pool).await? {
                if item_side as i64 != unit_side as i64 {
                    return Err(ApiError::Rejected(400, §WRONG_TYPE, §WRONG_TITLE, §WRONG_TEXT.to_string()));
                }
            }
        }
    }

""".Replace("§ITEM_VALUE", n.Content.FieldOf(s.ShipmentItem).IsOption ? "row.§C_ITEMF" : "Some(row.§C_ITEMF)");
        string walk = s.Shipment is null || s.Shipped is null ? "" : """"
/// The shipment of a unit: its own, else that of the nearest unit above it that has one.
async fn pack_unit_shipment(pool: &Pool, unit: §KT) -> ApiResult<Option<§SHIPT>> {
    let mut unit = Some(unit);
    let mut seen: Vec<§KT> = Vec::new();
    while let Some(key) = unit {
        if seen.contains(&key) {
            break;
        }
        seen.push(key);
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §UQ_SHIPMENT, §UQ_PARENT FROM §UNIT_TABLE WHERE §UQ_KEY = "#);
        builder.push_bind(key);
        let Some((shipment, parent)) = builder.build_query_as::<(Option<§SHIPT>, Option<§KT>)>().fetch_optional(pool).await? else { return Ok(None) };
        if shipment.is_some() {
            return Ok(shipment);
        }
        unit = parent;
    }
    Ok(None)
}


"""";
        string text = TemplateText.Fill(ContentText, ("§FORBIDS_FUNCTION", Forbids(n) + walk), ("§HAZARD_PART", hazard), ("§WRONG_PART", wrong), ("§OVER_PART", over));
        text = text.Replace("§FORBIDS_FLAG", s.Forbids ? "flag" : "!flag");
        return Fill(n, text);
    }

    public static string ItemUpdateLine => "    check_packing_item(&pool, id, &row).await?;";

    /// <summary> The check of the shipment item's route file: it cannot ship less than is already packed of it. </summary>
    public static string ItemCode(Names n)
    {
        string text = TemplateText.Fill("""
/// A shipment item cannot ship less than is already packed of it (400).
async fn check_packing_item(pool: &Pool, id: §ITEM_KEYT, row: &§ITEM_STRUCT) -> ApiResult<()> {
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§CQ_QTY AS §BIG) FROM §CONTENT_TABLE WHERE §CQ_ITEM = "#);
    builder.push_bind(id);
    let packed: i64 = builder.build_query_as::<(i64,)>().fetch_all(pool).await?.into_iter().map(|row| row.0).sum();
    if packed > row.§ITEM_QTYF as i64 {
        return Err(ApiError::Rejected(400, §BELOW_TYPE, §BELOW_TITLE, §BELOW_TEXT.to_string()));
    }
    Ok(())
}
""", ("§ITEM_STRUCT", n.Item!.Struct), ("§ITEM_QTYF", n.Item.FieldOf(n.Shape.Shipped!.Shape.Quantity).Name));
        return Fill(n, text);
    }

    private const string ContentText = """"
§FORBIDS_FUNCTION/// A hazardous item is refused in a unit marked not for hazardous goods (or inside one), and the quantity packed of a shipment item is never more than the shipment ships (400).
async fn check_packing_content(pool: &Pool, row_id: Option<§CKT>, row: &§CONTENT_STRUCT) -> ApiResult<()> {
    let _ = (pool, row_id, row);
§HAZARD_PART§WRONG_PART§OVER_PART    Ok(())
}
"""";
}
