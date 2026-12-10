using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Rust;

/// <summary> <c>src/health.rs</c> of the Rust API: the database check of the ASP.NET API (<see cref="DatabaseCheckWriter"/>) in Rust. The Rust API connects before it listens, so a database it
/// cannot open stops it: the reason is written to its window with the fix. Once connected it writes what the sign-in needs (the people who have a password, the active tenants), answers
/// <c>GET /api/health/database</c> (the sentences only when ENVIRONMENT is Development), and <c>cargo run</c> with <c>--check-database</c> after the double hyphen prints the check and ends. </summary>
public static class RustDatabaseCheck
{
    /// <summary> The module. <paramref name="server"/> and <paramref name="database"/> are the defaults of the connection (support.rs); <paramref name="signIn"/>: <c>users::count_sign_in</c> exists;
    /// <paramref name="tenants"/>: it counts the active tenants too. </summary>
    public static string File(SqlDialect dialect, string server, string database, bool signIn, bool tenants)
    {
        (string target, string explain) = dialect switch
        {
            SqlDialect.MySql => (MySqlTarget, MySqlExplain),
            SqlDialect.Sqlite => (SqliteTarget, SqliteExplain),
            _ => (PostgresTarget, PostgresExplain)
        };
        string reach = dialect switch
        {
            SqlDialect.MySql => "Check that its service (MySQL80 in services.msc) runs and listens on the port (3306 unless changed).",
            SqlDialect.Sqlite => "Check that the database file is there.",
            _ => "Check that its service (postgresql-x64 and the version, in services.msc) runs, that it listens on the port (5432 unless changed), and that pg_hba.conf lets this computer in."
        };
        return Text.Replace("§TARGET", target).Replace("§EXPLAIN", explain).Replace("§REACH", reach)
            .Replace("§SIGNIN", signIn ? (tenants ? SignInTenants : SignInPeople) : "")
            .Replace("§SERVER", server).Replace("§DATABASE", database).Replace("§ARG", DatabaseCheckWriter.Argument).Replace("§ROUTE", DatabaseCheckWriter.Route)
            .Replace("§UNREACHABLE", DatabaseCheckWriter.Unreachable).Replace("§LOGIN", DatabaseCheckWriter.LoginRefused).Replace("§MISSING", DatabaseCheckWriter.Missing)
            .Replace("§SCHEMA", DatabaseCheckWriter.SchemaMissing).Replace("§NOPEOPLE", DatabaseCheckWriter.NoPeople).Replace("§NOTENANT", DatabaseCheckWriter.NoTenant);
    }

    /// <summary> The function of <c>src/users.rs</c> the check calls: the people who have a password and the active tenants (None without a tenant table). </summary>
    public static string CountFunction(DatabaseModel database, ProjectSettings project)
    {
        var (plan, _) = UserTable.Resolve(database, project);
        if (plan is null)
            return "";
        var di = DialectInfo.For(plan.Table.Dialect);
        string hash = di.Quote(plan.PasswordHash.DbName);
        string people = $"SELECT COUNT(*) FROM {di.QuoteTable(plan.Table.SchemaName, plan.Table.DbTableName)} WHERE {hash} IS NOT NULL AND {hash} <> ''";
        var tenant = project.TenantTable is not null ? TenantPlan.TenantTableOf(database, project) : null;
        var o = new System.Text.StringBuilder();
        o.Append("/// How many people have a password and can sign in, and how many tenants are active (None without tenants): what the database check of health.rs reads.\n");
        o.Append("pub async fn count_sign_in(pool: &Pool) -> Result<(i64, Option<i64>), sqlx::Error> {\n");
        o.Append($"    let people: i64 = sqlx::query_scalar({RustTable.Raw(people)}).fetch_one(pool).await?;\n");
        if (tenant is null)
            o.Append("    Ok((people, None))\n");
        else
        {
            var conditions = new List<string>();
            if (tenant.IsActiveColumn is { } active)
                conditions.Add($"{di.Quote(active.DbName)} = {di.BooleanLiteral(!active.IsInactive)}");
            if (TenantPlan.DeletedFlagOf(tenant) is { } deleted)
                conditions.Add($"{di.Quote(deleted.DbName)} = {di.BooleanLiteral(false)}");
            string tenants = $"SELECT COUNT(*) FROM {di.QuoteTable(tenant.SchemaName, tenant.DbTableName)}" + (conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : "");
            o.Append($"    let tenants: i64 = sqlx::query_scalar({RustTable.Raw(tenants)}).fetch_one(pool).await?;\n");
            o.Append("    Ok((people, Some(tenants)))\n");
        }
        o.Append("}\n");
        return o.ToString();
    }

