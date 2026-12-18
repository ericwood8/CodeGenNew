"""Plays the forgotten user name and password routes of PasswordResetTable against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/password_reset.sql.

  python password_reset_run.py [--stack api,python,rust] [--port 5196] [--python <python with the generated requirements>] [--no-generate]

POST /api/auth/forgot and remind answer 202 with the same sentence whether or not the person exists and write a message row to the Mail queue only for a person with an email; the code in the message is the
only place it exists (the token table holds its hash); POST /api/auth/reset spends the code once, sets the password so the person can sign in, and refuses a short password, an unknown, used or expired
code the same way; one address is limited to PasswordResetPerMinute requests a minute."""
import argparse
import hashlib
import json
import os
import secrets
import sqlite3
import subprocess
import sys
import tempfile
from pathlib import Path

import httpx

from live_party_run import TOOLS
from order_quantity_run import play

NAME = "ResetShop"
SETTINGS = ["ApiAuth=true", "AuthProvider=Local", "UserTable=Employee", "UserNameColumn=Login", "UserRoleColumn=IsManager", "UserAdminColumn=IsAdministrator", "TokenTables=PasswordReset:CodeHash:ExpiresOn:UsedOn", "QueueTables=Mail",
            "PasswordResetTable=PasswordReset", "PasswordResetEmail=Email", "PasswordResetQueue=Mail:ToAddress:Body", "PasswordResetPerMinute=40", "AccessMode=Ef"]
FORGOT, REMIND, RESET, LOGIN = "/api/auth/forgot", "/api/auth/remind", "/api/auth/reset", "/api/auth/login"
SENT = "If that person is known, a message has been sent to them."
PASSWORD = "A new password 42"


def messages(database, kind=None):
    db = sqlite3.connect(database)
    rows = [(to, json.loads(body), status) for to, body, status in db.execute("SELECT ToAddress, Body, Status FROM Mail ORDER BY MailId").fetchall()]
    db.close()
    return [row for row in rows if kind is None or row[1]["kind"] == kind]


def checks(database):
    def run(stack, base):
        failures = []

        def check(label, ok, detail=""):
            print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
            if not ok:
                failures.append(label)

        client = httpx.Client(base_url=base, timeout=120)

        def signs_in(name, password):
            return client.post(LOGIN, json={"userName": name, "password": password}).status_code == 200

        check("the person cannot sign in before a password is set", not signs_in("ann", PASSWORD))

        known = client.post(FORGOT, json={"login": "ann"})
        unknown = client.post(FORGOT, json={"login": "nobody-at-all"})
        no_mail = client.post(FORGOT, json={"login": "nomail"})
        check("forgot answers 202 with the same body for a known, an unknown and a person with no email", {known.status_code, unknown.status_code, no_mail.status_code} == {202} and known.json() == unknown.json() == no_mail.json() == {"message": SENT}, [known.text, unknown.text, no_mail.text])
        sent = messages(database, "reset")
        check("only the person with an email has a message, addressed to their email", [(to, body["userName"]) for to, body, _ in sent] == [("ann@example.test", "ann")], sent)
        code = sent[0][1].get("token", "") if sent else ""
        check("the message is a pending queue row carrying a 64 character code", len(code) == 64 and sent[0][2] == "pending", sent)

        db = sqlite3.connect(database)
        stored = [row[0] for row in db.execute("SELECT CodeHash FROM PasswordReset").fetchall()]
        columns = [str(value) for row in db.execute("SELECT * FROM PasswordReset").fetchall() for value in row]
        db.close()
        check("the token table holds the hash of the code and never the code", stored == [hashlib.sha256(code.encode()).hexdigest()] and code not in columns, stored)

        by_email = client.post(FORGOT, json={"login": " ANN@Example.test "})
        check("forgot also finds the person by email in any case", by_email.status_code == 202 and len(messages(database, "reset")) == 2, messages(database, "reset"))
        check("forgot with nothing is refused", client.post(FORGOT, json={"login": " "}).status_code == 400 and client.post(FORGOT, json={}).status_code == 400)

        short = client.post(RESET, json={"token": code, "password": "short"})
        check("a short password is refused and does not spend the code", short.status_code == 400 and short.json().get("type", "").endswith("password-reset-short"), short.text)
        wrong = client.post(RESET, json={"token": "0" * 64, "password": PASSWORD})
        empty = client.post(RESET, json={"password": PASSWORD})
        check("an unknown and a missing code are the same 400", wrong.status_code == empty.status_code == 400 and wrong.json()["detail"] == empty.json()["detail"] and wrong.json().get("type", "").endswith("token-not-valid"), [wrong.text, empty.text])
        done = client.post(RESET, json={"token": code, "password": PASSWORD})
        check("the code sets the new password", done.status_code == 204, done.text)
        check("the person signs in with the new password and not the old one", signs_in("ann", PASSWORD) and not signs_in("ann", "x"))
        again = client.post(RESET, json={"token": code, "password": "Another password 7"})
        check("the code is spent once", again.status_code == 400 and signs_in("ann", PASSWORD), again.text)

        client.post(FORGOT, json={"login": "admin"})
        admin_code = [body["token"] for to, body, _ in messages(database, "reset") if body["userName"] == "admin"][-1]
        db = sqlite3.connect(database)
        db.execute("UPDATE PasswordReset SET ExpiresOn = '2000-01-01 00:00:00' WHERE CodeHash = ?", (hashlib.sha256(admin_code.encode()).hexdigest(),))
        db.commit()
        db.close()
        expired = client.post(RESET, json={"token": admin_code, "password": PASSWORD})
        check("an expired code is refused", expired.status_code == 400 and not signs_in("admin", PASSWORD), expired.text)

        before = len(messages(database, "reset"))
        client.post(FORGOT, json={"login": "shared@example.test"})
        shared = messages(database, "reset")[before:]
        check("an email shared by two people starts a message for each", sorted(body["userName"] for _, body, _ in shared) == ["cy", "dee"], shared)

        client.post(REMIND, json={"email": "shared@example.test"})
        client.post(REMIND, json={"email": "nobody@example.test"})
        reminded = messages(database, "remind")
        check("remind sends the user names of an email and nothing for an unknown email", sorted(body["userName"] for _, body, _ in reminded) == ["cy", "dee"] and all("token" not in body for _, body, _ in reminded), reminded)
        remind = client.post(REMIND, json={"email": "nobody@example.test"})
        check("remind answers the same sentence", remind.status_code == 202 and remind.json() == {"message": SENT} and client.post(REMIND, json={}).status_code == 400, remind.text)

        limited = 0
        for _ in range(60):
            if client.post(FORGOT, json={"login": "nobody"}).status_code == 429:
                limited += 1
        check("one address is stopped after PasswordResetPerMinute requests", limited > 0, limited)
        return failures

    return run


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5196)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "password_reset_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    schema = (TOOLS / "Schemas" / "password_reset.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "password_reset", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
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
        failed = play(stack, work / "out", args.port, args.python, dict(os.environ, Jwt__Key=secrets.token_urlsafe(48)), checks(database)) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
