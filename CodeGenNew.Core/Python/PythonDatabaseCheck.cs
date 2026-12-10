using CodeGenNew.Core.Api;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Python;

/// <summary> <c>app/health.py</c> of the Python API: the database check of the ASP.NET API (<see cref="DatabaseCheckWriter"/>) in Python. It opens the database and turns each way that fails into one
/// sentence with the fix, counts the people who can sign in and the active tenants, writes the result to the log when the API starts, prints it with <c>python -m app.health</c>, and answers
/// <c>GET /api/health/database</c> (the sentences only when ENVIRONMENT is Development) in the shape the sign-in pages read. </summary>
public static class PythonDatabaseCheck
{
    /// <summary> The module. <paramref name="signIn"/>: <c>app.users</c> has <c>count_sign_in</c>; <paramref name="tenants"/>: it counts the active tenants too. </summary>
    public static string File(SqlDialect dialect, bool signIn, bool tenants)
    {
        string explain = dialect switch
        {
            SqlDialect.PostgreSql => Postgres,
            SqlDialect.MySql => MySql,
            SqlDialect.Sqlite => Sqlite,
            _ => SqlServer
        };
        return Text.Replace("§EXPLAIN", explain).Replace("§IMPORT", signIn ? "from app.users import count_sign_in\n" : "")
            .Replace("§SIGNIN", signIn ? (tenants ? SignInTenants : SignInPeople) : "")
            .Replace("§ROUTE", DatabaseCheckWriter.Route).Replace("§UNREACHABLE", DatabaseCheckWriter.Unreachable).Replace("§LOGIN", DatabaseCheckWriter.LoginRefused)
            .Replace("§MISSING", DatabaseCheckWriter.Missing).Replace("§SCHEMA", DatabaseCheckWriter.SchemaMissing).Replace("§NOPEOPLE", DatabaseCheckWriter.NoPeople)
            .Replace("§NOTENANT", DatabaseCheckWriter.NoTenant);
    }

    /// <summary> The function of <c>app/users.py</c> the check calls: the people who have a password and the active tenants (None without a tenant table). </summary>
    public static string CountFunction(DatabaseModel database, ProjectSettings project, Func<string, string> str)
    {
        var (plan, _) = UserTable.Resolve(database, project);
        if (plan is null)
            return "";
        string hash = $"users.c[{str(plan.PasswordHash.DbName)}]";
        var tenant = project.TenantTable is not null ? TenantPlan.TenantTableOf(database, project) : null;
        var o = new System.Text.StringBuilder();
        o.Append("def count_sign_in(session: Session) -> tuple[int, int | None]:\n");
        o.Append("    \"\"\"How many people have a password and can sign in, and how many tenants are active (None without tenants): what the database check of app.health reads.\"\"\"\n");
        o.Append($"    people = session.scalar(select(func.count()).select_from(users).where({hash}.is_not(None), {hash} != \"\")) or 0\n");
        if (tenant is null)
            o.Append("    return people, None\n");
        else
        {
            var columns = new[] { tenant.IsActiveColumn, TenantPlan.DeletedFlagOf(tenant) }.OfType<ColumnModel>().ToList();
            bool named = tenant.Dialect is SqlDialect.SqlServer or SqlDialect.PostgreSql && !tenant.SchemaName.EqualsIgnoreCase(tenant.Dialect == SqlDialect.SqlServer ? "dbo" : "public");
            string lite = $"table({str(tenant.DbTableName)}{string.Concat(columns.Select(c => $", column({str(c.DbName)})"))}" + (named ? $", schema={str(tenant.SchemaName)}" : "") + ")";
            var conditions = new List<string>();
            if (tenant.IsActiveColumn is { } active)
                conditions.Add($"tenants.c[{str(active.DbName)}] == {(active.IsInactive ? "False" : "True")}");
            if (TenantPlan.DeletedFlagOf(tenant) is { } deleted)
                conditions.Add($"tenants.c[{str(deleted.DbName)}] == False");
            o.Append($"    tenants = {lite}\n");
            o.Append($"    active = session.scalar(select(func.count()).select_from(tenants){(conditions.Count > 0 ? ".where(" + string.Join(", ", conditions) + ")" : "")}) or 0\n");
            o.Append("    return people, active\n");
        }
        return o.ToString();
    }

