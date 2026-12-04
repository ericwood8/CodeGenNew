"""Plays SuggestTables against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/suggest.sql.

  python suggest_run.py [--stack api,python,rust] [--port 5198] [--python <python with the generated requirements>] [--no-generate]

The suggest route answers products (key, title, catalog number, picture), categories and manufacturers whose lowered text contains the lowered term, at most `limit` of each (5 by default, 10 at most),
reads a % or an _ in the term as itself, answers nothing for an empty term and 404 for no other route."""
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

NAME = "SuggestShop"
SETTINGS = ["SuggestTables=Product", "TreeTables=Category:ParentId", "AccessMode=Ef"]
ROUTE = "/api/products/suggest"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    def ask(term, limit=None):
        params = {"term": term}
        if limit is not None:
            params["limit"] = limit
        reply = client.get(ROUTE, params=params)
        return reply, (reply.json() if reply.status_code == 200 else {})

    reply, found = ask("wire")
    check("a term finds products by title", reply.status_code == 200 and {p["title"] for p in found["products"]} >= {"Building Wire NM-B Romex 14-2 AWG Copper", "Wire Nut Yellow Pack 100"}, reply.text)
    first = next((p for p in found.get("products", []) if p["code"] == "NM-B-14/2"), {})
    check("a product has its key, code and picture", first.get("id") == 1 and first.get("picture") == "pictures/nm-b-14-2.jpg", first)
    check("a product without a picture has none", next((p for p in found.get("products", []) if p["code"] == "NM-B-12/2"), {}).get("picture", "x") is None)
    check("a term finds categories by name", {c["name"] for c in found.get("categories", [])} >= {"Wire and Cable", "Wire Connectors"}, found.get("categories"))
    _, by_code = ask("emt-3")
    check("a catalog number is found in lower case", [p["code"] for p in by_code.get("products", [])] == ["EMT-3/4"], by_code)
    _, makers = ask("SOUTH")
    check("manufacturers are listed once, in order", makers.get("manufacturers") == ["Southwire"], makers)
    check("a manufacturer has no null in its list", None not in ask("a")[1].get("manufacturers", [None]))
    _, one = ask("e", 1)
    check("the limit cuts each list", all(len(one[key]) <= 1 for key in ("products", "categories", "manufacturers")) and len(one["products"]) == 1, one)
    _, many = ask("e", 500)
    check("the limit is at most ten", all(len(many[key]) <= 10 for key in ("products", "categories", "manufacturers")))
    _, odd = ask("100%")
    check("a percent sign is a percent sign", sorted(p["code"] for p in odd.get("products", [])) == ["PCT-10", "TIE-100"] or [p["code"] for p in odd.get("products", [])] == ["PCT-10"], odd)
    _, under = ask("_")
    check("an underscore is an underscore", [c["name"] for c in under.get("categories", [])] == ["Cable Ties_100%"], under)
    _, nothing = ask("   ")
    check("an empty term answers nothing", nothing == {"products": [], "categories": [], "manufacturers": []}, nothing)
    reply, zero = ask("zzzz")
    check("a term that matches nothing answers three empty lists", reply.status_code == 200 and zero == {"products": [], "categories": [], "manufacturers": []}, zero)
    reply, long = ask("w" * 500)
    check("a long term is cut and answers", reply.status_code == 200, reply.text)
    check("a bad limit is kept in range", ask("wire", 0)[0].status_code == 200 and len(ask("wire", 0)[1]["products"]) == 1)
    check("the product route still lists", client.get("/api/products").status_code == 200)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5198)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "suggest_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "suggest.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "suggest", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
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
