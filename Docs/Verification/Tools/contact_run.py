"""Plays GET contact and POST contact of BranchTables and SupportMessageTable against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/contact.sql.

  python contact_run.py [--stack api,python,rust] [--port 5196] [--python <python with the generated requirements>] [--no-generate]

The branches are answered without a sign-in, a message is stored once with its values trimmed and cut to the columns, a refused message stores nothing, and one address is limited to CartVisitorPerMinute requests a minute."""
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

NAME = "ContactShop"
SETTINGS = ["BranchTables=Branch", "SupportMessageTable=SupportMessage", "CartVisitorPerMinute=15", "AccessMode=Ef"]
ROUTE = "/api/contact"
DATABASE = Path(tempfile.gettempdir()) / "contact_run" / f"{NAME}.db"


def rows():
    db = sqlite3.connect(DATABASE)
    try:
        return db.execute("SELECT Name, Email, Subject, Message, CreatedOn FROM SupportMessage ORDER BY SupportMessageId").fetchall()
    finally:
        db.close()


def checks(stack, base):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    client = httpx.Client(base_url=base, timeout=120)

    reply = client.get(ROUTE)
    body = reply.json() if reply.status_code == 200 else {}
    branches = body.get("branches", [])
    check("the branches are answered without a sign-in, by name", reply.status_code == 200 and [b["name"] for b in branches] == ["Dallas", "Stuart"], reply.text)
    check("a branch has its address, hours, phone, email and map link", branches[:1] == [{"name": "Dallas", "address": "1 Main St", "hours": "Mon to Fri 6 to 6", "phone": "555-0100", "email": "dallas@example.test", "mapUrl": "https://maps.example.test/dallas"}], branches[:1])
    check("a branch with no email has null", branches[1:2] and branches[1]["email"] is None, branches)
    check("the answer says a message may be sent", body.get("canMessage") is True, body)

    before = len(rows())
    reply = client.post(ROUTE, json={"name": "  Ann Electric  ", "email": " ann@example.test ", "subject": "Quote", "message": "Please call me."})
    check("a message is answered 201", reply.status_code == 201 and reply.json().get("received") is True, reply.text)
    stored = rows()[before:]
    check("one row is stored with the values trimmed and the received time", len(stored) == 1 and stored[0][:4] == ("Ann Electric", "ann@example.test", "Quote", "Please call me.") and str(stored[0][4]).startswith("20"), stored)

    reply = client.post(ROUTE, json={"name": "N" * 60, "email": "bob@example.test", "subject": "S" * 50, "message": "M" * 300})
    stored = rows()[before + 1:]
    check("long values are cut to the columns", reply.status_code == 201 and len(stored) == 1 and [len(v) for v in stored[0][:4] if v is not None] == [30, 16, 20, 100], stored)

    reply = client.post(ROUTE, json={"name": "Cy", "email": "cy@example.test", "subject": "   ", "message": "No subject"})
    stored = rows()[before + 2:]
    check("a blank optional value is stored as null", reply.status_code == 201 and len(stored) == 1 and stored[0][2] is None, stored)

    count = len(rows())
    refused = {
        "no email": {"name": "Di", "message": "Hello"},
        "no message": {"name": "Di", "email": "di@example.test"},
        "a blank message": {"name": "Di", "email": "di@example.test", "message": "   "},
        "no name": {"email": "di@example.test", "message": "Hello"},
        "an email with no at sign": {"name": "Di", "email": "di.example.test", "message": "Hello"},
    }
    answers = {label: client.post(ROUTE, json=body) for label, body in refused.items()}
    for label, reply in answers.items():
        check(f"{label} is refused with one sentence", reply.status_code == 400 and bool(reply.json().get("detail")), reply.text)
    check("the sentence names the missing value", "Email" in answers["no email"].json().get("detail", "") and "Message" in answers["no message"].json().get("detail", ""), [r.text for r in answers.values()])
    check("a refused message stores nothing", len(rows()) == count, rows())

    limited = 0
    for _ in range(30):
        if client.get(ROUTE).status_code == 429:
            limited += 1
    check("one address is stopped after CartVisitorPerMinute requests", limited > 0, limited)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5196)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(DATABASE.parent))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "contact.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "contact", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in SETTINGS:
            command += ["--set", setting]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in stacks:
        db = sqlite3.connect(work / f"{NAME}.db")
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
