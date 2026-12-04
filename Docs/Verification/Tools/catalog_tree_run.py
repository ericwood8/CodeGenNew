"""Plays the category chips of FacetListControls against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/catalog_tree.sql.

  python catalog_tree_run.py [--stack api,python,rust] [--port 5194] [--python <python with the generated requirements>] [--no-generate]

GET categories?parent= answers the categories under a category (the top ones when none is given) with the number of products under each and the categories above it; facets and narrow take category=
and keep the products of that category and of every category under it. A key that is not a number is 400 facet-filter-invalid."""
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

NAME = "TreeShop"
SETTINGS = ["FacetTables=ProductAttribute", "TreeTables=Category:ParentId", "FacetListControls=true", "AccessMode=Ef"]
ROUTE = "/api/products"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def categories(parent=None):
        reply = client.get(f"{ROUTE}/categories", params={} if parent is None else {"parent": parent})
        return reply, (reply.json() if reply.status_code == 200 else {})

    def names(answer, field="children"):
        return [(item["name"], item.get("count")) for item in answer[field]]

    reply, top = categories()
    check("the top categories are in name order with the products under each", reply.status_code == 200 and names(top) == [("Conduit", 2), ("Lighting", 1), ("Wire and Cable", 4)] and top["trail"] == [], reply.text)
    _, wire = categories(1)
    check("a category lists the ones under it", names(wire) == [("Armored Cable", 1), ("Building Wire", 3)], wire)
    check("the trail is the category itself", [step["name"] for step in wire["trail"]] == ["Wire and Cable"], wire["trail"])
    _, deep = categories(5)
    check("a category with none under it has no children and the full trail", deep["children"] == [] and [step["name"] for step in deep["trail"]] == ["Wire and Cable", "Building Wire", "Romex"], deep)
    reply, unknown = categories(999)
    check("an unknown category has nothing under it", reply.status_code == 200 and unknown == {"trail": [], "children": []}, unknown)
    reply, _ = categories("abc")
    check("a category that is not a number is refused", reply.status_code == 400 and "facet-filter-invalid" in reply.text, reply.text)

    def ids(**params):
        reply = client.get(f"{ROUTE}/narrow", params={"pageSize": 200, **params})
        return reply, sorted(item["id"] for item in reply.json()["items"]) if reply.status_code == 200 else []

    check("without a category every product is listed", ids()[1] == [1, 2, 3, 4, 5, 6, 7, 8], ids())
    check("a category keeps its products and those of the ones under it", ids(category=1)[1] == [1, 2, 3, 4], ids(category=1))
    check("a category in the middle keeps the ones under it", ids(category=3)[1] == [1, 2, 3], ids(category=3))
    check("a category at the bottom keeps its own", ids(category=5)[1] == [1, 2], ids(category=5))
    check("a category with one product", ids(category=7)[1] == [7], ids(category=7))
    check("a keyword and a category work together", ids(q="wire", category=3)[1] == [1, 2, 3] and ids(q="wire", category=2)[1] == [], ids(q="wire", category=3))
    facets = client.get(f"{ROUTE}/facets", params={"category": 2}).json()
    check("the facets count only the products of the category", facets["total"] == 2 and [v["value"] for g in facets["facets"] if g["name"] == "Material" for v in g["values"]] == ["Steel"], facets)
    reply, _ = ids(category="abc")
    check("narrow refuses a category that is not a number", reply.status_code == 400 and "facet-filter-invalid" in reply.text, reply.text)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5194)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "catalog_tree_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "catalog_tree.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "catalog_tree", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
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
