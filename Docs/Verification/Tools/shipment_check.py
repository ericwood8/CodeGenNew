"""Plays the shipment rules against a running API (ASP.NET, Python or Rust) over a fresh copy of Schemas/shipments.sql.

    python shipment_check.py <base url> [parcel]     parcel: the tables of the live copies (ParcelOrder, ParcelOrderLine, Parcel, ParcelItem)

Settings: ShipmentTables=Shipment:ShipmentItem and CarrierTrackingUrls=UPS=https://tracking.example.test/ups?n={number}
"""
import json
import sys
import urllib.error
import urllib.request

BASE = ""
NAMES = ("SalesOrder", "SalesOrderLine", "Shipment", "ShipmentItem")
FAILED = []


def renamed(value):
    """The paths and JSON names of the SQLite tables, as the tables of the run call them."""
    pairs = [(old, new) for old, new in zip(("SalesOrder", "SalesOrderLine", "Shipment", "ShipmentItem"), NAMES) if old != new]
    if not pairs:
        return value
    swaps = {}
    for old, new in pairs:
        swaps[f"/api/{old.lower()}s"] = f"/api/{new.lower()}s"
        swaps[old[0].lower() + old[1:] + "Id"] = new[0].lower() + new[1:] + "Id"
    if isinstance(value, str):
        for old in sorted(swaps, key=len, reverse=True):
            value = value.replace(old, swaps[old])
    return value


def translated(value, back):
    if isinstance(value, dict):
        return {translated(k, back): translated(v, back) for k, v in value.items()}
    if isinstance(value, list):
        return [translated(v, back) for v in value]
    if not isinstance(value, str):
        return value
    for old, new in zip(("salesOrderId", "salesOrderLineId", "shipmentId", "shipmentItemId"),
                        (n[0].lower() + n[1:] + "Id" for n in NAMES)):
        if value == (new if back else old):
            return old if back else new
    return value


