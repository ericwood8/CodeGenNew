using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Python;

/// <summary> <c>tests/test_catalog.py</c> of the Python API (PY_TestCatalog), beside the <c>conftest.py</c> the approval tests share: the cases add products and attributes of their own through the routes, then play the facet counts, the alternatives within an attribute,
/// the keyword over the attribute values, the ranges, paging and the refusals (<see cref="CatalogWords"/>). Each case asks for a keyword of its own, so the rows other cases left in the scratch database do not count. </summary>
public static class PythonCatalogTests
{
    public static bool Applies(DatabaseModel database, ProjectSettings project) =>
        project.PythonTests && DialectInfo.For(database.Dialect).RunsPythonTests && CatalogTestPlan.For(database, project) is not null;

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plan = CatalogTestPlan.For(database, project)!;
        string auth = project.ApiAuth ? "from app.auth import CurrentUser, require_user\n" : "";
        string signIn = project.ApiAuth ? "    app.dependency_overrides[require_user] = lambda: CurrentUser(name=\"zz_catalog\", role=None, owner_id=None)\n" : "";
        string signOut = project.ApiAuth ? "    app.dependency_overrides.pop(require_user, None)\n" : "";
        string numberSet = plan.NumberJson is null ? "" : $"            if number is not None:\n                row[{PythonNames.Str(plan.NumberJson)}] = number\n";
        string text = plan.NumberJson is null ? Text : Text + RangeText;
        if (project.FacetCompare)
            text += CompareText + (plan.Shape.Key.IsIntegerColumn ? CompareKeyText : "");
        if (project.FacetListControls)
            text += ControlsText;
        if (project.ProductPage)
            text += PageText;
        if (Suggest.SuggestPlan.For(plan.Shape.Product, project, database) is not null)
            text += SuggestText;
        if (plan.LeadJson is not null)
            text += LeadText;
        if (plan.StockRoute is not null)
            text += StockText;
        var names = new (string, string)[]
        {
            ("§AUTHIMPORT\n", auth), ("§SIGNIN", signIn), ("§SIGNOUT", signOut), ("§NUMBERSET", numberSet),
            ("§PRODUCTROUTE", PythonNames.Str(plan.ProductRoute)), ("§ATTRIBUTEROUTE", PythonNames.Str(plan.AttributeRoute)), ("§PRODUCTBODY", PythonNames.Str(plan.ProductBody)), ("§ATTRIBUTEBODY", PythonNames.Str(plan.AttributeBody)),
            ("§UNIQUE", "[" + string.Join(", ", plan.UniqueJson.Select(PythonNames.Str)) + "]"), ("§KEYJSON", PythonNames.Str(plan.KeyJson)), ("§TITLEJSON", PythonNames.Str(plan.TitleJson)), ("§PRODUCTCOLUMN", PythonNames.Str(plan.ProductColumnJson)),
            ("§NAMEJSON", PythonNames.Str(plan.NameJson)), ("§VALUEJSON", PythonNames.Str(plan.ValueJson)), ("§T_FILTER", CatalogWords.BadFilterType), ("§T_PAGE", CatalogWords.BadPageType), ("§MISSINGKEY", plan.Shape.Key.IsIntegerColumn ? "2147483646" : "zz-no-such-product"), ("§T_COMPARE", CatalogWords.BadCompareType), ("§T_SORT", CatalogWords.BadSortType),
            ("§LEADJSON", PythonNames.Str(plan.LeadJson ?? "")), ("§LEAD3", CatalogAvailability.Lead(3)), ("§LEAD1", CatalogAvailability.Lead(1)), ("§CALL", CatalogAvailability.Call),
            ("§STOCKROUTE", PythonNames.Str(plan.StockRoute ?? "")), ("§INSTOCK", plan.StockSentence), ("§RECEIVED", CatalogTestPlan.StockReceived.ToString()),
            ("§STOCKEDEXTRA", "{" + string.Join(", ", plan.StockedExtras.Select(e => $"{PythonNames.Str(e.Name)}: {e.Value}")) + "}"),
            ("§SHORTITEM", plan.ShortExtras.Count == 0 ? "" : ", (\"short\", {" + string.Join(", ", plan.ShortExtras.Select(e => $"{PythonNames.Str(e.Name)}: {e.Value}")) + "})"),
            ("§SHORTASSERT", plan.ShortExtras.Count == 0 ? "" : "    assert said[f\"{catalog.token} short\"] == \"" + CatalogAvailability.Call + "\", said\n"),
        };
        return TemplateText.FillAll(text, names) + "\n";
    }

    private const string Text = """"
"""Catalog search with facets through the routes of the product table: the counts of each attribute value, the values of one attribute as alternatives, an attribute counted without its own filter, the keyword over the attribute values, paging and the refusals."""
import json
import uuid

import pytest
from fastapi.testclient import TestClient

§AUTHIMPORT
PRODUCTS = §PRODUCTROUTE
ATTRIBUTES = §ATTRIBUTEROUTE
PRODUCT = json.loads(§PRODUCTBODY)
ATTRIBUTE = json.loads(§ATTRIBUTEBODY)
UNIQUE = §UNIQUE


class Catalog:
    def __init__(self, client):
        self.client = client
        self.token = "zz" + uuid.uuid4().hex[:10]
        self.count = 0

    def product(self, text="", **attributes):
        """A product whose title starts with this case's token, with its attributes: a value, or a value and a number."""
        self.count += 1
        body = dict(PRODUCT)
        for name in UNIQUE:
            body[name] = f"{self.token}{self.count}"
        body[§TITLEJSON] = f"{self.token} {text}".strip()
        made = self.client.post(PRODUCTS, json=body)
        assert made.status_code == 201, made.text
        key = made.json()[§KEYJSON]
        for name, given in attributes.items():
            value, number = given if isinstance(given, tuple) else (given, None)
            row = dict(ATTRIBUTE)
            row[§PRODUCTCOLUMN] = key
            row[§NAMEJSON] = name
            row[§VALUEJSON] = value
