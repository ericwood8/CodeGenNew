"""Plays the product page of ProductPage against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/product_page.sql.

  python product_page_run.py [--stack api,python,rust] [--port 5195] [--python <python with the generated requirements>] [--no-generate]

GET {id}/page answers the product (key, title, catalog number, manufacturer, UPC, picture, detail), the categories from the top to its own and one row for each attribute name with its values; 404 when there is no such product."""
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

NAME = "PageShop"
SETTINGS = ["FacetTables=ProductAttribute", "TreeTables=Category:ParentId", "ProductPage=true", "ProductDocuments=ProductDocument", "AccessMode=Ef"]
ROUTE = "/api/products"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def page(key):
        reply = client.get(f"{ROUTE}/{key}/page")
        return reply, (reply.json() if reply.status_code == 200 else {})

    reply, first = page(1)
    product = first.get("product", {})
    check("the page answers the fields of the product", reply.status_code == 200 and product.get("id") == 1 and product.get("code") == "NM-B-14/2" and product.get("maker") == "Southwire" and product.get("upc") == "012345678905"
          and product.get("picture") == "https://example.test/nm14.png" and product.get("detail") == "Non-metallic sheathed cable" and product.get("title", "").startswith("Building Wire NM-B"), reply.text)
    check("the trail runs from the top category to the product's own", [step["name"] for step in first.get("trail", [])] == ["Wire and Cable", "Building Wire", "Romex"], first.get("trail"))
    check("one row for each attribute name in name order", first.get("attributes") == [{"name": "Color", "values": ["White"]}, {"name": "Material", "values": ["Copper"]}], first.get("attributes"))
    _, middle = page(3)
    check("a product in a middle category has the shorter trail and no UPC", [step["name"] for step in middle["trail"]] == ["Wire and Cable", "Building Wire"] and middle["product"]["upc"] is None and middle["product"]["picture"] is None, middle)
    _, none = page(8)
    check("a product without a category has an empty trail and still its attributes", none["trail"] == [] and none["attributes"] == [{"name": "Voltage", "values": ["120 V"]}] and none["product"]["maker"] == "Pass and Seymour", none)
    check("the documents are in kind order, then name, with their links", [(d["kind"], d["name"]) for d in first.get("documents", [])] == [(None, "Approvals"), ("Guide", "Installation guide"), ("Spec Sheet", "NM-B 14/2 data sheet")]
          and first["documents"][2]["url"] == "https://example.test/docs/nm14.pdf", first.get("documents"))
    check("a product without documents has an empty list", none["documents"] == [], none.get("documents"))
    reply, _ = page(999)
    check("a product that does not exist is 404", reply.status_code == 404, reply.text)
    reply, _ = page("abc")
    check("a key that is not a number is refused", reply.status_code in (400, 404, 422), reply.status_code)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5195)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "product_page_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "product_page.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "product_page", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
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
