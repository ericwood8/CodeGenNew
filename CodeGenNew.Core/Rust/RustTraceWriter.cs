using System.Text;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="TraceWriter"/> (<c>LotTables</c> and <c>IdentifierTables</c>). The lot's route file gets the routes trace and pick, the serial's the check of a save (the lot is a
/// lot of its own item) and the identifier's the check of a save (a scheme and a value belong to one row) and the route identify. Dates are read as text (cast in the query) and compared by their first ten characters, so the
/// same text serves the three databases. The words are <see cref="TraceWords"/>. </summary>
public static class RustTraceWriter
{
    public sealed record LotNames(LotShape Shape, RustTable Lot, IReadOnlyList<(LotLedger Ledger, RustTable Table)> Ledgers, RustTable? Serial, DialectInfo Dialect);

    public sealed record SerialNames(LotShape Shape, RustTable Serial, RustTable Lot, DialectInfo Dialect);

    public sealed record IdentifierNames(IdentifierShape Shape, RustTable Table, DialectInfo Dialect);

    public static LotNames? LotFor(LotShape? shape, ProjectSettings project, DialectInfo dialect) =>
        shape is null ? null : new LotNames(shape, RustTable.Of(shape.Lot, project), shape.Ledgers.Select(l => (l, RustTable.Of(l.Table, project))).ToList(), shape.Serial is null ? null : RustTable.Of(shape.Serial.Table, project), dialect);

    public static SerialNames? SerialFor(LotShape? shape, ProjectSettings project, DialectInfo dialect) =>
        shape?.Serial is null ? null : new SerialNames(shape, RustTable.Of(shape.Serial.Table, project), RustTable.Of(shape.Lot, project), dialect);

    public static IdentifierNames? IdentifierFor(IdentifierShape? shape, ProjectSettings project, DialectInfo dialect) => shape is null ? null : new IdentifierNames(shape, RustTable.Of(shape.Table, project), dialect);

    public static string LotRouteLines(string route, string readLayer) =>
        $"        .route(\"{route}/{{id}}/{TracePlan.TraceRoute}\", get(lot_trace){readLayer})\n        .route(\"{route}/{TracePlan.PickRoute}\", get(lot_pick){readLayer})\n";

    public static string IdentifierRouteLine(string route, string readLayer) => $"        .route(\"{route}/{TracePlan.LookupRoute}\", get(identifier_identify){readLayer})\n";

    public const string SerialCreateLine = "    check_serial_lot(&pool, &row).await?;";

    public const string SerialUpdateLine = "    check_serial_lot(&pool, &row).await?;";

    public const string IdentifierCreateLine = "    check_identifier(&pool, None, &row).await?;";

    public const string IdentifierUpdateLine = "    check_identifier(&pool, Some(id), &row).await?;";

    private static string Text(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Fill(string text, DialectInfo dialect, params (string Token, string Value)[] more)
    {
        var words = new (string, string)[]
        {
            ("§BIG", dialect.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT"), ("§TXT", dialect.Dialect == SqlDialect.MySql ? "CHAR" : "TEXT"),
            ("§BAD_TYPE", Text(TraceWords.InvalidType)), ("§BAD_TITLE", Text(TraceWords.InvalidTitle)), ("§W_NEEDS_PICK", Text(TraceWords.NeedsPick)), ("§W_NEEDS_LOOKUP", Text(TraceWords.NeedsLookup)),
            ("§W_NOLOT", Text(TraceWords.NoLot)), ("§W_NOIDENTIFIER", Text(TraceWords.NoIdentifier)),
            ("§TAKEN_TYPE", Text(TraceWords.TakenType)), ("§TAKEN_TITLE", Text(TraceWords.TakenTitle)), ("§TAKEN_TEXT", Text(TraceWords.Taken)),
            ("§WRONG_TYPE", Text(TraceWords.WrongLotType)), ("§WRONG_TITLE", Text(TraceWords.WrongLotTitle)), ("§WRONG_TEXT", Text(TraceWords.WrongLot)),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. more, .. words]);
    }

    private static string Q(DialectInfo dialect, ColumnModel? column) => column is null ? "" : dialect.Quote(column.DbName);

    /// <summary> The helpers, the routes and the handlers of the lot's route file. </summary>
    public static string LotCode(LotNames n)
    {
        var s = n.Shape;
        var d = n.Dialect;
        string kinds = string.Join(", ", TracePlan.OnHandKinds.Select(k => "'" + k + "'"));
        string best = s.BestBefore is null ? "CAST(NULL AS §TXT)" : $"CAST({Q(d, s.BestBefore)} AS §TXT)";
        var traceLedgers = new StringBuilder();
        var pickLedgers = new StringBuilder();
        foreach (var (l, table) in n.Ledgers)
        {
            string at = l.Stamp is null ? "CAST(NULL AS §TXT)" : $"CAST({Q(d, l.Stamp)} AS §TXT)";
            string reference = l.Reference is null ? "CAST(NULL AS §TXT)" : $"CAST({Q(d, l.Reference)} AS §TXT)";
            traceLedgers.Append($$"""
    {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{Q(d, l.Key)}} AS §BIG), CAST({{Q(d, l.Kind)}} AS §TXT), CAST({{Q(d, l.Quantity)}} AS §BIG), {{at}}, {{reference}} FROM {{table.Table}} WHERE {{Q(d, l.Lot)}} = "#);
        builder.push_bind(id);
        for row in builder.build_query_as::<(i64, String, i64, Option<String>, Option<String>)>().fetch_all(&pool).await? {
            lines.push(TraceLine { ledger: "{{l.Table.TableName}}", id: row.0, kind: row.1, quantity: row.2, at: trace_day(row.3.as_deref()), reference: row.4 });
        }
    }

""");
            pickLedgers.Append($$"""
    {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{Q(d, l.Lot)}} AS §BIG), CAST({{Q(d, l.Quantity)}} AS §BIG) FROM {{table.Table}} WHERE {{Q(d, l.Item)}} = "#);
        builder.push_bind(item);
        builder.push(r#" AND CAST({{Q(d, l.Kind)}} AS §TXT) IN ({{kinds}}) AND {{Q(d, l.Lot)}} IS NOT NULL"#);
        for (owner, amount) in builder.build_query_as::<(i64, i64)>().fetch_all(&pool).await? {
            *held.entry(owner).or_insert(0) += amount;
        }
    }

""");
        }
        string serials = "    let serials: Vec<(i64, String, Option<String>, Option<i64>)> = Vec::new();\n";
        if (n.Serial is { } serialTable && s.Serial is { } sh)
        {
            string status = sh.Status is null ? "CAST(NULL AS §TXT)" : $"CAST({Q(d, sh.Status)} AS §TXT)";
            string sale = sh.SaleLine is null ? "CAST(NULL AS §BIG)" : $"CAST({Q(d, sh.SaleLine)} AS §BIG)";
            serials = $$"""
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{Q(d, sh.Key)}} AS §BIG), CAST({{Q(d, sh.Serial)}} AS §TXT), {{status}}, {{sale}} FROM {{serialTable.Table}} WHERE {{Q(d, sh.Lot)}} = "#);
    builder.push_bind(id);
    builder.push(r#" ORDER BY {{Q(d, sh.Key)}}"#);
    let serials = builder.build_query_as::<(i64, String, Option<String>, Option<i64>)>().fetch_all(&pool).await?;

""";
        }
        return Fill("""
#[allow(dead_code)]
struct TraceLine {
    ledger: &'static str,
    id: i64,
    kind: String,
    quantity: i64,
    at: Option<String>,
    reference: Option<String>,
}

fn trace_day(value: Option<&str>) -> Option<String> {
    value.map(|text| text.chars().take(10).collect())
}

fn trace_today() -> String {
    chrono::Local::now().format("%Y-%m-%d").to_string()
}

const TRACE_KINDS: [&str; §KIND_COUNT] = [§KIND_LIST];

/// Every ledger line that moved the lot, every serial of it and what is on hand (the trace of a recall).
async fn lot_trace(State(pool): State<Pool>, Path(id): Path<§KT>) -> ApiResult<Json<serde_json::Value>> {
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_NUMBER AS §TXT), CAST(§Q_ITEM AS §BIG), §BEST FROM §LOT_TABLE WHERE §Q_KEY = "#);
    builder.push_bind(id);
    let Some((number, item, best)) = builder.build_query_as::<(String, i64, Option<String>)>().fetch_optional(&pool).await? else {
        return Err(ApiError::Rejected(404, §BAD_TYPE, §BAD_TITLE, §W_NOLOT.to_string()));
    };
    let mut lines: Vec<TraceLine> = Vec::new();
§LEDGERS    lines.sort_by(|a, b| (a.at.clone().unwrap_or_default(), a.id).cmp(&(b.at.clone().unwrap_or_default(), b.id)));
§SERIALS    let on_hand: i64 = lines.iter().filter(|line| TRACE_KINDS.contains(&line.kind.as_str())).map(|line| line.quantity).sum();
    let sold = serials.iter().filter(|row| row.3.is_some() || row.2.as_deref() == Some("sold")).count();
    let best = trace_day(best.as_deref());
    let expired = best.as_deref().is_some_and(|day| day < trace_today().as_str());
    let date_text = match best.as_deref() {
        None => String::new(),
        Some(day) if expired => format!(", expired {day}"),
        Some(day) => format!(", best before {day}"),
    };
    let summary = format!("Lot {number} of item {item}: {on_hand} on hand, {} ledger line(s), {} serial(s) ({sold} sold){date_text}", lines.len(), serials.len());
    Ok(Json(serde_json::json!({
        "lot": id, "lotNumber": number, "item": item, "bestBefore": best, "expired": expired, "onHand": on_hand, "moved": lines.len(), "serials": serials.len(), "sold": sold,
        "lines": lines.iter().map(|line| serde_json::json!({ "ledger": line.ledger, "id": line.id, "kind": line.kind, "quantity": line.quantity, "at": line.at, "reference": line.reference })).collect::<Vec<_>>(),
        "serialRows": serials.iter().map(|row| serde_json::json!({ "id": row.0, "serial": row.1, "status": row.2, "saleLine": row.3 })).collect::<Vec<_>>(),
        "summary": summary
    })))
}

#[derive(serde::Deserialize)]
struct LotPickQuery {
    item: Option<§IT>,
    quantity: Option<i64>,
}

/// The lots to take a quantity of an item from: the first to expire first, none that has expired or holds nothing.
async fn lot_pick(State(pool): State<Pool>, axum::extract::Query(query): axum::extract::Query<LotPickQuery>) -> ApiResult<Json<serde_json::Value>> {
    let (Some(item), Some(quantity)) = (query.item, query.quantity) else {
        return Err(ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, §W_NEEDS_PICK.to_string()));
    };
    if quantity <= 0 {
        return Err(ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, §W_NEEDS_PICK.to_string()));
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_KEY AS §BIG), CAST(§Q_NUMBER AS §TXT), §BEST FROM §LOT_TABLE WHERE §Q_ITEM = "#);
    builder.push_bind(item);
    let lots = builder.build_query_as::<(i64, String, Option<String>)>().fetch_all(&pool).await?;
    let mut held: std::collections::HashMap<i64, i64> = std::collections::HashMap::new();
§PICK_LEDGERS    let today = trace_today();
    let mut candidates: Vec<&(i64, String, Option<String>)> = lots.iter().filter(|lot| !trace_day(lot.2.as_deref()).is_some_and(|day| day < today)).collect();
    candidates.sort_by_key(|lot| (lot.2.is_none(), trace_day(lot.2.as_deref()).unwrap_or_default(), lot.0));
    let mut left = quantity;
    let mut take: Vec<serde_json::Value> = Vec::new();
    let mut names: Vec<String> = Vec::new();
    for lot in candidates {
        let on_hand = held.get(&lot.0).copied().unwrap_or(0);
        if on_hand <= 0 || left <= 0 {
            continue;
        }
        let taken = on_hand.min(left);
        let day = trace_day(lot.2.as_deref());
        names.push(format!("{taken} from lot {}{}", lot.1, day.as_deref().map(|text| format!(" (best before {text})")).unwrap_or_default()));
        take.push(serde_json::json!({ "lot": lot.0, "lotNumber": lot.1, "bestBefore": day, "onHand": on_hand, "take": taken }));
        left -= taken;
    }
    let list = if names.is_empty() { "no lot has stock".to_string() } else { names.join(", ") };
    let summary = if left == 0 { format!("Item {item}: take {list}") } else { format!("Item {item}: short by {left}, {list}") };
    Ok(Json(serde_json::json!({ "item": item, "quantity": quantity, "enough": left == 0, "short": left, "lots": take, "summary": summary })))
}
"""
, d, ("§KIND_COUNT", TracePlan.OnHandKinds.Length.ToString()), ("§KIND_LIST", string.Join(", ", TracePlan.OnHandKinds.Select(k => "\"" + k + "\""))), ("§KT", n.Lot.FieldOf(s.Key).BaseType), ("§IT", n.Lot.FieldOf(s.Item).BaseType),
            ("§Q_NUMBER", Q(d, s.Number)), ("§Q_ITEM", Q(d, s.Item)), ("§Q_KEY", Q(d, s.Key)), ("§LOT_TABLE", n.Lot.Table), ("§BEST", best.Replace("§TXT", d.Dialect == SqlDialect.MySql ? "CHAR" : "TEXT")),
            ("§LEDGERS", traceLedgers.ToString()), ("§PICK_LEDGERS", pickLedgers.ToString()), ("§SERIALS", serials));
    }

    /// <summary> The check of a serial save, in the serial's route file. </summary>
    public static string SerialCode(SerialNames n)
    {
        var s = n.Shape;
        var sh = s.Serial!;
        var lotField = n.Serial.FieldOf(sh.Lot);
        string read = lotField.IsOption ? $"    let Some(lot) = row.{lotField.Name} else {{ return Ok(()) }};\n" : $"    let lot = row.{lotField.Name};\n";
        return Fill($$"""
/// A serial that names a lot names a lot of its own item (400).
async fn check_serial_lot(pool: &Pool, row: &§SERIAL_STRUCT) -> ApiResult<()> {
{{read}}    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_KEY AS §BIG) FROM §LOT_TABLE WHERE §Q_KEY = "#);
    builder.push_bind(lot);
    builder.push(r#" AND §Q_ITEM = "#);
    builder.push_bind(row.§S_ITEMF);
    if builder.build_query_as::<(i64,)>().fetch_optional(pool).await?.is_none() {
        return Err(ApiError::Rejected(400, §WRONG_TYPE, §WRONG_TITLE, §WRONG_TEXT.to_string()));
    }
    Ok(())
}
""", n.Dialect, ("§SERIAL_STRUCT", n.Serial.Struct), ("§Q_KEY", Q(n.Dialect, s.Key)), ("§Q_ITEM", Q(n.Dialect, s.Item)), ("§LOT_TABLE", n.Lot.Table), ("§S_ITEMF", n.Serial.FieldOf(sh.Item).Name));
    }

    /// <summary> The check of an identifier save and the route identify, in the identifier's route file. </summary>
    public static string IdentifierCode(IdentifierNames n)
    {
        var s = n.Shape;
        var d = n.Dialect;
        return Fill("""
/// A scheme and a value belong to one row (409).
async fn check_identifier(pool: &Pool, row_id: Option<§KT>, row: &§STRUCT) -> ApiResult<()> {
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §Q_KEY FROM §TABLE WHERE §Q_SCHEME = "#);
    builder.push_bind(row.§SCHEMEF.clone());
    builder.push(r#" AND §Q_VALUE = "#);
    builder.push_bind(row.§VALUEF.clone());
    if builder.build_query_as::<(§KT,)>().fetch_all(pool).await?.into_iter().any(|found| Some(found.0) != row_id) {
        return Err(ApiError::Rejected(409, §TAKEN_TYPE, §TAKEN_TITLE, §TAKEN_TEXT.to_string()));
    }
    Ok(())
}

#[derive(serde::Deserialize)]
struct IdentifyQuery {
    value: Option<String>,
    scheme: Option<String>,
}

/// The item that has an identifier, by its value and, when it is known, its scheme.
async fn identifier_identify(State(pool): State<Pool>, axum::extract::Query(query): axum::extract::Query<IdentifyQuery>) -> ApiResult<Json<serde_json::Value>> {
    let Some(value) = query.value.map(|text| text.trim().to_string()).filter(|text| !text.is_empty()) else {
        return Err(ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, §W_NEEDS_LOOKUP.to_string()));
    };
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_KEY AS §BIG), CAST(§Q_ITEM AS §BIG), CAST(§Q_SCHEME AS §TXT), CAST(§Q_VALUE AS §TXT) FROM §TABLE WHERE §Q_VALUE = "#);
    builder.push_bind(value);
    if let Some(scheme) = query.scheme.map(|text| text.trim().to_string()).filter(|text| !text.is_empty()) {
        builder.push(r#" AND §Q_SCHEME = "#);
        builder.push_bind(scheme);
    }
    builder.push(r#" ORDER BY §Q_KEY"#);
    let rows = builder.build_query_as::<(i64, i64, String, String)>().fetch_all(&pool).await?;
    let Some(first) = rows.first() else {
        return Err(ApiError::Rejected(404, §BAD_TYPE, §BAD_TITLE, §W_NOIDENTIFIER.to_string()));
    };
    let more = if rows.len() > 1 { format!(" ({} rows match, the first is shown)", rows.len()) } else { String::new() };
    Ok(Json(serde_json::json!({
        "identifier": first.0, "item": first.1, "scheme": first.2, "value": first.3, "matches": rows.len(),
        "summary": format!("{} {} belongs to item {}{more}", first.2, first.3, first.1)
    })))
}
""", d, ("§KT", n.Table.FieldOf(s.Key).BaseType), ("§STRUCT", n.Table.Struct), ("§TABLE", n.Table.Table), ("§Q_KEY", Q(d, s.Key)), ("§Q_ITEM", Q(d, s.Item)), ("§Q_SCHEME", Q(d, s.Scheme)), ("§Q_VALUE", Q(d, s.Value)),
            ("§SCHEMEF", n.Table.FieldOf(s.Scheme).Name), ("§VALUEF", n.Table.FieldOf(s.Value).Name));
    }
}
