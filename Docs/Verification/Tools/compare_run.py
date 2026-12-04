"""Plays FacetCompare against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/catalog.sql.

  python compare_run.py [--stack api,python,rust] [--port 5196] [--python <python with the generated requirements>] [--no-generate]

GET compare?ids= puts two to six products side by side: the products in the order asked (a key twice counts once, an unknown key is left out) and one row for each attribute name any of them has, in name order,
with the value of each product (none where it has none) and whether the values differ. Fewer than two keys, more than six or a key that is not a number is 400."""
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

NAME = "CompareShop"
SETTINGS = ["FacetTables=ProductAttribute", "FacetCompare=true", "AccessMode=Ef"]
ROUTE = "/api/products/compare"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def ask(*ids):
        reply = client.get(ROUTE, params=[("ids", i) for i in ids])
        return reply, (reply.json() if reply.status_code == 200 else {})

    def row(answer, name):
        return next((r for r in answer.get("attributes", []) if r["name"] == name), {})

    reply, two = ask("1,2")
    check("two products are compared", reply.status_code == 200 and [p["id"] for p in two["products"]] == [1, 2], reply.text)
    check("a product has its title and code", two["products"][0]["code"] == "NM-B-14/2" and "Romex" in two["products"][0]["title"], two.get("products"))
    check("the attribute rows are in name order", [r["name"] for r in two["attributes"]] == ["Color", "Length", "Material", "Size", "Voltage"], two.get("attributes"))
    check("a value that differs is marked", row(two, "Color") == {"name": "Color", "values": ["White", "Yellow"], "differs": True}, row(two, "Color"))
    check("a value that is the same is not", row(two, "Voltage") == {"name": "Voltage", "values": ["600 V", "600 V"], "differs": False}, row(two, "Voltage"))
    _, flipped = ask("2,1")
    check("the products keep the order asked", [p["id"] for p in flipped["products"]] == [2, 1] and row(flipped, "Color")["values"] == ["Yellow", "White"], flipped.get("products"))
    _, other = ask("1,4")
    check("a missing value is none and a difference", row(other, "Color") == {"name": "Color", "values": ["White", None], "differs": True}, row(other, "Color"))
    check("a different material differs", row(other, "Material")["values"] == ["Copper", "Aluminum"] and row(other, "Material")["differs"], row(other, "Material"))
    _, repeated = ask("1", "2,3")
    check("the ids may be repeated or listed", [p["id"] for p in repeated["products"]] == [1, 2, 3], repeated.get("products"))
    _, twice = ask("1,1,2")
    check("a key twice counts once", [p["id"] for p in twice["products"]] == [1, 2], twice.get("products"))
    _, unknown = ask("1,2,9999")
    check("an unknown key is left out", [p["id"] for p in unknown["products"]] == [1, 2] and len(row(unknown, "Color")["values"]) == 2, unknown.get("products"))
    _, six = ask("1,2,3,4,5,6")
    check("six products are the most", len(six.get("products", [])) == 6 and all(len(r["values"]) == 6 for r in six["attributes"]), six.get("products"))
    for label, ids in (("one product is refused", ["1"]), ("seven products are refused", ["1,2,3,4,5,6,7"]), ("no products are refused", []), ("a key that is not a number is refused", ["1,abc"])):
        reply, _ = ask(*ids)
        check(label, reply.status_code == 400 and "compare-invalid" in reply.text, reply.text)
    check("the product route still lists", client.get("/api/products").status_code == 200)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5196)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "compare_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "catalog.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "catalog", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in SETTINGS:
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
