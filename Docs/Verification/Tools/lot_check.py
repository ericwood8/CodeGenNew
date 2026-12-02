"""Plays the lot, serial number and identifier rules against a running API (ASP.NET, Python or Rust) over a fresh copy of Schemas/lots.sql.

    python lot_check.py <base url>

Settings: LotTables=Lot:SerialNumber and IdentifierTables=ItemIdentifier. The schema has three items (1 milk, 2 pump, 3 hose) and nothing else.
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


def problem_type(answer):
    return answer.get("type", "") if isinstance(answer, dict) else ""


def identifier(item, scheme, value):
    return call("POST", "/api/itemidentifiers", {"itemId": item, "schemeCode": scheme, "identifierValue": value})


def lot(item, number, best):
    status, answer = call("POST", "/api/lots", {"itemId": item, "lotNumber": number, "bestBefore": best})
    check(f"lot {number} is saved", status == 201, (status, answer))
    return answer["lotId"] if status == 201 else None


def ledger(item, kind, quantity, lot_id):
    status, answer = call("POST", "/api/stockledgers", {"itemId": item, "kind": kind, "quantity": quantity, "occurredOn": "2026-01-01T00:00:00", "reference": "check", "lotId": lot_id})
    check(f"{kind} {quantity} is written", status == 201, (status, answer))


def main():
    status, answer = identifier(1, "gtin", "00012345678905")
    check("an identifier is saved", status == 201, (status, answer))
    first = answer["itemIdentifierId"] if status == 201 else None
    status, answer = identifier(2, "gtin", "00012345678905")
    check("a scheme and value that another row holds are refused", status == 409 and "identifier-taken" in problem_type(answer), (status, answer))
    status, answer = identifier(2, "sku", "00012345678905")
    check("the same value under another scheme is allowed", status == 201, (status, answer))
    status, answer = identifier(2, "supplier", "ACME-9")
    other = answer["itemIdentifierId"] if status == 201 else None
    check("another identifier is saved", status == 201, (status, answer))
    status, row = call("GET", f"/api/itemidentifiers/{other}")
    status, answer = call("PUT", f"/api/itemidentifiers/{other}", {**row, "schemeCode": "gtin", "identifierValue": "00012345678905"})
    check("a change to a taken pair is refused", status == 409 and "identifier-taken" in problem_type(answer), (status, answer))
    status, row = call("GET", f"/api/itemidentifiers/{first}")
    status, answer = call("PUT", f"/api/itemidentifiers/{first}", {**row, "note": "same pair"})
    check("a row can be saved with its own pair", status == 200, (status, answer))
    status, answer = call("GET", "/api/itemidentifiers/identify?value=00012345678905&scheme=gtin")
    check("the lookup finds the item by scheme and value", status == 200 and answer["item"] == 1 and "item 1" in answer["summary"], (status, answer))
    status, answer = call("GET", "/api/itemidentifiers/identify?value=ACME-9")
    check("the lookup finds the item by value alone", status == 200 and answer["item"] == 2, (status, answer))
    check("an unknown value is a 404", call("GET", "/api/itemidentifiers/identify?value=nothing")[0] == 404)
    check("a value under the wrong scheme is a 404", call("GET", "/api/itemidentifiers/identify?value=ACME-9&scheme=gtin")[0] == 404)
    check("the lookup needs a value", call("GET", "/api/itemidentifiers/identify")[0] == 400)

    expired = lot(1, "OLD", "2020-01-01")
    later = lot(1, "LATE", "2099-03-01")
    soon = lot(1, "SOON", "2099-01-01")
    open_ended = lot(1, "OPEN", None)
    other_item = lot(2, "PUMP-LOT", "2099-06-01")
    ledger(1, "receipt", 100, expired)
    ledger(1, "receipt", 10, later)
    ledger(1, "receipt", 5, soon)
    ledger(1, "sale", -2, soon)
    ledger(1, "reservation", 4, soon)
    ledger(1, "receipt", 7, open_ended)
    ledger(2, "receipt", 3, other_item)

    status, answer = call("GET", f"/api/lots/{soon}/trace")
    check("a trace lists every ledger line of the lot", status == 200 and answer["moved"] == 3 and {line["kind"] for line in answer["lines"]} == {"receipt", "sale", "reservation"}, (status, answer))
    check("a trace counts what is on hand and leaves out holds", status == 200 and answer["onHand"] == 3 and answer["lotNumber"] == "SOON" and answer["item"] == 1, answer)
    check("a trace says the best-before date and a summary", status == 200 and answer["bestBefore"] == "2099-01-01" and answer["expired"] is False and "Lot SOON of item 1" in answer["summary"], answer)
    status, answer = call("GET", f"/api/lots/{expired}/trace")
    check("an expired lot says so", status == 200 and answer["expired"] is True and "expired" in answer["summary"], (status, answer))
    check("an unknown lot has no trace", call("GET", "/api/lots/9999/trace")[0] == 404)

    status, answer = call("GET", "/api/lots/pick?item=1&quantity=6")
    check("a pick takes the first to expire first", status == 200 and [(t["lotNumber"], t["take"]) for t in answer["lots"]] == [("SOON", 3), ("LATE", 3)] and answer["enough"] is True, (status, answer))
    status, answer = call("GET", "/api/lots/pick?item=1&quantity=100")
    check("a pick leaves out the expired lot and takes the lot with no date last", status == 200 and [t["lotNumber"] for t in answer["lots"]] == ["SOON", "LATE", "OPEN"] and answer["enough"] is False and answer["short"] == 100 - 20, (status, answer))
    status, answer = call("GET", "/api/lots/pick?item=3&quantity=1")
    check("an item with no lots is short", status == 200 and answer["enough"] is False and answer["lots"] == [] and answer["short"] == 1, (status, answer))
    check("a pick needs an item", call("GET", "/api/lots/pick?quantity=1")[0] == 400)
    check("a pick needs a quantity above zero", call("GET", "/api/lots/pick?item=1&quantity=0")[0] == 400)

    status, answer = call("POST", "/api/serialnumbers", {"itemId": 1, "lotId": other_item, "serial": "S-1", "status": "in-stock"})
    check("a serial that names a lot of another item is refused", status == 400 and "serial-wrong-lot" in problem_type(answer), (status, answer))
    status, answer = call("POST", "/api/serialnumbers", {"itemId": 1, "lotId": later, "serial": "S-1", "status": "in-stock"})
    check("a serial of the lot's own item is saved", status == 201, (status, answer))
    serial = answer["serialNumberId"] if status == 201 else None
    status, answer = call("POST", "/api/serialnumbers", {"itemId": 1, "serial": "S-2", "status": "in-stock"})
    check("a serial with no lot is saved", status == 201, (status, answer))
    free = answer["serialNumberId"] if status == 201 else None
    status, row = call("GET", f"/api/serialnumbers/{free}")
    status, answer = call("PUT", f"/api/serialnumbers/{free}", {**row, "lotId": other_item})
    check("a serial moved to a lot of another item is refused", status == 400 and "serial-wrong-lot" in problem_type(answer), (status, answer))
    status, row = call("GET", f"/api/serialnumbers/{serial}")
    status, answer = call("PUT", f"/api/serialnumbers/{serial}", {**row, "status": "sold"})
    check("a serial is marked sold", status == 200, (status, answer))
    status, answer = call("GET", f"/api/lots/{later}/trace")
    check("a trace lists the serials of the lot and the ones sold", status == 200 and answer["serials"] == 1 and answer["sold"] == 1 and answer["serialRows"][0]["serial"] == "S-1", (status, answer))

    relation = {"itemId": 1, "relatedItemId": 2, "relationType": "substitute"}
    status, answer = call("POST", "/api/itemrelations", relation)
    check("a related item is saved", status == 201, (status, answer))
    status, answer = call("POST", "/api/itemrelations", {"itemId": 3, "relatedItemId": 3, "relationType": "accessory"})
    check("an item related to itself is refused with a sentence", status == 400 and "relation-self" in problem_type(answer) and "itself" in answer["detail"], (status, answer))
    status, answer = call("POST", "/api/itemrelations", relation)
    check("a pair and kind that is recorded is refused with a sentence", status == 409 and "relation-taken" in problem_type(answer), (status, answer))
    status, answer = call("POST", "/api/itemrelations", {**relation, "relationType": "accessory"})
    check("the same pair with another kind is allowed", status == 201, (status, answer))
    other = answer["itemRelationId"] if status == 201 else None
    status, row = call("GET", f"/api/itemrelations/{other}")
    status, answer = call("PUT", f"/api/itemrelations/{other}", {**row, "itemId": 2, "relatedItemId": 2})
    check("a change to a self relation is refused", status == 400 and "relation-self" in problem_type(answer), (status, answer))

    status, answer = call("GET", "/api/classificationcategories/classified?code=43000000")
    check("a code lists the items under it and under its sub-categories", status == 200 and answer["items"] == [1, 2] and answer["categories"] == 3 and "2 item(s)" in answer["summary"], (status, answer))
    status, answer = call("GET", "/api/classificationcategories/classified?code=43211500&scheme=UNSPSC")
    check("a leaf code lists its own items", status == 200 and answer["items"] == [1] and answer["name"] == "Computers", (status, answer))
    status, answer = call("GET", "/api/classificationcategories/classified?code=8413")
    check("a code of another scheme finds its items", status == 200 and answer["items"] == [3], (status, answer))
    check("a code under the wrong scheme is a 404", call("GET", "/api/classificationcategories/classified?code=8413&scheme=UNSPSC")[0] == 404)
    check("an unknown code is a 404", call("GET", "/api/classificationcategories/classified?code=1")[0] == 404)
    check("the code is needed", call("GET", "/api/classificationcategories/classified")[0] == 400)



if __name__ == "__main__":
    BASE = sys.argv[1].rstrip("/")
    main()
    print("failed: " + ", ".join(FAILED) if FAILED else "all checks passed")
    sys.exit(1 if FAILED else 0)
