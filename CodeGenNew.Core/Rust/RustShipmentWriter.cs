using System.Text;
using CodeGenNew.Core.Shipping;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="ShipmentWriter"/> (<c>ShipmentTables</c>): the shipment's route file holds the check of an order's quantities, the write of its status and the routes
/// open, ship-open, slip and tracking; the routes of the shipments, their items, the order lines and the orders save and delete through <c>insert_with_shipping</c>, <c>update_with_shipping</c> and
/// <c>delete_with_shipping</c>, which do the write and the check in one transaction. </summary>
public static class RustShipmentWriter
{
    /// <summary> What the table of a route file is to a shipment. </summary>
    public enum Role { Shipment, Item, Line, Order }

    public sealed record Names(ShipmentShape Shape, Role Role, RustTable Shipment, RustTable Item, RustTable Line, RustTable Order, DialectInfo Dialect, IReadOnlyList<(string Carrier, string Url)> Carriers);

    public static Names? NamesFor(TableModel table, ProjectSettings project, DatabaseModel database)
    {
        if (ShipmentPlan.Touching(table, project, database) is not [var s, ..])
            return null;
        var role = s.Shipment.TableName.EqualsIgnoreCase(table.TableName) ? Role.Shipment
            : s.Item.TableName.EqualsIgnoreCase(table.TableName) ? Role.Item
            : s.Line.TableName.EqualsIgnoreCase(table.TableName) ? Role.Line : Role.Order;
        return new Names(s, role, RustTable.Of(s.Shipment, project), RustTable.Of(s.Item, project), RustTable.Of(s.Line, project), RustTable.Of(s.OrderTable, project), DialectInfo.For(database.Dialect), ShipmentPlan.CarrierUrls(project));
    }

