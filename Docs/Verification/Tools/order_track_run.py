"""Plays GET order-track of OrderTrackEmail against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/order_track.sql.

  python order_track_run.py [--stack api,python,rust] [--port 5195] [--python <python with the generated requirements>] [--no-generate]

A guest who gives an order number and the email of its customer gets the status, lines and shipments; a wrong number, a wrong email and a customer with no email all get the same 404, and one address is limited to CartVisitorPerMinute lookups a minute."""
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

NAME = "TrackShop"
SETTINGS = ["CartTable=ShopCart", "CartOrderTable=ShopOrder", "CartOrderLineTable=ShopOrderLine", "ShipmentTables=ShopShipment:ShopShipmentItem",
            "CarrierTrackingUrls=UPS=https://track.example.test/?n={number}", "OrderTrackEmail=Email", "CartVisitorPerMinute=12", "AccessMode=Ef"]
ROUTE = "/api/order-track"


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    reply = client.get(ROUTE, params={"number": "1", "email": "ann@example.test"})
    body = reply.json() if reply.status_code == 200 else {}
    check("the number and the email (in either case) answer the order", reply.status_code == 200 and body.get("number") == "1" and body.get("status") == "placed" and body.get("currency") == "USD" and float(body.get("total", 0)) == 40, reply.text)
    check("the answer has the lines in order with their description, quantity and price", [(l["description"], float(l["quantity"]), float(l["unitPrice"])) for l in body.get("lines", [])] == [("Wire 12 AWG", 20.0, 1.5), ("Bolt", 40.0, 0.25)], body.get("lines"))
    check("an order with no shipment has none listed", body.get("shipments") == [], body.get("shipments"))
    check("the answer has the day the order was placed", str(body.get("placedOn", "")).startswith("2026-11-20"), body.get("placedOn"))

    reply = client.get(ROUTE, params={"number": "2", "email": " BOB@example.test "})
    body = reply.json() if reply.status_code == 200 else {}
    sent = body.get("shipments") or [{}]
    check("a shipment has its status, carrier, tracking number and the carrier's page", reply.status_code == 200 and sent[0].get("status") == "shipped" and sent[0].get("carrier") == "UPS" and sent[0].get("tracking") == "1Z999" and sent[0].get("trackingUrl") == "https://track.example.test/?n=1Z999", reply.text)
    check("a shipment has the day it was sent", str(sent[0].get("shippedOn", "")).startswith("2026-11-19"), sent[0])

    wrong = [client.get(ROUTE, params={"number": "1", "email": "bob@example.test"}), client.get(ROUTE, params={"number": "99", "email": "ann@example.test"}),
             client.get(ROUTE, params={"number": "abc", "email": "ann@example.test"})]
    check("a wrong email, a missing number and a number that is no number answer the same 404", all(r.status_code == 404 for r in wrong) and len({r.json()["detail"] for r in wrong}) == 1 and "No order matches" in wrong[0].text, [r.text for r in wrong])
    check("the 404 has the problem type", wrong[0].json().get("type", "").endswith("order-track-unknown"), wrong[0].text)
    reply = client.get(ROUTE, params={"number": "1"})
    check("a missing email is refused", reply.status_code == 400, reply.text)
    reply = client.get(ROUTE, params={"number": "1", "email": ""})
    check("an empty email is refused", reply.status_code == 400, reply.text)

    limited = 0
    for _ in range(20):
        if client.get(ROUTE, params={"number": "1", "email": "ann@example.test"}).status_code == 429:
            limited += 1
    check("one address is stopped after CartVisitorPerMinute lookups", limited > 0, limited)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5195)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "order_track_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "order_track.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "order_track", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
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
