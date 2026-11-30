"""Plays OrderQuantityTables against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/order_quantity.sql, or on a live database.

  python order_quantity_run.py [--stack api,python,rust] [--port 5197] [--python <python with the generated requirements>]
  python order_quantity_run.py mssql --host <server> --db InvoiceSystem_test --stack api,python [--tests]
  python order_quantity_run.py pg --host localhost --db <database> --user <login> [--tests]       (password in PGPASSWORD)
  python order_quantity_run.py mysql --host 127.0.0.1 --db <database> --user <login> [--tests]    (password in MYSQL_PWD)

A live database needs the tables of Schemas/order_quantity_sqlserver.sql (an orderrule schema, Windows authentication), order_quantity_postgres.sql or order_quantity_mysql.sql. The rows the checks
add are removed again and a changed rule is put back. With --tests the generated tests of the feature are run as well. Rust does not read SQL Server.

A quantity below the minimum or off the multiple is refused with the rule named (nothing is rounded), a saved line is judged again only when its product or quantity changes, GET order-rule answers the
rule, and (ASP.NET) an OData write and the lines saved inside an order's form are judged too."""
import argparse
import os
import shutil
import socket
import sqlite3
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import httpx

from common import cli_dir, cli_exe, home, run
from live_inbound_run import KINDS, PASSWORDS, STACKS
from live_party_run import TOOLS, tests
from manufacturer_tenant_run import database_environment
from rate_auth_run import serve