§NUMBERSET            added = self.client.post(ATTRIBUTES, json=row)
            assert added.status_code == 201, added.text
        return key

    def ask(self, route, query=None, **more):
        params = {"q": query or self.token, **more}
        return self.client.get(f"{PRODUCTS}/{route}", params=params)

    def facets(self, query=None, **more):
        answer = self.ask("facets", query, **more)
        assert answer.status_code == 200, answer.text
        return answer.json()


def counts(answer):
    return {group["name"]: {item["value"]: item["count"] for item in group["values"]} for group in answer["facets"]}


@pytest.fixture
def catalog(application):
    """A client over a scratch database."""
    app, _ = application
§SIGNIN    yield Catalog(TestClient(app))
§SIGNOUT

def test_the_facets_count_the_products_that_carry_each_value_and_an_attribute_ignores_its_own_filter(catalog):
    catalog.product("a", Material="Copper", Color="Red")
    catalog.product("b", Material="Copper", Color="Blue")
    catalog.product("c", Material="Steel", Color="Red")
    everything = catalog.facets()
    assert everything["total"] == 3
    assert counts(everything)["Material"] == {"Copper": 2, "Steel": 1}
    chosen = catalog.facets(filter=["Material:Copper"])
    assert chosen["total"] == 2
    assert counts(chosen)["Material"] == {"Copper": 2, "Steel": 1}, "an attribute is counted without its own filter"
    assert counts(chosen)["Color"] == {"Red": 1, "Blue": 1}
    assert catalog.facets(filter=["Material:Copper", "Material:Steel"])["total"] == 3, "several values of one attribute are alternatives"
    assert catalog.facets(filter=["Material:Copper", "Color:Red"])["total"] == 1, "different attributes all have to match"
    missing = catalog.facets(filter=["Material:Copper", "Color:Green"])
    green = next(item for group in missing["facets"] if group["name"] == "Color" for item in group["values"] if item["value"] == "Green")
    assert missing["total"] == 0 and green == {"value": "Green", "count": 0, "selected": True}


def test_the_keyword_reads_the_attribute_values_in_any_case(catalog):
    word = "zq" + uuid.uuid4().hex[:8]
    catalog.product("plain", Finish=word)
    catalog.product("other", Finish="Matte")
    found = catalog.ask("narrow", word.upper()).json()
    assert found["total"] == 1, found
    assert catalog.ask("narrow", catalog.token).json()["total"] == 2


