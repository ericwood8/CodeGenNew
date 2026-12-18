"""Plays AccessRequestTables and CreditApplicationAsset against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/access_request.sql (the order tables, a user table, a password reset token table, an asset table and an applicant table).

  python access_request_run.py [--stack api,python,rust] [--port 5196] [--python <python with the generated requirements>] [--no-generate]

A person asks for access without signing in (a pending row, a limit per address); an administrator approves (the customer and the person with no password, and a password setting token) or refuses; a person who is not an administrator is refused;
anyone downloads the credit application file. The administrator's name and password are made up for the run; the other person is a row that copies the administrator's password hash."""
import argparse
import hashlib
import os
import re
import secrets
import socket
import sqlite3
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import httpx

from live_party_run import TOOLS
from rate_auth_run import serve

NAME = "AccessShop"
SETTINGS = ["CartTable=ShopCart", "CartOrderTable=ShopOrder", "CartOrderLineTable=ShopOrderLine", "AccessMode=Ef", "ApiAuth=true", "AuthProvider=Local", "UserTable=ShopUser", "UserNameColumn=Login", "UserAdminColumn=IsAdministrator",
            "CartUserBuyerColumn=ShopBuyerId", "TokenTables=PasswordReset", "AssetTables=ShopAsset", "AccessRequestTables=AccessApplicant", "CreditApplicationAsset=ShopAsset:1", "CartVisitorPerMinute=15"]
ROUTE = "/api/access-request"
CREDIT = "/api/credit-application"


def schema():
    return (TOOLS / "Schemas" / "access_request.sql").read_text(encoding="utf-8")


def sign_in(base, name, password):
    token = httpx.post(base + "/api/auth/login", json={"userName": name, "password": password}, timeout=60).raise_for_status().json()["token"]
    return httpx.Client(base_url=base, timeout=120, headers={"Authorization": "Bearer " + token})


def checks(stack, base, database, password):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:500])
        if not ok:
            failures.append(label)

    def rows(sql, *values):
        with sqlite3.connect(database) as db:
            return db.execute(sql, values).fetchall()

    guest = httpx.Client(base_url=base, timeout=120)
    admin = sign_in(base, os.environ["API_USER"], password)

    file_bytes = b"%PDF-1.4 credit application " + secrets.token_bytes(16)
    uploaded = admin.post("/api/shopassets/upload", files={"file": ("credit-application.pdf", file_bytes, "application/pdf")})
    check("an administrator stores the credit application file as row 1", uploaded.status_code == 201 and uploaded.json().get("shopAssetId") == 1, uploaded.text)
    reply = guest.get(CREDIT)
    check("anyone downloads the credit application without signing in", reply.status_code == 200 and reply.content == file_bytes, reply.text[:200])
    check("the download is named as the file was", "credit-application.pdf" in reply.headers.get("content-disposition", ""), reply.headers)

    form = {"name": "Ann Electric", "email": "Ann.Electric@example.test", "company": "Ann Electric Co", "phone": "555-0100"}
    reply = guest.post(ROUTE, json=form)
    check("a person with no sign-in asks for access", reply.status_code == 201 and "received" in reply.text, reply.text)
    row = rows("SELECT Name, Email, Company, Phone, Status FROM AccessApplicant ORDER BY AccessApplicantId")
    check("the request is a pending row with every box", row == [("Ann Electric", "Ann.Electric@example.test", "Ann Electric Co", "555-0100", "pending")], row)

    for label, body, text in [("a missing email", {"name": "No Mail"}, "required"), ("an email without an at sign", {"name": "No At", "email": "nobody"}, "valid email"),
                              ("a box that is too long", {"name": "x" * 61, "email": "long@example.test"}, "longer than 60")]:
        reply = guest.post(ROUTE, json=body)
        check(f"{label} is refused with a sentence", reply.status_code == 400 and text in reply.text, reply.text)
    check("a refused request stores nothing", rows("SELECT COUNT(*) FROM AccessApplicant") == [(1,)])

    reply = guest.post(ROUTE + "/1/approve")
    check("approving needs a sign-in", reply.status_code == 401, reply.status_code)
    with sqlite3.connect(database) as db:
        hashed = db.execute("SELECT PasswordHash FROM ShopUser WHERE Login = ?", (os.environ["API_USER"],)).fetchone()[0]
        db.execute("INSERT INTO ShopUser (Login, PasswordHash, IsAdministrator) VALUES ('clerk', ?, 0)", (hashed,))
    clerk = sign_in(base, "clerk", password)
    check("a person who is not an administrator may not approve", clerk.post(ROUTE + "/1/approve").status_code == 403)
    check("and the request is still pending", rows("SELECT Status FROM AccessApplicant WHERE AccessApplicantId = 1") == [("pending",)])

    reply = admin.post(ROUTE + "/1/approve")
    body = reply.json() if reply.status_code == 200 else {}
    check("an administrator approves", reply.status_code == 200 and body.get("status") == "approved" and body.get("customer") and body.get("user"), reply.text)
    token = body.get("token") or ""
    check("the answer has a password setting token", re.fullmatch(r"[0-9a-f]{64}", token) is not None, body)
    check("the request is approved", rows("SELECT Status FROM AccessApplicant WHERE AccessApplicantId = 1") == [("approved",)])
    check("a customer row holds the name and the email", rows("SELECT Name, Email FROM ShopBuyer WHERE ShopBuyerId = ?", body.get("customer")) == [("Ann Electric", "Ann.Electric@example.test")])
    check("a user row has the email as its name, no password and the customer", rows("SELECT Login, PasswordHash, ShopBuyerId, IsAdministrator FROM ShopUser WHERE ShopUserId = ?", body.get("user")) == [("Ann.Electric@example.test", "!", body.get("customer"), 0)])
    check("the token is stored as its hash, unused, for the person", rows("SELECT TokenHash, UsedOn, ShopUserId FROM PasswordReset") == [(hashlib.sha256(token.encode()).hexdigest(), None, body.get("user"))])
    check("nobody can sign in as the new person yet", httpx.post(base + "/api/auth/login", json={"userName": "Ann.Electric@example.test", "password": "!"}, timeout=60).status_code == 401)

    check("a request already decided cannot be approved again", admin.post(ROUTE + "/1/approve").status_code == 409)
    check("or refused", admin.post(ROUTE + "/1/refuse").status_code == 409)
    check("an unknown request is a 404", admin.post(ROUTE + "/99/approve").status_code == 404)

    guest.post(ROUTE, json={"name": "Bob Wiring", "email": "bob@example.test"}).raise_for_status()
    reply = admin.post(ROUTE + "/2/refuse")
    check("an administrator refuses a request", reply.status_code == 200 and reply.json().get("status") == "refused", reply.text)
    check("a refusal makes no person and no customer", rows("SELECT COUNT(*) FROM ShopUser") == [(3,)] and rows("SELECT COUNT(*) FROM ShopBuyer") == [(1,)], rows("SELECT Login FROM ShopUser"))

    guest.post(ROUTE, json={"name": "Ann Again", "email": "ann.electric@example.test"}).raise_for_status()
    reply = admin.post(ROUTE + "/3/approve")
    check("a user name that exists already is a 409 and nothing is made", reply.status_code == 409 and "exists already" in reply.text and rows("SELECT Status FROM AccessApplicant WHERE AccessApplicantId = 3") == [("pending",)] and rows("SELECT COUNT(*) FROM ShopBuyer") == [(1,)], reply.text)

    limited = 0
    for _ in range(25):
        if guest.post(ROUTE, json={"name": "Spam", "email": "spam@example.test"}).status_code == 429:
            limited += 1
    check("one address is stopped after CartVisitorPerMinute requests", limited > 0, limited)
    return failures


