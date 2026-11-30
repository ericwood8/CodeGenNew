"""Plays the rules of stock per location over HTTP against a running generated API over a scratch copy of Schemas/stock_location.sql.

python stock_location_check.py <base url>

The API is generated with StockLocationTables=ItemLocationStock:StockLocationId and TreeTables=StockLocation. The rules it plays: every route takes the location; receive, reserve, commit, release and adjust change the level of one
location only; a transfer moves what is available between two locations and writes a transfer-out and a transfer-in row that share a transfer group; what is held cannot be moved and the last one goes to one transfer only;
low lists the items at or under the minimum of one location or of all, with what to order and the lead time; the level refuses a maximum below the minimum and a negative number; a latitude out of range is refused.
The ledger keeps its rows, so use a scratch database."""
import sys
import uuid
from concurrent.futures import ThreadPoolExecutor

import httpx

base = sys.argv[1]
client = httpx.Client(base_url=base, timeout=60)
failures = []
run = uuid.uuid4().hex[:8]
LEDGER, LEVELS, ITEMS, PLACES = "/api/locationstockledgers", "/api/itemlocationstocks", "/api/stockitems", "/api/stocklocations"


def check(label, ok, detail=""):
    print(("ok   " if ok else "FAIL ") + label + ("" if ok else "  " + str(detail)[:300]))
    if not ok:
        failures.append(label)


def problem(response, status, kind=""):
    return response.status_code == status and (not kind or response.json().get("type", "").endswith(kind))


def rows_of(response):
    body = response.json()
    return body if isinstance(body, list) else body.get("items") or body.get("data") or []


def added(route, body):
    response = client.post(route, json=body)
    response.raise_for_status()
    return response.json()


def new_item(label):
    body = added(ITEMS, {"stockItemId": 0, "name": f"Item {label} {run}"})
    return next(v for k, v in body.items() if k.lower() == "stockitemid")


warehouse = added("/api/stockwarehouses", {"stockWarehouseId": 0, "name": f"Warehouse {run}"})["stockWarehouseId"]


def place_body(label, **more):
    return {"stockLocationId": 0, "stockWarehouseId": warehouse, "code": f"{label}-{run}"[:20], "name": f"{label} {run}", **more}


def new_place(label, **more):
    body = added(PLACES, place_body(label, **more))
    return body["stockLocationId"]


def post(route, item, location, **more):
    return client.post(f"{LEDGER}/{route}", json={"item": item, "location": location, **more})


def level(item, location):
    response = client.get(f"{LEDGER}/available", params={"item": item, "location": location})
    body = response.json() if response.status_code == 200 else {}
    return body.get("onHand"), body.get("reserved"), body.get("available")


def ledger_rows(item):
    return [r for r in rows_of(client.get(LEDGER, params={"search": "", "pageSize": 200})) if r.get("itemId") == item]


def low(location=None):
    return client.get(f"{LEDGER}/low", params={} if location is None else {"location": location}).json()


north, south = new_place("North", latitude=47.5, longitude=-122.3), new_place("South")
check("a latitude out of range is refused", client.post(PLACES, json=place_body("Nowhere", latitude=91)).status_code == 400)
item = new_item("A")

check("an item with no row has nothing at a location", level(item, north) == (0, 0, 0), level(item, north))
check("available needs the location", problem(client.get(f"{LEDGER}/available", params={"item": item}), 400, "stock-invalid"))
check("available at a location that does not exist is refused", problem(client.get(f"{LEDGER}/available", params={"item": item, "location": 987654}), 404, "stock-unknown"))
check("a receipt needs the location", problem(client.post(f"{LEDGER}/receive", json={"item": item, "quantity": 5}), 400, "stock-invalid"))
check("a receipt at a location that does not exist is refused", problem(post("receive", item, 987654, quantity=5), 400, "stock-invalid"))

check("a receipt adds the level of that location", post("receive", item, north, quantity=10).status_code == 201 and level(item, north) == (10, 0, 10), level(item, north))
check("the other location still has nothing", level(item, south) == (0, 0, 0))
hold = post("reserve", item, north, quantity=4, reference="cart-" + run)
check("a reservation holds stock at its location", hold.status_code == 201 and level(item, north) == (10, 4, 6), hold.text)
check("a location without stock cannot be reserved", problem(post("reserve", item, south, quantity=1), 409, "insufficient-stock"))

check("a transfer needs where to", problem(post("transfer", item, north, quantity=1), 400, "stock-invalid"))
check("a transfer to the same location is refused", problem(post("transfer", item, north, to=north, quantity=1), 400, "stock-invalid"))
check("a transfer to a location that does not exist is refused", problem(post("transfer", item, north, to=987654, quantity=1), 400, "stock-invalid"))
check("a transfer of nothing is refused", problem(post("transfer", item, north, to=south, quantity=0), 400, "stock-invalid"))
check("what is held cannot be moved", problem(post("transfer", item, north, to=south, quantity=7), 409, "insufficient-stock"))
check("a refused transfer changed nothing", level(item, north) == (10, 4, 6) and level(item, south) == (0, 0, 0))
moved = post("transfer", item, north, to=south, quantity=5, reference="TR-" + run)
check("a transfer moves what is available", moved.status_code == 200 and level(item, north) == (5, 4, 1) and level(item, south) == (5, 0, 5), moved.text)
check("a transfer answers both levels", moved.status_code == 200 and (moved.json()["from"]["available"], moved.json()["to"]["available"]) == (1, 5), moved.text)
pair = [r for r in ledger_rows(item) if r["kind"].startswith("transfer")]
check("a transfer is two ledger rows in one group", sorted((r["kind"], r["quantity"], r["stockLocationId"]) for r in pair) == [("transfer-in", 5, south), ("transfer-out", -5, north)] and len({r["transferGroup"] for r in pair}) == 1 and pair[0]["transferGroup"], pair)