    private const string Text = """"
"""The database check: says why the database cannot serve the API (the server, the login, the database, the tables) and whether anyone can sign in.

Run it with: python -m app.health (it prints each check and ends). The API also writes it to its log when it starts, and GET §ROUTE answers it for the sign-in
pages, with the sentences only when the environment variable ENVIRONMENT is Development (they name the server, the database and the account)."""
import logging
import os
import re
import socket
import sys
import threading

from fastapi import APIRouter
from sqlalchemy import text
from sqlalchemy.exc import SQLAlchemyError
from sqlalchemy.orm import Session

from app.db import engine
§IMPORT
router = APIRouter()
log = logging.getLogger("uvicorn.error")

SETTING_NOTE = " The connection is DATABASE_URL, or the variables listed in .env.example."
LOCAL_HOSTS = {"localhost", ".", "(local)", "127.0.0.1", "::1"}


def _finding(passed: bool, problem: str | None, message: str) -> dict:
    return {"passed": passed, "problem": problem, "message": message}


def _target() -> dict:
    """The server, the database and the account of the connection, and whether the server named is another computer."""
    url = engine.url
    host = url.host or ""
    server = f"{host}:{url.port}" if url.port else host
    account = url.username or f"{os.environ.get('USERDOMAIN', '')}\\{os.environ.get('USERNAME', '')}"
    bare = host.split("\\")[0].split(",")[0].lower()
    elsewhere = bool(bare) and bare not in LOCAL_HOSTS and bare != socket.gethostname().lower()
    return {"server": server, "database": url.database or "", "account": account, "elsewhere": elsewhere, "windows": not url.username}


def _elsewhere(target: dict) -> str:
    if not target["elsewhere"]:
        return ""
    return (f" The connection names the server {target['server']}, which is not this computer ({socket.gethostname()}): if the database is here, use localhost"
            " (with \\InstanceName for a named SQL Server instance).")


def _explain(error: Exception, target: dict) -> dict:
    """One sentence with the fix for a database error; the driver's own error says what happened."""
    original = getattr(error, "orig", None) or error
    message = str(original)
§EXPLAIN    return _finding(False, "§UNREACHABLE", f"The database {target['database']} on {target['server']} could not be opened: {message}{_elsewhere(target)}{SETTING_NOTE}")


def check() -> dict:
    """Opens the database and reads what the sign-in needs."""
    findings: list[dict] = []
    target = _target()
    try:
        with engine.connect() as connection:
            connection.execute(text("SELECT 1"))
        findings.append(_finding(True, None, f"Connected to the database {target['database']} on {target['server']}."))
    except (SQLAlchemyError, OSError) as error:
        findings.append(_explain(error, target))
        return _report(findings)
§SIGNIN    return _report(findings)


def _report(findings: list[dict]) -> dict:
    failed = [f for f in findings if not f["passed"]]
    return {"ready": not failed, "problem": failed[0]["problem"] if failed else None, "findings": findings}


@router.get("§ROUTE")
def database_check() -> dict:
    """The check for the sign-in pages: open, since they read it before anyone can sign in."""
    report = check()
    return report if os.environ.get("ENVIRONMENT", "").lower() == "development" else {**report, "findings": []}


def _log() -> None:
    try:
        for finding in check()["findings"]:
            (log.info if finding["passed"] else log.error)("Database check: %s", finding["message"])
    except Exception:   # the check must never stop the API
        log.exception("Database check could not run.")


def log_at_start() -> None:
    """Writes the check to the log without holding up the start: a server that does not answer takes a while to say so."""
    threading.Thread(target=_log, daemon=True).start()


def main() -> int:
    report = check()
    for finding in report["findings"]:
        print(("ok    " if finding["passed"] else "FAIL  ") + finding["message"])
    print("The database is ready." if report["ready"] else "The database is not ready: fix the first FAIL line and run the check again.")
    return 0 if report["ready"] else 1


if __name__ == "__main__":
    sys.exit(main())

"""";

    private const string SqlServer = """
    numbers = {int(n) for n in re.findall(r"\((-?\d+)\)", message)}
    state = original.args[0] if getattr(original, "args", None) else ""
    named = "\\" in target["server"]
    if state == "IM002" or "Data source name not found" in message:
        return _finding(False, "§UNREACHABLE", "The ODBC driver for SQL Server is not installed: install ODBC Driver 18 for SQL Server, or name an installed one in the environment variable ODBC_DRIVER.")
    if 4060 in numbers:
        return _finding(False, "§MISSING", f"The database {target['database']} cannot be opened on {target['server']}: it is not there, or {target['account']} has no user in it. "
                        f"Restore it from a backup (RESTORE DATABASE [{target['database']}] FROM DISK = '...'), or give the account a user in it.{SETTING_NOTE}")
    if numbers & {18456, 18452, 233} or state == "28000":
        grant = (f"In Management Studio, as an administrator, run: CREATE LOGIN [{target['account']}] FROM WINDOWS; then in the database {target['database']}: CREATE USER [{target['account']}] FOR LOGIN "
                 f"[{target['account']}]; ALTER ROLE db_datareader ADD MEMBER [{target['account']}]; ALTER ROLE db_datawriter ADD MEMBER [{target['account']}]; GRANT EXECUTE TO [{target['account']}];"
                 if target["windows"] else "Check DB_USER and DB_PASSWORD, and that the server accepts SQL Server logins.")
        return _finding(False, "§LOGIN", f"SQL Server at {target['server']} refused the login of {target['account']}. {grant}{SETTING_NOTE}")
    if numbers & {208, 2812}:
        return _finding(False, "§SCHEMA", f"The database {target['database']} lacks something the API uses: {message} Restore the database from a backup of the one the API was generated from, or run its scripts.")
    if 26 in numbers:
        return _finding(False, "§UNREACHABLE", f"The named instance in {target['server']} was not found. A named instance is found through the SQL Server Browser service: start it and set it to "
                        f"Automatic (services.msc), and check the instance name (SELECT @@SERVERNAME).{_elsewhere(target)}{SETTING_NOTE}")
    if state in ("08001", "HYT00", "08S01") or numbers & {2, 40, 53, 64, 121, 258, 1225, 10054, 10060, 10061, 11001, 11004}:
        service = target["server"].split("\\")[1] if named else "MSSQLSERVER"
        return _finding(False, "§UNREACHABLE", f"SQL Server could not be reached at {target['server']}. Check, in this order: the database engine is installed (Management Studio alone is not a server); "
                        f"its service, SQL Server ({service}), is running in services.msc; TCP/IP and Named Pipes are enabled in SQL Server Configuration Manager (restart the service after); "
                        f"{'the SQL Server Browser service runs, since this is a named instance; ' if named else ''}the server name is right.{_elsewhere(target)}{SETTING_NOTE}")

""";

    private const string Postgres = """
    code = getattr(original, "sqlstate", None)
    if code in ("28P01", "28000"):
        return _finding(False, "§LOGIN", f"PostgreSQL at {target['server']} refused the login of {target['account']}. Check PGUSER and the password in PGPASSWORD, and that pg_hba.conf lets this computer in.{SETTING_NOTE}")
    if code == "3D000":
        return _finding(False, "§MISSING", f"There is no database {target['database']} on {target['server']}. Create it and restore the backup (pg_restore), or name the right database.{SETTING_NOTE}")
    if code in ("42P01", "42883", "3F000"):
        return _finding(False, "§SCHEMA", f"The database {target['database']} lacks something the API uses: {message} Restore the database from a backup of the one the API was generated from, or run its scripts.")
    if code is None:
        return _finding(False, "§UNREACHABLE", f"PostgreSQL could not be reached at {target['server']}: {message} Check that its service (postgresql-x64 and the version, in services.msc) runs, that it listens "
                        f"on the port (5432 unless changed), and that pg_hba.conf lets this computer in.{_elsewhere(target)}{SETTING_NOTE}")

""";

    private const string MySql = """
    code = original.args[0] if getattr(original, "args", None) and isinstance(original.args[0], int) else None
    if code == 1045:
        return _finding(False, "§LOGIN", f"MySQL at {target['server']} refused the login of {target['account']}. Check MYSQL_USER, the password in MYSQL_PWD, and that the account may connect from this computer.{SETTING_NOTE}")
    if code in (1044, 1049):
        return _finding(False, "§MISSING", f"The database {target['database']} cannot be opened on {target['server']}: it is not there, or {target['account']} may not use it.{SETTING_NOTE}")
    if code in (1146, 1305):
        return _finding(False, "§SCHEMA", f"The database {target['database']} lacks something the API uses: {message} Restore the database from a backup of the one the API was generated from, or run its scripts.")
    if code in (2003, 2005, 2013) or code is None:
        return _finding(False, "§UNREACHABLE", f"MySQL could not be reached at {target['server']}: {message} Check that its service (MySQL80 in services.msc) runs and listens on the port (3306 unless changed)."
                        f"{_elsewhere(target)}{SETTING_NOTE}")

""";

    private const string Sqlite = """
    if "unable to open database file" in message:
        return _finding(False, "§MISSING", f"The database file {target['database']} could not be opened: copy it beside the API, or name it in DATABASE_FILE or DATABASE_URL.")
    if "no such table" in message:
        return _finding(False, "§SCHEMA", f"The database file {target['database']} lacks something the API uses: {message} Copy the right file, or run its schema script.")

""";

    private const string SignInPeople = """
    try:
        with Session(engine) as session:
            people, _ = count_sign_in(session)
    except SQLAlchemyError as error:
        findings.append(_explain(error, target))
        return _report(findings)
    if people:
        findings.append(_finding(True, None, f"{people} {'person has' if people == 1 else 'people have'} a password and can sign in."))
    else:
        findings.append(_finding(False, "§NOPEOPLE", "Nobody can sign in yet: no person in the user table has a password. Open the sign-in page to make the first administrator, or set a person's "
                                 "password with: python -m app.users set-password <user name> (the password in the environment variable NEW_PASSWORD)."))

""";

    private const string SignInTenants = """
    try:
        with Session(engine) as session:
            people, tenants = count_sign_in(session)
    except SQLAlchemyError as error:
        findings.append(_explain(error, target))
        return _report(findings)
    if people:
        findings.append(_finding(True, None, f"{people} {'person has' if people == 1 else 'people have'} a password and can sign in."))
        if tenants:
            findings.append(_finding(True, None, f"{tenants} active {'tenant' if tenants == 1 else 'tenants'}."))
        else:
            findings.append(_finding(False, "§NOTENANT", "There is no active tenant, so nobody can work in one: mark a tenant active, or add one and make the people its members."))
    else:
        findings.append(_finding(False, "§NOPEOPLE", "Nobody can sign in yet: no person in the user table has a password. Open the sign-in page to make the first administrator, or set a person's "
                                 "password with: python -m app.users set-password <user name> (the password in the environment variable NEW_PASSWORD)."))

""";
}
