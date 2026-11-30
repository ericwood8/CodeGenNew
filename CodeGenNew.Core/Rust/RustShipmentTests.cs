using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Core.Rust;

/// <summary> <c>tests/api/shipment_routes.rs</c> of the Rust API (RS_TestShipment): the cases of <see cref="ShippingRuleTests"/>, played in process over a scratch database. </summary>
public static class RustShipmentTests
{
    public static bool Applies(DatabaseModel database, ProjectSettings project) => project.RustTests && ShipmentTestPlan.For(database, project) is not null;

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plan = ShipmentTestPlan.For(database, project)!;
        string text = (Head + (plan.UnshippedStatus is null ? "" : Unshipped) + (plan.TrackingPage is null ? "" : Tracking)).Replace("\r\n", "\n").TrimEnd('\n') + "\n";
        return TemplateText.FillAll(text, [("§ORDERROW", plan.OrderRow), ("§LINEROW", plan.LineRow), .. plan.Tokens(RustNames.Str)]);
    }

    private const string Head = """"
// Shipments over an order of two lines that each case adds: ship what is open, no more of a line than ordered, and an order status that follows the shipments.
// Written by RS_TestShipment; regenerated with the tables.
use axum::http::StatusCode;
use serde_json::{Value, json};

use crate::test_support::*;

/// Adds a row the tests need, its parents first, with unique values of its own; the new key.
fn add_row<'a>(api: &'a Client, row: &'a Value) -> std::pin::Pin<Box<dyn std::future::Future<Output = Value> + 'a>> {
    Box::pin(async move {
        let mut body = row["body"].clone();
        for (member, parent) in row["parents"].as_object().into_iter().flatten() {
            body[member.as_str()] = add_row(api, parent).await;
        }
        for (member, length) in row["unique"].as_object().into_iter().flatten() {
            let text: String = uuid::Uuid::new_v4().simple().to_string().chars().take(length.as_u64().unwrap_or(12) as usize).collect();
            body[member.as_str()] = json!(text);
        }
        let made = api.post(row["route"].as_str().unwrap_or_default(), &body).await;
        assert_eq!(made.status, StatusCode::CREATED, "{}", made.body);
        made.json()[row["key"].as_str().unwrap_or_default()].clone()
    })
}

/// An order in the given status with a line of 10 and a line of 4.
async fn order_of(api: &Client, status: &str) -> (Value, Value, Value) {
    let mut head = json!(§ORDERROW);
    head["body"]["§ORDERSTATUS"] = json!(status);
    let order = add_row(api, &head).await;
    let mut lines = Vec::new();
    for quantity in [10, 4] {
        let mut line = json!(§LINEROW);
        if let Some(parents) = line["parents"].as_object_mut() {
            parents.remove("§LINEORDER");
        }
        line["body"]["§LINEORDER"] = order.clone();
        line["body"]["§ORDERED"] = json!(quantity);
        lines.push(add_row(api, &line).await);
    }
    (order, lines[0].clone(), lines[1].clone())
}

async fn ship_open(api: &Client, order: &Value) -> Reply {
    api.post_empty(&format!("§SHIPMENTPATH/ship-open?order={order}&carrier=§CARRIER&trackingNumber=§NUMBER")).await
}

async fn made(api: &Client, order: &Value) -> Value {
    let answer = ship_open(api, order).await;
    assert_eq!(answer.status, StatusCode::CREATED, "{}", answer.body);
    answer.json()["shipment"].clone()
}

async fn read(api: &Client, path: &str) -> Value {
    let answer = api.get(path).await;
    assert_eq!(answer.status, StatusCode::OK, "{}", answer.body);
    answer.json()
}

async fn change(api: &Client, path: &str, member: &str, value: Value) -> Reply {
    let mut row = read(api, path).await;
    row[member] = value;
    api.put(path, &row).await
}

async fn status_of(api: &Client, order: &Value) -> String {
    read(api, &format!("§ORDERPATH/{order}")).await["§ORDERSTATUS"].as_str().unwrap_or_default().trim().to_string()
}

async fn item_of(api: &Client, shipment: &Value, line: &Value) -> Value {
    let all = read(api, §ITEMS).await;
    let rows = all.as_array().or_else(|| all["items"].as_array()).cloned().unwrap_or_default();
    rows.into_iter().find(|row| &row["§ITEMSHIPMENT"] == shipment && &row["§ITEMLINE"] == line).expect("the item of the line on the shipment")
}

fn refused(answer: &Reply) {
    assert!(answer.status == StatusCode::CONFLICT && answer.body.contains("§RULE"), "{}", answer.body);
}

#[tokio::test]
async fn everything_open_goes_on_one_shipment_and_no_line_is_shipped_beyond_what_was_ordered() {
    let Some(api) = Client::start().await else { return };
    let (order, first, second) = order_of(&api, "§PLACED").await;
    let opened = read(&api, &format!("§SHIPMENTPATH/open?order={order}")).await;
    assert_eq!(opened["lines"].as_array().into_iter().flatten().filter_map(|line| line["open"].as_i64()).sum::<i64>(), 14);
    let shipment = made(&api, &order).await;
    assert_eq!(status_of(&api, &order).await, "§PLACED", "a shipment still being packed leaves the order as it was");
    refused(&ship_open(&api, &order).await);
    let item = item_of(&api, &shipment, &first).await;
    refused(&change(&api, &format!("§ITEMPATH/{}", item["§ITEMKEY"]), "§QUANTITY", json!(11)).await);
    assert_eq!(item_of(&api, &shipment, &first).await["§QUANTITY"], json!(10), "a refused save writes nothing");
    assert_eq!(item_of(&api, &shipment, &second).await["§QUANTITY"], json!(4));
    assert!(api.get(&format!("§SHIPMENTPATH/{shipment}/slip")).await.body.contains("Packing slip"));
}

#[tokio::test]
async fn the_order_status_follows_the_shipments_and_is_not_set_by_hand() {
    let Some(api) = Client::start().await else { return };
    let (order, first, _) = order_of(&api, "§PLACED").await;
    let shipment = made(&api, &order).await;
    let item = item_of(&api, &shipment, &first).await;
    assert!(change(&api, &format!("§ITEMPATH/{}", item["§ITEMKEY"]), "§QUANTITY", json!(6)).await.status.is_success());
    assert!(change(&api, &format!("§SHIPMENTPATH/{shipment}"), "§STATUS", json!("§SENT")).await.status.is_success());
    assert_eq!(status_of(&api, &order).await, "§PARTLY");
    refused(&change(&api, &format!("§ORDERPATH/{order}"), "§ORDERSTATUS", json!("§SHIPPED")).await);
    let rest = made(&api, &order).await;
    assert_eq!(item_of(&api, &rest, &first).await["§QUANTITY"], json!(4));
    assert!(change(&api, &format!("§SHIPMENTPATH/{rest}"), "§STATUS", json!("§SENT")).await.status.is_success());
    assert_eq!(status_of(&api, &order).await, "§SHIPPED");
}
"""";

    private const string Unshipped = """"

#[tokio::test]
async fn an_order_that_is_not_placed_is_not_shipped() {
    let Some(api) = Client::start().await else { return };
    let (order, _, _) = order_of(&api, "§OTHER").await;
    refused(&ship_open(&api, &order).await);
}
"""";

    private const string Tracking = """"

#[tokio::test]
async fn the_tracking_page_is_the_carriers_page_for_the_number() {
    let Some(api) = Client::start().await else { return };
    let (order, _, _) = order_of(&api, "§PLACED").await;
    let shipment = made(&api, &order).await;
    assert_eq!(read(&api, &format!("§SHIPMENTPATH/{shipment}/tracking")).await["url"], json!("§PAGE"));
}
"""";
}
