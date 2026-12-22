"""Plays the cart (CartTable, CartOrderTable, SavedListTables) against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/cart.sql.

  python cart_run.py [--stack api,python,rust] [--port 5198] [--python <python with the generated requirements>] [--no-generate]
  python cart_run.py mssql --host <server> --db InvoiceSystem_test --stack api,python
  python cart_run.py pg --host localhost --db <database> --user <login>        (password in PGPASSWORD)
  python cart_run.py mysql --host 127.0.0.1 --db <database> --user <login>     (password in MYSQL_PWD)

A live database gets the tables of Schemas/cart_sqlserver.sql (a cartplay schema, Windows authentication), cart_postgres.sql or cart_mysql.sql, dropped and made again for each stack. Rust does not read SQL Server.

Opens a customer's cart, sets and removes products at today's price (price list, else the product), pastes a quick order, puts an earlier order and a saved list back, checks out (first refused
after a price change, then for short stock), holds the stock, expires an old cart into the archive and gives visitor carts to a customer. Every route that fills the cart sets a quantity, so each request is also sent twice."""
import argparse
import os
import shutil
import sqlite3
import subprocess
import sys
import tempfile
from pathlib import Path

import httpx

from common import cli_dir, cli_exe, home, run
from live_inbound_run import KINDS, PASSWORDS, STACKS
from live_party_run import TOOLS
from manufacturer_tenant_run import database_environment
from order_quantity_run import play

NAME = "CartShop"
STATUS_KEY = False
ORDER_NUMBER = False
SHIP_METHOD = False
TABLES = "ShopBuyer,ShopProduct,ShopPriceList,ShopPrice,ShopOrder,ShopOrderLine,ShopCart,ShopCartItem,ShopList,ShopListItem,ShopStockLevel,ShopStockLedger,ShopStockReservation,ShopCartArchive,ShopCartItemArchive"
SETTINGS = ["CartTable=ShopCart", "CartOrderTable=ShopOrder", "CartOrderLineTable=ShopOrderLine", "SavedListTables=ShopList:ShopListItem", "OrderQuantityTables=ShopCartItem,ShopOrderLine",
            "PriceListTables=ShopPrice:ShopPriceListId:ShopProductId:MinQuantity:UnitPrice:ShopPriceList", "AccessMode=Ef", "CartExpiryDays=30",
            "StockTables=ShopStockLevel:ShopProductId", "CartAnonymous=true", "CartHoldDays=3",
            "CartCommitStatus=shipped", "CartReleaseStatus=cancelled"]
CARTS = "/api/shopcarts"

# --placed: the stock is kept for each product and location, and a checkout takes it from the locations with the most
PLACES = (1, 2)
PLACED = False

# --choices (QuickOrderChoices=true): a line whose number names more than one product is answered with the candidates
CHOICES = False


def placed_schema(schema):
    """cart.sql with its stock tables kept per location, and two locations."""
    column = "\n    ShopStockPlaceId INTEGER NOT NULL REFERENCES ShopStockPlace (ShopStockPlaceId),"
    schema = schema.replace("CREATE TABLE ShopStockLevel (", "CREATE TABLE ShopStockPlace (\n    ShopStockPlaceId INTEGER PRIMARY KEY AUTOINCREMENT,\n    Name VARCHAR(40) NOT NULL\n);\n"
                            "INSERT INTO ShopStockPlace (Name) VALUES ('North'), ('South');\nCREATE TABLE ShopStockLevel (", 1)
    for table in ("ShopStockLevel", "ShopStockLedger", "ShopStockReservation"):
        head = f"CREATE TABLE {table} (\n    {table}Id INTEGER PRIMARY KEY AUTOINCREMENT,"
        assert head in schema, table
        schema = schema.replace(head, head + column, 1)
    level = "ShopProductId INTEGER NOT NULL UNIQUE REFERENCES ShopProduct (ShopProductId),"
    assert level in schema
    schema = schema.replace(level, "ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),", 1)
    return schema.replace("    ReorderLevel INTEGER NOT NULL DEFAULT 0\n);", "    ReorderLevel INTEGER NOT NULL DEFAULT 0,\n    UNIQUE (ShopProductId, ShopStockPlaceId)\n);", 1)

