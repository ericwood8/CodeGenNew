"""Plays the home routes of StorefrontHome against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/storefront_home.sql.

  python storefront_home_run.py [--stack api,python,rust] [--port 5196] [--python <python with the generated requirements>] [--no-generate]

GET categories/menu answers the top categories with their children and counts, GET manufacturers the manufacturers by letter and GET featured the featured and popular products and the featured categories."""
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

NAME = "HomeShop"
SETTINGS = ["FacetTables=ProductAttribute", "TreeTables=Category:ParentId", "FacetListControls=true", "StorefrontHome=true", "FeaturedColumn=IsFeatured", "PopularFrom=OrderLine", "AccessMode=Ef"]
ROUTE = "/api/products"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    menu = client.get(f"{ROUTE}/categories/menu")
    top = menu.json().get("categories", []) if menu.status_code == 200 else []
    check("the menu has the top categories in name order with their counts", [(c["name"], c["count"]) for c in top] == [("Conduit", 2), ("Lighting", 1), ("Wire and Cable", 4)], menu.text)
    check("each top category lists its children with their counts", [[(k["name"], k["count"]) for k in c["children"]] for c in top] == [[("Steel Conduit", 2)], [], [("Armored Cable", 1), ("Building Wire", 3)]], menu.text)

    reply = client.get(f"{ROUTE}/manufacturers")
    body = reply.json() if reply.status_code == 200 else {}
    check("the manufacturers come in name order with their product counts and the letters that have one", [(m["name"], m["count"]) for m in body.get("items", [])] == [("AFC Cable", 1), ("Allied Tube", 2), ("Pass and Seymour", 1), ("Southwire", 3), ("Sylvania", 1)] and body.get("letters") == ["A", "P", "S"], reply.text)
    body = client.get(f"{ROUTE}/manufacturers", params={"letter": "a"}).json()
    check("a letter keeps the manufacturers that start with it, in either case", [m["name"] for m in body["items"]] == ["AFC Cable", "Allied Tube"] and body["letters"] == ["A", "P", "S"], body)
    body = client.get(f"{ROUTE}/manufacturers", params={"q": "TUBE"}).json()
    check("the text keeps the names that have it", [m["name"] for m in body["items"]] == ["Allied Tube"], body)
    reply = client.get(f"{ROUTE}/manufacturers", params={"letter": "ab"})
    check("a letter of two characters is refused", reply.status_code == 400, reply.text)

    reply = client.get(f"{ROUTE}/featured")
    body = reply.json() if reply.status_code == 200 else {}
    check("the featured products are the flagged ones in key order, with their tile fields", [p["id"] for p in body.get("products", [])] == [2, 7] and body["products"][0]["code"] == "NM-B-12/2" and body["products"][0]["maker"] == "Southwire" and "picture" in body["products"][0], reply.text)
    check("the popular products have the most quantity on the lines first", [p["id"] for p in body.get("popular", [])] == [5, 3, 1, 8] and body["popular"][2]["picture"] == "https://example.test/nm14.png", body.get("popular"))
    check("the featured categories are the flagged ones in name order", [(c["id"], c["name"]) for c in body.get("categories", [])] == [(2, "Conduit"), (7, "Lighting")], body.get("categories"))
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5196)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "storefront_home_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "storefront_home.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "storefront_home", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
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