    private const string Text = """
//! The database check: says why the database cannot serve the API (the server, the login, the database, the tables) and whether anyone can sign in.
//! The API connects before it listens, so a database it cannot open stops it with the reason in its window. `cargo run` with §ARG after the double hyphen
//! prints the check and ends, and GET §ROUTE answers it for the sign-in pages, with the sentences only when the environment variable ENVIRONMENT is Development.
use axum::{Json, Router, extract::State, routing::get};
use serde::Serialize;

use crate::support::Pool;

pub const ARGUMENT: &str = "§ARG";

/// One thing the check looked at: whether it passed, the code of a problem a screen can word, and the sentence with the fix.
#[derive(Serialize, Clone)]
pub struct Finding {
    pub passed: bool,
    pub problem: Option<&'static str>,
    pub message: String,
}

/// The result, in the shape the sign-in pages read.
#[derive(Serialize)]
pub struct Report {
    pub ready: bool,
    pub problem: Option<&'static str>,
    pub findings: Vec<Finding>,
}

fn finding(passed: bool, problem: Option<&'static str>, message: String) -> Finding {
    Finding { passed, problem, message }
}

fn report(findings: Vec<Finding>) -> Report {
    let problem = findings.iter().find(|f| !f.passed).and_then(|f| f.problem);
    Report { ready: findings.iter().all(|f| f.passed), problem, findings }
}

fn env_or(name: &str, default: &str) -> String {
    std::env::var(name).ok().filter(|v| !v.trim().is_empty()).unwrap_or_else(|| default.to_string())
}

/// The server and the database the API connects to, as the person set them.
fn target() -> (String, String) {
    if let Ok(url) = std::env::var("DATABASE_URL") {
        return (format!("the server of DATABASE_URL ({})", url.split('@').next_back().unwrap_or("")), String::new());
    }
§TARGET}

const SETTING_NOTE: &str = " The connection is DATABASE_URL, or the variables listed in .env.example.";

fn elsewhere(server: &str) -> String {
    let host = server.split(':').next().unwrap_or("").to_lowercase();
    let this = std::env::var("COMPUTERNAME").or_else(|_| std::env::var("HOSTNAME")).unwrap_or_default().to_lowercase();
    if host.is_empty() || ["localhost", "127.0.0.1", "::1", "."].contains(&host.as_str()) || host == this {
        return String::new();
    }
    format!(" The connection names the server {server}, which is not this computer: if the database is here, use localhost.")
}

/// One sentence with the fix for a database error.
pub fn explain(error: &sqlx::Error) -> Finding {
    let (server, database) = target();
    if let sqlx::Error::Database(db) = error {
        let message = db.message().to_string();
§EXPLAIN        return finding(false, Some("§SCHEMA"), format!("The database {database} on {server} refused a query the API uses: {message} Restore the database from a backup of the one the API was generated from, or run its scripts."));
    }
    if matches!(error, sqlx::Error::Io(_) | sqlx::Error::PoolTimedOut | sqlx::Error::Tls(_)) {
        return finding(false, Some("§UNREACHABLE"), format!("The database server at {server} could not be reached ({error}). §REACH{}{SETTING_NOTE}", elsewhere(&server)));
    }
    finding(false, Some("§UNREACHABLE"), format!("The database {database} on {server} could not be opened: {error}{}{SETTING_NOTE}", elsewhere(&server)))
}

/// Reads what the sign-in needs over a connected pool.
pub async fn check(pool: &Pool) -> Report {
    let (server, database) = target();
    let mut findings = Vec::new();
    if let Err(error) = sqlx::query("SELECT 1").execute(pool).await {
        findings.push(explain(&error));
        return report(findings);
    }
    findings.push(finding(true, None, format!("Connected to the database {database} on {server}.")));
§SIGNIN    report(findings)
}

/// The check for the command line: each line ok or FAIL, and the exit code (1 when the database is not ready).
pub async fn print() -> i32 {
    let report = match crate::support::connect().await {
        Ok(pool) => check(&pool).await,
        Err(error) => report(vec![explain(&error)]),
    };
    for f in &report.findings {
        println!("{}{}", if f.passed { "ok    " } else { "FAIL  " }, f.message);
    }
    println!("{}", if report.ready { "The database is ready." } else { "The database is not ready: fix the first FAIL line and run the check again." });
    if report.ready { 0 } else { 1 }
}

/// Writes the check to the window once the API is connected.
pub async fn log(pool: &Pool) {
    for f in check(pool).await.findings {
        if f.passed {
            println!("Database check: {}", f.message);
        } else {
            eprintln!("Database check: {}", f.message);
        }
    }
}

/// GET §ROUTE: open, since the sign-in pages read it before anyone can sign in.
pub fn router() -> Router<Pool> {
    Router::new().route("§ROUTE", get(database_check))
}

async fn database_check(State(pool): State<Pool>) -> Json<Report> {
    let mut report = check(&pool).await;
    if !std::env::var("ENVIRONMENT").map(|v| v.eq_ignore_ascii_case("development")).unwrap_or(false) {
        report.findings.clear();
    }
    Json(report)
}

""";