PASTE = "WIRE-1, 15\n111\tx\nbolt-1 x 100\n\nNOPE,1\nTWIN, 2\nNUT-x2 x4\nNOPRICE,1\nWIRE-1, 5\njust words"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:400])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def row(table, key):
        return client.get(f"/api/{table}/{key}").raise_for_status().json()

    def change(table, key, **values):
        client.put(f"/api/{table}/{key}", json={**row(table, key), **values}).raise_for_status()

    def lines(view):
        return {row["number"] + "/" + str(row["product"]): (float(row["quantity"]), round(float(row["unitPrice"]), 2)) for row in view["lines"]}

    def problem(reply, status, kind, words=""):
        return reply.status_code == status and kind in reply.text and words in reply.json().get("detail", "")

    opened = client.post(f"{CARTS}/open", params={"customer": 1})
    check("a cart is opened", opened.status_code == 200 and opened.json()["lines"] == [], opened.text)
    cart = opened.json()["id"]
    def choose_ship(cart_id):
        if SHIP_METHOD:
            client.put(f"{CARTS}/{cart_id}/needs", json={"field": "shopShipMethodId", "value": 2}).raise_for_status()
    if SHIP_METHOD:
        listed = client.get(f"{CARTS}/{cart}/needs")
        check("the cart lists the choice the order needs, with its options", listed.status_code == 200 and [(n["field"], n["value"], [o["name"] for o in n["options"]]) for n in listed.json()] == [("shopShipMethodId", None, ["Delivery", "Pickup from the store (will call)"])], listed.text)
        check("a key the lookup does not hold is refused", client.put(f"{CARTS}/{cart}/needs", json={"field": "shopShipMethodId", "value": 99}).status_code == 400)
        check("a field that is not a choice is refused", client.put(f"{CARTS}/{cart}/needs", json={"field": "status", "value": 1}).status_code == 400)
        refused_ship = client.post(f"{CARTS}/{cart}/checkout")
        check("checkout names the missing choice", refused_ship.status_code == 400 or refused_ship.status_code == 409, refused_ship.text)
        chosen = client.put(f"{CARTS}/{cart}/needs", json={"field": "shopShipMethodId", "value": 2})
        check("a choice is saved and answered", chosen.status_code == 200 and chosen.json()[0]["value"] == 2, chosen.text)
    check("and the same one is answered again", client.post(f"{CARTS}/open", params={"customer": 1}).json()["id"] == cart)
    check("an unknown customer is 404", problem(client.post(f"{CARTS}/open", params={"customer": 99}), 404, "cart-unknown"))
    check("no customer is 400", problem(client.post(f"{CARTS}/open"), 400, "cart-invalid"))

    def put(product, quantity, to=None):
        return client.put(f"{CARTS}/{to or cart}/products/{product}", json={"quantity": quantity})

    first = put(1, 10)
    check("a product is added at its list price", first.status_code == 200 and lines(first.json()) == {"WIRE-1/1": (10, 2.00)}, first.text)
    check("sending it again changes nothing", lines(put(1, 10).json()) == {"WIRE-1/1": (10, 2.00)})
    check("a new quantity replaces the old", lines(put(1, 15).json()) == {"WIRE-1/1": (15, 2.00)} and float(put(1, 15).json()["total"]) == 30)
    check("the order rule is followed", problem(put(1, 12), 400, "cart-invalid", "Min 10, multiples of 5"), put(1, 12).text)
    check("and the line keeps its quantity", lines(client.get(f"{CARTS}/{cart}/view").json()) == {"WIRE-1/1": (15, 2.00)})
    check("zero is refused", problem(put(1, 0), 400, "cart-invalid"))
    check("a part of a unit is refused", problem(put(2, 1.5), 400, "cart-invalid", "whole number"))
    check("an unknown product is 404", problem(put(999, 1), 404, "cart-unknown"))
    check("a product without a price is refused", problem(put(4, 1), 400, "cart-invalid", "no price"))
    check("the price list comes before the list price, by quantity break", lines(put(2, 5).json())["BOLT-1/2"] == (5, 0.40) and lines(put(2, 100).json())["BOLT-1/2"] == (100, 0.30))
    removed = client.delete(f"{CARTS}/{cart}/products/2")
    check("a product is removed", removed.status_code == 200 and "BOLT-1/2" not in lines(removed.json()), removed.text)
    check("removing it again is harmless", client.delete(f"{CARTS}/{cart}/products/2").status_code == 200)

    pasted = client.post(f"{CARTS}/{cart}/quick-order", json={"text": PASTE})
    check("a paste is answered", pasted.status_code == 200, pasted.text)
    expected = {"WIRE-1/1": (20, 2.00), "BOLT-1/2": (100, 0.30), "NUT-x2/3": (4, 0.25)}
    check("matched lines are set, lines of one product added together", lines(pasted.json()["cart"]) == expected, pasted.json()["cart"])
    missed = [(row["line"], row["reason"]) for row in pasted.json()["unmatched"]]
    check("every other line is answered with why", missed == [(2, "No quantity found."), (5, "No product has this number."), (6, "More than one product has this number."), (8, "There is no price for this product."), (10, "No quantity found.")], missed)
    if CHOICES:
        held = {row["line"]: row.get("choices") for row in pasted.json()["unmatched"]}
        twins = held.get(6) or []
        check("a held line lists its candidates", [(c["product"], c["number"], c["description"]) for c in twins] == [(5, "TWIN", "Twin one"), (6, "TWIN", "Twin two")], twins)
        check("only a held line has candidates", [line for line, found in held.items() if found] == [6], held)
        check("a held line is not in the cart", all(line["number"] != "TWIN" for line in pasted.json()["cart"]["lines"]))
    check("pasting again changes nothing", lines(client.post(f"{CARTS}/{cart}/quick-order", json={"text": PASTE}).json()["cart"]) == expected)
    zero = client.post(f"{CARTS}/{cart}/quick-order", json={"text": "BOLT-1,0"}).json()
    check("a pasted line of quantity zero is answered, not dropped", [(u["line"], u["reason"]) for u in zero["unmatched"]] == [(1, "The quantity must be more than zero.")], zero)
    check("too many lines are refused", problem(client.post(f"{CARTS}/{cart}/quick-order", json={"text": "BOLT-1,1\n" * 501}), 400, "cart-invalid"))

    for product in (1, 2, 3):
        client.delete(f"{CARTS}/{cart}/products/{product}")
    again = client.post(f"{CARTS}/{cart}/reorder", params={"order": 1})
    check("an earlier order is put back at today's price", again.status_code == 200 and lines(again.json()["cart"]) == {"WIRE-1/1": (20, 2.00), "NUT-x2/3": (4, 0.25)}, again.text)
    check("a line that cannot be added is answered", [row["text"] for row in again.json()["unmatched"]] == ["NOPRICE"], again.json()["unmatched"])
    check("another customer's order is 404", problem(client.post(f"{CARTS}/{cart}/reorder", params={"order": 2}), 404, "cart-unknown"))
    listed = client.post(f"{CARTS}/{cart}/add-list", params={"list": 1})
    check("a saved list is put in the cart", listed.status_code == 200 and lines(listed.json()["cart"]) == {"WIRE-1/1": (20, 2.00), "NUT-x2/3": (8, 0.25), "BOLT-1/2": (100, 0.30)}, listed.text)
    check("another customer's list is 404", problem(client.post(f"{CARTS}/{cart}/add-list", params={"list": 2}), 404, "cart-unknown"))
    choices = client.get(f"{CARTS}/choices", params={"customer": 1}).json()
    if ORDER_NUMBER:
        check("an order is listed by its number", [row.get("number") for row in choices["orders"]] == ["W100001"], choices)
    check("the orders and lists of the customer are named", [row["id"] for row in choices["orders"]] == [1] and [(row["name"], row["lines"]) for row in choices["lists"]] == [("Restock", 2)], choices)

    change("shopproducts", 1, listPrice=3.00)
    choose_ship(cart)
    refused = client.post(f"{CARTS}/{cart}/checkout")
    check("a changed price stops the first checkout", problem(refused, 409, "cart-price-changed"), refused.text)
    check("and the cart now holds today's price", lines(client.get(f"{CARTS}/{cart}/view").json())["WIRE-1/1"] == (20, 3.00))
    def receive(product, quantity):
        # per location half goes to each, so a line of the order needs both
        parts = [(PLACES[0], quantity // 2), (PLACES[1], quantity - quantity // 2)] if PLACED else [(None, quantity)]
        for place, part in parts:
            body = {"item": product, "quantity": part, **({} if place is None else {"location": place})}
            answer = client.post("/api/shopstockledgers/receive", json=body)
            assert answer.is_success, (body, answer.text)

    def stock(product):
        levels = [client.get("/api/shopstockledgers/available", params={"item": product, **({} if place is None else {"location": place})}).raise_for_status().json()
                  for place in (PLACES if PLACED else (None,))]
        return {key: sum(level[key] for level in levels) for key in ("onHand", "reserved", "available")}

    receive(1, 20)
    receive(2, 99)
    short = client.post(f"{CARTS}/{cart}/checkout")
    check("checkout is refused when stock is short, naming the products", problem(short, 409, "cart-short-stock", "BOLT-1") and "NUT-x2" in short.text and "WIRE-1" not in short.text, short.text)
    check("and holds nothing", stock(1)["reserved"] == 0 and client.get(f"{CARTS}/{cart}/view").json()["status"] == "open", stock(1))
    receive(2, 11)
    receive(3, 8)
    bought = client.post(f"{CARTS}/{cart}/checkout")
    check("the second checkout makes the order", bought.status_code == 200, bought.text)
    if bought.status_code == 200:
        order = bought.json()["order"]
        if ORDER_NUMBER:
            check("checkout answers the number of the order", bought.json().get("number") == f"W{100000 + order}", bought.text)
        header = row("shoporders", order)
        check("the order is placed with its total", (header["shopBuyerId"], header["status"], header["currencyCode"].strip(), bool(header["placedOn"]), round(float(header["total"]), 2)) == (1, "placed", "USD", True, 92.00), header)
        rows = sorted((r for r in client.get("/api/shoporderlines").raise_for_status().json() if r["shopOrderId"] == order), key=lambda r: r["shopProductId"])
        copied = [(r["itemNumber"], r["description"], int(r["quantity"]), round(float(r["unitPrice"]), 2)) for r in rows]
        check("and its lines copy the product", copied == [("WIRE-1", "Wire", 20, 3.00), ("BOLT-1", "Bolt", 100, 0.30), ("NUT-x2", "Nut", 8, 0.25)], copied)
        check("the stock of each product is held for the order", [(stock(p)["reserved"], stock(p)["available"]) for p in (1, 2, 3)] == [(20, 0), (100, 10), (8, 0)], [stock(p) for p in (1, 2, 3)])
        holds = client.get("/api/shopstockreservations").raise_for_status().json()
        check("with the order named on each hold", sorted(h["reference"] for h in holds) == [f"order {order}"] * (6 if PLACED else 3), holds)
        if PLACED:
            split = {p: sorted((h["shopStockPlaceId"], h["quantity"]) for h in holds if h["shopProductId"] == p) for p in (1, 2, 3)}
            check("a line is taken from the location with the most and the rest from the next", split == {1: [(1, 10), (2, 10)], 2: [(1, 44), (2, 56)], 3: [(1, 4), (2, 4)]}, split)
            view = client.get(f"{CARTS}/{cart}/view").json()
            check("and the cart shows what an item has over its locations", [line["available"] for line in view["lines"] if line["product"] == 2] == [10], view)
        made = row("shopcarts", cart)
        check("the cart is converted and names the order", (made["shopCartStatusId"] if STATUS_KEY else made["status"], made["shopOrderId"]) == (2 if STATUS_KEY else "converted", order), made)
    check("a converted cart takes nothing more", problem(put(1, 10), 409, "cart-closed") and problem(client.post(f"{CARTS}/{cart}/checkout"), 409, "cart-closed"))
    fresh = client.post(f"{CARTS}/open", params={"customer": 1}).json()["id"]
    check("the next open makes a new cart", fresh != cart)
    check("an empty cart is not checked out", problem(client.post(f"{CARTS}/{fresh}/checkout"), 400, "cart-empty"))
    check("an unknown cart is 404", problem(client.get(f"{CARTS}/999/view"), 404, "cart-unknown"))
    change("shopcarts", fresh, lastTouchedOn="2000-01-01T00:00:00")
    aged = client.post(f"{CARTS}/expire")
    check("a cart nobody touched is abandoned", aged.status_code == 200 and aged.json()["abandoned"] == 1, aged.text)
    archived = client.get(f"/api/shopcartarchives/{fresh}")
    check("and moved to the archive", aged.json().get("archived") == 1 and client.get(f"/api/shopcarts/{fresh}").status_code == 404 and archived.status_code == 200 and (archived.json()["shopCartStatusId"] == 3 if STATUS_KEY else archived.json()["status"] == "abandoned"), (aged.text, archived.text))

    # a visitor's cart, known by its session key
    offered = client.get(f"{CARTS}/catalog", params={"search": "wire"})
    check("a visitor searches the catalog", offered.status_code == 200 and [(r["product"], r["number"], round(float(r["price"]), 2)) for r in offered.json()] == [(1, "WIRE-1", 3.00)], offered.text)
    check("and no search lists the products", len(client.get(f"{CARTS}/catalog").json()) >= 3)
    guest = client.post(f"{CARTS}/open-anonymous")
    check("a visitor gets a cart and a key", guest.status_code == 200 and len(guest.json()["session"]) == 64 and guest.json()["cart"]["customer"] is None, guest.text)
    key, visit = {"X-Cart-Session": guest.json()["session"]}, guest.json()["cart"]["id"]
    check("the stored key is a hash", row("shopcarts", visit)["sessionKey"] not in (None, key["X-Cart-Session"]), row("shopcarts", visit))
    check("without the key the cart is not found", problem(client.get(f"{CARTS}/{visit}/view"), 404, "cart-unknown")
          and problem(client.get(f"{CARTS}/{visit}/view", headers={"X-Cart-Session": "0" * 64}), 404, "cart-unknown")
          and problem(put(1, 10, visit), 404, "cart-unknown"))
    filled = client.put(f"{CARTS}/{visit}/products/3", json={"quantity": 4}, headers=key)
    check("with the key it is filled", filled.status_code == 200 and lines(filled.json()) == {"NUT-x2/3": (4, 0.25)}, filled.text)
    check("a visitor does not check out", problem(client.post(f"{CARTS}/{visit}/checkout", headers=key), 400, "cart-invalid"))
    claimed = client.post(f"{CARTS}/{visit}/claim", params={"customer": 2}, headers=key)
    check("a customer takes the visitor's cart", claimed.status_code == 200 and claimed.json()["cart"]["id"] == visit and claimed.json()["cart"]["customer"] == 2, claimed.text)
    check("and the key no longer matters", client.get(f"{CARTS}/{visit}/view").status_code == 200)
    second = client.post(f"{CARTS}/open-anonymous").json()
    other = {"X-Cart-Session": second["session"]}
    client.put(f"{CARTS}/{second['cart']['id']}/products/3", json={"quantity": 2}, headers=other).raise_for_status()
    client.put(f"{CARTS}/{second['cart']['id']}/products/2", json={"quantity": 5}, headers=other).raise_for_status()
    merged = client.post(f"{CARTS}/{second['cart']['id']}/claim", params={"customer": 2}, headers=other)
    check("a second visit is added to the open cart", merged.status_code == 200 and merged.json()["cart"]["id"] == visit and {k: v[0] for k, v in lines(merged.json()["cart"]).items()} == {"NUT-x2/3": 6, "BOLT-1/2": 5}, merged.text)
    check("and the visitor's cart is closed", (row("shopcarts", second["cart"]["id"])["shopCartStatusId"] == 3 if STATUS_KEY else row("shopcarts", second["cart"]["id"])["status"] == "abandoned"))

    # the status of an order settles the stock held for it
    if bought.status_code == 200:
        change("shoporders", order, status="shipped")
        check("a shipped order's holds are committed: the stock leaves", [(stock(p)["onHand"], stock(p)["reserved"]) for p in (1, 2, 3)] == [(0, 0), (10, 0), (0, 0)], [stock(p) for p in (1, 2, 3)])
        receive(3, 10)
        again = client.post(f"{CARTS}/open", params={"customer": 1}).json()["id"]
        choose_ship(again)
        put(3, 4, again).raise_for_status()
        second_order = client.post(f"{CARTS}/{again}/checkout").raise_for_status().json()["order"]
        check("a new order holds its stock", (stock(3)["onHand"], stock(3)["reserved"]) == (10, 4), stock(3))
        change("shoporders", second_order, status="cancelled")
        check("a cancelled order's holds are released", (stock(3)["onHand"], stock(3)["reserved"]) == (10, 0), stock(3))
        settled = client.post(f"{CARTS}/expire")
        check("and the expiry finds nothing left to settle", settled.json().get("settled") == 0, settled.text)
    return failures


def load(args):
    """Drops and makes the tables of the live database again."""
    schemas = TOOLS / "Schemas"
    if args.kind == "mssql":
        command = ["sqlcmd", "-S", args.host, "-d", args.db, "-E", "-C", "-b", "-I", "-i", str(schemas / "cart_sqlserver.sql")]
    elif args.kind == "pg":
        command = [shutil.which("psql") or r"C:\Program Files\PostgreSQL\18\bin\psql.exe", "-h", args.host, "-U", args.user, "-d", args.db, "-q", "-v", "ON_ERROR_STOP=1", "-f", str(schemas / "cart_postgres.sql")]
    else:
        command = [shutil.which("mysql") or r"C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe", "-h", args.host, "-u", args.user, args.db, "-e", "source " + (schemas / "cart_mysql.sql").as_posix()]
    result = subprocess.run(command, capture_output=True, text=True)
    if result.returncode != 0:
        raise SystemExit("the tables could not be made: " + (result.stderr or result.stdout)[-1500:])


def live(args, stacks):
    password = os.environ.get(PASSWORDS.get(args.kind, ""), "")
    cli = cli_dir(args.cli_dir)
    name = "LiveCart" + args.kind.title()
    work = Path(tempfile.gettempdir()) / f"live_cart_{args.kind}"
    if args.kind == "mssql" and "rust" in stacks:
        print("rust: the generator refuses Rust over SQL Server (sqlx cannot read it)")
        stacks.remove("rust")
    load(args)
    settings = {"ProjectName": name, "Stacks": ",".join(STACKS[s] for s in stacks), "EnumTables": "none", "DatabaseProvider": KINDS[args.kind], "DatabaseName": args.db, "OnlyTables": TABLES}
    settings.update(item.split("=", 1) for item in SETTINGS)
    if args.kind != "mssql":
        settings["DatabaseUser"] = args.user or ""
    if args.kind == "mysql":
        settings["NamingStyle"] = "Pascal"
    shutil.rmtree(work, ignore_errors=True)
    connect = ["--provider", KINDS[args.kind], "-S", args.host, "-d", args.db]
    connect += ["-E", "--schema", "cartplay"] if args.kind == "mssql" else ["-U", args.user or ""] + (["-P", password] if password else [])
    projects = home(cli) / "Projects"
    projects.mkdir(parents=True, exist_ok=True)
    config = projects / f"{name}.config"
    config.write_text("".join(f"{k}={v}\n" for k, v in settings.items()), encoding="utf-8")
    try:
        result = run([cli_exe(cli), "generate", *connect, "--project", name, "-o", work, "--essentials", "--force"])
    finally:
        config.unlink(missing_ok=True)
    output = (result.stdout + result.stderr).replace(password, "***") if password else result.stdout + result.stderr
    print((result.stdout.strip().splitlines() or [""])[-1])
    print("\n".join(line.strip() for line in output.splitlines() if line.strip().startswith(("Error", "Warning")))[:1500])
    if result.returncode != 0:
        print(output[-1500:])
        return 1
    failed = False
    for stack in stacks:
        load(args)
        failed = play(stack, work, args.port, args.python, database_environment(args, stack, password), checks) or failed
    print("output:", work)
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


def status_key_schema(schema):
    """cart.sql with the cart's status held as a key to a ShopCartStatus lookup, as the archive keeps it too."""
    lookup = ("CREATE TABLE ShopCartStatus (\n    ShopCartStatusId INTEGER PRIMARY KEY AUTOINCREMENT,\n    Code VARCHAR(20) NOT NULL,\n    Name VARCHAR(40) NOT NULL\n);\n"
              "INSERT INTO ShopCartStatus (Code, Name) VALUES ('OPEN', 'Open'), ('CONVERTED', 'Converted'), ('ABANDONED', 'Abandoned');\n")
    schema = schema.replace("CREATE TABLE ShopCart (", lookup + "CREATE TABLE ShopCart (", 1)
    schema = schema.replace("    Status VARCHAR(12) NOT NULL DEFAULT 'open',", "    ShopCartStatusId INTEGER NOT NULL DEFAULT 1 REFERENCES ShopCartStatus (ShopCartStatusId),", 1)
    return schema.replace("    CurrencyCode CHAR(3) NOT NULL,\n    Status VARCHAR(12) NOT NULL,", "    CurrencyCode CHAR(3) NOT NULL,\n    ShopCartStatusId INTEGER NOT NULL,", 1)


def order_number_schema(schema):
    """cart.sql with a text OrderNumber on the order that the database fills after the insert, as a sequence would."""
    schema = schema.replace("    Total DECIMAL(12,2) NOT NULL DEFAULT 0\n);\nCREATE TABLE ShopOrderLine", "    Total DECIMAL(12,2) NOT NULL DEFAULT 0,\n    OrderNumber VARCHAR(20) NULL\n);\n"
                            "CREATE TRIGGER ShopOrderNumber AFTER INSERT ON ShopOrder BEGIN UPDATE ShopOrder SET OrderNumber = 'W' || (100000 + NEW.ShopOrderId) WHERE ShopOrderId = NEW.ShopOrderId; END;\nCREATE TABLE ShopOrderLine", 1)
    assert "OrderNumber" in schema
    return schema


def ship_method_schema(schema):
    """cart.sql with a ship method: a nullable key on the cart that the order cannot do without."""
    schema = schema.replace("CREATE TABLE ShopPriceList (", "CREATE TABLE ShopShipMethod (\n    ShopShipMethodId INTEGER PRIMARY KEY AUTOINCREMENT,\n    Name VARCHAR(60) NOT NULL\n);\nINSERT INTO ShopShipMethod (Name) VALUES ('Delivery'), ('Pickup from the store (will call)');\nCREATE TABLE ShopPriceList (", 1)
    schema = schema.replace("    SessionKey VARCHAR(64) NULL,\n", "    SessionKey VARCHAR(64) NULL,\n    ShopShipMethodId INTEGER NULL REFERENCES ShopShipMethod (ShopShipMethodId),\n", 1)
    schema = schema.replace("    Total DECIMAL(12,2) NOT NULL DEFAULT 0\n);\nCREATE TABLE ShopOrderLine", "    Total DECIMAL(12,2) NOT NULL DEFAULT 0,\n    ShopShipMethodId INTEGER NOT NULL DEFAULT 1 REFERENCES ShopShipMethod (ShopShipMethodId)\n);\nCREATE TABLE ShopOrderLine", 1)
    assert schema.count("ShopShipMethodId") >= 4
    return schema


def product_name_schema(schema):
    """cart.sql where the products have a Name and an empty Description: the cart describes a product by its name."""
    schema = schema.replace("    Description VARCHAR(60) NOT NULL,\n    ListPrice", "    Description VARCHAR(60) NOT NULL,\n    Name VARCHAR(60) NULL,\n    ListPrice", 1)
    assert "Name VARCHAR(60) NULL" in schema
    return schema.rstrip() + "\nUPDATE ShopProduct SET Name = Description, Description = '';\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("kind", nargs="?", choices=list(KINDS), help="a live database; without it a scratch SQLite copy")
    parser.add_argument("--host")
    parser.add_argument("--db")
    parser.add_argument("--user")
    parser.add_argument("--cli-dir")
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5198)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "cart_run"))
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--placed", action="store_true", help="stock per location (SQLite only)")
    parser.add_argument("--choices", action="store_true", help="QuickOrderChoices=true: a held line lists its candidates")
    parser.add_argument("--order-number", action="store_true", help="the order has a text OrderNumber the database fills, and checkout and the order choices answer it (SQLite only)")
    parser.add_argument("--ship-method", action="store_true", help="the cart has a ship method the order needs: the needs routes are played (SQLite, ASP.NET API only)")
    parser.add_argument("--product-name", action="store_true", help="the products have a Name and an empty Description, so the cart shows the name (SQLite only)")
    parser.add_argument("--status-key", action="store_true", help="the cart's status is a key to a ShopCartStatus lookup (OPEN, CONVERTED, ABANDONED), not text (SQLite only)")
    args = parser.parse_args()
    global PLACED, TABLES, CHOICES, STATUS_KEY, ORDER_NUMBER, SHIP_METHOD
    PLACED = args.placed
    STATUS_KEY = args.status_key
    ORDER_NUMBER = args.order_number
    SHIP_METHOD = args.ship_method
    if SHIP_METHOD:
        TABLES += ",ShopShipMethod"
    CHOICES = args.choices
    if CHOICES:
        SETTINGS.append("QuickOrderChoices=true")
    settings = list(SETTINGS)
    if args.status_key:
        TABLES += ",ShopCartStatus"
    if PLACED:
        if args.kind:
            parser.error("--placed runs over SQLite")
        TABLES += ",ShopStockPlace"
        settings = [s for s in settings if not s.startswith("StockTables=")] + ["StockLocationTables=ShopStockLevel:ShopStockPlaceId:ShopProductId"]
    if args.kind:
        if not args.host or not args.db:
            parser.error("a live database needs --host and --db")
        return live(args, [s.strip() for s in args.stack.split(",") if s.strip()])
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "cart.sql").read_text(encoding="utf-8")
    if PLACED:
        schema = placed_schema(schema)
    if args.ship_method:
        if args.kind or any(st != "api" for st in stacks):
            parser.error("--ship-method runs over SQLite on the ASP.NET API only")
        schema = ship_method_schema(schema)
    if args.product_name:
        if args.kind:
            parser.error("--product-name runs over SQLite")
        schema = product_name_schema(schema)
    if args.order_number:
        if args.kind:
            parser.error("--order-number runs over SQLite")
        schema = order_number_schema(schema)
    if args.status_key:
        if args.kind or PLACED:
            parser.error("--status-key runs over SQLite only")
        schema = status_key_schema(schema)
    if not args.no_generate:
        if PLACED or args.status_key or args.order_number or args.product_name or args.ship_method:
            work.mkdir(parents=True, exist_ok=True)
            (work / "cart_placed.sql").write_text(schema, encoding="utf-8")
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", str(work / "cart_placed.sql") if PLACED or args.status_key or args.order_number or args.product_name or args.ship_method else "cart", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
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
