"""Plays QuickOrderCustomLines against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/cart_custom.sql.

  python cart_custom_run.py [--stack api,python,rust] [--port 5199] [--python <python with the generated requirements>] [--no-generate]

A pasted number that names no product is kept as a custom line (manufacturer MISC, note TBD) under the pasted text, with its quantity set, so a second paste changes nothing. The buyer renames it, says
who makes it and what it is, changes its quantity or removes it. A visitor's custom line goes to the customer who claims the cart, and a checkout sends it to the order as a line with no product, a
price of nothing and a note that it needs a price."""
import argparse
import os
import sqlite3
import subprocess
import sys
import tempfile
from pathlib import Path

import httpx

from live_party_run import TOOLS
from order_quantity_run import play

NAME = "CartCustom"
SETTINGS = ["CartTable=ShopCart", "CartOrderTable=ShopOrder", "CartOrderLineTable=ShopOrderLine", "AccessMode=Ef", "CartAnonymous=true", "QuickOrderCustomLines=true"]
CARTS = "/api/shopcarts"
PASTE = "WIRE-1, 5\nBE2, 3\nbe2 x 2\na very long product name, 4\nNOQTY\nZERO, 0"
LONG = "a very long product"

# --excel (QuickOrderExcel=true): the template and the upload
EXCEL = False
LIMIT = 30000


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def problem(reply, status, kind, words=""):
        return reply.status_code == status and kind in reply.text and words in reply.json().get("detail", "")

    def shown(view):
        # the lines of the cart in name order: the stacks add the product lines and the custom lines of one paste in their own order
        return sorted(((row["number"] or row["description"], float(row["quantity"]), round(float(row["unitPrice"]), 2), (row.get("custom") or {}).get("manufacturer"), (row.get("custom") or {}).get("note")) for row in view["lines"]), key=lambda r: r[0])

    def customs(view):
        return {row["custom"]["name"]: row["custom"]["line"] for row in view["lines"] if row.get("custom")}

    cart = client.post(f"{CARTS}/open", params={"customer": 1}).json()["id"]
    pasted = client.post(f"{CARTS}/{cart}/quick-order", json={"text": PASTE})
    check("a paste is answered", pasted.status_code == 200, pasted.text)
    view = pasted.json()["cart"]
    expected = sorted([("WIRE-1", 5.0, 2.00, None, None), ("BE2", 5.0, 0.0, "MISC", "TBD"), (LONG, 4.0, 0.0, "MISC", "TBD")], key=lambda r: r[0])
    check("a number that names no product is a custom line, lines of one name added together, the name cut to the column", shown(view) == expected, shown(view))
    check("the lines without a quantity or with a zero one are answered with why", [(row["line"], row["reason"]) for row in pasted.json()["unmatched"]]
          == [(5, "No quantity found."), (6, "The quantity must be greater than zero.")], pasted.json()["unmatched"])
    check("a custom line has no product", sorted(row["product"] is None for row in view["lines"]) == [False, True, True] and all(row["product"] == 1 for row in view["lines"] if not row.get("custom")), view["lines"])
    check("pasting again changes nothing", shown(client.post(f"{CARTS}/{cart}/quick-order", json={"text": PASTE}).json()["cart"]) == expected)
    check("the total counts the priced line only", float(view["total"]) == 10.0, view["total"])

    line = customs(view)["BE2"]
    changed = client.put(f"{CARTS}/{cart}/custom/{line}", json={"name": "Arlington BE2", "manufacturer": "Arlington", "note": "box extender", "quantity": 6})
    check("a custom line is changed", changed.status_code == 200 and ("Arlington BE2", 6.0, 0.0, "Arlington", "box extender") in shown(changed.json()), changed.text)
    check("a value left out stays as it was", ("Arlington BE2", 7.0, 0.0, "Arlington", "box extender") in shown(client.put(f"{CARTS}/{cart}/custom/{line}", json={"quantity": 7}).json()))
    check("a blank name is refused", problem(client.put(f"{CARTS}/{cart}/custom/{line}", json={"name": "  "}), 400, "cart-invalid", "name"))
    check("a quantity of nothing is refused", problem(client.put(f"{CARTS}/{cart}/custom/{line}", json={"quantity": 0}), 400, "cart-invalid", "greater than zero"))
    check("an unknown line is 404", problem(client.put(f"{CARTS}/{cart}/custom/9999", json={"quantity": 1}), 404, "cart-unknown"))
    gone = client.delete(f"{CARTS}/{cart}/custom/{customs(view)[LONG]}")
    check("a custom line is removed", gone.status_code == 200 and [row[0] for row in shown(gone.json())] == ["Arlington BE2", "WIRE-1"], gone.text)
    check("removing it again is harmless", client.delete(f"{CARTS}/{cart}/custom/{customs(view)[LONG]}").status_code == 200)

    # a visitor's custom line goes to the customer who claims the cart
    guest = client.post(f"{CARTS}/open-anonymous").json()
    key = {"X-Cart-Session": guest["session"]}
    visit = guest["cart"]["id"]
    client.post(f"{CARTS}/{visit}/quick-order", json={"text": "WIRE-1, 2\nGizmo, 3"}, headers=key).raise_for_status()
    elsewhere = customs(client.get(f"{CARTS}/{visit}/view", headers=key).json())["Gizmo"]
    check("a custom line of another cart is not found", problem(client.put(f"{CARTS}/{cart}/custom/{elsewhere}", json={"quantity": 1}), 404, "cart-unknown")
          and client.delete(f"{CARTS}/{cart}/custom/{elsewhere}").status_code == 200 and "Gizmo" in customs(client.get(f"{CARTS}/{visit}/view", headers=key).json()))
    claimed = client.post(f"{CARTS}/{visit}/claim", params={"customer": 1}, headers=key)
    names = [row[0] for row in shown(claimed.json()["cart"])] if claimed.status_code == 200 else claimed.text
    check("a visitor's custom line goes to the customer's open cart", claimed.status_code == 200 and sorted(names) == ["Arlington BE2", "Gizmo", "WIRE-1"], claimed.text)
    check("and the product line is added to the customer's", ("WIRE-1", 7.0, 2.00, None, None) in shown(claimed.json()["cart"]), claimed.text)

    bought = client.post(f"{CARTS}/{cart}/checkout")
    check("a checkout makes the order", bought.status_code == 200, bought.text)
    if bought.status_code == 200:
        order = bought.json()["order"]
        rows = [r for r in client.get("/api/shoporderlines").raise_for_status().json() if r["shopOrderId"] == order]
        found = sorted((r["shopProductId"] is None, r["itemNumber"], r["description"], int(r["quantity"]), round(float(r["unitPrice"]), 2), r["customName"], r["customManufacturer"], r["customNote"]) for r in rows)
        check("the order has the product line and a custom line each that needs a price",
              found == [(False, "WIRE-1", "Wire", 7, 2.00, None, None, None), (True, "Arlington BE2", "Arlington BE2", 7, 0.0, "Arlington BE2", "Arlington", "Needs a price. box extender"),
                        (True, "Gizmo", "Gizmo", 3, 0.0, "Gizmo", "MISC", "Needs a price. TBD")], found)
        header = client.get(f"/api/shoporders/{order}").json()
        check("and its total counts the priced line only", round(float(header["total"]), 2) == 14.00, header)
    if EXCEL:
        failures += excel_checks(stack, client, check, problem, shown)
    return failures