def test_narrow_pages_the_matching_products_in_key_order(catalog):
    keys = [catalog.product(str(n), Material="Copper") for n in range(3)]
    first = catalog.ask("narrow", pageSize=2).json()
    assert first["total"] == 3 and first["page"] == 1 and [item["id"] for item in first["items"]] == keys[:2], first
    second = catalog.ask("narrow", pageSize=2, page=2).json()
    assert [item["id"] for item in second["items"]] == keys[2:], second
    assert catalog.ask("narrow", pageSize=100000).json()["pageSize"] == 200


def test_a_bad_filter_and_a_bad_page_are_refused(catalog):
    bad = catalog.client.get(f"{PRODUCTS}/facets", params={"filter": "Material"})
    assert bad.status_code == 400 and bad.json()["type"].endswith("§T_FILTER"), bad.text
    page = catalog.client.get(f"{PRODUCTS}/narrow", params={"page": 0})
    assert page.status_code == 400 and page.json()["type"].endswith("§T_PAGE"), page.text
"""";

    private const string CompareText = """"


def test_compare_puts_the_products_side_by_side_by_their_attributes(catalog):
    first = catalog.product("a", Material="Copper", Color="Red")
    second = catalog.product("b", Material="Copper", Color="Blue", Size="Big")
    answer = catalog.client.get(f"{PRODUCTS}/compare", params={"ids": f"{first},{second}"}).json()
    assert [item["id"] for item in answer["products"]] == [first, second], answer
    rows = {row["name"]: row for row in answer["attributes"]}
    assert [row["name"] for row in answer["attributes"]] == ["Color", "Material", "Size"]
    assert rows["Color"] == {"name": "Color", "values": ["Red", "Blue"], "differs": True}
    assert rows["Material"]["values"] == ["Copper", "Copper"] and not rows["Material"]["differs"]
    assert rows["Size"]["values"] == [None, "Big"] and rows["Size"]["differs"]
    flipped = catalog.client.get(f"{PRODUCTS}/compare", params={"ids": [str(second), str(first)]}).json()
    assert [item["id"] for item in flipped["products"]] == [second, first], "the products keep the order asked"
    assert {row["name"]: row for row in flipped["attributes"]}["Color"]["values"] == ["Blue", "Red"]


def test_compare_refuses_too_few_and_too_many_products(catalog):
    keys = [catalog.product(str(n), Material="Copper") for n in range(7)]
    for ids in ([str(keys[0])], [str(key) for key in keys], []):
        bad = catalog.client.get(f"{PRODUCTS}/compare", params={"ids": ids})
        assert bad.status_code == 400 and bad.json()["type"].endswith("§T_COMPARE"), bad.text
"""";

    private const string PageText = """"


def test_the_page_answers_the_product_and_one_row_for_each_attribute(catalog):
    key = catalog.product("page", Material="Copper", Color="Red")
    answer = catalog.client.get(f"{PRODUCTS}/{key}/page").json()
    assert answer["product"]["id"] == key, answer
    assert answer["product"]["title"].startswith(catalog.token), answer
    assert [row["name"] for row in answer["attributes"]] == ["Color", "Material"], answer
    assert answer["attributes"][1]["values"] == ["Copper"], answer
    assert isinstance(answer["trail"], list)


def test_the_page_of_a_product_that_does_not_exist_is_not_found(catalog):
    assert catalog.client.get(f"{PRODUCTS}/§MISSINGKEY/page").status_code == 404
"""";

    private const string CompareKeyText = """"


def test_compare_refuses_a_key_that_is_not_a_number(catalog):
    key = catalog.product("a", Material="Copper")
    bad = catalog.client.get(f"{PRODUCTS}/compare", params={"ids": f"{key},abc"})
    assert bad.status_code == 400 and bad.json()["type"].endswith("§T_COMPARE"), bad.text
"""";

    private const string ControlsText = """"


def test_narrow_sorts_by_the_title_and_refuses_another_sort(catalog):
    for text in ("b", "c", "a"):
        catalog.product(text, Material="Copper")
    by_name = catalog.ask("narrow", sort="name").json()
    titles = [item["title"] for item in by_name["items"]]
    assert len(titles) == 3 and titles == sorted(titles), by_name
    backwards = [item["title"] for item in catalog.ask("narrow", sort="-name").json()["items"]]
    assert backwards == sorted(titles, reverse=True), backwards
    plain = [item["id"] for item in catalog.ask("narrow").json()["items"]]
    assert [item["id"] for item in catalog.ask("narrow", sort="relevance").json()["items"]] == plain
    bad = catalog.ask("narrow", sort="price")
    assert bad.status_code == 400 and bad.json()["type"].endswith("§T_SORT"), bad.text