committed = client.post(f"{LEDGER}/commit/{hold.json()['reservation']}")
check("a commit sells from the location of the hold", committed.status_code == 200 and level(item, north) == (1, 0, 1) and level(item, south) == (5, 0, 5), committed.text)
again = post("reserve", item, south, quantity=2)
check("a release gives the hold back at its location", client.post(f"{LEDGER}/release/{again.json()['reservation']}").status_code == 200 and level(item, south) == (5, 0, 5))
counted = post("adjust", item, south, counted=3)
check("a stock-take counts one location", counted.status_code == 200 and counted.json().get("difference") == -2 and level(item, south) == (3, 0, 3) and level(item, north) == (1, 0, 1), counted.text)
check("a stock-take that finds no difference is recorded", post("adjust", item, south, counted=3).status_code == 200)
checked = client.get(f"{LEDGER}/check").json()
check("every level agrees with the ledger", all(d["item"] != item for d in checked["differences"]), checked)

race = new_item("Race")
post("receive", race, north, quantity=1)
with ThreadPoolExecutor(max_workers=8) as pool:
    answers = list(pool.map(lambda _: post("transfer", race, north, to=south, quantity=1).status_code, range(8)))
check("the last one is moved once", answers.count(200) == 1 and level(race, north) == (0, 0, 0) and level(race, south) == (1, 0, 1), (answers, level(race, south)))

planned = new_item("Planned")
post("receive", planned, north, quantity=3)
row = next(r for r in rows_of(client.get(LEVELS, params={"pageSize": 200})) if r["itemId"] == planned)
key = row["itemLocationStockId"]
check("a maximum below the minimum is refused", problem(client.put(f"{LEVELS}/{key}", json={**row, "minQuantity": 10, "maxQuantity": 5}), 400, "stock-invalid"))
negative = client.put(f"{LEVELS}/{key}", json={**row, "reorderQuantity": -1})
check("a negative reorder quantity is refused", negative.status_code == 400, negative.text)
print("     it answered", negative.text[:200])
check("the minimum, maximum and lead time are edited by hand", client.put(f"{LEVELS}/{key}", json={**row, "minQuantity": 10, "maxQuantity": 40, "leadTimeDays": 7}).status_code in (200, 204))
check("a quantity is not edited by hand", problem(client.put(f"{LEVELS}/{key}", json={**row, "onHand": 99}), 400, "stock-managed"))
mine = next((r for r in low(north) if r["item"] == planned), None)
check("low lists the item at its location with what brings it up to the maximum and the lead time", mine is not None and (mine["location"], mine["orderQuantity"], mine["leadTimeDays"], mine["reorderLevel"]) == (north, 37, 7, 10), mine)
check("the low list of another location does not have it", all(r["item"] != planned for r in low(south)))
check("low without a location lists every location", any(r["item"] == planned for r in low()))
client.put(f"{LEVELS}/{key}", json={**row, "minQuantity": 10, "maxQuantity": 40, "reorderQuantity": 25, "leadTimeDays": 7})
check("a reorder quantity of its own wins over the maximum", next(r for r in low(north) if r["item"] == planned)["orderQuantity"] == 25)

# a lot is written on the ledger rows of a receipt, a stock-take and a transfer, and must be a lot of the item
lotted = new_item("Lotted")
lot = added("/api/stocklots", {"stockLotId": 0, "itemId": lotted, "lotNumber": "L-" + run})["stockLotId"]
check("a receipt takes a lot", post("receive", lotted, north, quantity=6, lot=lot).status_code == 201)
check("a transfer takes a lot", post("transfer", lotted, north, to=south, quantity=2, lot=lot).status_code == 200)
check("a stock-take takes a lot", post("adjust", lotted, south, counted=1, lot=lot).status_code == 200)
written = sorted((r["kind"], r["lotId"]) for r in ledger_rows(lotted))
check("the ledger rows name the lot", written == sorted([("receipt", lot), ("transfer-out", lot), ("transfer-in", lot), ("adjustment", lot)]), written)
check("a lot of another item is refused", problem(post("receive", item, north, quantity=1, lot=lot), 400, "stock-invalid"))
check("a lot that does not exist is refused", problem(post("transfer", lotted, north, to=south, quantity=1, lot=987654), 400, "stock-invalid"))
check("a refused lot changed nothing", level(lotted, north) == (4, 0, 4), level(lotted, north))

some = ledger_rows(item)[0]
check("a ledger row is never changed", client.put(f"{LEDGER}/{some['locationStockLedgerId']}", json=some).status_code == 405)
check("a ledger row is never deleted", client.delete(f"{LEDGER}/{some['locationStockLedgerId']}").status_code == 405)

print("ALL OK" if not failures else f"{len(failures)} FAILED")
sys.exit(1 if failures else 0)