def play(stack, work, database, port, python):
    with sqlite3.connect(database) as db:
        db.execute("PRAGMA foreign_keys = OFF")
        for (name,) in db.execute("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'").fetchall():
            db.execute(f'DROP TABLE "{name}"')
        db.executescript(schema())
    user, password = "zz_" + secrets.token_hex(3), secrets.token_urlsafe(18)
    environment = dict(os.environ, Jwt__Key=secrets.token_urlsafe(48), ASPNETCORE_ENVIRONMENT="Development")
    command, folder, env = serve(stack, work, port, python, environment)
    log = work / f"serve_{stack}.log"
    with open(log, "w") as out:
        server = subprocess.Popen(command, cwd=folder, env=env, stdout=out, stderr=subprocess.STDOUT)
        try:
            deadline = time.time() + 600
            while time.time() < deadline and server.poll() is None:
                try:
                    socket.create_connection(("localhost", port), timeout=1).close()
                    break
                except OSError:
                    time.sleep(2)
            if server.poll() is not None:
                print(stack, "the server stopped:", "\n".join(log.read_text(errors="replace").splitlines()[-15:]))
                return True
            time.sleep(2)
            base = f"http://localhost:{port}"
            httpx.post(base + "/api/auth/first-person", json={"userName": user, "password": password}, timeout=60).raise_for_status()
            os.environ["API_USER"] = user
            return bool(checks(stack, base, database, password))
        finally:
            subprocess.run(["taskkill", "/PID", str(server.pid), "/T", "/F"], capture_output=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5196)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "access_request_run"))
    parser.add_argument("--no-generate", action="store_true")
    args = parser.parse_args()
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    if not args.no_generate:
        work.mkdir(parents=True, exist_ok=True)
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "access_request", "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
        for setting in SETTINGS:
            command += ["--set", setting]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        print("\n".join(line.strip() for line in result.stdout.splitlines() if line.strip().startswith(("Error", "Warning")))[:1500])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in stacks:
        failed = play(stack, work / "out", database, args.port, args.python) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