    private static string Text(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Fill(Names n, string text)
    {
        var s = n.Shape;
        string Q(ColumnModel c) => n.Dialect.Quote(c.DbName);
        string S(ColumnModel c) => n.Shipment.FieldOf(c).Name;
        string I(ColumnModel c) => n.Item.FieldOf(c).Name;
        string L(ColumnModel c) => n.Line.FieldOf(c).Name;
        string O(ColumnModel c) => n.Order.FieldOf(c).Name;
        string Read(ColumnModel? c) => c is null ? "None" : n.Shipment.FieldOf(c).IsOption ? $"row.{S(c)}.clone()" : $"Some(row.{S(c)}.clone())";
        string description = s.Description is null ? "None" : n.Line.FieldOf(s.Description).IsOption ? $"row.{L(s.Description)}.clone()" : $"Some(row.{L(s.Description)}.clone())";
        return TemplateText.FillAll(text.Replace("\r\n", "\n"),
        [
            ("§OKT", n.Order.FieldOf(s.OrderKey).BaseType), ("§SKT", n.Shipment.FieldOf(s.Key).BaseType), ("§LKT", n.Line.FieldOf(s.LineKey).BaseType), ("§QT", n.Item.FieldOf(s.Quantity).BaseType),
            ("§S_KEY", S(s.Key)), ("§S_ORDER", S(s.Order)), ("§S_STATUS", S(s.Status)),
            ("§I_SHIPMENT", I(s.ItemShipment)), ("§I_LINE", I(s.ItemLine)), ("§I_QTY", I(s.Quantity)),
            ("§L_KEY", L(s.LineKey)), ("§L_ORDER", L(s.LineOrder)), ("§L_ORDERED", L(s.Ordered)), ("§L_DESCRIPTION", description),
            ("§O_STATUS_FIELD", O(s.OrderStatus)),
            ("§SHIPMENT_TABLE", n.Shipment.Table), ("§ITEM_TABLE", n.Item.Table), ("§LINE_TABLE", n.Line.Table), ("§ORDER_TABLE", n.Order.Table),
            ("§SHIPMENT_LIST", n.Shipment.SelectList), ("§ITEM_LIST", n.Item.SelectList), ("§LINE_LIST", n.Line.SelectList), ("§ORDER_LIST", n.Order.SelectList),
            ("§SQ_KEY", Q(s.Key)), ("§SQ_ORDER", Q(s.Order)), ("§SQ_STATUS", Q(s.Status)), ("§IQ_KEY", Q(s.ItemKey)), ("§IQ_SHIPMENT", Q(s.ItemShipment)), ("§IQ_QTY", Q(s.Quantity)),
            ("§LQ_KEY", Q(s.LineKey)), ("§LQ_ORDER", Q(s.LineOrder)), ("§OQ_KEY", Q(s.OrderKey)), ("§OQ_STATUS", Q(s.OrderStatus)),
            ("§SHIPMENT", n.Shipment.Struct), ("§ITEM", $"crate::models::{n.Item.Module}::{n.Item.Struct}"), ("§LINE", $"crate::models::{n.Line.Module}::{n.Line.Struct}"), ("§ORDER", $"crate::models::{n.Order.Module}::{n.Order.Struct}"),
            ("§ROUTE", n.Shipment.Route),
            ("§CARRIER_READ", Read(s.Carrier)), ("§TRACKING_READ", Read(s.Tracking)),
            ("§CARRIERS", string.Join(", ", n.Carriers.Select(c => $"({Text(c.Carrier.ToLowerInvariant())}, {Text(c.Url)})"))),
            ("§PLACED_L", Text(s.Placed.ToLowerInvariant())), ("§PARTLY_L", Text(s.Partly.ToLowerInvariant())), ("§SHIPPED_L", Text(s.Shipped.ToLowerInvariant())),
            ("§PLACED", Text(s.Placed)), ("§PARTLY", Text(s.Partly)), ("§SHIPPED", Text(s.Shipped)),
            ("§RULE_TYPE", Text(ShipmentWords.RuleType)), ("§RULE_TITLE", Text(ShipmentWords.RuleTitle)), ("§BAD_TYPE", Text(ShipmentWords.InvalidType)), ("§BAD_TITLE", Text(ShipmentWords.InvalidTitle)),
            ("§W_ORDER", Text(ShipmentWords.NeedsOrder)), ("§W_CARRIER", Text(ShipmentWords.NeedsCarrier)), ("§W_NO_ORDER", Text(ShipmentWords.OrderMissing)),
            ("§W_STATUS", Text(ShipmentWords.OrderNotShippable)), ("§W_NOTHING", Text(ShipmentWords.NothingOpen)), ("§W_OVER", Text(ShipmentWords.OverShipped)),
            ("§W_WRONG", Text(ShipmentWords.WrongOrder)), ("§W_ZERO", Text(ShipmentWords.ZeroShipped)),("§W_DERIVED", Text(ShipmentWords.DerivedStatus)),
            ("§STYLE", Text(ShipmentWriter.SlipStyle)),
        ]);
    }

    /// <summary> The routes the shipment's router adds. </summary>
    public static string RouteLines(string route, string readLayer, string writeLayer) =>
        $"        .route(\"{route}/{ShipmentPlan.OpenRoute}\", get(shipment_open){readLayer})\n"
        + $"        .route(\"{route}/{ShipmentPlan.ShipOpenRoute}\", post(shipment_ship_open){writeLayer})\n"
        + $"        .route(\"{route}/{{id}}/{ShipmentPlan.SlipRoute}\", get(shipment_slip){readLayer})\n"
        + $"        .route(\"{route}/{{id}}/{ShipmentPlan.TrackingRoute}\", get(shipment_tracking){readLayer})\n";

    /// <summary> The check and the routes, written into the shipment's route file. </summary>
    public static string Shared(Names n)
    {
        var s = n.Shape;
        string stamp = "";
        if (s.ShippedOn is not null)
            stamp = $"    let mut stamp = sqlx::QueryBuilder::<crate::support::Db>::new({RustTable.Raw($"UPDATE {n.Shipment.Table} SET {n.Dialect.Quote(s.ShippedOn.DbName)} = ")});\n"
                + "    stamp.push_bind(chrono::Local::now().naive_local());\n"
                + $"    stamp.push({RustTable.Raw($" WHERE {n.Dialect.Quote(s.ShippedOn.DbName)} IS NULL AND LOWER({n.Dialect.Quote(s.Status.DbName)}) IN ('{ShipmentPlan.Sent}', '{ShipmentPlan.Delivered}') AND {n.Dialect.Quote(s.Order.DbName)} = ")});\n"
                + "    stamp.push_bind(order);\n"
                + "    stamp.build().execute(&mut **tx).await?;\n";
        string carrierSet = s.Carrier is null ? "" : n.Shipment.FieldOf(s.Carrier).IsOption ? $"        {n.Shipment.FieldOf(s.Carrier).Name}: carrier.clone(),\n" : $"        {n.Shipment.FieldOf(s.Carrier).Name}: carrier.clone().unwrap_or_default(),\n";
        string trackingSet = s.Tracking is null ? "" : n.Shipment.FieldOf(s.Tracking).IsOption ? $"        {n.Shipment.FieldOf(s.Tracking).Name}: tracking.clone(),\n" : $"        {n.Shipment.FieldOf(s.Tracking).Name}: tracking.clone().unwrap_or_default(),\n";
        string needsCarrier = s.Carrier is { IsNullable: false } ? "    if carrier.is_none() {\n        return Err(shipment_rule(§W_CARRIER));\n    }\n" : "";
        string shippedOnLine = s.ShippedOn is null ? "" : n.Shipment.FieldOf(s.ShippedOn).IsOption
            ? $"    if let Some(day) = row.{n.Shipment.FieldOf(s.ShippedOn).Name} {{\n        head.push_str(&format!(\"<br>Shipped on {{}}\", day.format(\"%Y-%m-%d\")));\n    }}\n" : "";
        return Fill(n, $$""""
const CARRIER_PAGES: &[(&str, &str)] = &[§CARRIERS];

pub(crate) fn shipment_rule(message: &str) -> ApiError {
    ApiError::Rejected(409, §RULE_TYPE, §RULE_TITLE, message.to_string())
}

fn shipment_invalid(message: &str) -> ApiError {
    ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, message.to_string())
}

pub(crate) fn tracking_url(carrier: Option<&str>, number: Option<&str>) -> Option<String> {
    let number = number.map(str::trim).filter(|n| !n.is_empty())?;
    let carrier = carrier?.trim().to_ascii_lowercase();
    CARRIER_PAGES.iter().find(|(name, _)| *name == carrier).map(|(_, page)| page.replace("{{ShipmentPlan.NumberMark}}", &crate::support::path_segment(number)))
}

pub(crate) fn status_word(status: &str) -> String {
    status.trim().to_lowercase()
}

pub(crate) fn derived_status(status: &str) -> bool {
    status == §PARTLY_L || status == §SHIPPED_L
}

fn follows(status: &str) -> bool {
    status == §PLACED_L || derived_status(status)
}

/// Takes the order row first, so two writes of one order's shipments are checked one after the other.
pub(crate) async fn lock_order(tx: &mut sqlx::Transaction<'_, crate::support::Db>, order: §OKT) -> Result<(), sqlx::Error> {
    let mut lock = sqlx::QueryBuilder::<crate::support::Db>::new(r#"UPDATE §ORDER_TABLE SET §OQ_STATUS = §OQ_STATUS WHERE §OQ_KEY = "#);
    lock.push_bind(order);
    lock.build().execute(&mut **tx).await?;
    Ok(())
}

#[derive(serde::Serialize)]
struct OpenLine {
    line: §LKT,
    description: Option<String>,
    ordered: i64,
    allocated: i64,
    shipped: i64,
    open: i64,
}

async fn shipments_of(tx: &mut sqlx::Transaction<'_, crate::support::Db>, order: §OKT) -> Result<Vec<§SHIPMENT>, sqlx::Error> {
    let mut query = sqlx::QueryBuilder::<crate::support::Db>::new(r#"SELECT §SHIPMENT_LIST FROM §SHIPMENT_TABLE WHERE §SQ_ORDER = "#);
    query.push_bind(order);
    query.push(r#" ORDER BY §SQ_KEY"#);
    query.build_query_as::<§SHIPMENT>().fetch_all(&mut **tx).await
}

async fn items_of(tx: &mut sqlx::Transaction<'_, crate::support::Db>, shipment: §SKT) -> Result<Vec<§ITEM>, sqlx::Error> {
    let mut query = sqlx::QueryBuilder::<crate::support::Db>::new(r#"SELECT §ITEM_LIST FROM §ITEM_TABLE WHERE §IQ_SHIPMENT = "#);
    query.push_bind(shipment);
    query.push(r#" ORDER BY §IQ_KEY"#);
    query.build_query_as::<§ITEM>().fetch_all(&mut **tx).await
}

/// The lines of an order with what is on shipments and what has been shipped, and whether a shipment holds a line of another order.
async fn order_lines(tx: &mut sqlx::Transaction<'_, crate::support::Db>, order: §OKT) -> Result<(Vec<OpenLine>, bool), sqlx::Error> {
    let mut query = sqlx::QueryBuilder::<crate::support::Db>::new(r#"SELECT §LINE_LIST FROM §LINE_TABLE WHERE §LQ_ORDER = "#);
    query.push_bind(order);
    query.push(r#" ORDER BY §LQ_KEY"#);
    let rows = query.build_query_as::<§LINE>().fetch_all(&mut **tx).await?;
    let mut items = Vec::new();
    for shipment in shipments_of(tx, order).await? {
        let status = status_word(&shipment.§S_STATUS);
        for item in items_of(tx, shipment.§S_KEY).await? {
            items.push((status.clone(), item.§I_LINE, item.§I_QTY as i64));
        }
    }
    let wrong = items.iter().any(|(_, line, _)| !rows.iter().any(|row| row.§L_KEY == *line));
    let lines = rows
        .iter()
        .map(|row| {
            let own = items.iter().filter(|(_, line, _)| *line == row.§L_KEY);
            let allocated: i64 = own.clone().filter(|(status, _, _)| status != "{{ShipmentPlan.Returned}}" && status != "{{ShipmentPlan.Cancelled}}").map(|(_, _, quantity)| quantity).sum();
            let shipped: i64 = own.filter(|(status, _, _)| status == "{{ShipmentPlan.Sent}}" || status == "{{ShipmentPlan.Delivered}}").map(|(_, _, quantity)| quantity).sum();
            let ordered = row.§L_ORDERED as i64;
            OpenLine { line: row.§L_KEY, description: §L_DESCRIPTION, ordered, allocated, shipped, open: (ordered - allocated).max(0) }
        })
        .collect();
    Ok((lines, wrong))
}

async fn order_row(tx: &mut sqlx::Transaction<'_, crate::support::Db>, order: §OKT) -> Result<Option<§ORDER>, sqlx::Error> {
    let mut query = sqlx::QueryBuilder::<crate::support::Db>::new(r#"SELECT §ORDER_LIST FROM §ORDER_TABLE WHERE §OQ_KEY = "#);
    query.push_bind(order);
    query.build_query_as::<§ORDER>().fetch_optional(&mut **tx).await
}

/// Refuses quantities and statuses that do not fit, then writes the order's status when the write asks for it.
pub(crate) async fn settle_order(tx: &mut sqlx::Transaction<'_, crate::support::Db>, order: §OKT, derive: bool) -> ApiResult<()> {
    let Some(head) = order_row(tx, order).await? else {
        return Ok(());
    };
    let (lines, wrong) = order_lines(tx, order).await?;
    if wrong {
        return Err(shipment_rule(§W_WRONG));
    }
    let mut zero = sqlx::QueryBuilder::<crate::support::Db>::new(r#"SELECT COUNT(*) FROM §ITEM_TABLE WHERE §IQ_QTY <= 0 AND §IQ_SHIPMENT IN (SELECT §SQ_KEY FROM §SHIPMENT_TABLE WHERE §SQ_ORDER = "#);
    zero.push_bind(order);
    zero.push(")");
    if zero.build_query_scalar::<i64>().fetch_one(&mut **tx).await? > 0 {
        return Err(shipment_rule(§W_ZERO));
    }
    if lines.iter().any(|line| line.allocated > line.ordered) {
        return Err(shipment_rule(§W_OVER));
    }
    let status = status_word(&head.§O_STATUS_FIELD);
    if !follows(&status) {
        if lines.iter().any(|line| line.shipped > 0) {
            return Err(shipment_rule(§W_STATUS));
        }
        return Ok(());
    }
    if !derive {
        return Ok(());
    }
{{stamp}}    let wanted = if !lines.is_empty() && lines.iter().all(|line| line.shipped >= line.ordered) {
        §SHIPPED
    } else if lines.iter().any(|line| line.shipped > 0) {
        §PARTLY
    } else {
        §PLACED
    };
    if status != wanted.to_lowercase() {
        let mut write = sqlx::QueryBuilder::<crate::support::Db>::new(r#"UPDATE §ORDER_TABLE SET §OQ_STATUS = "#);
        write.push_bind(wanted);
        write.push(r#" WHERE §OQ_KEY = "#);
        write.push_bind(order);
        write.build().execute(&mut **tx).await?;
    }
    Ok(())
}

#[derive(serde::Deserialize)]
struct OrderQuery {
    order: Option<§OKT>,
    carrier: Option<String>,
    #[serde(rename = "trackingNumber")]
    tracking_number: Option<String>,
}

async fn order_answer(tx: &mut sqlx::Transaction<'_, crate::support::Db>, order: §OKT) -> Result<Option<serde_json::Value>, sqlx::Error> {
    let Some(head) = order_row(tx, order).await? else {
        return Ok(None);
    };
    let (lines, _) = order_lines(tx, order).await?;
    let shipments: Vec<serde_json::Value> = shipments_of(tx, order)
        .await?
        .iter()
        .map(|row| {
            let carrier: Option<String> = §CARRIER_READ;
            let number: Option<String> = §TRACKING_READ;
            let url = tracking_url(carrier.as_deref(), number.as_deref());
            serde_json::json!({ "shipment": row.§S_KEY, "status": row.§S_STATUS.trim(), "carrier": carrier, "trackingNumber": number, "trackingUrl": url })
        })
        .collect();
    Ok(Some(serde_json::json!({ "order": order, "status": head.§O_STATUS_FIELD.trim(), "lines": lines, "shipments": shipments })))
}

/// What is left to ship of an order and the shipments it has.
async fn shipment_open(State(pool): State<Pool>, Query(query): Query<OrderQuery>) -> ApiResult<Json<serde_json::Value>> {
    let Some(order) = query.order else {
        return Err(shipment_invalid(§W_ORDER));
    };
    let mut tx = pool.begin().await?;
    let answer = order_answer(&mut tx, order).await?;
    tx.rollback().await?;
    answer.map(Json).ok_or_else(|| shipment_invalid(§W_NO_ORDER))
}

/// A shipment, still being packed, of everything of the order that is on no shipment yet.
async fn shipment_ship_open(State(pool): State<Pool>, Query(query): Query<OrderQuery>) -> ApiResult<Response> {
    let Some(order) = query.order else {
        return Err(shipment_invalid(§W_ORDER));
    };
    let carrier = query.carrier.as_deref().map(str::trim).filter(|v| !v.is_empty()).map(str::to_string);
    let tracking = query.tracking_number.as_deref().map(str::trim).filter(|v| !v.is_empty()).map(str::to_string);
{{needsCarrier}}    let mut tx = pool.begin().await?;
    lock_order(&mut tx, order).await?;
    let Some(head) = order_row(&mut tx, order).await? else {
        return Err(shipment_rule(§W_NO_ORDER));
    };
    if !follows(&status_word(&head.§O_STATUS_FIELD)) {
        return Err(shipment_rule(§W_STATUS));
    }
    let open: Vec<(§LKT, i64)> = order_lines(&mut tx, order).await?.0.iter().filter(|line| line.open > 0).map(|line| (line.line, line.open)).collect();
    if open.is_empty() {
        return Err(shipment_rule(§W_NOTHING));
    }
    // the columns not written here keep their defaults, which the schema was checked for
    let shipment: §SHIPMENT = serde_json::from_value(serde_json::json!({ "{{n.Shipment.FieldOf(s.Order).Json}}": order, "{{n.Shipment.FieldOf(s.Status).Json}}": "{{ShipmentPlan.Packing}}"{{(s.Carrier is null ? "" : $", \"{n.Shipment.FieldOf(s.Carrier).Json}\": \"\"")}} })).map_err(|_| shipment_invalid(§W_ORDER))?;
    let shipment = §SHIPMENT {
{{carrierSet}}{{trackingSet}}        ..shipment
    };
    let saved = repo::insert_in(&mut tx, &shipment).await?;
    for (line, quantity) in open {
        let item: §ITEM = serde_json::from_value(serde_json::json!({ "{{n.Item.FieldOf(s.ItemShipment).Json}}": saved.§S_KEY, "{{n.Item.FieldOf(s.ItemLine).Json}}": line, "{{n.Item.FieldOf(s.Quantity).Json}}": quantity as §QT })).map_err(|_| shipment_invalid(§W_ORDER))?;
        crate::repos::{{n.Item.Module}}::insert_in(&mut tx, &item).await?;
    }
    settle_order(&mut tx, order, true).await?;
    let answer = order_answer(&mut tx, order).await?;
    tx.commit().await?;
    Ok(crate::support::created(format!("§ROUTE/{}", saved.§S_KEY), serde_json::json!({ "shipment": saved.§S_KEY, "order": answer })))
}

fn escape_html(value: &str) -> String {
    value.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;").replace('"', "&quot;").replace('\'', "&#39;")
}

/// The packing slip of a shipment as a page to print.
async fn shipment_slip(State(pool): State<Pool>, Path(id): Path<§SKT>) -> ApiResult<axum::response::Html<String>> {
    let row = repo::get_by_id(&pool, id).await?.ok_or(ApiError::NotFound)?;
    let order = row.§S_ORDER;
    let mut tx = pool.begin().await?;
    let items = items_of(&mut tx, id).await?;
    let (lines, _) = order_lines(&mut tx, order).await?;
    tx.rollback().await?;
    let carrier: Option<String> = §CARRIER_READ;
    let number: Option<String> = §TRACKING_READ;
    let mut head = format!("<h1>Packing slip {id}</h1>\n<p>Order {order}<br>Status {}", escape_html(row.§S_STATUS.trim()));
    if let Some(carrier) = &carrier {
        head.push_str(&format!("<br>Carrier {}", escape_html(carrier)));
    }
    if let Some(number) = &number {
        head.push_str(&format!("<br>Tracking number {}", escape_html(number)));
    }
{{shippedOnLine}}    let mut page = format!("<!doctype html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title>Packing slip {id}</title>\n<style>{}</style>\n</head>\n<body>\n{head}</p>\n<table>\n<tr><th>Line</th><th>Description</th><th class=\"n\">Ordered</th><th class=\"n\">In this shipment</th></tr>\n", §STYLE);
    for item in items {
        let of = lines.iter().find(|line| line.line == item.§I_LINE);
        let description = of.and_then(|line| line.description.as_deref()).unwrap_or("");
        let ordered = of.map(|line| line.ordered.to_string()).unwrap_or_default();
        page.push_str(&format!("<tr><td>{}</td><td>{}</td><td class=\"n\">{ordered}</td><td class=\"n\">{}</td></tr>\n", item.§I_LINE, escape_html(description), item.§I_QTY));
    }
    page.push_str("</table>\n<p><button onclick=\"window.print()\">Print</button></p>\n</body>\n</html>\n");
    Ok(axum::response::Html(page))
}

/// The tracking number of a shipment and the address of its carrier's page for it (null when the carrier has none).
async fn shipment_tracking(State(pool): State<Pool>, Path(id): Path<§SKT>) -> ApiResult<Json<serde_json::Value>> {
    let row = repo::get_by_id(&pool, id).await?.ok_or(ApiError::NotFound)?;
    let carrier: Option<String> = §CARRIER_READ;
    let number: Option<String> = §TRACKING_READ;
    let url = tracking_url(carrier.as_deref(), number.as_deref());
    Ok(Json(serde_json::json!({ "shipment": id, "carrier": carrier, "trackingNumber": number, "url": url })))
}


"""");
    }

    /// <summary> The saves and deletes of the table's route file: each reads what the row was, takes the order rows, writes and checks, in one transaction. </summary>
    public static string Wrappers(Names n, RustTable t)
    {
        var s = n.Shape;
        string row = t.Struct, key = t.Key.Name;
        string module = n.Role == Role.Shipment ? "" : $"crate::routes::{n.Shipment.Module}::";
        var o = new StringBuilder();
        void L(string text = "") => o.Append(text).Append('\n');

        // what was and what is are read before the transaction starts, so its first statement is the lock (a MySQL snapshot then holds what other writers committed)
        if (n.Role != Role.Order)
        {
            L("/// ShipmentTables: the orders whose shipments a write of this row can change.");
            L($"async fn shipping_orders(pool: &Pool, rows: &[&{row}]) -> Result<Vec<{n.Order.FieldOf(s.OrderKey).BaseType}>, sqlx::Error> {{");
            switch (n.Role)
            {
                case Role.Shipment:
                    L("    let _ = pool;");
                    L($"    let mut orders: Vec<_> = rows.iter().map(|row| row.{n.Shipment.FieldOf(s.Order).Name}).collect();");
                    break;
                case Role.Item:
                    L("    let mut orders = Vec::new();");
                    L("    for row in rows {");
                    L($"        if let Some(shipment) = crate::repos::{n.Shipment.Module}::get_by_id(pool, row.{n.Item.FieldOf(s.ItemShipment).Name}).await? {{");
                    L($"            orders.push(shipment.{n.Shipment.FieldOf(s.Order).Name});");
                    L("        }");
                    L("    }");
                    break;
                default:
                    // a line change moves the status only of an order that has shipments
                    L("    let mut orders = Vec::new();");
                    L("    for row in rows {");
                    L($"        if has_shipments(pool, row.{n.Line.FieldOf(s.LineOrder).Name}).await? {{");
                    L($"            orders.push(row.{n.Line.FieldOf(s.LineOrder).Name});");
                    L("        }");
                    L("    }");
                    break;
            }
            L("    orders.sort();");
            L("    orders.dedup();");
            L("    Ok(orders)");
            L("}");
            L();
        }
        if (n.Role is Role.Line or Role.Order)
        {
            L($"async fn has_shipments(pool: &Pool, order: {n.Order.FieldOf(s.OrderKey).BaseType}) -> Result<bool, sqlx::Error> {{");
            L($"    let mut query = sqlx::QueryBuilder::<crate::support::Db>::new({RustTable.Raw($"SELECT COUNT(*) FROM {n.Shipment.Table} WHERE {n.Dialect.Quote(s.Order.DbName)} = ")});");
            L("    query.push_bind(order);");
            L("    let count: i64 = query.build_query_scalar().fetch_one(pool).await?;");
            L("    Ok(count > 0)");
            L("}");
            L();
        }

        bool order = n.Role == Role.Order;
        string derive = order ? "false" : "true";
        string status = order ? n.Order.FieldOf(s.OrderStatus).Name : "";
        string refuse = order ? $"return Err({module}shipment_rule({Text(ShipmentWords.DerivedStatus)}));" : "";

        L($"async fn insert_with_shipping(pool: &Pool, row: &{row}) -> ApiResult<{row}> {{");
        if (order)
        {
            L($"    if {module}derived_status(&{module}status_word(&row.{status})) {{");
            L($"        {refuse}");
            L("    }");
            L("    let mut tx = pool.begin().await?;");
            L("    let saved = repo::insert_in(&mut tx, row).await?;");
        }
        else
        {
            L("    let orders = shipping_orders(pool, &[row]).await?;");
            L("    let mut tx = pool.begin().await?;");
            L($"    for order in &orders {{\n        {module}lock_order(&mut tx, *order).await?;\n    }}");
            L("    let saved = repo::insert_in(&mut tx, row).await?;");
            L($"    for order in &orders {{\n        {module}settle_order(&mut tx, *order, true).await?;\n    }}");
        }
        L($"    let saved = repo::get_by_id_in(&mut tx, saved.{key}).await?.ok_or(sqlx::Error::RowNotFound)?;");
        L("    tx.commit().await?;");
        L("    Ok(saved)");
        L("}");
        L();

        L($"async fn update_with_shipping(pool: &Pool, id: {t.Key.BaseType}, row: &{row}) -> ApiResult<Option<{row}>> {{");
        L("    let Some(previous) = repo::get_by_id(pool, id).await? else {\n        return Ok(None);\n    };");
        if (order)
        {
            L($"    let was = {module}status_word(&previous.{status});");
            L($"    let now = {module}status_word(&row.{status});");
            L($"    if was != now && ({module}derived_status(&now) || ({module}derived_status(&was) && has_shipments(pool, id).await?)) {{");
            L($"        {refuse}");
            L("    }");
            L("    let orders = if was != now { vec![id] } else { Vec::new() };");
        }
        else
            L("    let orders = shipping_orders(pool, &[row, &previous]).await?;");
        L("    let mut tx = pool.begin().await?;");
        L($"    for order in &orders {{\n        {module}lock_order(&mut tx, *order).await?;\n    }}");
        L("    if repo::update_in(&mut tx, id, row).await?.is_none() {\n        return Ok(None);\n    }");
        L($"    for order in &orders {{\n        {module}settle_order(&mut tx, *order, {derive}).await?;\n    }}");
        L("    let saved = repo::get_by_id_in(&mut tx, id).await?;");
        L("    tx.commit().await?;");
        L("    Ok(saved)");
        L("}");

        if (!order)
        {
            L();
            L($"async fn delete_with_shipping(pool: &Pool, id: {t.Key.BaseType}) -> ApiResult<u64> {{");
            L("    let Some(previous) = repo::get_by_id(pool, id).await? else {\n        return Ok(0);\n    };");
            L("    let orders = shipping_orders(pool, &[&previous]).await?;");
            L("    let mut tx = pool.begin().await?;");
            L($"    for order in &orders {{\n        {module}lock_order(&mut tx, *order).await?;\n    }}");
            L("    let gone = repo::delete_in(&mut tx, id).await?;");
            L($"    for order in &orders {{\n        {module}settle_order(&mut tx, *order, true).await?;\n    }}");
            L("    tx.commit().await?;");
            L("    Ok(gone)");
            L("}");
        }
        L();
        return o.ToString();
    }

    /// <summary> A copy is checked like any new row; one the rules refuse is removed again. </summary>
    public static string CloneLines(Names n, RustTable t) => n.Role == Role.Order ? "" :
        $"    let orders = shipping_orders(&pool, &[&copy]).await?;\n"
        + "    let mut tx = pool.begin().await?;\n"
        + $"    for order in &orders {{\n        {(n.Role == Role.Shipment ? "" : $"crate::routes::{n.Shipment.Module}::")}lock_order(&mut tx, *order).await?;\n"
        + $"        if let Err(refused) = {(n.Role == Role.Shipment ? "" : $"crate::routes::{n.Shipment.Module}::")}settle_order(&mut tx, *order, true).await {{\n"
        + $"            tx.rollback().await?;\n            repo::delete(&pool, copy.{t.Key.Name}).await?;\n            return Err(refused);\n        }}\n    }}\n"
        + "    tx.commit().await?;";
}
