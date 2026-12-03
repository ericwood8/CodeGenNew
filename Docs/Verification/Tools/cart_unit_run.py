"""Plays the cart with units of measure (UnitLineTables=ShopCartItem,ShopOrderLine) against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/cart_units.sql (Schemas/cart.sql with unit tables added).

  python cart_unit_run.py [--stack api,python,rust] [--port 5199] [--python <python with the generated requirements>] [--no-generate]

A product is put in the cart in a unit of its own (the quantity is the quantity in that unit, the cart line keeps the quantity of the base unit that is priced, the unit and the quantity in it), the order
rule is judged in the unit, a unit the product does not have is refused, a quick order line may name the unit after the quantity, a checkout writes the unit on the order line, and a reorder puts it back."""
import argparse
import os
import sqlite3
import subprocess
import sys
import tempfile
from pathlib import Path

import httpx

from cart_run import CARTS, NAME, SETTINGS
from order_quantity_run import play

TOOLS = Path(__file__).resolve().parent
UNIT_SETTINGS = ["UnitTables=ShopItemUnit", "UnitLineTables=ShopCartItem,ShopOrderLine,ShopListItem"]
PASTE = "WIRE-1, 10 CS\nWIRE-1, 5 CS\nBOLT-1\t4 bx\nNUT-x2, 4 CS\nTWIN, 3\n"
MIXED = "WIRE-1, 10 CS\nWIRE-1, 10\n"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def problem(reply, status, kind, words=""):
        return reply.status_code == status and kind in reply.text and words in reply.json().get("detail", "")

    def line(view, number):
        found = [row for row in view["lines"] if row["number"] == number]
        return found[0] if found else None

    def shape(row):
        return None if row is None else (float(row["quantity"]), round(float(row["unitPrice"]), 2), row["unit"], None if row["unitQuantity"] is None else float(row["unitQuantity"]),
                                         None if row["packPrice"] is None else round(float(row["packPrice"]), 2))

    def put(cart, product, quantity, unit=None):
        body = {"quantity": quantity}
        if unit is not None:
            body["unit"] = unit
        return client.put(f"{CARTS}/{cart}/products/{product}", json=body)

    cart = client.post(f"{CARTS}/open", params={"customer": 1}).raise_for_status().json()["id"]
    cases = put(cart, 1, 10, "CS")
    check("a product is put in the cart in cases", cases.status_code == 200 and shape(line(cases.json(), "WIRE-1")) == (120.0, 2.0, "CS", 10.0, 24.0), cases.text)
    check("the line total is the base quantity at its price", abs(float(cases.json()["total"]) - 240) < 0.001, cases.text)
    check("sending it again changes nothing", shape(line(put(cart, 1, 10, "CS").json(), "WIRE-1")) == (120.0, 2.0, "CS", 10.0, 24.0))
    check("a unit code of another casing is the same unit", shape(line(put(cart, 1, 10, "cs").json(), "WIRE-1")) == (120.0, 2.0, "CS", 10.0, 24.0))
    check("the order rule is judged in the unit", problem(put(cart, 1, 2, "CS"), 400, "cart-invalid", "Min 10"), put(cart, 1, 2, "CS").text)
    check("and the line keeps its quantity", shape(line(client.get(f"{CARTS}/{cart}/view").json(), "WIRE-1")) == (120.0, 2.0, "CS", 10.0, 24.0))
    check("a unit the product does not have is refused", problem(put(cart, 3, 4, "CS"), 400, "cart-invalid", "does not have that unit"), put(cart, 3, 4, "CS").text)
    check("and so is a code that is no unit", problem(put(cart, 1, 10, "ZZ"), 400, "cart-invalid", "does not have that unit"))
    check("a part of a unit that is not a whole number of the base unit is refused", problem(put(cart, 2, 1.5, "BX"), 400, "cart-invalid", "whole number"), put(cart, 2, 1.5, "BX").text)
    boxes = put(cart, 2, 4, "BX")
    check("the price break is read at the quantity of the base unit", boxes.status_code == 200 and shape(line(boxes.json(), "BOLT-1")) == (100.0, 0.30, "BX", 4.0, 7.5), boxes.text)
    plain = put(cart, 1, 15)
    check("a quantity with no unit is the base unit and clears the unit", plain.status_code == 200 and shape(line(plain.json(), "WIRE-1")) == (15.0, 2.0, None, None, None), plain.text)
    check("zero in a unit is refused", problem(put(cart, 1, 0, "CS"), 400, "cart-invalid"))
    client.delete(f"{CARTS}/{cart}/products/1")
    client.delete(f"{CARTS}/{cart}/products/2")

    pasted = client.post(f"{CARTS}/{cart}/quick-order", json={"text": PASTE})
    check("a paste may name the unit after the quantity", pasted.status_code == 200, pasted.text)
    if pasted.status_code == 200:
        view = pasted.json()["cart"]
        check("lines of one product in one unit are added together", shape(line(view, "WIRE-1")) == (180.0, 2.0, "CS", 15.0, 24.0), view)
        check("a unit of another casing is understood", shape(line(view, "BOLT-1")) == (100.0, 0.30, "BX", 4.0, 7.5), view)
        missed = [(row["line"], row["reason"]) for row in pasted.json()["unmatched"]]
        check("a unit the product does not have is answered for its line", missed == [(4, "The item does not have that unit."), (5, "More than one product has this number.")], missed)
    client.delete(f"{CARTS}/{cart}/products/1")
    mixed = client.post(f"{CARTS}/{cart}/quick-order", json={"text": MIXED})
    check("lines of one product in different units are refused", mixed.status_code == 200 and [row["line"] for row in mixed.json()["unmatched"]] == [1, 2]
          and "two different units" in mixed.json()["unmatched"][0]["reason"] and line(mixed.json()["cart"], "WIRE-1") is None, mixed.text)
    put(cart, 1, 10, "CS").raise_for_status()

    def receive(product, quantity):
        answer = client.post("/api/shopstockledgers/receive", json={"item": product, "quantity": quantity})
        assert answer.is_success, answer.text

    receive(1, 1000)
    receive(2, 1000)
    bought = client.post(f"{CARTS}/{cart}/checkout")
    check("checkout makes the order", bought.status_code == 200, bought.text)
    if bought.status_code == 200:
        order = bought.json()["order"]
        rows = sorted((r for r in client.get("/api/shoporderlines").raise_for_status().json() if r["shopOrderId"] == order), key=lambda r: r["shopProductId"])
        written = [(r["shopProductId"], int(r["quantity"]), r["shopUnitOfMeasureId"], None if r["unitQuantity"] is None else float(r["unitQuantity"]), None if r["packPrice"] is None else round(float(r["packPrice"]), 2)) for r in rows]
        check("the order line keeps the unit and the quantity in it", written == [(1, 120, 2, 10.0, 24.0), (2, 100, 3, 4.0, 7.5)], written)
        holds = {h["shopProductId"]: h["quantity"] for h in client.get("/api/shopstockreservations").raise_for_status().json()}
        check("the stock held is the base quantity", holds == {1: 120, 2: 100}, holds)
        again = client.post(f"{CARTS}/open", params={"customer": 1}).raise_for_status().json()["id"]
        back = client.post(f"{CARTS}/{again}/reorder", params={"order": order})
        check("an earlier order puts its units back in the cart", back.status_code == 200 and shape(line(back.json()["cart"], "WIRE-1")) == (120.0, 2.0, "CS", 10.0, 24.0)
              and shape(line(back.json()["cart"], "BOLT-1")) == (100.0, 0.30, "BX", 4.0, 7.5), back.text)
        base_order = client.post(f"{CARTS}/{again}/reorder", params={"order": 1})
        check("and an order of lines with no unit puts the base quantity", base_order.status_code == 200 and shape(line(base_order.json()["cart"], "NUT-x2")) == (4.0, 0.25, None, None, None), base_order.text)

    # a saved list whose lines state a unit puts them in the cart in that unit
    third = client.post(f"{CARTS}/open", params={"customer": 1}).raise_for_status().json()["id"]
    added = client.post(f"{CARTS}/{third}/add-list", params={"list": 3})
    check("a saved list puts its lines in the cart in their units", added.status_code == 200 and shape(line(added.json()["cart"], "WIRE-1")) == (120.0, 2.0, "CS", 10.0, 24.0)
          and shape(line(added.json()["cart"], "BOLT-1")) == (100.0, 0.30, "BX", 4.0, 7.5) and shape(line(added.json()["cart"], "NUT-x2")) == (8.0, 0.25, None, None, None), added.text)

    # a changed price reaches the pack price, and a visitor's cart keeps its units when it is taken by a customer
    other = client.post(f"{CARTS}/open", params={"customer": 2}).raise_for_status().json()["id"]
    put(other, 1, 10, "CS").raise_for_status()
    product = client.get("/api/shopproducts/1").raise_for_status().json()
    client.put("/api/shopproducts/1", json={**product, "listPrice": 3.00}).raise_for_status()
    stopped = client.post(f"{CARTS}/{other}/checkout")
    check("a changed price stops the checkout", problem(stopped, 409, "cart-price-changed"), stopped.text)
    check("and the cart holds the pack price at today's price", shape(line(client.get(f"{CARTS}/{other}/view").json(), "WIRE-1")) == (120.0, 3.0, "CS", 10.0, 36.0))
    client.put("/api/shopproducts/1", json=product).raise_for_status()
    put(other, 1, 10, "CS").raise_for_status()

    def visit(product_id, quantity, unit=None):
        guest = client.post(f"{CARTS}/open-anonymous").raise_for_status().json()
        key = {"X-Cart-Session": guest["session"]}
        body = {"quantity": quantity}
        if unit is not None:
            body["unit"] = unit
        client.put(f"{CARTS}/{guest['cart']['id']}/products/{product_id}", json=body, headers=key).raise_for_status()
        return client.post(f"{CARTS}/{guest['cart']['id']}/claim", params={"customer": 2}, headers=key)

    merged = visit(1, 10, "CS")
    check("a visitor's line in the same unit is added in that unit", merged.status_code == 200 and shape(line(merged.json()["cart"], "WIRE-1")) == (240.0, 2.0, "CS", 20.0, 24.0), merged.text)
    carried = visit(2, 4, "BX")
    check("a visitor's line of a product the cart lacks keeps its unit", carried.status_code == 200 and shape(line(carried.json()["cart"], "BOLT-1")) == (100.0, 0.30, "BX", 4.0, 7.5), carried.text)
    mixed_claim = visit(1, 15)
    check("lines in different units are added in the base unit", mixed_claim.status_code == 200 and shape(line(mixed_claim.json()["cart"], "WIRE-1")) == (255.0, 2.0, None, None, None), mixed_claim.text)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5199)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "cart_unit_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "cart_units.sql").read_text(encoding="utf-8")
    settings = SETTINGS + UNIT_SETTINGS
    if not args.no_generate:
        work.mkdir(parents=True, exist_ok=True)
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "cart_units", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in settings:
            command += ["--set", setting]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in stacks:
        db = sqlite3.connect(database)
        db.execute("PRAGMA foreign_keys = OFF")
        for (table,) in db.execute("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'").fetchall():
            db.execute(f'DROP TABLE "{table}"')
        db.executescript(schema)
        db.commit()
        db.close()
        failed = play(stack, work / "out", args.port, args.python, os.environ, checks) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