def test_a_facet_shows_all_its_values_and_can_be_searched(catalog):
    for n in range(14):
        catalog.product(str(n), Size=f"S{n:02d}")
    assert len(counts(catalog.facets(maxValues=5))["Size"]) == 5
    assert len(counts(catalog.facets(maxValues=5, all="Size"))["Size"]) == 14
    assert sorted(counts(catalog.facets(facetSearch="Size:s1"))["Size"]) == ["S10", "S11", "S12", "S13"]
    bad = catalog.ask("facets", facetSearch="nothing")
    assert bad.status_code == 400 and bad.json()["type"].endswith("§T_FILTER"), bad.text
"""";

    private const string LeadText = """"


def test_narrow_says_the_lead_time_of_a_product_with_nothing_in_stock_and_asks_for_a_call_when_there_is_none(catalog):
    for count, (text, days) in enumerate((("slow", 3), ("quick", 1), ("none", 0))):
        body = dict(PRODUCT)
        for name in UNIQUE:
            body[name] = f"{catalog.token}{count}"
        body[§TITLEJSON] = f"{catalog.token} {text}"
        body[§LEADJSON] = days
        made = catalog.client.post(PRODUCTS, json=body)
        assert made.status_code == 201, made.text
    said = {item["title"]: item["availability"] for item in catalog.ask("narrow").json()["items"]}
    assert said[f"{catalog.token} slow"] == "§LEAD3", said
    assert said[f"{catalog.token} quick"] == "§LEAD1", said
    assert said[f"{catalog.token} none"] == "§CALL", said
"""";

    private const string StockText = """"


def test_narrow_says_in_stock_for_a_product_with_stock_even_when_it_has_a_lead_time(catalog):
    for count, (text, extra) in enumerate((("stocked", §STOCKEDEXTRA)§SHORTITEM)):
        body = dict(PRODUCT)
        for name in UNIQUE:
            body[name] = f"{catalog.token}{count}"
        body[§TITLEJSON] = f"{catalog.token} {text}"
        body.update(extra)
        made = catalog.client.post(PRODUCTS, json=body)
        assert made.status_code == 201, made.text
        received = catalog.client.post(§STOCKROUTE + "/receive", json={"item": made.json()[§KEYJSON], "quantity": §RECEIVED})
        assert received.status_code == 201, received.text
    said = {item["title"]: item["availability"] for item in catalog.ask("narrow").json()["items"]}
    assert said[f"{catalog.token} stocked"] == "§INSTOCK", said
§SHORTASSERT
"""";

    private const string SuggestText = """"


def test_suggest_offers_the_products_whose_title_has_the_term(catalog):
    key = catalog.product("zebra crossing")
    found = catalog.client.get(f"{PRODUCTS}/suggest", params={"term": catalog.token}).json()
    assert key in [item["id"] for item in found["products"]], found
    assert catalog.client.get(f"{PRODUCTS}/suggest", params={"term": " "}).json() == {"products": [], "categories": [], "manufacturers": []}
"""";

    private const string RangeText = """"


def test_a_range_keeps_the_products_with_a_number_inside_it_and_the_group_tells_its_ends(catalog):
    catalog.product("a", Voltage=("120 V", 120))
    catalog.product("b", Voltage=("240 V", 240))
    catalog.product("c", Voltage=("600 V", 600))
    inside = catalog.facets(range=["Voltage:100:300"])
    voltage = next(group for group in inside["facets"] if group["name"] == "Voltage")
    assert inside["total"] == 2
    assert float(voltage["min"]) == 120 and float(voltage["max"]) == 600, "the ends are those of the attribute without its own range"
    assert float(voltage["selectedMin"]) == 100 and float(voltage["selectedMax"]) == 300
    assert catalog.facets(range=["Voltage::200"])["total"] == 1
    assert catalog.facets(range=["Voltage:500:"])["total"] == 1
    assert catalog.facets(range=["Voltage:1000:2000"])["total"] == 0


def test_a_range_without_numbers_is_refused(catalog):
    for value in ("Voltage::", "Voltage:abc:5", "Voltage:100"):
        bad = catalog.client.get(f"{PRODUCTS}/narrow", params={"range": value})
        assert bad.status_code == 400 and bad.json()["type"].endswith("§T_FILTER"), bad.text
"""";
}
