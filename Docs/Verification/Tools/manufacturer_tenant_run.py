"""Plays ManufacturerNumberTables over two tenants against the ASP.NET, Python and Rust APIs on a scratch SQLite copy of Schemas/manufacturer_numbers_tenants.sql, or on a live database.

  python manufacturer_tenant_run.py [--stack api,python,rust] [--port 5196] [--python <python with the generated requirements>]
  python manufacturer_tenant_run.py mssql --host <server> --db InvoiceSystem_test --stack api,python --tests
  python manufacturer_tenant_run.py pg --host localhost --db <database> --user <login> [--tests]       (password in PGPASSWORD)
  python manufacturer_tenant_run.py mysql --host 127.0.0.1 --db <database> --user <login> [--tests]    (password in MYSQL_PWD)

A live database needs the tables of Schemas/manufacturer_tenants_sqlserver.sql (a maker schema, Windows authentication), manufacturer_tenants_postgres.sql or manufacturer_tenants_mysql.sql. The rows the
checks add are removed again. With --tests the generated tests of the feature are run as well. Rust does not read SQL Server.

Generates with ApiAuth, TenantTable=Tenant and OData into a scratch folder, then for each stack empties the database, starts the API with a random Jwt__Key and signs its own tokens for an administrator of
each tenant. Both tenants hold the same manufacturer and catalog number, each finds and addresses only its own product, a repeat within a tenant is refused, and (ASP.NET) so is one written through OData with
another tenant named in the body."""
import argparse
import base64
import hashlib
import hmac
import json
import os
import secrets
import shutil
import socket
import sqlite3
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import httpx

from common import cli_dir
from common import home, cli_exe, run
from live_inbound_run import KINDS, PASSWORDS, STACKS, connection_string, url
from live_party_run import TOOLS, tests
from rate_auth_run import serve

NAME = "MakerTenants"
SETTINGS = ["ManufacturerNumberTables=ManufacturerProduct", "TenantTable=Tenant", "ApiAuth=true", "AuthProvider=Local", "OData=true", "AccessMode=Ef"]

class Names:
    """The routes and the JSON names of a product table, its numbers table and the tenant column."""

    def __init__(self, product, tenant_table):
        camel = product[0].lower() + product[1:]
        self.products = f"/api/{product.lower()}s"
        self.numbers = f"/api/{product.lower()}numbers"
        self.tenants = f"/api/{tenant_table.lower()}s"
        self.key = camel + "Id"
        self.number_key = camel + "NumberId"
        self.tenant = tenant_table[0].lower() + tenant_table[1:] + "Id"


def token(key, name, tenant):
    part = lambda value: base64.urlsafe_b64encode(json.dumps(value).encode()).rstrip(b"=")
    claims = {"sub": "zz", "name": "zz", "role": "Administrator", "iss": name + ".Api", "aud": name, "exp": int(time.time()) + 3600, "nbf": int(time.time()) - 60}
    if tenant is not None:   # no tenant claim: a platform administrator
        claims["tenant"] = str(tenant)
    signed = part({"alg": "HS256", "typ": "JWT"}) + b"." + part(claims)
    return (signed + b"." + base64.urlsafe_b64encode(hmac.new(key.encode(), signed, hashlib.sha256).digest()).rstrip(b"=")).decode()


