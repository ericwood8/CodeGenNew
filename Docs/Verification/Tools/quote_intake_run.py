"""Plays POST /api/quote-request of QuoteRequestTable=SalesQuote against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/quote_intake.sql.

  python quote_intake_run.py [--stack api,python,rust] [--port 5197] [--bot-port 5198] [--python <python with the generated requirements>] [--no-generate]

A request becomes a quote with the status requested, no customer and a line for the product; a request with a bad body, with no bot check answer or with a bad one stores nothing, a request that fills the hidden field is
answered and dropped, an unknown product keeps the quote without a line, and a quote with no customer is refused when it is accepted. The bot check service is a small server of this script (QUOTE_BOT_URL points at it)."""
import argparse
import os
import sqlite3
import subprocess
import sys
import tempfile
import threading
import urllib.parse
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path

import httpx

from live_party_run import TOOLS
from order_quantity_run import play

NAME = "QuoteIntake"
SECRET = "test-secret"
SETTINGS = ["QuoteTables=SalesQuote:SalesQuoteLine:SalesOrder:SalesOrderLine", "QuoteRequestTable=SalesQuote", "QuoteRequestBotCheck=turnstile", "QuoteRequestBotSiteKey=1x00000000000000000000AA",
            "CartVisitorPerMinute=40", "AccessMode=Ef", "ProductPage=true", "FacetTables=ProductAttribute", "TreeTables=Category:ParentId"]
ROUTE = "/api/quote-request"
DATABASE = Path(tempfile.gettempdir()) / "quote_intake_run" / f"{NAME}.db"
asked = []


class Verify(BaseHTTPRequestHandler):
    def do_POST(self):
        form = urllib.parse.parse_qs(self.rfile.read(int(self.headers.get("Content-Length", 0))).decode())
        asked.append({key: values[0] for key, values in form.items()})
        good = form.get("secret") == [SECRET] and form.get("response") == ["good-token"]
        body = ('{"success": true}' if good else '{"success": false}').encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *args):
        pass


def quotes():
    db = sqlite3.connect(DATABASE)
    try:
        return db.execute("SELECT SalesQuoteId, CustomerId, Status, RevisionNo, ContactName, ContactEmail, Company, Phone, Notes FROM SalesQuote ORDER BY SalesQuoteId").fetchall()
    finally:
        db.close()


def lines():
    db = sqlite3.connect(DATABASE)
    try:
        return db.execute("SELECT SalesQuoteId, ProductId, Quantity, UnitPrice FROM SalesQuoteLine ORDER BY SalesQuoteLineId").fetchall()
    finally:
        db.close()


