"""Plays the Stock Indicator facet of FacetListControls against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/catalog_stock.sql.

  python catalog_stock_run.py [--stack api,python,rust] [--port 5193] [--python <python with the generated requirements>] [--no-generate]

The facets route has a group Stock Indicator with the values In stock (more available than the reorder level), Low stock (available, but no more than the reorder level) and Out of stock (nothing available,
also a product with no stock row), counted like any other facet; filter=Stock Indicator:In stock keeps those products, several states are alternatives, and the group is counted without its own filter."""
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

NAME = "StockShop"
SETTINGS = ["FacetTables=ProductAttribute", "StockTables=StockLevel:ItemId:OnHand:Reserved:StockLedger:StockReservation:ReorderLevel", "FacetListControls=true", "AvailabilityBadges=true", "StorefrontHome=true", "FeaturedColumn=IsFeatured", "HomeStrips=Featured Picks:IsFeatured,Lead Items:IsFeatured", "AccessMode=Ef"]
QUANTITY = False
ROUTE = "/api/products"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def stock_group(answer):
        return next((g for g in answer["facets"] if g["name"] == "Stock Indicator"), None)

    def counts(answer):
        group = stock_group(answer)
        return {v["value"]: v["count"] for v in group["values"]} if group else {}

    def ids(**params):
        reply = client.get(f"{ROUTE}/narrow", params={"pageSize": 200, **params})
        return reply, sorted(item["id"] for item in reply.json()["items"]) if reply.status_code == 200 else []

    reply = client.get(f"{ROUTE}/facets")
    everything = reply.json()
    check("the group counts the products in each state", reply.status_code == 200 and counts(everything) == {"In stock": 1, "Low stock": 2, "Out of stock": 2}, stock_group(everything))
    check("the states are in order", [v["value"] for v in stock_group(everything)["values"]] == ["In stock", "Low stock", "Out of stock"])
    check("a product with no stock row is out of stock", ids(filter="Stock Indicator:Out of stock")[1] == [4, 5], ids(filter="Stock Indicator:Out of stock"))
    check("in stock keeps what is above the reorder level", ids(filter="Stock Indicator:In stock")[1] == [1], ids(filter="Stock Indicator:In stock"))
    check("low stock counts what is reserved", ids(filter="Stock Indicator:Low stock")[1] == [2, 3], ids(filter="Stock Indicator:Low stock"))
    check("several states are alternatives", ids(filter=["Stock Indicator:In stock", "Stock Indicator:Low stock"])[1] == [1, 2, 3])
    check("a state and a value together", ids(filter=["Stock Indicator:Low stock", "Material:Aluminum"])[1] == [3])
    chosen = client.get(f"{ROUTE}/facets", params={"filter": "Stock Indicator:In stock"}).json()
    check("the group is counted without its own filter", counts(chosen) == {"In stock": 1, "Low stock": 2, "Out of stock": 2} and chosen["total"] == 1, counts(chosen))
    check("the chosen state is marked", [v["selected"] for v in stock_group(chosen)["values"]] == [True, False, False])
    check("the other facets follow the stock filter", {v["value"]: v["count"] for g in chosen["facets"] if g["name"] == "Material" for v in g["values"]} == {"Copper": 1})
    check("the chosen name is not listed twice", sum(1 for g in chosen["facets"] if g["name"] == "Stock Indicator") == 1)
    check("a state that does not exist keeps nothing", ids(filter="Stock Indicator:Plenty")[1] == [])
    check("the keyword and the state work together", ids(q="wire c", filter="Stock Indicator:Low stock")[1] == [3])
    rows = {item["id"]: item for item in client.get(f"{ROUTE}/narrow", params={"pageSize": 200}).json()["items"]}
    in_stock = ["50 in stock", "5 in stock"] if QUANTITY else ["In stock"] * 2
    check("a product with stock is in stock, whatever its lead time", [rows[i]["availability"] for i in (1, 3)] == in_stock, rows)
    check("stock that does not cover the order minimum is not in stock", rows[2]["availability"] == "Call for Availability", rows[2])
    check("nothing available but a lead time says the days", rows[4]["availability"] == "5 days lead time", rows[4])
    check("nothing available and no lead time says to call", rows[5]["availability"] == "Call for Availability", rows[5])
    check("a row has no separate quantity", all(set(item) <= {"id", "title", "code", "detail", "availability"} for item in rows.values()), rows[1])
    home = client.get(f"{ROUTE}/featured")
    tiles = {tile["title"]: tile for tile in home.json()["products"]} if home.status_code == 200 else {}
    named = home.json().get("strips", []) if home.status_code == 200 else []
    check("the named strips come in order, each with the same sentences", [x["name"] for x in named] == ["Featured Picks", "Lead Items"] and all({t["title"]: t.get("availability") for t in x["products"]} == {"Wire A": in_stock[0], "Wire D": "5 days lead time"} for x in named), named)
    check("the home strip gives each tile the same sentence", {k: v.get("availability") for k, v in tiles.items()} == {"Wire A": in_stock[0], "Wire D": "5 days lead time"}, home.text[:300])
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5193)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "catalog_stock_run"))
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--quantity", action="store_true", help="AvailabilityShowQuantity=true: the sentence holds the quantity (50 in stock)")
    args = parser.parse_args()
    global QUANTITY
    QUANTITY = args.quantity
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "catalog_stock.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "catalog_stock", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in SETTINGS + (["AvailabilityShowQuantity=true"] if QUANTITY else []):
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
