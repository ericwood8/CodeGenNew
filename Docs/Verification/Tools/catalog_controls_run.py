"""Plays FacetListControls against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/catalog.sql.

  python catalog_controls_run.py [--stack api,python,rust] [--port 5195] [--python <python with the generated requirements>] [--no-generate]

GET narrow takes sort= (relevance or nothing: the key order; name; code; maker, each with a minus sign in front for the reverse order): the page of products that match comes in the order of that text column and then the key, and a page of a smaller size
continues where the one before stopped. Any other sort is 400 facet-sort-invalid."""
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

NAME = "ControlShop"
SETTINGS = ["FacetTables=ProductAttribute", "FacetListControls=true", "AccessMode=Ef"]
ROUTE = "/api/products"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def narrow(**params):
        reply = client.get(f"{ROUTE}/narrow", params=params)
        return reply, (reply.json() if reply.status_code == 200 else {})

    def field(row, name):
        return next(v for k, v in row.items() if k.lower() == name.lower())

    everything = client.get(ROUTE).json()
    reply, plain = narrow(pageSize=200)
    check("the key order is the default", reply.status_code == 200 and [i["id"] for i in plain["items"]] == sorted(field(r, "ProductId") for r in everything), reply.text)
    for sort, column, label in (("name", "Name", "the name"), ("code", "CatalogNumber", "the catalog number"), ("maker", "Manufacturer", "the manufacturer")):
        reply, found = narrow(pageSize=200, sort=sort)
        expected = [field(r, "ProductId") for r in sorted(everything, key=lambda r: (field(r, column) or "", field(r, "ProductId")))]
        check(f"sort={sort} orders by {label}, then the key", reply.status_code == 200 and [i["id"] for i in found["items"]] == expected, reply.text)
        reply, found = narrow(pageSize=200, sort="-" + sort)
        backwards = sorted(sorted(everything, key=lambda r: field(r, "ProductId")), key=lambda r: field(r, column) or "", reverse=True)
        check(f"sort=-{sort} reverses {label}, then the key", reply.status_code == 200 and [i["id"] for i in found["items"]] == [field(r, "ProductId") for r in backwards], reply.text)
    makers = sorted({field(r, "Manufacturer") for r in everything})
    maker = makers[0]
    reply, only = narrow(pageSize=200, filter=f"Manufacturer:{maker}")
    expected = sorted(field(r, "ProductId") for r in everything if field(r, "Manufacturer") == maker)
    check("filter=Manufacturer keeps the products of exactly that manufacturer", reply.status_code == 200 and sorted(i["id"] for i in only["items"]) == expected and only["total"] == len(expected), reply.text)
    group = next((g for g in client.get(f"{ROUTE}/facets").json()["facets"] if g["name"] == "Manufacturer"), None)
    counts = {v["value"]: v["count"] for v in group["values"]} if group else {}
    check("the facets list the manufacturers with their counts", counts == {m: sum(1 for r in everything if field(r, "Manufacturer") == m) for m in makers}, counts)
    chosen = next((g for g in client.get(f"{ROUTE}/facets", params={"filter": f"Manufacturer:{maker}"}).json()["facets"] if g["name"] == "Manufacturer"), None)
    check("a chosen manufacturer is marked selected and the others stay listed", chosen is not None and [v["value"] for v in chosen["values"] if v["selected"]] == [maker] and len(chosen["values"]) == len(makers), chosen)
    _, relevance = narrow(pageSize=200, sort="relevance")
    check("sort=relevance is the key order", [i["id"] for i in relevance["items"]] == [i["id"] for i in plain["items"]])
    _, first = narrow(pageSize=5, page=1, sort="name")
    _, second = narrow(pageSize=5, page=2, sort="name")
    _, whole = narrow(pageSize=200, sort="name")
    check("the next page continues the order", [i["id"] for i in first["items"] + second["items"]] == [i["id"] for i in whole["items"]][:10] and len(first["items"]) == 5, (first, second))
    _, wire = narrow(q="wire", pageSize=200, sort="code")
    codes = [i["code"] for i in wire["items"]]
    check("the keyword and the sort work together", len(codes) > 1 and codes == sorted(codes), wire)
    reply, _ = narrow(sort="price")
    check("another sort is refused", reply.status_code == 400 and "facet-sort-invalid" in reply.text, reply.text)
    def values(answer, name):
        return [v["value"] for g in answer["facets"] if g["name"] == name for v in g["values"]]

    limited = client.get(f"{ROUTE}/facets", params={"maxValues": 1}).json()
    check("a facet is cut to the value limit", len(values(limited, "Size")) == 1, values(limited, "Size"))
    everything_size = client.get(f"{ROUTE}/facets", params=[("maxValues", 1), ("all", "Size")]).json()
    check("Show all lifts the limit of that attribute only", len(values(everything_size, "Size")) > 1 and len(values(everything_size, "Material")) == 1, (values(everything_size, "Size"), values(everything_size, "Material")))
    searched = client.get(f"{ROUTE}/facets", params={"facetSearch": "Size:14"}).json()
    check("a search inside a facet keeps the values with the text", values(searched, "Size") == ["14 AWG"], values(searched, "Size"))
    check("the other facets are not searched", len(values(searched, "Material")) > 1, values(searched, "Material"))
    lowered = client.get(f"{ROUTE}/facets", params={"facetSearch": "size: AWG"}).json()
    check("the search ignores case and the edges", sorted(values(lowered, "Size")) == ["12 AWG", "14 AWG"], values(lowered, "Size"))
    percent = client.get(f"{ROUTE}/facets", params={"facetSearch": "Size:%"}).json()
    check("a percent sign is a percent sign", values(percent, "Size") == [], values(percent, "Size"))
    bad = client.get(f"{ROUTE}/facets", params={"facetSearch": "nothing"})
    check("a search without a name and a colon is refused", bad.status_code == 400 and "facet-filter-invalid" in bad.text, bad.text)
    check("the facets route still answers", client.get(f"{ROUTE}/facets").status_code == 200)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5195)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "catalog_controls_run"))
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
