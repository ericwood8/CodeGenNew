"""Plays the stock checks over a scratch SQLite copy of Schemas/stock.sql for the ASP.NET, Python and Rust APIs.

  python stock_sqlite_run.py [--placed] [--stack api,python,rust] [--set KEY=VALUE] [--check script[:argument]] [--port 5197] [--python <python with the generated requirements>]

Generates StockTables=StockLevel into a scratch folder and database, starts the API and runs stock_check.py over HTTP. With --placed it generates stock per location
(Schemas/stock_location.sql, StockLocationTables) and runs stock_location_check.py. Prints one line per check script and one line with the result."""
import argparse
import os
import sys
import tempfile
import subprocess
from pathlib import Path

from common import cli_dir
from live_party_run import TOOLS
from rate_sqlite_run import play

SETTINGS = ["StockTables=StockLevel"]
PLACED_SETTINGS = ["StockLocationTables=ItemLocationStock:StockLocationId", "TreeTables=StockLocation", "ApiAnnotations=true"]


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--schema")
    parser.add_argument("--placed", action="store_true", help="stock per location")
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--set", action="append", default=[], help="KEY=VALUE project setting; repeat")
    parser.add_argument("--check", action="append", default=[], help="a check script, optionally :argument; repeat (default stock_check.py)")
    parser.add_argument("--port", type=int, default=5197)
    parser.add_argument("--python", default=sys.executable, help="the Python that has the generated requirements.txt installed")
    parser.add_argument("--dir", default=str(Path(tempfile.gettempdir()) / "stock_sqlite"))
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--cli-dir")
    args = parser.parse_args()
    cli_dir(args.cli_dir)
    work = Path(args.dir)
    database = work / "StockSqlite.db"
    os.environ["STOCK_SQLITE"] = str(database)   # stock_check.py moves the end of a hold into the past through this file
    args.schema = args.schema or ("stock_location" if args.placed else "stock")
    schema = (TOOLS / "Schemas" / f"{args.schema}.sql").read_text(encoding="utf-8")
    checks = args.check or ["stock_location_check.py" if args.placed else "stock_check.py"]
    settings = {item.partition("=")[0]: item.partition("=")[2] for item in (PLACED_SETTINGS if args.placed else SETTINGS) + args.set}
    if not args.no_generate:
        command = [sys.executable, str(TOOLS / "new_scratch_project.py"), "StockSqlite", "--schema", args.schema, "--stack", "api,python,rust", "--dir", str(work)]
        for key, value in settings.items():
            command += ["--set", f"{key}={value}"]
        result = subprocess.run(command, capture_output=True, text=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in [s.strip() for s in args.stack.split(",") if s.strip()]:
        failed = play(stack, work / "out", database, schema, args.port, args.python, checks) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
