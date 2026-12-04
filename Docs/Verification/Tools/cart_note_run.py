"""Plays CartItemNoteColumn, CartLineActions and CartSaveForLater against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/cart_custom.sql.

  python cart_note_run.py [--stack api,python,rust] [--port 5199] [--python <python with the generated requirements>] [--no-generate]

The buyer writes a note on a cart line (trimmed, cut to the column, an empty note clears it), a change of quantity leaves it, a visitor's note goes with the line to the customer who claims the cart
(the customer's own note stays), and a checkout copies it to the order line. The count of a cart (also a visitor's, by its session key) and Remove All of an open cart. Save for Later moves a line into the buyer's list \"Saved for later\" (made once, quantities added) and a visitor or a closed cart is refused."""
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

NAME = "NoteShop"
SETTINGS = ["CartTable=ShopCart", "CartOrderTable=ShopOrder", "CartOrderLineTable=ShopOrderLine", "AccessMode=Ef", "CartAnonymous=true", "QuickOrderCustomLines=true", "CartItemNoteColumn=Notes", "CartLineActions=true", "SavedListTables=ShopList:ShopListItem", "CartSaveForLater=true"]
CARTS = "/api/shopcarts"
COLUMN = 60


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def problem(reply, status, kind, words=""):
        return reply.status_code == status and kind in reply.text and words in reply.json().get("detail", "")

    def note_of(view):
        return next((row.get("note") for row in view["lines"] if row["product"] == 1), "no line")

    cart = client.post(f"{CARTS}/open", params={"customer": 1}).json()["id"]
    check("a line has no note at first", note_of(client.put(f"{CARTS}/{cart}/products/1", json={"quantity": 2}).json()) is None)
    written = client.put(f"{CARTS}/{cart}/products/1/note", json={"note": "  leave at the dock  "})
    check("a note is written, trimmed", written.status_code == 200 and note_of(written.json()) == "leave at the dock", written.text)
    check("the cart reads it back", note_of(client.get(f"{CARTS}/{cart}/view").json()) == "leave at the dock")
    check("a change of quantity leaves the note", note_of(client.put(f"{CARTS}/{cart}/products/1", json={"quantity": 5}).json()) == "leave at the dock")
    cut = client.put(f"{CARTS}/{cart}/products/1/note", json={"note": "x" * (COLUMN + 25)})
    check("a long note is cut to the column", cut.status_code == 200 and note_of(cut.json()) == "x" * COLUMN, cut.text)
    cleared = client.put(f"{CARTS}/{cart}/products/1/note", json={"note": "   "})
    check("an empty note clears it", cleared.status_code == 200 and note_of(cleared.json()) is None, cleared.text)
    check("a product not in the cart is 404", problem(client.put(f"{CARTS}/{cart}/products/999/note", json={"note": "x"}), 404, "cart-unknown", "not in the cart"))
    check("an unknown cart is 404", problem(client.put(f"{CARTS}/9999/products/1/note", json={"note": "x"}), 404, "cart-unknown"))

    # a visitor's note goes with the line, and the customer's own note on the same product stays
    guest = client.post(f"{CARTS}/open-anonymous").json()
    key = {"X-Cart-Session": guest["session"]}
    visit = guest["cart"]["id"]
    client.put(f"{CARTS}/{visit}/products/1", json={"quantity": 1}, headers=key).raise_for_status()
    client.put(f"{CARTS}/{visit}/products/1/note", json={"note": "from the visitor"}, headers=key).raise_for_status()
    claimed = client.post(f"{CARTS}/{visit}/claim", params={"customer": 1}, headers=key)
    check("a visitor's note goes to a customer's line that has none", claimed.status_code == 200 and note_of(claimed.json()["cart"]) == "from the visitor", claimed.text)
    second = client.post(f"{CARTS}/open-anonymous").json()
    again = {"X-Cart-Session": second["session"]}
    client.put(f"{CARTS}/{second['cart']['id']}/products/1", json={"quantity": 1}, headers=again).raise_for_status()
    client.put(f"{CARTS}/{second['cart']['id']}/products/1/note", json={"note": "second visitor"}, headers=again).raise_for_status()
    kept = client.post(f"{CARTS}/{second['cart']['id']}/claim", params={"customer": 1}, headers=again)
    check("the customer's own note stays", kept.status_code == 200 and note_of(kept.json()["cart"]) == "from the visitor", kept.text)

    bought = client.post(f"{CARTS}/{cart}/checkout")
    check("a checkout makes the order", bought.status_code == 200, bought.text)
    if bought.status_code == 200:
        order = bought.json()["order"]
        rows = [r for r in client.get("/api/shoporderlines").raise_for_status().json() if r["shopOrderId"] == order]
        check("the order line has the note", [r["notes"] for r in rows] == ["from the visitor"], rows)

    closed = client.put(f"{CARTS}/{cart}/products/1/note", json={"note": "late"})
    check("a closed cart refuses a note", closed.status_code == 409 and "cart-closed" in closed.text, closed.text)

    # the count and Remove All
    own = client.post(f"{CARTS}/open", params={"customer": 2}).json()["id"]
    check("an empty cart counts nothing", client.get(f"{CARTS}/{own}/count").json() == {"lines": 0, "quantity": 0}, client.get(f"{CARTS}/{own}/count").text)
    client.put(f"{CARTS}/{own}/products/1", json={"quantity": 3}).raise_for_status()
    client.post(f"{CARTS}/{own}/quick-order", json={"text": "Gizmo, 4"}).raise_for_status()
    counted = client.get(f"{CARTS}/{own}/count")
    check("the count has the lines and the quantity, custom lines too", counted.status_code == 200 and counted.json() == {"lines": 2, "quantity": 7}, counted.text)
    visitor = client.post(f"{CARTS}/open-anonymous").json()
    seen = {"X-Cart-Session": visitor["session"]}
    client.put(f"{CARTS}/{visitor['cart']['id']}/products/1", json={"quantity": 2}, headers=seen).raise_for_status()
    check("a visitor's cart is counted by its session key", client.get(f"{CARTS}/{visitor['cart']['id']}/count", headers=seen).json() == {"lines": 1, "quantity": 2})
    check("a visitor's cart is not counted without the key", problem(client.get(f"{CARTS}/{visitor['cart']['id']}/count"), 404, "cart-unknown"))
    check("an unknown cart is 404", problem(client.get(f"{CARTS}/9999/count"), 404, "cart-unknown"))
    emptied = client.delete(f"{CARTS}/{own}/products")
    check("Remove All empties the cart", emptied.status_code == 200 and emptied.json()["lines"] == [] and float(emptied.json()["total"]) == 0, emptied.text)
    check("and the count is nothing", client.get(f"{CARTS}/{own}/count").json() == {"lines": 0, "quantity": 0})
    check("Remove All twice is harmless", client.delete(f"{CARTS}/{own}/products").status_code == 200)
    check("Remove All of a closed cart is refused", problem(client.delete(f"{CARTS}/{cart}/products"), 409, "cart-closed"), client.delete(f"{CARTS}/{cart}/products").text)
    check("Remove All of an unknown cart is 404", problem(client.delete(f"{CARTS}/9999/products"), 404, "cart-unknown"))

    # Save for Later
    later = client.post(f"{CARTS}/open", params={"customer": 2}).json()["id"]
    client.put(f"{CARTS}/{later}/products/1", json={"quantity": 3}).raise_for_status()
    moved = client.post(f"{CARTS}/{later}/products/1/save-for-later")
    check("a line moves out of the cart", moved.status_code == 200 and moved.json()["lines"] == [], moved.text)

    def saved():
        return [(row["name"], row["lines"]) for row in client.get(f"{CARTS}/choices", params={"customer": 2}).json()["lists"]]

    check("into a list made for it", saved() == [("Saved for later", 1)], saved())
    check("a line that is no longer in the cart is 404", problem(client.post(f"{CARTS}/{later}/products/1/save-for-later"), 404, "cart-unknown", "not in the cart"))
    client.put(f"{CARTS}/{later}/products/1", json={"quantity": 4}).raise_for_status()
    client.post(f"{CARTS}/{later}/products/1/save-for-later").raise_for_status()
    check("a second save uses the same list", saved() == [("Saved for later", 1)], saved())
    back = client.post(f"{CARTS}/{later}/add-list", params={"list": client.get(f"{CARTS}/choices", params={"customer": 2}).json()["lists"][0]["id"]})
    check("the quantities were added on the list", back.status_code == 200 and [float(l["quantity"]) for l in back.json()["cart"]["lines"]] == [7.0], back.text)
    check("a visitor's cart is refused", problem(client.post(f"{CARTS}/{visitor['cart']['id']}/products/1/save-for-later", headers=seen), 400, "cart-invalid", "Sign in"))
    check("a closed cart is refused", problem(client.post(f"{CARTS}/{cart}/products/1/save-for-later"), 409, "cart-closed"))
    check("an unknown cart is 404", problem(client.post(f"{CARTS}/9999/products/1/save-for-later"), 404, "cart-unknown"))
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5199)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "cart_note_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "cart_custom.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "cart_custom", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in SETTINGS:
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