NAME = "OrderRules"
TABLES = "RuleProduct,RulePriceList,RulePrice,RuleOrder,RuleOrderLine,RuleCartItem"
SETTINGS = ["OrderQuantityTables=RuleOrderLine,RuleCartItem", "PriceListTables=RulePrice:RulePriceListId:RuleProductId:MinQuantity:UnitPrice:RulePriceList:CurrencyCode:ValidFrom:ValidTo:CustomerGroup", "OData=true", "AccessMode=Ef", "DetailMasterTables=RuleOrder", "EditableChildren=RuleOrder.RuleOrderLine"]
PRODUCTS, ORDERS, LINES, CART = "/api/ruleproducts", "/api/ruleorders", "/api/ruleorderlines", "/api/rulecartitems"
REFUSED = "order-quantity-refused"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:300])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)
    products = {row["name"]: row for row in client.get(PRODUCTS).raise_for_status().json()}
    ids = {name: row["ruleProductId"] for name, row in products.items()}
    orders = {row["reference"]: row for row in client.get(ORDERS).raise_for_status().json()}
    order, dollars, euros = orders["A1"], orders["Dollars"], orders["Euros"]
    order_id = order["ruleOrderId"]
    before = {row["ruleOrderLineId"] for row in client.get(LINES).json()}, {row["ruleCartItemId"] for row in client.get(CART).json()}

    def refused(reply, words=""):
        return reply.status_code == 400 and REFUSED in reply.text and words in reply.json().get("detail", "")

    def rule(name, route=LINES):
        return client.get(route + "/order-rule", params={"product": ids[name]} if name else {}).raise_for_status().json()

    def line(product, quantity, **more):
        return {"ruleOrderLineId": 0, "ruleOrderId": order_id, "ruleProductId": ids[product], "quantity": quantity, "notes": None, **more}

    def number(value):
        return None if value is None else float(value)

    for name, first, text in (("Wire", 250, "Min 250, multiples of 250"), ("Bolt", 12, "Min 10, multiples of 4"), ("Conduit", 2.5, "Multiples of 2.5"), ("Nut", 5, "Min 5"), ("Plain", None, ""), (None, None, "")):
        answer = rule(name)
        check(f"the rule of {name or 'no product'}", number(answer["first"]) == first and answer["text"] == text, answer)

    wire = client.post(LINES, json=line("Wire", 500))
    check("a quantity the rule allows is saved", wire.status_code == 201, wire.text)
    check("between two multiples is refused with the rule", refused(client.post(LINES, json=line("Wire", 300)), "Min 250, multiples of 250."))
    check("zero is below the minimum", refused(client.post(LINES, json=line("Wire", 0))))
    check("below the minimum is refused although a multiple", refused(client.post(LINES, json=line("Bolt", 8)), "Min 10"))
    check("above the minimum but off the multiple is refused", refused(client.post(LINES, json=line("Bolt", 10))))
    check("the first allowed quantity is saved", client.post(LINES, json=line("Bolt", 12)).status_code == 201)
    check("a product without a rule takes any quantity", client.post(LINES, json=line("Plain", 7)).status_code == 201)

    row = wire.json()
    key = row["ruleOrderLineId"]
    changed = client.put(f"{LINES}/{key}", json={**row, "quantity": 501})
    check("a change off the multiple is refused", refused(changed), changed.text)
    check("and nothing is rounded or saved", client.get(f"{LINES}/{key}").json()["quantity"] == 500)
    check("a change of product is judged against the new product", refused(client.put(f"{LINES}/{key}", json={**row, "ruleProductId": ids["Bolt"], "quantity": 10})))

    held = products["Wire"]
    client.put(f"{PRODUCTS}/{ids['Wire']}", json={**held, "minimumOrderQuantity": 1000}).raise_for_status()
    try:
        note = client.put(f"{LINES}/{key}", json={**row, "notes": "kept"})
        check("a saved line keeps its quantity when the rule changes", note.status_code == 200, note.text)
        check("but a new quantity follows the new rule", refused(client.put(f"{LINES}/{key}", json={**row, "quantity": 750}), "Min 1000"))
    finally:
        client.put(f"{PRODUCTS}/{ids['Wire']}", json=held).raise_for_status()

    def cart(product, quantity):
        return {"ruleCartItemId": 0, "ruleProductId": ids[product] if product else None, "quantity": quantity, "currencyCode": None, "notes": None}

    check("a decimal multiple is saved", client.post(CART, json=cart("Conduit", 7.5)).status_code == 201)
    check("a decimal off the multiple is refused", refused(client.post(CART, json=cart("Conduit", 6)), "Multiples of 2.5."))
    check("a line with no product or no quantity is not judged", client.post(CART, json=cart(None, 3)).status_code == 201 and client.post(CART, json=cart("Wire", None)).status_code == 201)

    if stack == "api":
        odata = client.post(LINES.replace("/api/", "/odata/"), json=line("Wire", 3))
        check("an OData add is judged", refused(odata), (odata.status_code, odata.text))
        odata = client.put(f"{LINES.replace('/api/', '/odata/')}/{key}", json={**row, "quantity": 3})
        check("an OData change is judged", refused(odata), (odata.status_code, odata.text))
        kept = [r for r in client.get(LINES).json() if r["ruleOrderId"] == order_id]
        saved = client.put(f"{ORDERS}/{order_id}", json={**order, "ruleOrderLines": kept + [line("Wire", 3)]})
        check("a bad line saved inside the order's form is refused", refused(saved), (saved.status_code, saved.text))
        check("and no line of that save is stored", len([r for r in client.get(LINES).json() if r["ruleOrderId"] == order_id]) == len(kept))
        saved = client.put(f"{ORDERS}/{order_id}", json={**order, "ruleOrderLines": kept + [line("Wire", 250)]})
        check("a good line saved inside the order's form is stored", saved.status_code == 200 and len([r for r in client.get(LINES).json() if r["ruleOrderId"] == order_id]) == len(kept) + 1, saved.text)

    # a price row of the list in force today in the order's currency (no customer group) comes before the product's own rule
    def priced(name, **context):
        return client.get(LINES + "/order-rule" if "document" in context else CART + "/order-rule", params={"product": ids[name], **context}).raise_for_status().json()["text"]

    for label, name, context, text in (
            ("the dollar list's rule", "Wire", {"document": dollars["ruleOrderId"]}, "Min 500, multiples of 500"),
            ("no list in euros, so the product's", "Wire", {"document": euros["ruleOrderId"]}, "Min 250, multiples of 250"),
            ("an order with no currency, so the product's", "Wire", {"document": order["ruleOrderId"]}, "Min 250, multiples of 250"),
            ("the smallest break that states a rule", "Plain", {"document": dollars["ruleOrderId"]}, "Min 20, multiples of 20"),
            ("an expired list does not count", "Bolt", {"document": dollars["ruleOrderId"]}, "Min 10, multiples of 4"),
            ("a group's list does not count", "Nut", {"document": dollars["ruleOrderId"]}, "Min 5"),
            ("a line's own currency, whatever its case", "Wire", {"currency": "usd"}, "Min 500, multiples of 500")):
        check(label, priced(name, **context) == text, priced(name, **context))
    in_dollars = {**line("Wire", 250), "ruleOrderId": dollars["ruleOrderId"]}
    check("a line is judged by the price row of its order's currency", refused(client.post(LINES, json=in_dollars), "Min 500"))
    made = client.post(LINES, json=line("Wire", 250))
    check("the same quantity is allowed in an order with no currency", made.status_code == 201, made.text)
    moved = client.put(f"{LINES}/{made.json()['ruleOrderLineId']}", json={**made.json(), "ruleOrderId": dollars["ruleOrderId"]})
    check("and judged again when the line moves to a dollar order", refused(moved, "Min 500"), moved.text)
    check("a cart line in dollars follows the dollar list", refused(client.post(CART, json={**cart("Wire", 250), "currencyCode": "USD"}), "Min 500") and client.post(CART, json={**cart("Wire", 1000), "currencyCode": "USD"}).status_code == 201)

    copied = client.post(LINES, json=line("Wire", 250)).json()
    again = client.post(f"{LINES}/{copied['ruleOrderLineId']}/clone")
    check("a line the rule allows is copied", again.status_code == 201, again.text)
    client.put(f"{PRODUCTS}/{ids['Wire']}", json={**held, "minimumOrderQuantity": 1000}).raise_for_status()
    try:
        count = len(client.get(LINES).json())
        stale = client.post(f"{LINES}/{copied['ruleOrderLineId']}/clone")
        check("a copy the rule no longer allows is refused", refused(stale, "Min 1000") and len(client.get(LINES).json()) == count, (stale.status_code, stale.text))
    finally:
        client.put(f"{PRODUCTS}/{ids['Wire']}", json=held).raise_for_status()

    for route, id_name, kept in ((LINES, "ruleOrderLineId", before[0]), (CART, "ruleCartItemId", before[1])):
        for row in client.get(route).json():
            if row[id_name] not in kept:
                client.delete(f"{route}/{row[id_name]}").raise_for_status()
    return failures