    private const string PostgresTarget = """
    (format!("{}:{}", env_or("PGHOST", "§SERVER"), env_or("PGPORT", "5432")), env_or("PGDATABASE", "§DATABASE"))

""";

    private const string MySqlTarget = """
    (format!("{}:{}", env_or("MYSQL_HOST", "§SERVER"), env_or("MYSQL_TCP_PORT", "3306")), env_or("MYSQL_DATABASE", "§DATABASE"))

""";

    private const string SqliteTarget = """
    ("this computer".to_string(), env_or("DATABASE_FILE", "§DATABASE"))

""";

    private const string PostgresExplain = """
        match db.code().as_deref() {
            Some("28P01") | Some("28000") => return finding(false, Some("§LOGIN"), format!("PostgreSQL at {server} refused the login: {message}. Check PGUSER, the password in PGPASSWORD, and that pg_hba.conf lets this computer in.{SETTING_NOTE}")),
            Some("3D000") => return finding(false, Some("§MISSING"), format!("There is no database {database} on {server}. Create it and restore the backup (pg_restore), or name the right database.{SETTING_NOTE}")),
            _ => {}
        }

""";

    private const string MySqlExplain = """
        match db.try_downcast_ref::<sqlx::mysql::MySqlDatabaseError>().map(|e| e.number()) {
            Some(1045) => return finding(false, Some("§LOGIN"), format!("MySQL at {server} refused the login: {message} Check MYSQL_USER, the password in MYSQL_PWD, and that the account may connect from this computer.{SETTING_NOTE}")),
            Some(1044) | Some(1049) => return finding(false, Some("§MISSING"), format!("The database {database} cannot be opened on {server}: it is not there, or the account may not use it.{SETTING_NOTE}")),
            _ => {}
        }

""";

    private const string SqliteExplain = """
        if message.contains("unable to open database file") {
            return finding(false, Some("§MISSING"), format!("The database file {database} could not be opened: copy it beside the API, or name it in DATABASE_FILE or DATABASE_URL."));
        }

""";

    private const string SignInPeople = """
    match crate::users::count_sign_in(pool).await {
        Ok((people, _)) if people > 0 => findings.push(finding(true, None, format!("{people} {} a password and can sign in.", if people == 1 { "person has" } else { "people have" }))),
        Ok(_) => findings.push(finding(false, Some("§NOPEOPLE"), "Nobody can sign in yet: no person in the user table has a password. Open the sign-in page to make the first administrator, or set a person's password with set-password <user name> after the double hyphen of cargo run (the password in the environment variable NEW_PASSWORD).".to_string())),
        Err(error) => findings.push(explain(&error)),
    }

""";

    private const string SignInTenants = """
    match crate::users::count_sign_in(pool).await {
        Ok((people, tenants)) if people > 0 => {
            findings.push(finding(true, None, format!("{people} {} a password and can sign in.", if people == 1 { "person has" } else { "people have" })));
            match tenants {
                Some(count) if count > 0 => findings.push(finding(true, None, format!("{count} active {}.", if count == 1 { "tenant" } else { "tenants" }))),
                _ => findings.push(finding(false, Some("§NOTENANT"), "There is no active tenant, so nobody can work in one: mark a tenant active, or add one and make the people its members.".to_string())),
            }
        }
        Ok(_) => findings.push(finding(false, Some("§NOPEOPLE"), "Nobody can sign in yet: no person in the user table has a password. Open the sign-in page to make the first administrator, or set a person's password with set-password <user name> after the double hyphen of cargo run (the password in the environment variable NEW_PASSWORD).".to_string())),
        Err(error) => findings.push(explain(&error)),
    }

""";
}
