using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Rust;

/// <summary> <c>tests/api/order_quantity_routes.rs</c> of the Rust API (RS_TestOrderQuantity): the same cases as the Python tests (<see cref="Python.PythonOrderQuantityTests"/>), through the router. </summary>
public static class RustOrderQuantityTests
{
    public static bool Applies(DatabaseModel database, ProjectSettings project) => project.RustTests && OrderQuantityTestPlan.For(database, project) is not null;

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plan = OrderQuantityTestPlan.For(database, project)!;
        var s = plan.Shape;
        // the parents are looked up and the unique columns get a new ending, then the values of the case are put in
        string Fill(OrderQuantityTestRow row) =>
            string.Concat(row.Parents.Select(p => $"    let listed = api.get({RustNames.Str(p.Route)}).await.json();\n    body[{RustNames.Str(p.Field)}] = listed.as_array()?.first()?[{RustNames.Str(p.Key)}].clone();\n"))
            + string.Concat(row.Unique.Select(u => $"    body[{RustNames.Str(u.Field)}] = json!(format!(\"zz{{}}\", uuid::Uuid::new_v4().simple()).chars().take({u.Length}).collect::<String>());\n"));
        var rule = string.Concat(new (ColumnModel? Column, int Value)[] { (s.Minimum, OrderQuantityTestPlan.Minimum), (s.Multiple, OrderQuantityTestPlan.Multiple) }
            .Where(r => r.Column is not null).Select(r => $"    body[\"{JsonNames.Camel(r.Column!.Name)}\"] = json!({r.Value});\n"));
        return TemplateText.FillAll(Text, ("§PRODUCTROUTE", RustNames.Str(plan.Product.Route)), ("§LINEROUTE", RustNames.Str(plan.Line.Route)), ("§PRODUCTBODY", plan.Product.Body), ("§LINEBODY", plan.Line.Body),
            ("§PRODUCTFILL", Fill(plan.Product) + rule), ("§LINEFILL", Fill(plan.Line)), ("§PRODUCTKEY", JsonNames.Camel(s.ProductKey.Name)), ("§KEY", JsonNames.Camel(s.Key.Name)),
            ("§LINK", JsonNames.Camel(s.Link.Name)), ("§QTY", JsonNames.Camel(s.Quantity.Name)), ("§RULE", OrderQuantityPlan.RuleRoute), ("§QUERY", OrderQuantityPlan.ProductQuery),
            ("§ALLOWED", OrderQuantityTestPlan.Allowed.ToString()), ("§REFUSED", string.Join(", ", OrderQuantityTestPlan.Refused(s))), ("§OFF", OrderQuantityTestPlan.Refused(s)[0].ToString()),
            ("§WORDS", OrderQuantityTestPlan.Words(s)), ("§TYPE", OrderQuantityWords.RefusedType)) + "\n";
    }

    private const string Text = """"
// Order quantity rules: a line is saved only when its quantity follows its product's minimum and multiple, and the refusal names the rule. Written by RS_TestOrderQuantity; regenerated with the tables.
// Each test adds its own product and lines and removes them again.
use axum::http::StatusCode;
use serde_json::{Value, json};

use crate::test_support::*;

const PRODUCTS: &str = §PRODUCTROUTE;
const LINES: &str = §LINEROUTE;

/// The key of a new product with a rule of its own; None when the database holds no row a product has to point at.
async fn add_product(api: &Client) -> Option<Value> {
    let mut body = json!(§PRODUCTBODY);
§PRODUCTFILL    let made = api.post(PRODUCTS, &body).await;
    assert_eq!(made.status, StatusCode::CREATED, "{}", made.body);
    Some(made.json()["§PRODUCTKEY"].clone())
}

async fn add_line(api: &Client, product: &Value, quantity: i64) -> Option<Reply> {
    let mut body = json!(§LINEBODY);
§LINEFILL    body["§LINK"] = product.clone();
    body["§QTY"] = json!(quantity);
    Some(api.post(LINES, &body).await)
}

async fn remove(api: &Client, product: &Value, lines: &[Value]) {
    for line in lines {
        api.delete(&format!("{LINES}/{line}")).await;
    }
    api.delete(&format!("{PRODUCTS}/{product}")).await;
}

fn refused(reply: &Reply) -> bool {
    reply.status == StatusCode::BAD_REQUEST && reply.body.contains("§TYPE") && reply.body.contains("§WORDS")
}

#[tokio::test]
async fn a_quantity_the_rule_does_not_allow_is_refused_with_the_rule() {
    let Some(api) = Client::start().await else { return };
    let Some(product) = add_product(&api).await else {
        skip("the database holds no row a product has to point at");
        return;
    };
    let rule = api.get(&format!("{LINES}/§RULE?§QUERY={product}")).await;
    let mut wrong = Vec::new();
    for quantity in [§REFUSED] {
        let Some(reply) = add_line(&api, &product, quantity).await else { break };
        if !refused(&reply) {
            wrong.push(format!("{quantity}: {}", reply.body));
        }
    }
    let made = add_line(&api, &product, §ALLOWED).await;
    let lines: Vec<Value> = made.iter().filter(|m| m.status == StatusCode::CREATED).map(|m| m.json()["§KEY"].clone()).collect();
    remove(&api, &product, &lines).await;
    assert_eq!(rule.json()["text"], "§WORDS", "{}", rule.body);
    assert!(wrong.is_empty(), "{wrong:?}");
    assert!(made.is_none_or(|m| m.status == StatusCode::CREATED), "an allowed quantity is saved");
}

#[tokio::test]
async fn a_change_the_rule_does_not_allow_saves_nothing() {
    let Some(api) = Client::start().await else { return };
    let Some(product) = add_product(&api).await else {
        skip("the database holds no row a product has to point at");
        return;
    };
    let Some(made) = add_line(&api, &product, §ALLOWED).await else {
        remove(&api, &product, &[]).await;
        skip("the database holds no row a line has to point at");
        return;
    };
    assert_eq!(made.status, StatusCode::CREATED, "{}", made.body);
    let mut row = made.json();
    let key = row["§KEY"].clone();
    row["§QTY"] = json!(§OFF);
    let changed = api.put(&format!("{LINES}/{key}"), &row).await;
    let kept = api.get(&format!("{LINES}/{key}")).await.json();
    remove(&api, &product, &[key]).await;
    assert!(refused(&changed), "{}", changed.body);
    assert_eq!(kept["§QTY"].as_f64(), Some(§ALLOWED.0), "nothing is rounded or saved");
}
"""";
}