def call(method, path, body=None):
    path = renamed(path)
    body = None if body is None else translated(body, False)
    request = urllib.request.Request(BASE + path, method=method, data=None if body is None else json.dumps(body).encode(), headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            status, raw = response.status, response.read().decode()
    except urllib.error.HTTPError as error:
        status, raw = error.code, error.read().decode()
    try:
        return status, translated(json.loads(raw), True) if raw else None
    except ValueError:
        return status, raw


def check(label, condition, detail=None):
    print(("ok   " if condition else "FAIL ") + label + ("" if condition else f": {detail}"))
    if not condition:
        FAILED.append(label)


def rows(path):
    answer = call("GET", path)[1]
    return answer if isinstance(answer, list) else answer["items"]


def change(path, **values):
    row = call("GET", path)[1]
    row.update(values)
    return call("PUT", path, row)


def status_of(order):
    return call("GET", f"/api/salesorders/{order}")[1]["status"]


def opened(order=1):
    return call("GET", f"/api/shipments/open?order={order}")[1]


def items_of(shipment):
    return sorted((r for r in rows("/api/shipmentitems") if r["shipmentId"] == shipment), key=lambda r: r["salesOrderLineId"])


def main():
    status, answer = call("GET", "/api/shipments/open?order=1")
    check("open lists what is left", status == 200 and [x["open"] for x in answer["lines"]] == [10, 4] and answer["shipments"] == [], (status, answer))
    check("open needs an order", call("GET", "/api/shipments/open")[0] == 400)
    check("open of an unknown order is refused", call("GET", "/api/shipments/open?order=99")[0] == 400)
    status, answer = call("POST", "/api/shipments/ship-open?order=1")
    check("a carrier is needed", status == 409, (status, answer))
    status, answer = call("POST", "/api/shipments/ship-open?order=2&carrier=UPS")
    check("a draft order is not shipped", status == 409, (status, answer))
    status, answer = call("POST", "/api/shipments/ship-open?order=1&carrier=UPS&trackingNumber=1Z%2099")
    check("ship-open makes a shipment", status == 201 and [x["open"] for x in answer["order"]["lines"]] == [0, 0], (status, answer))
    first = answer["shipment"]
    check("a packing shipment leaves the order placed", status_of(1) == "placed", status_of(1))
    status, answer = call("POST", "/api/shipments/ship-open?order=1&carrier=UPS")
    check("nothing left to ship", status == 409, (status, answer))
    anvil, bellows = items_of(first)
    status, answer = change(f"/api/shipmentitems/{anvil['shipmentItemId']}", quantity=11)
    check("more than ordered is refused", status == 409 and "ordered" in str(answer), (status, answer))
    check("and nothing was written", items_of(first)[0]["quantity"] == 10, items_of(first))
    status, answer = change(f"/api/shipmentitems/{anvil['shipmentItemId']}", quantity=6)
    check("a smaller quantity is saved", status < 300, (status, answer))
    status, answer = change(f"/api/shipments/{first}", status="shipped")
    check("the shipment is marked shipped", status < 300, (status, answer))
    check("the order is partly shipped", status_of(1) == "part-shipped", status_of(1))
    check("the day it was shipped is stamped", call("GET", f"/api/shipments/{first}")[1]["shippedOn"] is not None)
    status, answer = change("/api/salesorders/1", status="shipped")
    check("the status is not set by hand", status == 409, (status, answer))
    status, answer = change("/api/salesorders/1", notes="call first")
    check("another change of the order is saved", status < 300 and status_of(1) == "part-shipped", (status, answer))
    status, answer = change("/api/salesorders/1", status="cancelled")
    check("an order with shipments is not cancelled", status == 409, (status, answer))
    status, answer = call("POST", "/api/shipments/ship-open?order=1&carrier=Local")
    check("the rest makes a second shipment", status == 201, (status, answer))
    second = answer["shipment"]
    check("with the quantity left", [(x["salesOrderLineId"], x["quantity"]) for x in items_of(second)] == [(1, 4)], items_of(second))
    change(f"/api/shipments/{second}", status="delivered")
    check("all shipped", status_of(1) == "shipped", status_of(1))
    status, answer = change("/api/salesorderlines/1", quantity=9)
    check("an ordered quantity below what is shipped is refused", status == 409, (status, answer))
    status, answer = change("/api/salesorderlines/1", quantity=12)
    check("a larger ordered quantity opens the order again", status < 300 and status_of(1) == "part-shipped", (status, answer, status_of(1)))
    change("/api/salesorderlines/1", quantity=10)
    status, answer = call("POST", "/api/shipmentitems", {"shipmentId": second, "salesOrderLineId": 3, "quantity": 1})
    check("a line of another order is refused", status == 409, (status, answer))
    status, answer = call("GET", f"/api/shipments/{first}/tracking")
    check("tracking gives the carrier's page", status == 200 and answer["url"] == "https://tracking.example.test/ups?n=1Z%2099", (status, answer))
    check("a carrier without a page has none", call("GET", f"/api/shipments/{second}/tracking")[1]["url"] is None)
    status, page = call("GET", f"/api/shipments/{first}/slip")
    check("the packing slip is a page", status == 200 and "Packing slip" in str(page) and "Anvil" in str(page), (status, str(page)[:200]))
    check("an unknown shipment has no slip", call("GET", "/api/shipments/999/slip")[0] == 404)
    change(f"/api/shipments/{second}", status="returned")
    check("a returned shipment counts as not shipped", status_of(1) == "part-shipped" and opened()["lines"][0]["open"] == 4, (status_of(1), opened()))
    for shipment in (second, first):
        for item in items_of(shipment):
            call("DELETE", f"/api/shipmentitems/{item['shipmentItemId']}")
        status = call("DELETE", f"/api/shipments/{shipment}")[0]
        check(f"shipment {shipment} is deleted", status < 300, status)
    check("without shipments the order is placed again", status_of(1) == "placed", status_of(1))
    status, answer = call("POST", "/api/salesorders", {"customerName": "Initech", "status": "shipped"})
    check("a new order is not made shipped", status == 409, (status, answer))


if __name__ == "__main__":
    BASE = sys.argv[1].rstrip("/")
    if sys.argv[2:] == ["parcel"]:
        NAMES = ("ParcelOrder", "ParcelOrderLine", "Parcel", "ParcelItem")
    main()
    print("all passed" if not FAILED else f"{len(FAILED)} failed")
    sys.exit(1 if FAILED else 0)