def checks(stack, base, key, name, names):
    failures = []

    def check(label, ok, detail=""):
        print(stack, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:300])
        if not ok:
            failures.append(label)

    def client(tenant):
        return httpx.Client(base_url=base, timeout=120, headers={"Authorization": "Bearer " + token(key, name, tenant)})

    one, two = sorted(row[names.tenant] for row in client(None).get(names.tenants).raise_for_status().json())[:2]
    first, second = client(one), client(two)
    PRODUCTS, NUMBERS, KEY = names.products, names.numbers, names.key

    def product(number, **more):
        return {KEY: 0, names.tenant: 0, "manufacturerCode": "SQD", "catalogNumber": number, "description": "Test", **more}

    def taken(reply):
        return reply.status_code == 409 and "manufacturer-number-taken" in reply.text

    def found(client, number):
        return [row[KEY] for row in client.get(PRODUCTS + "/by-number", params={"value": number}).json()]

    mine, theirs = first.post(PRODUCTS, json=product("QO120")), second.post(PRODUCTS, json=product("QO120"))
    check("each tenant holds the same pair", mine.status_code == 201 and theirs.status_code == 201, (mine.text, theirs.text))
    mine, theirs = mine.json()[KEY], theirs.json()[KEY]
    check("a repeat within a tenant is refused", taken(second.post(PRODUCTS, json=product(" qo120 "))))
    check("a tenant naming another in the body is judged in its own", taken(second.post(PRODUCTS, json=product("QO120", **{names.tenant: one}))))
    check("each tenant finds only its own product", found(first, "QO120") == [mine] and found(second, "QO120") == [theirs], (found(first, "QO120"), found(second, "QO120")))
    for client, key_of in ((first, mine), (second, theirs)):
        reply = client.get(PRODUCTS + "/by-manufacturer/SQD/QO120")
        check(f"the address answers the tenant's own product ({key_of})", reply.status_code == 200 and reply.json()[KEY] == key_of, reply.text)
    added = first.post(NUMBERS, json={names.number_key: 0, names.tenant: 0, KEY: mine, "numberType": "Replaced", "numberValue": "OLD1", "notes": None})
    check("an old number is added", added.status_code == 201, added.text)
    check("the old number leads to the product in its tenant", found(first, "OLD1") == [mine] and first.get(PRODUCTS + "/by-manufacturer/SQD/OLD1", follow_redirects=False).status_code == 307)
    other = second.get(PRODUCTS + "/by-manufacturer/SQD/OLD1", follow_redirects=False)
    check("and not in the other tenant", found(second, "OLD1") == [] and other.status_code == 404, other.text)
    if stack == "api":
        odata = PRODUCTS.replace("/api/", "/odata/")
        only = second.post(PRODUCTS, json=product("ONLY2")).json()[KEY]
        repeat = second.post(odata, json=product("ONLY2", **{names.tenant: one}))
        check("an OData add that repeats a pair of its tenant is refused", taken(repeat), (repeat.status_code, repeat.text))
        row = second.post(PRODUCTS, json=product("MOVE")).json()
        change = second.put(f"{odata}/{row[KEY]}", json={**row, "catalogNumber": "ONLY2", names.tenant: one})
        check("an OData change into a pair of its tenant is refused", taken(change), (change.status_code, change.text))
        check("the product is held once", found(second, "ONLY2") == [only], found(second, "ONLY2"))
    # the tables hold only what these checks add, so every row of both tenants goes again
    for signed in (first, second):
        for rows, route, id_name in ((signed.get(NUMBERS).json(), NUMBERS, names.number_key), (signed.get(PRODUCTS).json(), PRODUCTS, KEY)):
            for row in rows:
                signed.delete(f"{route}/{row[id_name]}").raise_for_status()
    return failures


def play(stack, work, port, python, environment, name, names):
    key = secrets.token_urlsafe(48)
    command, folder, env = serve(stack, work, port, python, dict(environment, Jwt__Key=key, ASPNETCORE_ENVIRONMENT="Development"))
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
            return bool(checks(stack, f"http://localhost:{port}", key, name, names))
        finally:
            subprocess.run(["taskkill", "/PID", str(server.pid), "/T", "/F"], capture_output=True)


def database_environment(args, stack, password):
    """The variables that point the API of one stack at the live database."""
    env = dict(os.environ)
    if stack == "api":
        env["ConnectionStrings__DbConnectionString"] = connection_string(args.kind, args.host, args.db, args.user, password)
    elif stack == "python":
        env["DATABASE_URL"] = url(args.kind, args.host, args.db, args.user, password)
    elif args.kind == "pg":
        env.update(PGHOST=args.host.split(":")[0], PGUSER=args.user or "", PGDATABASE=args.db)
    else:
        env.update(MYSQL_HOST=args.host.split(":")[0], MYSQL_USER=args.user or "", MYSQL_DATABASE=args.db)
    return env