def excel_checks(stack, client, check, problem, shown):
    import io

    from openpyxl import Workbook, load_workbook

    template = client.get(f"{CARTS}/quick-order/template")
    heads = [c.value for c in load_workbook(io.BytesIO(template.content)).active[1]] if template.status_code == 200 else None
    check("the template is a workbook with a heading row", template.status_code == 200 and "spreadsheetml" in template.headers.get("content-type", "") and heads == ["Catalog number", "Quantity"], (template.status_code, heads))

    def workbook(rows):
        book = Workbook()
        for row in rows:
            book.active.append(row)
        buffer = io.BytesIO()
        book.save(buffer)
        return buffer.getvalue()

    cart = client.post(f"{CARTS}/open", params={"customer": 2}).json()["id"]
    file = workbook([["Catalog number", "Quantity"], ["WIRE-1", 4], ["Gadget", 2], [None, 9], ["NOQTY", None]])
    sent = client.post(f"{CARTS}/{cart}/quick-order/upload", files={"file": ("order.xlsx", file, "application/octet-stream")})
    check("a filled workbook is read like the paste box", sent.status_code == 200 and shown(sent.json()["cart"]) == [("Gadget", 2.0, 0.0, "MISC", "TBD"), ("WIRE-1", 4.0, 2.0, None, None)], sent.text)
    check("a row with no quantity is answered with why", [(r["line"], r["reason"]) for r in sent.json()["unmatched"]] == [(3, "No quantity found.")], sent.json()["unmatched"])
    again = client.post(f"{CARTS}/{cart}/quick-order/upload", files={"file": ("order.xlsx", file, "application/octet-stream")})
    check("sending it again changes nothing", shown(again.json()["cart"]) == shown(sent.json()["cart"]))
    check("a workbook without a heading row is read too", shown(client.post(f"{CARTS}/{cart}/quick-order/upload", files={"file": ("a.xlsx", workbook([["WIRE-1", 9]]), "x/y")}).json()["cart"])[1][1] == 9.0)
    check("another file type is refused", problem(client.post(f"{CARTS}/{cart}/quick-order/upload", files={"file": ("order.csv", b"A,1", "text/csv")}), 400, "cart-invalid", "xlsx"))
    check("a file that is not a workbook is refused", problem(client.post(f"{CARTS}/{cart}/quick-order/upload", files={"file": ("order.xlsx", b"not a workbook", "x/y")}), 400, "cart-invalid", "not an .xlsx"))
    big = client.post(f"{CARTS}/{cart}/quick-order/upload", files={"file": ("big.xlsx", workbook([["WIRE-1", 1]]) + b"0" * LIMIT, "x/y")})
    check("a file over the limit is refused", problem(big, 400, "cart-invalid", "larger"), big.text[:200])
    check("no file is refused", client.post(f"{CARTS}/{cart}/quick-order/upload").status_code in (400, 422))
    check("an unknown cart is 404", problem(client.post(f"{CARTS}/9999/quick-order/upload", files={"file": ("order.xlsx", file, "x/y")}), 404, "cart-unknown"))
    return []


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5199)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "cart_custom_run"))
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--excel", action="store_true", help="QuickOrderExcel=true: the template and the upload")
    args = parser.parse_args()
    global EXCEL
    EXCEL = args.excel
    settings = list(SETTINGS) + (["QuickOrderExcel=true", f"QuickOrderUploadBytes={LIMIT}"] if EXCEL else [])
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "cart_custom.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "cart_custom", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in settings:
            command += ["--set", setting]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in stacks:
        db = sqlite3.connect(database)   # each stack starts on the seeded rows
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
