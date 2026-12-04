using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Cart;

/// <summary> The Rust counterpart of <see cref="OrderTrackWriter"/>: <c>GET /api/order-track?number=&amp;email=</c>, in <c>track_router</c> of the cart routes module. </summary>
public static class RustOrderTrack
{
    public const string Router = "track_router";

    public static string Code(OrderTrackShape t, DatabaseModel database, ProjectSettings project)
    {
        var o = t.Orders;
        var di = DialectInfo.For(database.Dialect);
        var order = RustTable.Of(o.Table, project);
        var line = RustTable.Of(o.Line, project);
        var buyer = RustTable.Of(t.BuyerTable, project);
        bool mySql = database.Dialect == SqlDialect.MySql;
        string real = database.Dialect switch { SqlDialect.PostgreSql => "DOUBLE PRECISION", SqlDialect.MySql => "DOUBLE", _ => "REAL" };
        string big = mySql ? "SIGNED" : "BIGINT", text = mySql ? "CHAR" : "TEXT";
        string Q(ColumnModel c) => di.Quote(c.DbName);
        string AsText(ColumnModel? c) => c is null ? $"CAST(NULL AS {text})" : $"CAST({Q(c)} AS {text})";
        string AsReal(ColumnModel? c) => c is null ? $"CAST(NULL AS {real})" : $"CAST({Q(c)} AS {real})";
        string Raw(string sql) => RustTable.Raw(sql);

        string orderSql = $"SELECT CAST({Q(o.Key)} AS {big}), CAST({Q(o.Buyer)} AS {big}), {AsText(t.Number)}, {AsText(o.Status)}, {AsText(o.PlacedOn)}, {AsText(o.Currency)}, {AsReal(o.Total)} FROM {order.Table} WHERE {Q(t.Number)} = ";
        string numberBind = t.NumberIsText
            ? "    let wanted_number = number.to_string();\n"
            : "    let Ok(wanted_number) = number.parse::<i64>() else {\n        return Err(track_unknown());\n    };\n";
        string lineSql = $"SELECT {AsText(t.Description)}, CAST({Q(o.LineQuantity)} AS {real}), CAST({Q(o.LinePrice)} AS {real}) FROM {line.Table} WHERE {Q(o.LineOrder)} = ";
        string lineOrder = $" ORDER BY {Q(o.LineKey)}";
        string emailSql = $"SELECT COUNT(*) FROM {buyer.Table} WHERE {Q(t.BuyerKey)} = ";
        string emailTail = $" AND LOWER({Q(t.Email)}) = ";

        string shipments = "Vec::new()";
        string shipmentCode = "";
        if (t.Shipment is { } s)
        {
            var shipment = RustTable.Of(s.Shipment, project);
            string sql = $"SELECT {AsText(s.Status)}, {AsText(s.Carrier)}, {AsText(s.Tracking)}, {AsText(s.ShippedOn)} FROM {shipment.Table} WHERE {Q(s.Order)} = ";
            string tail = $" ORDER BY {Q(s.Key)}";
            shipmentCode = $$"""
    let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(sql)}});
    builder.push_bind(id).push({{Raw(tail)}});
    let sent = builder.build_query_as::<(Option<String>, Option<String>, Option<String>, Option<String>)>().fetch_all(&pool).await?;

""";
            shipments = $"sent.into_iter().map(|(status, carrier, tracking, shipped_on)| TrackShipment {{ status: status.unwrap_or_default().trim().to_string(), tracking_url: crate::routes::{shipment.Module}::tracking_url(carrier.as_deref(), tracking.as_deref()), carrier, tracking, shipped_on }}).collect()";
        }

        return $$"""

#[derive(Deserialize)]
struct TrackQuery {
    number: Option<String>,
    email: Option<String>,
}

#[derive(Serialize)]
struct TrackLine {
    description: Option<String>,
    quantity: f64,
    #[serde(rename = "unitPrice")]
    unit_price: f64,
}

#[derive(Serialize)]
struct TrackShipment {
    status: String,
    carrier: Option<String>,
    tracking: Option<String>,
    #[serde(rename = "trackingUrl")]
    tracking_url: Option<String>,
    #[serde(rename = "shippedOn")]
    shipped_on: Option<String>,
}

#[derive(Serialize)]
struct TrackView {
    number: String,
    status: Option<String>,
    #[serde(rename = "placedOn")]
    placed_on: Option<String>,
    currency: Option<String>,
    total: Option<f64>,
    lines: Vec<TrackLine>,
    shipments: Vec<TrackShipment>,
}

/// The order lookup of a guest: open to anyone, with a limit on how often one address may ask.
pub fn {{Router}}() -> Router<Pool> {
    Router::new()
        .route("{{OrderTrackWords.Path}}", get(order_track))
        .route_layer(axum::middleware::from_fn(limit_track))
}

/// One address makes at most {{project.CartVisitorPerMinute}} order lookups a minute (CartVisitorPerMinute); the count is of this process.
async fn limit_track(request: axum::extract::Request, next: axum::middleware::Next) -> ApiResult<axum::response::Response> {
    static TRACKS: std::sync::LazyLock<std::sync::Mutex<std::collections::HashMap<String, (u64, u32)>>> = std::sync::LazyLock::new(Default::default);
    let address = request.extensions().get::<axum::extract::ConnectInfo<std::net::SocketAddr>>().map(|info| info.0.ip().to_string()).unwrap_or_default();
    let minute = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|time| time.as_secs() / 60).unwrap_or_default();
    let count = {
        let mut tracks = TRACKS.lock().unwrap_or_else(std::sync::PoisonError::into_inner);
        if tracks.len() > 10000 {
            tracks.clear();
        }
        let seen = tracks.entry(address).or_insert((minute, 0));
        *seen = if seen.0 == minute { (minute, seen.1 + 1) } else { (minute, 1) };
        seen.1
    };
    if count > {{project.CartVisitorPerMinute}} {
        return Err(ApiError::Rejected(429, "{{CartWords.BusyType}}", "{{CartWords.BusyTitle}}", "{{CartWords.Busy}}".into()));
    }
    Ok(next.run(request).await)
}

/// A wrong number and a wrong email answer the same, so the route cannot be used to find orders.
fn track_unknown() -> ApiError {
    ApiError::Rejected(404, "{{OrderTrackWords.UnknownType}}", "{{OrderTrackWords.UnknownTitle}}", "{{OrderTrackWords.Unknown}}".into())
}

async fn order_track(State(pool): State<Pool>, Query(query): Query<TrackQuery>) -> ApiResult<Json<TrackView>> {
    let number = query.number.as_deref().map(str::trim).unwrap_or_default();
    let email = query.email.as_deref().map(str::trim).unwrap_or_default();
    if number.is_empty() || email.is_empty() {
        return Err(ApiError::Rejected(400, "{{OrderTrackWords.InvalidType}}", "{{OrderTrackWords.InvalidTitle}}", "{{OrderTrackWords.Invalid}}".into()));
    }
{{numberBind}}    let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(orderSql)}});
    builder.push_bind(wanted_number);
    let Some((id, owner, number, status, placed_on, currency, total)) = builder.build_query_as::<(i64, Option<i64>, String, Option<String>, Option<String>, Option<String>, Option<f64>)>().fetch_optional(&pool).await? else {
        return Err(track_unknown());
    };
    let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(emailSql)}});
    builder.push_bind(owner).push({{Raw(emailTail)}}).push_bind(email.to_lowercase());
    if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {
        return Err(track_unknown());
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(lineSql)}});
    builder.push_bind(id).push({{Raw(lineOrder)}});
    let lines = builder.build_query_as::<(Option<String>, f64, f64)>().fetch_all(&pool).await?.into_iter().map(|(description, quantity, unit_price)| TrackLine { description, quantity, unit_price }).collect();
{{shipmentCode}}    Ok(Json(TrackView { number, status: status.map(|s| s.trim().to_string()), placed_on, currency, total, lines, shipments: {{shipments}} }))
}

""";
    }
}
