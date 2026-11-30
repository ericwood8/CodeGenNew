using CodeGenNew.Core.Shipping;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Python;

/// <summary> <c>tests/test_shipments.py</c> of the Python API (PY_TestShipment): the cases of <see cref="ShippingRuleTests"/>, beside the <c>conftest.py</c> the other tests share. </summary>
public static class PythonShipmentTests
{
    public static bool Applies(DatabaseModel database, ProjectSettings project) =>
        project.PythonTests && DialectInfo.For(database.Dialect).RunsPythonTests && ShipmentTestPlan.For(database, project) is not null;

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plan = ShipmentTestPlan.For(database, project)!;
        string text = (Head + (plan.UnshippedStatus is null ? "" : Unshipped) + (plan.TrackingPage is null ? "" : Tracking)).Replace("\r\n", "\n").TrimEnd('\n') + "\n";
        return TemplateText.FillAll(text, [
            ("§AUTHIMPORT\n", project.ApiAuth ? "from app.auth import CurrentUser, require_user\n" : ""),
            ("§SIGNIN\n", project.ApiAuth ? $"    app.dependency_overrides[require_user] = lambda: CurrentUser(name=\"zz_ship\", role={PythonNames.Str(project.AuthAdminRole)}, owner_id=None)\n" : ""),
            ("§SIGNOUT\n", project.ApiAuth ? "    app.dependency_overrides.pop(require_user, None)\n" : ""),
            ("§ORDERROW", PythonNames.Str(plan.OrderRow)), ("§LINEROW", PythonNames.Str(plan.LineRow)),
            .. plan.Tokens(PythonNames.Str),
        ]);
    }

    private const string Head = """"
"""Shipments over an order of two lines that each case adds: ship what is open, no more of a line than ordered, and an order status that follows the shipments."""
import json
import uuid

import pytest
from fastapi.testclient import TestClient

§AUTHIMPORT
ORDER = json.loads(§ORDERROW)
LINE = json.loads(§LINEROW)


def add_row(client, row) -> int:
    """Adds a row the tests need, its parents first, with unique values of its own; the new key."""
    body = dict(row["body"])
    for member, parent in row["parents"].items():
        body[member] = add_row(client, parent)
    for member, length in row["unique"].items():
        body[member] = uuid.uuid4().hex[:length]
    made = client.post(row["route"], json=body)
    assert made.status_code == 201, made.text
    return made.json()[row["key"]]


@pytest.fixture
def client(application):
    """A client over a scratch database."""
    app, _ = application
§SIGNIN
    yield TestClient(app)
§SIGNOUT


def order_of(client, status="§PLACED"):
    """An order in the given status with a line of 10 and a line of 4."""
    order = add_row(client, {**ORDER, "body": {**ORDER["body"], "§ORDERSTATUS": status}})
    parents = {member: row for member, row in LINE["parents"].items() if member != "§LINEORDER"}
    first, second = (add_row(client, {**LINE, "parents": parents, "body": {**LINE["body"], "§LINEORDER": order, "§ORDERED": quantity}}) for quantity in (10, 4))
    return order, first, second


def ship_open(client, order):
    return client.post(f"§SHIPMENTPATH/ship-open?order={order}&carrier=§CARRIER&trackingNumber=§NUMBER")


def made(client, order) -> int:
    answer = ship_open(client, order)
    assert answer.status_code == 201, answer.text
    return answer.json()["shipment"]


def change(client, path, member, value):
    row = client.get(path).json()
    row[member] = value
    return client.put(path, json=row)


def status_of(client, order):
    return client.get(f"§ORDERPATH/{order}").json()["§ORDERSTATUS"].strip()


def item_of(client, shipment, line):
    rows = client.get(§ITEMS).json()
    rows = rows if isinstance(rows, list) else rows["items"]
    return next(row for row in rows if row["§ITEMSHIPMENT"] == shipment and row["§ITEMLINE"] == line)


def refused(answer):
    assert answer.status_code == 409 and "§RULE" in answer.text, answer.text


def test_everything_open_goes_on_one_shipment_and_no_line_is_shipped_beyond_what_was_ordered(client):
    order, first, second = order_of(client)
    opened = client.get(f"§SHIPMENTPATH/open?order={order}").json()
    assert sum(line["open"] for line in opened["lines"]) == 14
    shipment = made(client, order)
    assert status_of(client, order) == "§PLACED", "a shipment still being packed leaves the order as it was"
    refused(ship_open(client, order))
    item = item_of(client, shipment, first)
    refused(change(client, f"§ITEMPATH/{item['§ITEMKEY']}", "§QUANTITY", 11))
    assert item_of(client, shipment, first)["§QUANTITY"] == 10, "a refused save writes nothing"
    assert item_of(client, shipment, second)["§QUANTITY"] == 4
    assert "Packing slip" in client.get(f"§SHIPMENTPATH/{shipment}/slip").text


def test_the_order_status_follows_the_shipments_and_is_not_set_by_hand(client):
    order, first, _ = order_of(client)
    shipment = made(client, order)
    item = item_of(client, shipment, first)
    assert change(client, f"§ITEMPATH/{item['§ITEMKEY']}", "§QUANTITY", 6).is_success
    assert change(client, f"§SHIPMENTPATH/{shipment}", "§STATUS", "§SENT").is_success
    assert status_of(client, order) == "§PARTLY"
    refused(change(client, f"§ORDERPATH/{order}", "§ORDERSTATUS", "§SHIPPED"))
    rest = made(client, order)
    assert item_of(client, rest, first)["§QUANTITY"] == 4
    assert change(client, f"§SHIPMENTPATH/{rest}", "§STATUS", "§SENT").is_success
    assert status_of(client, order) == "§SHIPPED"
"""";

    private const string Unshipped = """"


def test_an_order_that_is_not_placed_is_not_shipped(client):
    order, _, _ = order_of(client, "§OTHER")
    refused(ship_open(client, order))
"""";

    private const string Tracking = """"


def test_the_tracking_page_is_the_carriers_page_for_the_number(client):
    order, _, _ = order_of(client)
    shipment = made(client, order)
    assert client.get(f"§SHIPMENTPATH/{shipment}/tracking").json()["url"] == "§PAGE"
"""";
}
