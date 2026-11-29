"""Generates ManufacturerNumberTables=ManufacturerProduct for a live SQL Server, PostgreSQL or MySQL database that has the tables (SQL Server: dbo.ManufacturerProduct of InvoiceSystemTableShapes.sql;
PostgreSQL and MySQL: Schemas/manufacturer_numbers_postgres.sql, manufacturer_numbers_mysql.sql), starts each API stack on a port over it and plays manufacturer_number_check.py and
manufacturer_number_race_check.py over HTTP, then removes the rows they made.

  python live_manufacturer_run.py mssql --host <server> --db InvoiceSystem_test --stack api,python --tests
  python live_manufacturer_run.py pg --host localhost --db <database> --user <login> --stack api,python,rust     (password in PGPASSWORD)
  python live_manufacturer_run.py mysql --host 127.0.0.1 --db <database> --user <login> --stack api,python,rust  (password in MYSQL_PWD)

SQL Server uses Windows authentication. The checks add rows, so give a test database. With --tests the generated tests of the feature are run as well."""
import argparse
import os
import shutil
import sys
import tempfile
from pathlib import Path

from common import cli_dir, cli_exe, home, run
from live_inbound_run import KINDS, PASSWORDS, STACKS
from live_party_run import play, tests


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("kind", choices=list(KINDS))
    parser.add_argument("--host", required=True)
    parser.add_argument("--db", required=True)
    parser.add_argument("--user")
    parser.add_argument("--stack", default="api")
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--port", type=int, default=5192)
    parser.add_argument("--tests", action="store_true")
    parser.add_argument("--cli-dir")
    args = parser.parse_args()

    password = os.environ.get(PASSWORDS.get(args.kind, ""), "")
    cli = cli_dir(args.cli_dir)
    work = Path(tempfile.gettempdir()) / f"live_manufacturer_{args.kind}"
    name = "LiveMaker" + args.kind.title()
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    if args.kind == "mssql" and "rust" in stacks:
        print("rust: the generator refuses Rust over SQL Server (sqlx cannot read it)")
        stacks.remove("rust")

    settings = {"ProjectName": name, "Stacks": ",".join(STACKS[s] for s in stacks), "EnumTables": "none", "AccessMode": "Ef", "DatabaseProvider": KINDS[args.kind], "DatabaseName": args.db,
                "ManufacturerNumberTables": "ManufacturerProduct", "OnlyTables": "ManufacturerProduct,ManufacturerProductNumber", "ApiTests": "true", "PythonTests": "true", "RustTests": "true"}
    if args.kind != "mssql":
        settings["DatabaseUser"] = args.user or ""
    if args.kind == "mysql":
        settings["NamingStyle"] = "Pascal"

    shutil.rmtree(work, ignore_errors=True)
    connect = ["--provider", KINDS[args.kind], "-S", args.host, "-d", args.db]
    connect += ["-E"] if args.kind == "mssql" else ["-U", args.user or ""] + (["-P", password] if password else [])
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
    if result.returncode != 0:
        print(output[-1500:].replace(password, "***") if password else output[-1500:])
        return 1

    failed = False
    for stack in stacks:
        if args.tests:
            failed = tests(args, stack, work, name, password, "FullyQualifiedName~ManufacturerProductApiTests", "tests/test_manufacturer_numbers.py", "manufacturer_routes", "manufacturer number") or failed
        failed = play(args, stack, work, password, checks=[("manufacturer_number_check.py", []), ("manufacturer_number_race_check.py", []), ("manufacturer_number_cleanup.py", [])]) or failed
    print("output:", work)
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
