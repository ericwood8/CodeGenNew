"""Plays the unit of measure rules against a running API (ASP.NET, Python or Rust) over a fresh copy of Schemas/units.sql.

    python unit_check.py <base url>

Setting: UnitTables=ItemUnit. Items: 1 milk (not sold in fractions; each, case of 12, pallet of 480), 2 pump (kilogram base, gram of 0.001), 3 hose (each). Units: 1 EA, 2 CS, 3 PL, 4 KG, 5 G.
"""
import json
import sys
import urllib.error
import urllib.request

BASE = ""
ARGS = sys.argv[2] if len(sys.argv) > 2 else ""
RULES = "rules" in ARGS
CHAIN = "chain" in ARGS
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


def unit(item, unit_id, quantity, base=False):
    return call("POST", "/api/itemunits", {"itemId": item, "unitOfMeasureId": unit_id, "baseQuantity": quantity, "isBase": base, "isSalesDefault": False, "isPurchaseDefault": False})


def convert(item, source, target, quantity):
    return call("GET", f"/api/itemunits/convert?item={item}&from={source}&to={target}&quantity={quantity}")


def near(value, expected):
    return isinstance(value, (int, float)) and abs(value - expected) < 1e-6


def main():
    status, answer = convert(1, "CS", "EA", 3)
    check("3 cases are 36 each", status == 200 and near(answer.get("result"), 36), (status, answer))
    check("the answer is one sentence", status == 200 and answer.get("summary") == "3 CS = 36 EA", answer)
    status, answer = convert(1, "pl", "cs", 2)
    check("units are matched without regard to case: 2 pallets are 80 cases", status == 200 and near(answer.get("result"), 80), (status, answer))
    status, answer = convert(2, "G", "KG", 500)
    check("a pump is sold in fractions: 500 g are 0.5 kg", status == 200 and near(answer.get("result"), 0.5), (status, answer))
    status, answer = convert(1, "EA", "CS", 5)
    check("5 each of milk are not a whole number of cases and milk is not sold in fractions", status == 400 and "unit-fraction" in problem_type(answer), (status, answer))
    status, answer = convert(1, "EA", "CS", 24)
    check("24 each of milk are 2 cases", status == 200 and near(answer.get("result"), 2), (status, answer))
    status, answer = convert(3, "EA", "CS", 1)
    check("an item that does not have the unit is refused", status == 404 and "unit-unknown" in problem_type(answer), (status, answer))
    status, answer = call("GET", "/api/itemunits/convert?item=1&from=EA")
    check("a request without the other unit and the quantity is refused", status == 400 and "unit-invalid" in problem_type(answer), (status, answer))
    status, answer = unit(1, 4, 0)
    check("a unit that holds nothing is refused", status == 400 and "unit-quantity" in problem_type(answer), (status, answer))
    status, answer = unit(3, 4, 2, True)
    check("a base unit that holds 2 is refused", status == 400 and "unit-base-quantity" in problem_type(answer), (status, answer))
    status, answer = unit(1, 2, 6)
    check("an item has a unit once", status == 409 and "unit-taken" in problem_type(answer), (status, answer))
    status, answer = unit(1, 4, 1, True)
    check("an item has one base unit", status == 409 and "unit-base-taken" in problem_type(answer), (status, answer))
    status, answer = unit(3, 2, 6)
    check("a new pack level is saved", status == 201, (status, answer))
    created = answer.get("itemUnitId") if status == 201 else None
    status, answer = convert(3, "CS", "EA", 2)
    check("the new pack level converts: 2 cases of the hose are 12 each", status == 200 and near(answer.get("result"), 12), (status, answer))
    if created is not None:
        status, answer = call("PUT", f"/api/itemunits/{created}", {"itemUnitId": created, "itemId": 3, "unitOfMeasureId": 2, "baseQuantity": 0, "isBase": False, "isSalesDefault": False, "isPurchaseDefault": False})
        check("a change to a quantity of nothing is refused", status == 400 and "unit-quantity" in problem_type(answer), (status, answer))
        status, answer = call("PUT", f"/api/itemunits/{created}", {"itemUnitId": created, "itemId": 3, "unitOfMeasureId": 2, "baseQuantity": 10, "isBase": False, "isSalesDefault": True, "isPurchaseDefault": False})
        check("a change that keeps the rules is saved", status in (200, 204), (status, answer))
        status, answer = convert(3, "CS", "EA", 1)
        check("the changed pack level converts: a case of the hose is 10 each", status == 200 and near(answer.get("result"), 10), (status, answer))
    status, answer = convert(1, "CS", "EA", 3)
    check("the answer carries the price of one of each unit: a case of milk is 24.00, an each is 2.00", status == 200 and near(answer.get("fromPrice"), 24) and near(answer.get("toPrice"), 2), (status, answer))
    status, answer = call("POST", "/api/itemunits", {"itemId": 3, "unitOfMeasureId": 3, "baseQuantity": 100, "isBase": False, "isSalesDefault": False, "isPurchaseDefault": False, "gtin": "10012345678902"})
    check("a pack GTIN that another item's pack holds is refused", status == 409 and "unit-gtin-taken" in problem_type(answer), (status, answer))
    status, answer = call("POST", "/api/itemunits", {"itemId": 3, "unitOfMeasureId": 3, "baseQuantity": 100, "isBase": False, "isSalesDefault": False, "isPurchaseDefault": False, "gtin": "00012345678905"})
    check("a pack GTIN that is an identifier of another item is refused", status == 409 and "unit-gtin-taken" in problem_type(answer), (status, answer))
    status, answer = call("POST", "/api/itemunits", {"itemId": 3, "unitOfMeasureId": 3, "baseQuantity": 100, "isBase": False, "isSalesDefault": False, "isPurchaseDefault": False, "gtin": "10099999999990"})
    check("a pack GTIN nobody holds is saved", status == 201, (status, answer))

    def order_line(item, unit_id, entered, quantity=0):
        return call("POST", "/api/orderlines", {"unitPrice": 0, "itemId": item, "unitOfMeasureId": unit_id, "unitQuantity": entered, "quantity": quantity})

    status, answer = order_line(1, 2, 3)
    check("a line of 3 cases stores 36 each", status == 201 and answer.get("quantity") == 36, (status, answer))
    line = answer.get("orderLineId") if status == 201 else None
    if line is not None:
        status, answer = call("PUT", f"/api/orderlines/{line}", {"unitPrice": 0, "orderLineId": line, "itemId": 1, "unitOfMeasureId": 2, "unitQuantity": 2, "quantity": 36})
        check("a change of the quantity in the unit is saved", status in (200, 204), (status, answer))
        status, answer = call("GET", f"/api/orderlines/{line}")
        check("the changed line stores 24 each", status == 200 and answer.get("quantity") == 24 and near(answer.get("unitQuantity"), 2), (status, answer))
    status, answer = call("POST", "/api/orderlines", {"itemId": 1, "unitOfMeasureId": 2, "unitQuantity": 1, "quantity": 0, "unitPrice": 2})
    check("a line in cases carries the price of a case: 2.00 each is 24.00 a case", status == 201 and near(answer.get("packPrice"), 24), (status, answer))
    status, answer = call("POST", "/api/orderlines", {"itemId": 1, "quantity": 3, "unitPrice": 2, "packPrice": 99})
    check("a line without a unit carries no price of a unit", status == 201 and answer.get("packPrice") is None, (status, answer))
    status, answer = order_line(1, 2, 0.01)
    check("a part of an each of an item that is sold whole is refused", status == 400 and "unit-fraction" in problem_type(answer), (status, answer))
    status, answer = order_line(2, 5, 500)
    check("half a kilogram does not fit a whole number column", status == 400 and "unit-fraction" in problem_type(answer), (status, answer))
    status, answer = order_line(3, 5, 4)
    check("a unit the item does not have is refused", status == 404 and "unit-unknown" in problem_type(answer), (status, answer))
    status, answer = call("POST", "/api/orderlines", {"unitPrice": 0, "itemId": 1, "unitOfMeasureId": 2, "quantity": 5})
    check("a unit without the quantity in it is refused", status == 400 and "unit-line-quantity" in problem_type(answer), (status, answer))
    status, answer = call("POST", "/api/orderlines", {"unitPrice": 0, "itemId": 1, "quantity": 7})
    check("a line without a unit keeps its quantity", status == 201 and answer.get("quantity") == 7, (status, answer))
    if CHAIN:
        status, answer = call("POST", "/api/orderlines", {"unitPrice": 0, "itemId": 1, "quantity": 5})
        order = answer.get("orderLineId") if status == 201 else None
        check("an order line of the milk is saved", order is not None, (status, answer))
        status, answer = call("POST", "/api/shiplines", {"orderLineId": order, "unitOfMeasureId": 2, "unitQuantity": 2, "quantity": 0})
        check("a shipped line reaches its item through its order line: 2 cases are 24 each", status == 201 and answer.get("quantity") == 24, (status, answer))
        ship = answer.get("shipLineId") if status == 201 else None
        status, answer = call("POST", "/api/shippacks", {"shipLineId": ship, "unitOfMeasureId": 2, "unitQuantity": 1, "quantity": 0})
        check("a pack content reaches its item through two lines: a case is 12 each", status == 201 and answer.get("quantity") == 12, (status, answer))
        status, answer = call("POST", "/api/shippacks", {"shipLineId": ship, "unitOfMeasureId": 4, "unitQuantity": 1, "quantity": 0})
        check("a unit the item does not have is refused through the chain", status == 404 and "unit-unknown" in problem_type(answer), (status, answer))
        status, answer = call("POST", "/api/shiplines", {"orderLineId": order, "unitOfMeasureId": 2, "unitQuantity": 0.01, "quantity": 0})
        check("a part of an each of the milk is refused through the chain", status == 400 and "unit-fraction" in problem_type(answer), (status, answer))
    if RULES:
        status, answer = order_line(3, 2, 2)
        check("the hose is ordered in fours: 2 cases are refused although the 20 each they hold are a multiple of 4", status == 400 and "order-quantity" in problem_type(answer).replace("_", "-"), (status, answer))
        status, answer = order_line(3, 2, 4)
        check("4 cases of the hose are allowed and store 40 each", status == 201 and answer.get("quantity") == 40, (status, answer))
        status, answer = call("POST", "/api/orderlines", {"unitPrice": 0, "itemId": 3, "quantity": 6})
        check("a line without a unit is still judged in each: 6 each are refused", status == 400, (status, answer))
    if FAILED:
        print(f"{len(FAILED)} failed")
        sys.exit(1)
    print("all passed")


if __name__ == "__main__":
    BASE = sys.argv[1].rstrip("/")
    main()
