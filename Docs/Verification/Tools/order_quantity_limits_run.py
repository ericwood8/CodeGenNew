"""Plays OrderQuantityTables with a product table limited to an owner or a tenant against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/order_quantity.sql.

  python order_quantity_limits_run.py [--kind owner|tenant] [--stack api,python,rust] [--port 5199] [--python <python with the generated requirements>]

Adds the owner column (OwnedTables=RuleProduct, OwnedChildren=false) or the tenant columns (TenantTable=RuleTenant on the product and the order lines) to the scratch copy, generates with ApiAuth, starts each API with a random
Jwt__Key and signs its own tokens. GET order-rule answers a product only to a caller who may see it (an administrator sees every owner's), and a save is judged by the product's rule."""
import argparse
import base64
import hashlib
import hmac
import json
import os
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
from order_quantity_run import REFUSED, SETTINGS
from rate_auth_run import serve

NAME = "OrderLimits"
LINES = "/api/ruleorderlines"

OWNER_SQL = "ALTER TABLE RuleProduct ADD COLUMN EmployeeId INTEGER NOT NULL DEFAULT 1;\nUPDATE RuleProduct SET EmployeeId = 2 WHERE Name = 'Bolt';\n"
TENANT_SQL = """INSERT INTO RuleTenant (Name) VALUES ('North'), ('South');
UPDATE RuleProduct SET RuleTenantId = 2 WHERE Name = 'Bolt';
"""
TENANT_COLUMN = "    RuleTenantId INTEGER NOT NULL DEFAULT 1 REFERENCES RuleTenant (RuleTenantId),"
TENANT_TABLE = "CREATE TABLE RuleTenant (RuleTenantId INTEGER PRIMARY KEY AUTOINCREMENT, Name VARCHAR(60) NOT NULL);"


def schema_for(kind, extra):
    text = (TOOLS / "Schemas" / "order_quantity.sql").read_text(encoding="utf-8")
    if kind == "tenant":
        for table in ("RuleProduct", "RuleOrder", "RuleOrderLine"):
            text = text.replace(f"CREATE TABLE {table} (", f"CREATE TABLE {table} (\n{TENANT_COLUMN}")
        text = TENANT_TABLE + "\n" + text
    return text + "\n" + extra


KINDS = {
    "owner": (OWNER_SQL, ["ApiAuth=true", "AuthProvider=Local", "OwnedTables=RuleProduct", "OwnerColumn=EmployeeId", "OwnedChildren=false"]),
    "tenant": (TENANT_SQL, ["ApiAuth=true", "AuthProvider=Local", "TenantTable=RuleTenant", "TenantColumn=RuleTenantId", "NoTenantTables=RuleCartItem,RulePriceList,RulePrice"]),
}


def token(key, **claims):
    part = lambda value: base64.urlsafe_b64encode(json.dumps(value).encode()).rstrip(b"=")
    claims = {"sub": "zz", "name": "zz", "iss": NAME + ".Api", "aud": NAME, "exp": int(time.time()) + 3600, "nbf": int(time.time()) - 60, **claims}
    signed = part({"alg": "HS256", "typ": "JWT"}) + b"." + part(claims)
    return (signed + b"." + base64.urlsafe_b64encode(hmac.new(key.encode(), signed, hashlib.sha256).digest()).rstrip(b"=")).decode()


def checks(kind, stack, base, key):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:300])
        if not ok:
            failures.append(label)

    def client(**claims):
        return httpx.Client(base_url=base, timeout=120, headers={"Authorization": "Bearer " + token(key, **claims)})

    if kind == "owner":
        first, second = client(role="Member", employeeId="1"), client(role="Member", employeeId="2")
        admin = client(role="Administrator")
    else:
        first, second = client(role="Administrator", tenant="1"), client(role="Administrator", tenant="2")
        admin = None
    wire, bolt = 1, 2

    def rule(who, product):
        reply = who.get(LINES + "/order-rule", params={"product": product})
        return reply.json().get("text") if reply.status_code == 200 else f"{reply.status_code} {reply.text}"

    check("a caller reads the rule of its own product", rule(first, wire) == "Min 250, multiples of 250" and rule(second, bolt) == "Min 10, multiples of 4", (rule(first, wire), rule(second, bolt)))
    check("and nothing of another's", rule(first, bolt) == "" and rule(second, wire) == "", (rule(first, bolt), rule(second, wire)))
    if admin is not None:
        check("the administrator reads every owner's", rule(admin, wire) == "Min 250, multiples of 250" and rule(admin, bolt) == "Min 10, multiples of 4")

    def line(product, quantity):
        return {"ruleOrderLineId": 0, "ruleOrderId": 1, "ruleProductId": product, "quantity": quantity, "notes": None, "ruleTenantId": 0}

    wrong = first.post(LINES, json=line(wire, 300))
    check("a caller's line is judged by its product's rule", wrong.status_code == 400 and REFUSED in wrong.text, (wrong.status_code, wrong.text))
    made = first.post(LINES, json=line(wire, 500))
    check("an allowed quantity is saved", made.status_code == 201, made.text)
    if kind == "owner":
        other = first.post(LINES, json=line(bolt, 10))
        check("a line naming another owner's product is still judged", other.status_code == 400 and REFUSED in other.text, (other.status_code, other.text))
    if made.status_code == 201:
        first.delete(f"{LINES}/{made.json()['ruleOrderLineId']}")
    return failures


def play(kind, stack, work, port, python):
    key = secrets.token_urlsafe(48)
    command, folder, env = serve(stack, work, port, python, dict(os.environ, Jwt__Key=key, ASPNETCORE_ENVIRONMENT="Development"))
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
            return bool(checks(kind, stack, f"http://localhost:{port}", key))
        finally:
            subprocess.run(["taskkill", "/PID", str(server.pid), "/T", "/F"], capture_output=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--kind", choices=list(KINDS), default="owner")
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5199)
    parser.add_argument("--python", default=sys.executable)
    args = parser.parse_args()
    extra, settings = KINDS[args.kind]
    work = Path(tempfile.gettempdir()) / f"order_limits_{args.kind}"
    work.mkdir(parents=True, exist_ok=True)
    schema = schema_for(args.kind, extra)
    schema_file = work / "schema.sql"
    schema_file.write_text(schema, encoding="utf-8")
    command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", str(schema_file), "--stack", "api,python,rust", "--dir", str(work), "--build-cli"]
    for setting in [s for s in SETTINGS if not s.startswith(("OData", "EditableChildren", "DetailMasterTables"))] + settings:
        command += ["--set", setting]
    result = subprocess.run(command, capture_output=True, text=True)
    print((result.stdout.strip().splitlines() or [""])[-1])
    if result.returncode != 0:
        print(result.stderr[-1500:] or result.stdout[-1500:])
        return 1
    failed = False
    for stack in [s.strip() for s in args.stack.split(",") if s.strip()]:
        with sqlite3.connect(work / f"{NAME}.db") as db:   # each stack starts on an empty copy
            for (table,) in db.execute("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'").fetchall():
                db.execute(f'DROP TABLE "{table}"')
            db.executescript(schema)
        failed = play(args.kind, stack, work / "out", args.port, args.python) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
