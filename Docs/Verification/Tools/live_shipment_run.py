"""Generates the parcel tables (Schemas/shipments_sqlserver.sql, shipments_postgres.sql, shipments_mysql.sql) with ShipmentTables=Parcel:ParcelItem for a live SQL Server, PostgreSQL or MySQL
database, makes the tables afresh before each API stack, starts the stack on a port over them, plays shipment_check.py and then sends the same "ship the open lines" many times at once.

  python live_shipment_run.py mssql --host <server> --db InvoiceSystem_test --stack api,python
  python live_shipment_run.py pg --host localhost --db <database> --user <login> --stack api,python,rust     (password in PGPASSWORD)
  python live_shipment_run.py mysql --host 127.0.0.1 --db <database> --user <login> --stack api,python,rust  (password in MYSQL_PWD)

SQL Server uses Windows authentication and the ship schema. The tables are dropped and made again, so give a test database. The password is read from the environment and only handed to the
generator, the client and the servers of the run, never written to a file."""
import argparse
import os
import shutil
import sys
import tempfile
from pathlib import Path

from common import cli_dir, cli_exe, home, run
from live_inbound_run import KINDS, PASSWORDS, STACKS
from live_party_run import play

TOOLS = Path(__file__).resolve().parent
SETTINGS = {"ShipmentTables": "Parcel:ParcelItem", "CarrierTrackingUrls": "UPS=https://tracking.example.test/ups?n={number}"}
TABLES = "ParcelOrder,ParcelOrderLine,Parcel,ParcelItem"
MYSQL_TABLES = "parcel_order,parcel_order_line,parcel,parcel_item"
SCHEMAS = {"mssql": "shipments_sqlserver.sql", "pg": "shipments_postgres.sql", "mysql": "shipments_mysql.sql"}


def apply_schema(args, runner):
    file = str(TOOLS / "Schemas" / SCHEMAS[args.kind])
    if args.kind == "mssql":
        command = ["sqlcmd", "-S", args.host, "-E", "-d", args.db, "-b", "-I", "-i", file]
    else:
        command = [sys.executable, runner, "--engine", {"pg": "postgres", "mysql": "mysql"}[args.kind], "--host", args.host, "--db", args.db, "--allow-multi", "--file", file,
                   "--user", args.user or "", "--password-env", PASSWORDS[args.kind]]
    result = run(command)
    if result.returncode != 0:
        raise SystemExit("the schema could not be made: " + (result.stdout + result.stderr)[-600:])


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("kind", choices=list(KINDS))
    parser.add_argument("--host", required=True)
    parser.add_argument("--db", required=True)
    parser.add_argument("--user")
    parser.add_argument("--stack", default="api")
    parser.add_argument("--sql-runner", help="PostgreSQL and MySQL: path of a one-file SQL runner with the options of sql_run.py")
    parser.add_argument("--python", default=sys.executable, help="the Python that has the generated requirements.txt installed (a virtual environment)")
    parser.add_argument("--port", type=int, default=5192)
    parser.add_argument("--requests", type=int, default=20)
    parser.add_argument("--rounds", type=int, default=3)
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--cli-dir")
    args = parser.parse_args()

    password = os.environ.get(PASSWORDS.get(args.kind, ""), "")
    cli = cli_dir(args.cli_dir)
    work = Path(tempfile.gettempdir()) / f"live_shipment_{args.kind}"
    name = "LiveShipment" + args.kind.title()
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    if args.kind == "mssql" and "rust" in stacks:
        print("rust: the generator refuses Rust over SQL Server (sqlx cannot read it)")
        stacks.remove("rust")

    settings = {"ProjectName": name, "Stacks": ",".join(STACKS[s] for s in stacks), "EnumTables": "none", "AccessMode": "Ef", "DatabaseProvider": KINDS[args.kind], "DatabaseName": args.db, **SETTINGS}
    if args.kind != "mssql":
        settings["DatabaseUser"] = args.user or ""
        settings["OnlyTables"] = MYSQL_TABLES if args.kind == "mysql" else TABLES
    if args.kind == "mysql":
        settings["NamingStyle"] = "Pascal"

    apply_schema(args, args.sql_runner)
    if not args.no_generate:
        shutil.rmtree(work, ignore_errors=True)
        connect = ["--provider", KINDS[args.kind], "-S", args.host, "-d", args.db]
        if args.kind == "mssql":
            connect += ["-E", "--schema", "ship"]
        else:
            connect += ["-U", args.user or ""]
            if args.kind == "pg":
                connect += ["--schema", "shipping"]
            if password:
                connect += ["-P", password]
        projects = home(cli) / "Projects"
        projects.mkdir(parents=True, exist_ok=True)
        config = projects / f"{name}.config"
        config.write_text("".join(f"{k}={v}\n" for k, v in settings.items()), encoding="utf-8")
        try:
            result = run([cli_exe(cli), "generate", *connect, "--project", name, "-o", work, "--essentials", "--force"])
        finally:
            config.unlink(missing_ok=True)
        output = result.stdout + result.stderr
        print((result.stdout.strip().splitlines() or [""])[-1])
        problems = [line.strip() for line in output.splitlines() if line.strip().startswith(("Error", "Warning"))]
        print(len(problems), "errors and warnings", problems[:5])
        if any(p.startswith("Error") for p in problems) or result.returncode != 0:
            print(output[-1500:].replace(password, "***") if password else output[-1500:])
            return 1

    failed = False
    for stack in stacks:
        for checks in ([("shipment_check.py", ["parcel"])], [("shipment_race_check.py", [])]):
            apply_schema(args, args.sql_runner)
            failed = play(args, stack, work, password, checks) or failed
    print("output:", work)
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