def run_sql(sql):
    db = sqlite3.connect(DATABASE)
    db.execute(sql)
    db.commit()
    db.close()


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)
    good = {"name": "  Ann Lee ", "company": "Lee Electric", "email": " ann@example.test ", "phone": "555-0100", "product": "NM-B-14/2 - Building Wire", "productKey": "1", "quantity": 250, "note": "Need it by Friday", "botToken": "good-token"}

    before = len(quotes())
    reply = client.post(ROUTE, json=good)
    check("a request is answered 202", reply.status_code == 202, reply.text)
    stored = quotes()[before:]
    check("one quote is stored: requested, no customer, revision 1", len(stored) == 1 and stored[0][1] is None and stored[0][2] == "requested" and stored[0][3] == 1, stored)
    check("the contact values are trimmed into their columns", stored and stored[0][4:8] == ("Ann Lee", "ann@example.test", "Lee Electric", "555-0100"), stored)
    check("the note holds the product and the visitor's words", stored and "Product: NM-B-14/2 - Building Wire" in (stored[0][8] or "") and "Need it by Friday" in (stored[0][8] or ""), stored)
    made = lines()
    check("a line holds the product and the quantity at no price", stored and made[-1:] == [(stored[0][0], 1, 250, 0)], made[-2:])
    check("the service was asked with the secret and the answer", asked and asked[-1].get("secret") == SECRET and asked[-1].get("response") == "good-token", asked[-1:])

    count, line_count = len(quotes()), len(lines())
    reply = client.post(ROUTE, json=dict(good, productKey="99999", quantity=3))
    stored = quotes()[count:]
    check("an unknown product keeps the quote and puts the quantity in the note", reply.status_code == 202 and len(stored) == 1 and "Quantity: 3" in (stored[0][8] or "") and len(lines()) == line_count, (reply.text, stored))

    count, asks = len(quotes()), len(asked)
    reply = client.post(ROUTE, json=dict(good, website="http://spam.test"))
    check("a request that fills the hidden field is answered and dropped before the check", reply.status_code == 202 and len(quotes()) == count and len(asked) == asks, (reply.text, len(quotes()), count))

    refused = {
        "no name": dict(good, name=" "),
        "no email": dict(good, email=None),
        "an email with no host": dict(good, email="ann@"),
        "a quantity of zero": dict(good, quantity=0),
        "a quantity too large": dict(good, quantity=1000000000),
    }
    answers = {label: client.post(ROUTE, json=body) for label, body in refused.items()}
    for label, answer in answers.items():
        check(f"{label} is refused with one sentence", answer.status_code == 400 and bool(answer.json().get("detail")), answer.text)
    check("a refused request stores nothing", len(quotes()) == count, quotes()[count:])

    reply = client.post(ROUTE, json=dict(good, botToken=None))
    check("no check answer is refused as a bot problem", reply.status_code == 400 and reply.json().get("type", "").endswith("quote-request-bot"), reply.text)
    reply = client.post(ROUTE, json=dict(good, botToken="bad-token"))
    check("a bad check answer is refused as a bot problem", reply.status_code == 400 and reply.json().get("type", "").endswith("quote-request-bot"), reply.text)
    check("neither wrote a quote", len(quotes()) == count, quotes()[count:])

    request = quotes()[before][0]
    reply = client.post(f"/api/salesquotes/{request}/accept")
    check("a requested quote is not open for accepting", reply.status_code == 409, reply.text)
    run_sql(f"UPDATE SalesQuote SET Status = 'submitted' WHERE SalesQuoteId = {request}")
    reply = client.post(f"/api/salesquotes/{request}/accept")
    check("a submitted quote with no customer is refused with the sentence", reply.status_code == 409 and "Choose a customer" in reply.text, reply.text)
    run_sql(f"UPDATE SalesQuote SET CustomerId = 1 WHERE SalesQuoteId = {request}")
    reply = client.post(f"/api/salesquotes/{request}/accept")
    check("with a customer it becomes an order", reply.status_code == 200 and reply.json().get("order"), reply.text)

    limited = 0
    for _ in range(60):
        if client.post(ROUTE, json=dict(good, website="x")).status_code == 429:
            limited += 1
    check("one address is stopped after CartVisitorPerMinute requests", limited > 0, limited)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5197)
    parser.add_argument("--bot-port", type=int, default=5198)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(DATABASE.parent))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "quote_intake.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "quote_intake", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in SETTINGS:
            command += ["--set", setting]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    server = HTTPServer(("localhost", args.bot_port), Verify)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    environment = dict(os.environ, QUOTE_BOT_SECRET=SECRET, QUOTE_BOT_URL=f"http://localhost:{args.bot_port}/verify")
    failed = False
    for stack in stacks:
        db = sqlite3.connect(work / f"{NAME}.db")
        db.execute("PRAGMA foreign_keys = OFF")
        for (table,) in db.execute("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'").fetchall():
            db.execute(f'DROP TABLE "{table}"')
        db.executescript(schema)
        db.commit()
        db.close()
        failed = play(stack, work / "out", args.port, args.python, environment, checks) or failed
    server.shutdown()
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