def live(args, stacks):
    password = os.environ.get(PASSWORDS.get(args.kind, ""), "")
    cli = cli_dir(args.cli_dir)
    name = "LiveTenant" + args.kind.title()
    work = Path(tempfile.gettempdir()) / f"live_tenant_{args.kind}"
    if args.kind == "mssql" and "rust" in stacks:
        print("rust: the generator refuses Rust over SQL Server (sqlx cannot read it)")
        stacks.remove("rust")
    settings = {"ProjectName": name, "Stacks": ",".join(STACKS[s] for s in stacks), "EnumTables": "none", "DatabaseProvider": KINDS[args.kind], "DatabaseName": args.db,
                "ManufacturerNumberTables": "TenantProduct", "TenantTable": "MakerTenant", "TenantColumn": "MakerTenantId", "ApiAuth": "true", "AccessMode": "Ef",
                "OnlyTables": "MakerTenant,TenantProduct,TenantProductNumber", "ApiTests": "true", "PythonTests": "true", "RustTests": "true"}
    if "api" in stacks:
        settings["OData"] = "true"
    if args.kind != "mssql":
        settings["DatabaseUser"] = args.user or ""
    if args.kind == "mysql":
        settings["NamingStyle"] = "Pascal"
    shutil.rmtree(work, ignore_errors=True)
    connect = ["--provider", KINDS[args.kind], "-S", args.host, "-d", args.db]
    connect += ["-E", "--schema", "maker"] if args.kind == "mssql" else ["-U", args.user or ""] + (["-P", password] if password else [])
    projects = home(cli) / "Projects"
    projects.mkdir(parents=True, exist_ok=True)
    config = projects / f"{name}.config"
    config.write_text("".join(f"{k}={v}\n" for k, v in settings.items()), encoding="utf-8")
    try:
        result = run([cli_exe(cli), "generate", *connect, "--project", name, "-o", work, "--essentials", "--force"])
    finally:
        config.unlink(missing_ok=True)
    output = (result.stdout + result.stderr).replace(password, "***") if password else result.stdout + result.stderr
    print((result.stdout.strip().splitlines() or [""])[-1])
    print("\n".join(line.strip() for line in output.splitlines() if line.strip().startswith(("Error", "Warning")))[:1500])
    if result.returncode != 0:
        print(output[-1500:])
        return 1
    failed = False
    names = Names("TenantProduct", "MakerTenant")
    for stack in stacks:
        if args.tests:
            failed = tests(args, stack, work, name, password, "FullyQualifiedName~TenantProductApiTests", "tests/test_manufacturer_numbers.py", "manufacturer_routes", "manufacturer number") or failed
        failed = play(stack, work, args.port, args.python, database_environment(args, stack, password), name, names) or failed
    print("output:", work)
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("kind", nargs="?", choices=list(KINDS), help="a live database; without it a scratch SQLite copy")
    parser.add_argument("--host")
    parser.add_argument("--db")
    parser.add_argument("--user")
    parser.add_argument("--tests", action="store_true", help="live: also run the generated tests of the feature")
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5196)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "maker_tenants"))
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--cli-dir")
    args = parser.parse_args()
    if args.kind:
        if not args.host or not args.db:
            parser.error("a live database needs --host and --db")
        return live(args, [s.strip() for s in args.stack.split(",") if s.strip()])
    cli_dir(args.cli_dir)
    work = Path(args.dir)
    database = work / f"{NAME}.db"
    schema = (TOOLS / "Schemas" / "manufacturer_numbers_tenants.sql").read_text(encoding="utf-8")
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), NAME, "--schema", "manufacturer_numbers_tenants", "--stack", "api,python,rust", "--dir", str(work)]
        for setting in SETTINGS:
            command += ["--set", setting]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in [s.strip() for s in args.stack.split(",") if s.strip()]:
        with sqlite3.connect(database) as db:   # each stack starts on an empty copy
            for (table,) in db.execute("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'").fetchall():
                db.execute(f'DROP TABLE "{table}"')
            db.executescript(schema)
        failed = play(stack, work / "out", args.port, args.python, os.environ, NAME, Names("ManufacturerProduct", "Tenant")) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
