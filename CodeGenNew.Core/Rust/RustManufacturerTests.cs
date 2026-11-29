using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Rust;

/// <summary> <c>tests/api/manufacturer_routes.rs</c> of the Rust API (RS_TestManufacturerNumbers): the same cases as the Python tests (<see cref="Python.PythonManufacturerTests"/>), through the router. </summary>
public static class RustManufacturerTests
{
    public static bool Applies(DatabaseModel database, ProjectSettings project) => project.RustTests && ManufacturerTestPlan.For(database, project) is not null;

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plan = ManufacturerTestPlan.For(database, project)!;
        var s = plan.Shape;
        string Json(ColumnModel c) => JsonNames.Camel(c.Name);
        var fills = new List<(string, string)>
        {
            ("§PRODUCTROUTE", RustNames.Str(RustTable.Of(s.Product, project).Route)), ("§PRODUCTBODY", plan.ProductBody),
            ("§KEY", Json(s.Key)), ("§MAKER", Json(s.Maker)), ("§NUMBER", Json(s.Number)),
            ("§T_TAKEN", ManufacturerWords.TakenType), ("§T_UNKNOWN", ManufacturerWords.UnknownType), ("§FIND", ManufacturerNumberPlan.FindRoute), ("§ADDRESS", ManufacturerNumberPlan.AddressRoute)
        };
        string old = "";
        if (plan.NumberBody is not null)
        {
            old = OldText;
            fills.AddRange([("§NUMBERROUTE", RustNames.Str(RustTable.Of(s.Numbers!, project).Route)), ("§NUMBERBODY", plan.NumberBody),
                ("§NUMBERKEY", Json(s.Numbers!.PrimaryKeyColumns[0])), ("§LINK", Json(s.Link!)), ("§VALUE", Json(s.Value!))]);
        }
        if (s.Tenant is not null)
        {
            old += TenantText;
            fills.Add(("§ADMIN", project.AuthAdminRole));
        }
        return TemplateText.FillAll(Text + old, [.. fills]) + "\n";
    }

    private const string Text = """"
// Products addressed by manufacturer code and catalog number: the pair is held by one product, a product is found by its numbers, and its address is the pair. Written by RS_TestManufacturerNumbers;
// regenerated with the tables. Each test adds its own products and removes them again.
use axum::http::StatusCode;
use serde_json::{Value, json};

use crate::test_support::*;

const PRODUCTS: &str = §PRODUCTROUTE;

fn tag() -> String {
    uuid::Uuid::new_v4().simple().to_string().chars().take(8).collect::<String>().to_uppercase()
}

async fn add(api: &Client, maker: &str, number: &str) -> Reply {
    let mut body = json!(§PRODUCTBODY);
    body["§MAKER"] = json!(maker);
    body["§NUMBER"] = json!(number);
    api.post(PRODUCTS, &body).await
}

async fn remove(api: &Client, products: &[&Reply]) {
    for made in products {
        if made.status == StatusCode::CREATED {
            api.delete(&format!("{PRODUCTS}/{}", made.json()["§KEY"])).await;
        }
    }
}

fn keys(reply: &Reply) -> Vec<Value> {
    keys_of(&reply.json(), "§KEY")
}

#[tokio::test]
async fn a_manufacturer_and_number_another_product_holds_are_refused() {
    let Some(api) = Client::start().await else { return };
    let tag = tag();
    let (maker, number) = (format!("ZM{tag}"), format!("N-{tag}"));
    let first = add(&api, &format!("  {maker} "), &format!(" {number} ")).await;
    let same = add(&api, &maker.to_lowercase(), &number.to_lowercase()).await;
    let other = add(&api, &format!("ZX{tag}"), &number).await;
    let second = add(&api, &maker, &format!("S/{tag}")).await;
    let unchanged = api.put(&format!("{PRODUCTS}/{}", first.json()["§KEY"]), &first.json()).await;
    let mut row = second.json();
    row["§NUMBER"] = json!(number);
    let clash = api.put(&format!("{PRODUCTS}/{}", row["§KEY"]), &row).await;
    remove(&api, &[&first, &same, &other, &second]).await;
    assert_eq!(first.status, StatusCode::CREATED, "{}", first.body);
    assert!(first.json()["§MAKER"] == maker && first.json()["§NUMBER"] == number, "both are trimmed: {}", first.body);
    assert!(same.status == StatusCode::CONFLICT && same.body.contains("§T_TAKEN"), "{}", same.body);
    assert_eq!(other.status, StatusCode::CREATED, "{}", other.body);
    assert_eq!(second.status, StatusCode::CREATED, "{}", second.body);
    assert!(unchanged.status.is_success(), "a product keeps its own pair: {}", unchanged.body);
    assert!(clash.status == StatusCode::CONFLICT && clash.body.contains("§T_TAKEN"), "{}", clash.body);
}

#[tokio::test]
async fn a_product_is_found_by_its_number() {
    let Some(api) = Client::start().await else { return };
    let tag = tag();
    let (maker, number) = (format!("ZM{tag}"), format!("N-{tag}"));
    let first = add(&api, &maker, &number).await;
    let other = add(&api, &format!("ZX{tag}"), &number).await;
    let both = api.get(&format!("{PRODUCTS}/§FIND?value={}", number.to_lowercase())).await;
    let one = api.get(&format!("{PRODUCTS}/§FIND?value={number}&manufacturer={}", maker.to_lowercase())).await;
    let none = api.get(&format!("{PRODUCTS}/§FIND?value=NOTHING{tag}")).await;
    let spaces = api.get(&format!("{PRODUCTS}/§FIND?value=%20")).await;
    remove(&api, &[&first, &other]).await;
    assert!(first.status == StatusCode::CREATED && other.status == StatusCode::CREATED, "{} {}", first.body, other.body);
    let (first_key, other_key) = (first.json()["§KEY"].clone(), other.json()["§KEY"].clone());
    assert!(keys(&both).len() == 2 && keys(&both).contains(&first_key) && keys(&both).contains(&other_key), "{}", both.body);
    assert_eq!(keys(&one), vec![first_key], "the manufacturer code narrows the search: {}", one.body);
    assert!(none.status == StatusCode::OK && keys(&none).is_empty(), "{}", none.body);
    assert_eq!(spaces.status, StatusCode::BAD_REQUEST, "{}", spaces.body);
}

#[tokio::test]
async fn the_address_of_a_product_is_its_manufacturer_and_number() {
    let Some(api) = Client::start().await else { return };
    let tag = tag();
    let maker = format!("ZM{tag}");
    let first = add(&api, &maker, &format!("S/{tag}")).await;
    let found = api.get(&format!("{PRODUCTS}/§ADDRESS/{}/S%2F{tag}", maker.to_lowercase())).await;
    let unknown = api.get(&format!("{PRODUCTS}/§ADDRESS/{maker}/NOTHING{tag}")).await;
    remove(&api, &[&first]).await;
    assert!(found.status == StatusCode::OK && found.json()["§KEY"] == first.json()["§KEY"], "a number with a slash is addressed: {}", found.body);
    assert!(unknown.status == StatusCode::NOT_FOUND && unknown.body.contains("§T_UNKNOWN"), "{}", unknown.body);
}
"""";

    private const string TenantText = """"

#[tokio::test]
async fn another_tenant_holds_its_own_manufacturer_and_number() {
    let Some(api) = Client::start().await else { return };
    let Some(other_tenant) = api.other_tenant else {
        skip("the database has one tenant only");
        return;
    };
    let elsewhere = api.in_tenant(other_tenant, "§ADMIN");
    let tag = tag();
    let (maker, number) = (format!("ZM{tag}"), format!("N-{tag}"));
    let mine = add(&api, &maker, &number).await;
    let theirs = add(&elsewhere, &maker, &number).await;
    let here = api.get(&format!("{PRODUCTS}/§FIND?value={number}")).await;
    let there = elsewhere.get(&format!("{PRODUCTS}/§FIND?value={number}")).await;
    let addressed = elsewhere.get(&format!("{PRODUCTS}/§ADDRESS/{maker}/{number}")).await;
    remove(&api, &[&mine]).await;
    remove(&elsewhere, &[&theirs]).await;
    assert_eq!(mine.status, StatusCode::CREATED, "{}", mine.body);
    assert_eq!(theirs.status, StatusCode::CREATED, "the pair is held within a tenant: {}", theirs.body);
    assert_eq!(keys(&here), vec![mine.json()["§KEY"].clone()], "a tenant finds its own product only: {}", here.body);
    assert_eq!(keys(&there), vec![theirs.json()["§KEY"].clone()], "{}", there.body);
    assert_eq!(addressed.json()["§KEY"], theirs.json()["§KEY"], "the address is within the tenant: {}", addressed.body);
}
"""";

    private const string OldText = """"

const NUMBERS: &str = §NUMBERROUTE;

#[tokio::test]
async fn an_old_number_leads_to_the_current_one() {
    let Some(api) = Client::start().await else { return };
    let tag = tag();
    let (maker, number, old) = (format!("ZM{tag}"), format!("N-{tag}"), format!("O-{tag}"));
    let first = add(&api, &maker, &number).await;
    let mut body = json!(§NUMBERBODY);
    body["§LINK"] = first.json()["§KEY"].clone();
    body["§VALUE"] = json!(old);
    let added = api.post(NUMBERS, &body).await;
    let found = api.get(&format!("{PRODUCTS}/§FIND?value={old}&manufacturer={maker}")).await;
    let moved = api.get(&format!("{PRODUCTS}/§ADDRESS/{maker}/{old}")).await;
    let elsewhere = api.get(&format!("{PRODUCTS}/§ADDRESS/ZX{tag}/{old}")).await;
    if added.status == StatusCode::CREATED {
        api.delete(&format!("{NUMBERS}/{}", added.json()["§NUMBERKEY"])).await;
    }
    remove(&api, &[&first]).await;
    assert_eq!(added.status, StatusCode::CREATED, "{}", added.body);
    assert_eq!(keys(&found), vec![first.json()["§KEY"].clone()], "the product is found by its old number: {}", found.body);
    assert_eq!(moved.status, StatusCode::TEMPORARY_REDIRECT, "{}", moved.body);
    assert!(moved.location.as_deref().is_some_and(|to| to.ends_with(&format!("/§ADDRESS/{maker}/{number}"))), "{:?}", moved.location);
    assert_eq!(elsewhere.status, StatusCode::NOT_FOUND, "another manufacturer's code does not find it: {}", elsewhere.body);
}
"""";
}