def play(stack, work, port, python, environment, plays=None):
    command, folder, env = serve(stack, work, port, python, dict(environment, ASPNETCORE_ENVIRONMENT="Development"))
    log = work / f"serve_{stack}.log"
    with open(log, "w") as out:
        server = subprocess.Popen(command, cwd=folder, env=env, stdout=out, stderr=subprocess.STDOUT)
        try:
            deadline = time.time() + 600
            while time.time() < deadline and server.poll() is None:
                try:
                    socket.create_connection(("localhost", port), timeout=1).close()
                    break
                except OSError:
                    time.sleep(2)
            if server.poll() is not None:
                print(stack, "the server stopped:", "\n".join(log.read_text(errors="replace").splitlines()[-15:]))
                return True
            time.sleep(2)
            return bool((plays or checks)(stack, f"http://localhost:{port}"))
        finally:
            subprocess.run(["taskkill", "/PID", str(server.pid), "/T", "/F"], capture_output=True)


def live(args, stacks):
    password = os.environ.get(PASSWORDS.get(args.kind, ""), "")
    cli = cli_dir(args.cli_dir)
    name = "LiveOrderRules" + args.kind.title()
    work = Path(tempfile.gettempdir()) / f"live_order_rules_{args.kind}"
    if args.kind == "mssql" and "rust" in stacks:
        print("rust: the generator refuses Rust over SQL Server (sqlx cannot read it)")
        stacks.remove("rust")
    settings = {"ProjectName": name, "Stacks": ",".join(STACKS[s] for s in stacks), "EnumTables": "none", "DatabaseProvider": KINDS[args.kind], "DatabaseName": args.db,
                "OnlyTables": TABLES, "ApiTests": "true", "PythonTests": "true", "RustTests": "true"}
    settings.update(item.split("=", 1) for item in SETTINGS)
    if args.kind != "mssql":
        settings["DatabaseUser"] = args.user or ""
    if args.kind == "mysql":
        settings["NamingStyle"] = "Pascal"
    shutil.rmtree(work, ignore_errors=True)
    connect = ["--provider", KINDS[args.kind], "-S", args.host, "-d", args.db]
    connect += ["-E", "--schema", "orderrule"] if args.kind == "mssql" else ["-U", args.user or ""] + (["-P", password] if password else [])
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
        if args.tests:
            failed = tests(args, stack, work, name, password, "FullyQualifiedName~RuleOrderLineApiTests|FullyQualifiedName~RuleCartItemApiTests", "tests/test_order_quantity.py", "order_quantity_routes", "order quantity") or failed
        failed = play(stack, work, args.port, args.python, database_environment(args, stack, password)) or failed
    print("output:", work)
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("kind", nargs="?", choices=list(KINDS), help="a live database; without it a scratch SQLite copy")
    parser.add_argument("--host")
    parser.add_argument("--db")
    parser.add_argument("--user")
    parser.add_argument("--tests", action="store_true", help="live: also run the generated tests of the feature")
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5197)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "order_rules"))
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--cli-dir")
    args = parser.parse_args()
    if args.kind:
        if not args.host or not args.db:
            parser.error("a live database needs --host and --db")
        return live(args, [s.strip() for s in args.stack.split(",") if s.strip()])
    cli_dir(args.cli_dir)
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    schema = (TOOLS / "Schemas" / "order_quantity.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "order_quantity", "--stack", "api,python,rust", "--dir", str(work), "--build-cli"]
        for setting in SETTINGS:
            command += ["--set", setting]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in [s.strip() for s in args.stack.split(",") if s.strip()]:
        with sqlite3.connect(database) as db:   # each stack starts on an empty copy
            for (table,) in db.execute("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'").fetchall():
                db.execute(f'DROP TABLE "{table}"')
            db.executescript(schema)
        failed = play(stack, work / "out", args.port, args.python, os.environ) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
