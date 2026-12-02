"""Plays the packing rules against a running API (ASP.NET, Python or Rust) over a fresh copy of Schemas/packing.sql.

    python packing_check.py <base url>

Settings: ShipmentTables=Shipment:ShipmentItem, TreeTables=HandlingUnit:ParentHandlingUnitId and PackingTables=HandlingUnit:HandlingUnitItem.
The schema has one shipment (1) with two items: 10 of the first line (item 1) and 4 of the second (item 2).
"""
import json
import sys
import urllib.error
import urllib.request

BASE = ""
FAILED = []


def call(method, path, body=None):
    request = urllib.request.Request(BASE + path, method=method, data=None if body is None else json.dumps(body).encode(), headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            status, raw = response.status, response.read().decode()
    except urllib.error.HTTPError as error:
        status, raw = error.code, error.read().decode()
    try:
        return status, json.loads(raw) if raw else None
    except ValueError:
        return status, raw


def check(label, condition, detail=None):
    print(("ok   " if condition else "FAIL ") + label + ("" if condition else f": {detail}"))
    if not condition:
        FAILED.append(label)


def unit(code, kind="carton", parent=None, shipment=1, **more):
    body = {"unitType": kind, "code": code, "parentHandlingUnitId": parent, "shipmentId": shipment, "allowsHazardous": True}
    body.update(more)
    status, answer = call("POST", "/api/handlingunits", body)
    check(f"unit {code} is saved", status == 201, (status, answer))
    return answer["handlingUnitId"] if status == 201 else None


def content(holder, item, quantity, **more):
    body = {"handlingUnitId": holder, "shipmentItemId": item, "quantity": quantity, "isHazardous": False}
    body.update(more)
    return call("POST", "/api/handlingunititems", body)


def change(path, **values):
    row = call("GET", path)[1]
    row.update(values)
    return call("PUT", path, row)


def problem_type(answer):
    return answer.get("type", "") if isinstance(answer, dict) else ""


def main():
    pallet = unit("PAL-1", "pallet", None, lengthCm=120, widthCm=80, heightCm=100, weightKg=20)
    first = unit("CTN-1", "carton", pallet, lengthCm=60, widthCm=40, heightCm=40, weightKg=5, sealNumber="S-1")
    marked = unit("CTN-2", "carton", pallet, lengthCm=60, widthCm=40, heightCm=40, weightKg=6, allowsHazardous=False)
    status, answer = content(first, 1, 6)
    check("six of item 1 go in the first carton", status == 201, (status, answer))
    status, answer = content(marked, 1, 4)
    check("four more of item 1 go in the second", status == 201, (status, answer))
    status, answer = content(first, 2, 2, storageTempMinC=5, storageTempMaxC=30)
    check("two of item 2 go in the first carton", status == 201, (status, answer))

    status, answer = call("GET", f"/api/handlingunits/{pallet}/rollup")
    check("the roll-up adds the weight of every unit", status == 200 and abs(answer["weight"] - 31) < 1e-6 and abs(answer["ownWeight"] - 20) < 1e-6, (status, answer))
    check("the roll-up counts units, rows and quantity", status == 200 and answer["units"] == 3 and answer["rows"] == 3 and answer["quantity"] == 12, answer)
    check("the volume is the pallet's and the cartons take less", status == 200 and abs(answer["volume"] - 0.96) < 1e-6 and abs(answer["containedVolume"] - 0.192) < 1e-6 and answer["fits"] is True, answer)
    check("the temperatures the goods allow", status == 200 and answer["temperatureMin"] == 5 and answer["temperatureMax"] == 30 and answer["temperatureClash"] is False and answer["hazardous"] is False, answer)
    status, answer = call("GET", f"/api/handlingunits/{first}/rollup")
    check("a carton rolls up on its own", status == 200 and answer["units"] == 1 and answer["quantity"] == 8, (status, answer))
    check("an unknown unit has no roll-up", call("GET", "/api/handlingunits/999/rollup")[0] == 404)

    status, answer = content(marked, 2, 1, isHazardous=True)
    check("a hazardous item is refused in a unit marked against it", status == 400 and problem_type(answer).endswith("packing-hazard"), (status, answer))
    box = unit("BOX-1", "box", marked)
    status, answer = content(box, 2, 1, isHazardous=True)
    check("and in a unit inside it", status == 400 and problem_type(answer).endswith("packing-hazard"), (status, answer))
    plain = unit("CTN-3", "carton", pallet, weightKg=4)
    status, answer = content(plain, 2, 1, isHazardous=True)
    check("a hazardous item goes in an ordinary unit", status == 201, (status, answer))
    hazardous = answer["handlingUnitItemId"] if status == 201 else None
    status, answer = call("GET", f"/api/handlingunits/{pallet}/rollup")
    check("the roll-up says it is hazardous", status == 200 and answer["hazardous"] is True, (status, answer))
    status, answer = change(f"/api/handlingunits/{plain}", allowsHazardous=False)
    check("a unit that holds hazardous goods is not marked against them", status == 400 and problem_type(answer).endswith("packing-hazard"), (status, answer))
    status, answer = change(f"/api/handlingunits/{plain}", parentHandlingUnitId=marked)
    check("or moved into a marked unit", status == 400 and problem_type(answer).endswith("packing-hazard"), (status, answer))
    status, answer = change(f"/api/handlingunits/{plain}", weightKg=4.5)
    check("another change of it is saved", status < 300, (status, answer))
    status, answer = change(f"/api/handlingunititems/{hazardous}", isHazardous=False)
    check("the item is made ordinary again", status < 300, (status, answer))
    status, answer = change(f"/api/handlingunits/{plain}", allowsHazardous=False)
    check("then the unit can be marked", status < 300, (status, answer))
    status, answer = change(f"/api/handlingunititems/{hazardous}", isHazardous=True)
    check("and the item can no longer be made hazardous in it", status == 400, (status, answer))

    status, answer = call("GET", "/api/handlingunits/packing-check?shipment=1")
    shortage = {row["item"]: row for row in answer["items"]} if status == 200 else {}
    check("the check says item 2 is short of one", status == 200 and answer["complete"] is False and shortage[2]["status"] == "short" and shortage[2]["difference"] == 1 and shortage[1]["status"] == "packed", (status, answer))
    status, answer = content(marked, 2, 2)
    check("more than the shipment ships is refused", status == 400 and problem_type(answer).endswith("packing-over"), (status, answer))
    status, answer = content(marked, 2, 1)
    check("the missing one is packed", status == 201, (status, answer))
    status, answer = call("GET", "/api/handlingunits/packing-check?shipment=1")
    check("then the shipment is complete", status == 200 and answer["complete"] is True, (status, answer))
    row = call("GET", "/api/handlingunititems")[1]
    rows = row if isinstance(row, list) else row["items"]
    one = next(r for r in rows if r["handlingUnitId"] == first and r["shipmentItemId"] == 1)
    status, answer = change(f"/api/handlingunititems/{one['handlingUnitItemId']}", quantity=7)
    check("raising a packed quantity past what is shipped is refused", status == 400 and problem_type(answer).endswith("packing-over"), (status, answer))
    status, answer = change(f"/api/handlingunititems/{one['handlingUnitItemId']}", quantity=5)
    check("lowering it is saved", status < 300, (status, answer))
    status, answer = call("GET", "/api/handlingunits/packing-check?shipment=1")
    check("and the check shows the shortage again", status == 200 and answer["complete"] is False, (status, answer))
    check("the check needs a shipment", call("GET", "/api/handlingunits/packing-check")[0] == 400)

    status, order = call("POST", "/api/salesorders", {"customerName": "Contoso", "status": "placed"})
    status, line = call("POST", "/api/salesorderlines", {"salesOrderId": order["salesOrderId"], "itemNumber": "C-3", "description": "Cog", "quantity": 5, "unitPrice": 1})
    status, shipment = call("POST", "/api/shipments", {"salesOrderId": order["salesOrderId"], "carrier": "Local", "status": "packing"})
    status, other = call("POST", "/api/shipmentitems", {"shipmentId": shipment["shipmentId"], "salesOrderLineId": line["salesOrderLineId"], "quantity": 5})
    check("a second shipment has an item", status == 201, (status, other))
    status, answer = content(first, other["shipmentItemId"], 1)
    check("an item of another shipment is refused in a unit of this one", status == 400 and problem_type(answer).endswith("packing-wrong-shipment"), (status, answer))
    free = unit("CTN-9", "carton", None, shipment=None)
    status, answer = content(free, other["shipmentItemId"], 1)
    check("a unit with no shipment takes it", status == 201, (status, answer))
    status, answer = change(f"/api/shipmentitems/1", quantity=8)
    check("a shipment item cannot ship less than is packed", status == 400 and problem_type(answer).endswith("packing-below"), (status, answer))
    status, answer = change(f"/api/shipmentitems/1", quantity=9)
    check("down to what is packed is saved", status < 300, (status, answer))
    status, line2 = call("POST", "/api/salesorderlines", {"salesOrderId": order["salesOrderId"], "itemNumber": "C-4", "description": "Nut", "quantity": 3, "unitPrice": 1})
    status, answer = call("POST", "/api/shipmentitems", {"shipmentId": shipment["shipmentId"], "salesOrderLineId": line2["salesOrderLineId"], "quantity": 0})
    check("a shipment item that ships none is refused", status in (400, 409) and "at least one" in str(answer), (status, answer))
    status, answer = call("POST", "/api/shipmentitems", {"shipmentId": shipment["shipmentId"], "salesOrderLineId": line2["salesOrderLineId"], "quantity": -1})
    check("a negative shipment quantity is refused", status in (400, 409), (status, answer))
    status, answer = call("POST", "/api/shipmentitems", {"shipmentId": shipment["shipmentId"], "salesOrderLineId": line2["salesOrderLineId"], "quantity": 3})
    check("a shipment item that ships the line is saved", status == 201, (status, answer))
    status, answer = change(f"/api/shipmentitems/{answer['shipmentItemId']}", quantity=0)
    check("and cannot be changed to ship none", status in (400, 409) and "at least one" in str(answer), (status, answer))

    status, answer = change(f"/api/handlingunits/{pallet}", parentHandlingUnitId=first)
    check("a unit cannot be moved inside a unit it holds", status == 400, (status, answer))
    status, page = call("GET", "/api/handlingunits/packing-list?shipment=1")
    check("the packing list is a page of the units and their contents", status == 200 and "PAL-1" in str(page) and "CTN-1" in str(page) and "BOX-1" in str(page) and "seal S-1" in str(page) and "Anvil" in str(page), (status, str(page)[:300]))
    status, page = call("GET", f"/api/handlingunits/packing-list?unit={first}")
    check("one unit has its own page", status == 200 and "CTN-1" in str(page) and "PAL-1" not in str(page), (status, str(page)[:300]))
    check("the page needs a shipment or a unit", call("GET", "/api/handlingunits/packing-list")[0] == 400)


if __name__ == "__main__":
    BASE = sys.argv[1].rstrip("/")
    main()
    print("failed: " + ", ".join(FAILED) if FAILED else "all checks passed")
    sys.exit(1 if FAILED else 0)
