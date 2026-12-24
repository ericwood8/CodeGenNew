using CodeGenNew.Core.Tenant;
namespace CodeGenNew.Core.Api;

/// <summary> <c>DatabaseCheck.cs</c> of the generated API: before the host is built it reads the settings files and names a JSON mistake; once the API runs it opens the database and turns each way that
/// fails into one sentence with the fix, then counts the people who can sign in and the active tenants. The API writes the result to its log at start, <c>dotnet run -- --check-database</c> prints it, and
/// <c>GET /api/health/database</c> answers it, with the sentences in Development only. SQL Server errors are named by number; the other databases say the provider's own message. </summary>
public static class DatabaseCheckWriter
{
    /// <summary> The command-line argument that prints the check and ends. </summary>
    public const string Argument = "--check-database";

    /// <summary> The route the sign-in page reads. </summary>
    public const string Route = "/api/health/database";

    /// <summary> What <c>problem</c> holds when the database is not ready, so a screen can word it without the details. </summary>
    public const string Unreachable = "database-unreachable";
    public const string LoginRefused = "database-login-refused";
    public const string Missing = "database-missing";
    public const string SchemaMissing = "database-schema-missing";
    public const string NoPeople = "no-people";
    public const string NoTenant = "no-tenant";

    /// <summary> What the sign-in page says for each problem code; the API window and <c>dotnet run -- --check-database</c> say why in full. </summary>
    public static IReadOnlyList<(string Code, string Text)> ScreenTexts { get; } =
    [
        (Unreachable, "The API cannot open its database."),
        (LoginRefused, "The database refused the login of the API."),
        (Missing, "The database of the API was not found on its server."),
        (SchemaMissing, "The database lacks tables or routines the app uses."),
        (NoPeople, "Nobody can sign in yet: no one in the database has a password."),
        (NoTenant, "There is no active tenant, so nobody can work in one.")
    ];

    /// <summary> What the sign-in page says when it cannot reach the API at all. </summary>
    public const string NoApiText = "The sign-in cannot reach the API. Start the API, and if it stops at once, read why in its window; then reload this page.";

    /// <summary> Where the page sends a person for the details outside Development. </summary>
    public const string DetailsText = "The window the API runs in says why and how to fix it.";

    /// <summary> The server a generated connection string names: <c>localhost</c> in place of the name of the computer it was generated on (with a named instance kept), since the project is
    /// often run on another one, where that name points back at the first. </summary>
    public static string PortableServer(string? server)
    {
        string value = string.IsNullOrWhiteSpace(server) ? "localhost" : server.Trim();
        string host = value.Split('\\', ',')[0];
        return host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase) ? "localhost" + value[host.Length..] : value;
    }

    /// <summary> DEPLOYMENT.md of the API: the checklist of a new machine, each step with its command. </summary>
    public static string Deployment(string projectName, SqlDialect dialect, string server, string database, int apiPort, bool auth, bool auth0 = false)
    {
        string engine = dialect switch
        {
            SqlDialect.PostgreSql => "1. Install PostgreSQL and create or restore the database (`pg_restore`). The service must run and accept connections on port 5432.",
            SqlDialect.MySql => "1. Install MySQL and create or restore the database. The service (`MySQL80`) must run and accept connections on port 3306.",
            SqlDialect.Sqlite => "1. SQLite needs no server: copy the database file beside the API and name it in the connection string.",
            _ => SqlServerSteps
        };
        return DeploymentText.Replace("§ENGINE", engine).Replace("§AUTH", auth ? (auth0 ? Auth0Part : AuthPart) : "").Replace("§PROJECT", projectName).Replace("§DB", database)
            .Replace("§SERVER", server).Replace("§PORT", apiPort.ToString(System.Globalization.CultureInfo.InvariantCulture)).Replace("§ARG", Argument).Replace("§ROUTE", Route);
    }

    private const string DeploymentText = """
# Running §PROJECT.Api on a new machine

The API says what is wrong with its database in the window it runs in, when it starts. To check without starting it:

```
dotnet run -- §ARG
```

Each line says `ok` or `FAIL` with the fix; fix the first `FAIL` and run it again. In Development, `GET §ROUTE` answers the same.

## The database

§ENGINE

## The connection string

It is `ConnectionStrings:DbConnectionString` in `appsettings.json`, generated with the server `§SERVER` and the database `§DB`. Name this machine's server (`localhost`, or `localhost\InstanceName`), not the one the project was generated on.

- In `appsettings.json` a backslash is written twice: `"Server=localhost\\SQLEXPRESS;..."`. One backslash makes the file invalid, and the API stops at start saying which line.
- An environment variable overrides the file, and there a backslash is written once. In Command Prompt, in the window that then starts the API:

  ```
  set ConnectionStrings__DbConnectionString=Server=localhost\SQLEXPRESS;Database=§DB;Trusted_Connection=True;TrustServerCertificate=True;
  ```

§AUTH## Start it

```
dotnet run
```

The API listens on http://localhost:§PORT.
""";

    private const string SqlServerSteps = """
1. **Install the SQL Server database engine**, not only Management Studio: Management Studio is a client and holds no database.
2. **Start its service.** In `services.msc`, `SQL Server (MSSQLSERVER)` for the default instance, or `SQL Server (<name>)` for a named one, must be Running and set to Automatic.
3. **Turn on TCP/IP and Named Pipes** in SQL Server Configuration Manager (SQL Server Network Configuration, Protocols for the instance), then restart the service.
4. **A named instance** (`localhost\SQLEXPRESS`, `localhost\MSSQLSERVER01`) is found through the `SQL Server Browser` service: start it and set it to Automatic. `SELECT @@SERVERNAME` in Management Studio shows the name to use.
5. **Restore the database** from a backup of the machine it was built on:

   ```
   sqlcmd -S localhost -E -Q "RESTORE DATABASE [§DB] FROM DISK = 'C:\Temp\§DB.bak' WITH REPLACE"
   ```

6. **Let your Windows account in** when it is not an administrator of the server: `CREATE LOGIN [DOMAIN\user] FROM WINDOWS`, then in the database `CREATE USER [DOMAIN\user] FOR LOGIN [DOMAIN\user]`, the roles `db_datareader` and `db_datawriter`, and `GRANT EXECUTE`.
7. **Check it** before starting the API:

   ```
   sqlcmd -S localhost -E -d §DB -Q "SELECT @@SERVERNAME, DB_NAME()"
   ```
""";

    private const string Auth0Part = """
## Signing in

- **Auth0 does the sign-in.** The API checks the Auth0 access token: the tenant domain and the API's audience are written into `Apis/Auth.cs`, and the environment variables `Auth0__Domain` and `Auth0__Audience` override them. There is no signing key to set here: the tenant publishes its keys.
- **`Auth0__TestSigningKey`** is for the generated tests only. The API refuses to start with it when it runs in production.
- **A 401 with a token** means the token's issuer or audience is not this API's: the application asked Auth0 for a token for another API, or the audience here is not the identifier of the Auth0 API. People and their roles live in Auth0.


""";

    private const string AuthPart = """
## Signing in

- **The signing key** is the environment variable `Jwt__Key` (two underscores), 32 characters or more, never a file: `set Jwt__Key=<your key>` in the window that starts the API.
- **The first administrator.** When nobody in the user table has a password, the sign-in page offers to make the first administrator (and, with tenants, a first tenant when the tenant table is empty). Or set a person's password from the command line: `set NEW_PASSWORD=<password>`, then `dotnet run -- set-password <user name>`.
- **"The user name or password is not right"** with the right password means the API reached a database where that person has no password, or another database than you expect: run the check above.


""";

    /// <summary> <c>DatabaseCheck.cs</c> of the ASP.NET API. <paramref name="signIn"/>: the project has a user table (<c>SignInData</c> in TableUserDirectory.cs counts its people); <paramref name="tenants"/>:
    /// it has a tenant table too. </summary>
    public static string Text(string apiNamespace, string contextType, SqlDialect dialect, bool signIn, bool tenants, bool auth) =>
        Body(apiNamespace, contextType, dialect, signIn, tenants, ApiHost.Replace("§ANON", auth ? "\n        .AllowAnonymous()" : ""), "", ApiSettingNote, ApiNoPeople);

    /// <summary> <c>DatabaseCheck.cs</c> of a desktop app that opens the database itself (WinUI3): the same check, which the sign-in view runs when it opens. <paramref name="signInData"/> is the
    /// <c>SignInData</c> class (<see cref="SignInDataText"/>), written in the same file since the app has no user directory of its own. </summary>
    public static string DesktopText(string appNamespace, string contextType, SqlDialect dialect, bool tenants, string signInData) =>
        Body(appNamespace, contextType, dialect, signIn: true, tenants, DesktopHost, "\n" + signInData, DesktopSettingNote, DesktopNoPeople);

    private static string Body(string ns, string contextType, SqlDialect dialect, bool signIn, bool tenants, string host, string extra, string settingNote, string noPeople)
    {
        string explain = dialect switch
        {
            SqlDialect.SqlServer => SqlServerExplain,
            SqlDialect.PostgreSql => PostgresExplain,
            SqlDialect.MySql => MySqlExplain,
            _ => ""
        };
        string text = Template.Replace("§HOST", host).Replace("§EXPLAIN", explain).Replace("§EXTRA", extra)
            .Replace("§SIGNIN", signIn ? (tenants ? SignInWithTenants : SignInPeople) : "")
            .Replace("§SETTINGNOTE", settingNote).Replace("§NOPEOPLETEXT", noPeople);
        return text.Replace("§NS", ns).Replace("§CTX", contextType).Replace("§ARG", Argument).Replace("§ROUTE", Route)
            .Replace("§UNREACHABLE", Unreachable).Replace("§LOGIN", LoginRefused).Replace("§MISSING", Missing).Replace("§SCHEMA", SchemaMissing)
            .Replace("§NOPEOPLE", NoPeople).Replace("§NOTENANT", NoTenant);
    }

    /// <summary> The <c>SignInData</c> class the check calls: how many people of the user table have a password, and how many tenants are active (null without a tenant table). </summary>
    public static string SignInDataText(DatabaseModel database, ProjectSettings project, string contextType)
    {
        var (plan, _) = UserTable.Resolve(database, project);
        if (plan is null)
            return "";
        var tenant = project.TenantTable is not null ? TenantPlan.TenantTableOf(database, project) : null;
        string hash = plan.PasswordHash.CSharpName();
        string tenants = "        int? tenants = null;\n";
        if (tenant is not null)
        {
            string activeWhere = tenant.IsActiveColumn is { } active ? $".Where(t => {(active.IsInactive ? "!" : "")}t.{active.CSharpName()})" : "";
            string softWhere = TenantPlan.DeletedFlagOf(tenant) is { } deleted ? $".Where(t => !t.{deleted.CSharpName()})" : "";
            tenants = $"        int? tenants = await context.Set<{tenant.TableName}>().IgnoreQueryFilters(){activeWhere}{softWhere}.CountAsync(cancellationToken);\n";
        }
        return "/// <summary> What the database check reads (DatabaseCheck.cs): how many people have a password and can sign in, and how many tenants are active (null without tenants). </summary>\n"
            + "public static class SignInData\n{\n"
            + $"    public static async Task<(int People, int? Tenants)> CountAsync({contextType} context, CancellationToken cancellationToken = default)\n    {{\n"
            + $"        int people = await context.Set<{plan.Table.TableName}>().IgnoreQueryFilters().CountAsync(u => u.{hash} != null && u.{hash} != \"\", cancellationToken);\n"
            + tenants
            + "        return (people, tenants);\n    }\n}\n";
    }

    /// <summary> The TypeScript the React and Angular sign-in pages share: the shape of the check's answer and the sentences a page shows for it (the tenant's only with tenants). </summary>
    public static string TsProblem(bool tenants) => TsProblemText
        .Replace("§TEXTS", string.Concat(ScreenTexts.Where(t => tenants || t.Code != NoTenant).Select(t => $"    '{t.Code}': '{t.Text}',\n")))
        .Replace("§FIRSTTEXT", ScreenTexts[0].Text).Replace("§NOAPITEXT", NoApiText).Replace("§DETAILS", DetailsText).Replace("§ROUTE", Route);

    private const string TsProblemText = """
/** What the API says about its database (§ROUTE): ready, the code of the first problem and, in Development, each check with its sentence. */
export interface DatabaseState {
  ready: boolean;
  problem: string | null;
  findings: { passed: boolean; message: string }[];
}

/** The sentences a sign-in page shows for a database state: the problem in plain words, then the details the API gave (Development) or where to find them. 'no-api': the API did not answer. */
export function databaseProblem(state: DatabaseState | 'no-api' | null): string[] {
  if (state === 'no-api') return ['§NOAPITEXT'];
  if (state === null || state.ready) return [];
  const texts: Record<string, string> = {
§TEXTS  };
  const details = (state.findings ?? []).filter((finding) => !finding.passed).map((finding) => finding.message);
  return [texts[state.problem ?? ''] ?? '§FIRSTTEXT', ...(details.length > 0 ? details : ['§DETAILS'])];
}
""";

    /// <summary> <c>DatabaseSetup.cs</c> of a .NET app that calls the API (Blazor, Uno): reads the check and words it for the sign-in page. </summary>
    public static string ClientCs(string ns) => ClientCsText.Replace("§NS", ns)
        .Replace("§TEXTS", string.Concat(ScreenTexts.Select(t => $"        [\"{t.Code}\"] = \"{t.Text}\",\n")))
        .Replace("§FIRSTTEXT", ScreenTexts[0].Text).Replace("§NOAPITEXT", NoApiText).Replace("§DETAILS", DetailsText).Replace("§ROUTE", Route).Replace("§NOPEOPLE", NoPeople);

    private const string ClientCsText = """
using System.Net.Http.Json;

namespace §NS;

/// <summary> One check of the API's database: whether it passed, the problem's code, and the sentence (Development only). </summary>
public sealed record DatabaseFinding(bool Passed, string? Problem, string Message);

/// <summary> What GET §ROUTE answers. </summary>
public sealed record DatabaseReport(bool Ready, string? Problem, List<DatabaseFinding>? Findings);

/// <summary> Why nobody can sign in, for the sign-in page: the API's database check in plain words. </summary>
public static class DatabaseSetup
{
    /// <summary> The problem's code when nobody has a password: the page then offers the first administrator instead. </summary>
    public const string NoPeople = "§NOPEOPLE";

    private static readonly Dictionary<string, string> Texts = new()
    {
§TEXTS    };

    /// <summary> The problem's code and the sentences to show; empty when the database is ready or the API does not say (an older API). </summary>
    public static async Task<(string? Problem, IReadOnlyList<string> Lines)> ReadAsync(HttpClient http)
    {
        try
        {
            using var response = await http.GetAsync("§ROUTE");
            if (!response.IsSuccessStatusCode)
                return (int)response.StatusCode >= 500 ? ("no-api", ["§NOAPITEXT"]) : (null, []);
            var report = await response.Content.ReadFromJsonAsync<DatabaseReport>();
            if (report is null || report.Ready)
                return (null, []);
            var details = (report.Findings ?? []).Where(f => !f.Passed).Select(f => f.Message).ToList();
            return (report.Problem, [Texts.GetValueOrDefault(report.Problem ?? "", "§FIRSTTEXT"), .. details.Count > 0 ? details : ["§DETAILS"]]);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return ("no-api", ["§NOAPITEXT"]);   // nothing listens where the API should be
        }
        catch (System.Text.Json.JsonException)
        {
            return (null, []);
        }
    }
}
""";

    private const string ApiSettingNote = " The connection string is ConnectionStrings:DbConnectionString in appsettings.json, or the environment variable ConnectionStrings__DbConnectionString.";
    private const string DesktopSettingNote = " The connection string is ConnectionStrings:DbConnectionString in appsettings.json, in the folder of the app's .exe.";
    private const string ApiNoPeople = "Open the sign-in page to make the first administrator, or set a person's password with: dotnet run -- set-password <user name> (the password in the environment variable NEW_PASSWORD).";
    private const string DesktopNoPeople = "The sign-in offers to make the first administrator when the user table allows it; or ask an administrator to set a password.";

    private const string Template = """
using System.Data.Common;
using System.Text.Json;

namespace §NS;

/// <summary> One thing the check looked at: whether it passed, the code of a problem a screen can word, and the sentence with the fix. </summary>
public sealed record DatabaseFinding(bool Passed, string? Problem, string Message);

/// <summary> The result of the check. Outside Development the API leaves the sentences out: they name the server, the database and the account. </summary>
public sealed record DatabaseReport(bool Ready, string? Problem, IReadOnlyList<DatabaseFinding> Findings);

/// <summary> Says why the database cannot serve the app: the settings file, the connection, the tables and the people who can sign in. </summary>
public static partial class DatabaseCheck
{
    /// <summary> A settings file that is not valid JSON fails before anything else can say why, so it is read first: the answer names the file and the line, or is null when the files are valid. </summary>
    public static string? SettingsProblem(string folder, string? environment)
    {
        foreach (string file in new[] { "appsettings.json", $"appsettings.{environment ?? "Production"}.json" })
        {
            string path = Path.Combine(folder, file);
            if (!File.Exists(path))
                continue;
            try
            {
                using var _ = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            }
            catch (JsonException error)
            {
                return $"{file} is not valid JSON at line {(error.LineNumber ?? 0) + 1}: {error.Message} In a connection string there a backslash is written twice (Server=localhost\\\\SQLEXPRESS); "
                    + "in an environment variable it is written once.";
            }
        }
        return null;
    }

    /// <summary> Opens the database and reads what the sign-in needs. </summary>
    public static async Task<DatabaseReport> CheckAsync(§CTX context, CancellationToken cancellationToken = default)
    {
        var findings = new List<DatabaseFinding>();
        ConnectionTarget target;
        try
        {
            target = Target(context.Database.GetConnectionString());
            await context.Database.OpenConnectionAsync(cancellationToken);
            await context.Database.CloseConnectionAsync();
            findings.Add(new DatabaseFinding(true, null, $"Connected to the database {target.Database} on {target.Server}."));
        }
        catch (Exception error) when (error is DbException or InvalidOperationException or ArgumentException or InvalidDataException)
        {
            findings.Add(Explain(error, Target(SafeConnectionString(context))));
            return Report(findings);
        }
§SIGNIN        return Report(findings);
    }
§HOST
    private static DatabaseReport Report(List<DatabaseFinding> findings) =>
        new(findings.All(f => f.Passed), findings.FirstOrDefault(f => !f.Passed)?.Problem, findings);

    private static string? SafeConnectionString(§CTX context)
    {
        try { return context.Database.GetConnectionString(); }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException) { return null; }
    }

    private sealed record ConnectionTarget(string Server, string Database, string Account, bool ServerIsElsewhere, bool Windows);

    // the server, the database and the account of the connection string, and whether the server named is another computer
    private static ConnectionTarget Target(string? connection)
    {
        var parts = new DbConnectionStringBuilder();
        try { parts.ConnectionString = connection ?? ""; } catch (ArgumentException) { }
        string Read(params string[] keys) => keys.Select(k => parts.TryGetValue(k, out var v) ? v?.ToString() : null).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
        string server = Read("Server", "Data Source", "Host", "Address", "Addr");
        string port = Read("Port");
        string database = Read("Database", "Initial Catalog");
        bool windows = Read("Trusted_Connection", "Integrated Security").Equals("true", StringComparison.OrdinalIgnoreCase)
            || Read("Trusted_Connection", "Integrated Security").Equals("sspi", StringComparison.OrdinalIgnoreCase);
        string account = windows ? $"{Environment.UserDomainName}\\{Environment.UserName}" : Read("User Id", "User ID", "Uid", "Username", "User Name");
        string host = server.Split('\\', ',')[0].Replace("tcp:", "", StringComparison.OrdinalIgnoreCase).Trim();
        bool elsewhere = host.Length > 0 && !new[] { "localhost", ".", "(local)", "127.0.0.1", "::1", Environment.MachineName }.Contains(host, StringComparer.OrdinalIgnoreCase)
            && !host.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase);
        return new ConnectionTarget(port.Length > 0 ? $"{server}:{port}" : server, database, account, elsewhere, windows);
    }

    private static string ElsewhereNote(ConnectionTarget target) => target.ServerIsElsewhere
        ? $" The connection string names the server {target.Server}, which is not this computer ({Environment.MachineName}): if the database is here, use localhost (with \\InstanceName for a named SQL Server instance)."
        : "";

    private const string SettingNote = "§SETTINGNOTE";

    private static DatabaseFinding Explain(Exception thrown, ConnectionTarget target)
    {
        // EF wraps the provider's error (a transient failure); the provider's own one says what happened
        var error = thrown;
        while (error is not DbException && error.InnerException is not null)
            error = error.InnerException;
        if (error is InvalidDataException)
            return new DatabaseFinding(false, "§UNREACHABLE", $"The settings could not be read: {error.Message} In appsettings.json a backslash is written twice (Server=localhost\\\\SQLEXPRESS).");
§EXPLAIN        return new DatabaseFinding(false, "§UNREACHABLE", $"The database {target.Database} on {target.Server} could not be opened: {error.Message}{ElsewhereNote(target)}{SettingNote}");
    }

    // the lines that let the account in, for a login or database refusal
    private static string Grant(ConnectionTarget target) => !target.Windows
        ? $"check the user name and password in the connection string, that the server accepts SQL Server logins (Server Properties, Security, SQL Server and Windows Authentication mode), and that the login {target.Account} has a user in the database {target.Database}."
        : $"CREATE LOGIN [{target.Account}] FROM WINDOWS; then in the database {target.Database}: CREATE USER [{target.Account}] FOR LOGIN [{target.Account}]; "
        + $"ALTER ROLE db_datareader ADD MEMBER [{target.Account}]; ALTER ROLE db_datawriter ADD MEMBER [{target.Account}]; GRANT EXECUTE TO [{target.Account}];";
}
§EXTRA
""";

    private const string ApiHost = """

    public const string Argument = "§ARG";

    /// <summary> The check with the context of the API's services. </summary>
    public static async Task<DatabaseReport> RunAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        return await CheckAsync(scope.ServiceProvider.GetRequiredService<§CTX>(), cancellationToken);
    }

    /// <summary> The check as lines for the command line (dotnet run with §ARG after the double hyphen); the exit code is 1 when the database is not ready. </summary>
    public static async Task<int> PrintAsync(IServiceProvider services)
    {
        var report = await RunAsync(services);
        foreach (var finding in report.Findings)
            Console.WriteLine((finding.Passed ? "ok    " : "FAIL  ") + finding.Message);
        Console.WriteLine(report.Ready ? "The database is ready." : "The database is not ready: fix the first FAIL line and run the check again.");
        return report.Ready ? 0 : 1;
    }

    /// <summary> Writes the check to the log once the API listens, so a problem shows in the window the API runs in. </summary>
    public static void LogAtStart(WebApplication app) => app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        try
        {
            var report = await RunAsync(app.Services);
            foreach (var finding in report.Findings)
                if (finding.Passed)
                    app.Logger.LogInformation("Database check: {Message}", finding.Message);
                else
                    app.Logger.LogError("Database check: {Message} (run the check again with {Argument} after the double hyphen of dotnet run)", finding.Message, Argument);
        }
        catch (Exception error)
        {
            app.Logger.LogError(error, "Database check could not run.");
        }
    }));

    /// <summary> GET §ROUTE: open, since the sign-in page reads it before anyone can sign in. </summary>
    public static void MapDatabaseCheck(this WebApplication app)
    {
        app.MapGet("§ROUTE", async (HttpContext http, IWebHostEnvironment environment) =>
        {
            var report = await RunAsync(http.RequestServices, http.RequestAborted);
            return Results.Ok(environment.IsDevelopment() ? report : report with { Findings = [] });
        })§ANON
        .WithName("DatabaseCheck")
        .Produces<DatabaseReport>();
    }

""";

    private const string DesktopHost = """

    /// <summary> The check of the app's own database, for the sign-in view: a settings file that cannot be read is named first. </summary>
    public static async Task<DatabaseReport> RunAsync(CancellationToken cancellationToken = default)
    {
        if (SettingsProblem(AppContext.BaseDirectory, null) is { } settings)
            return new DatabaseReport(false, "§UNREACHABLE", new[] { new DatabaseFinding(false, "§UNREACHABLE", settings) });
        try
        {
            await using var context = new §CTX();
            return await CheckAsync(context, cancellationToken);
        }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or FileNotFoundException)
        {
            return new DatabaseReport(false, "§UNREACHABLE", new[] { new DatabaseFinding(false, "§UNREACHABLE", $"The database settings could not be read: {error.Message}{SettingNote}") });
        }
    }

    /// <summary> What the sign-in view shows: nothing when the database is ready, else the first problem with its fix. </summary>
    public static string? Problem(DatabaseReport report) => report.Ready ? null : report.Findings.FirstOrDefault(f => !f.Passed)?.Message;

""";

    private const string SqlServerExplain = """
        if (error is Microsoft.Data.SqlClient.SqlException sql)
        {
            bool named = target.Server.Contains('\\');
            switch (sql.Number)
            {
                case 26:
                    return new DatabaseFinding(false, "§UNREACHABLE", $"The named instance in {target.Server} was not found. A named instance is found through the SQL Server Browser service: start it and set it to Automatic "
                        + $"(services.msc), check that the instance name is right (SELECT @@SERVERNAME in Management Studio shows it), and that its service runs.{ElsewhereNote(target)}{SettingNote}");
                case 2 or 40 or 53 or 64 or 121 or 258 or 1225 or 10054 or 10060 or 10061 or 11001 or 11004 or -1:
                    return new DatabaseFinding(false, "§UNREACHABLE", $"SQL Server could not be reached at {target.Server}. Check, in this order: the database engine is installed (Management Studio alone is not a server); "
                        + $"its service, SQL Server ({(named ? target.Server.Split('\\')[1] : "MSSQLSERVER")}), is running in services.msc; TCP/IP and Named Pipes are enabled in SQL Server Configuration Manager "
                        + $"(restart the service after); {(named ? "the SQL Server Browser service runs, since this is a named instance; " : "")}the server name is right.{ElsewhereNote(target)}{SettingNote}");
                case 18456 or 18452 or 233:
                    return new DatabaseFinding(false, "§LOGIN", $"SQL Server at {target.Server} refused the login of {target.Account}. {(target.Windows ? "In Management Studio, as an administrator, run: " : "In Management Studio, ")}{Grant(target)}{SettingNote}");
                case 4060:
                    return new DatabaseFinding(false, "§MISSING", $"The database {target.Database} cannot be opened on {target.Server}: it is not there, or {target.Account} has no user in it. "
                        + $"Restore it from a backup (RESTORE DATABASE [{target.Database}] FROM DISK = '...'), or give the account a user: {Grant(target)}{SettingNote}");
                case 208 or 2812:
                    return new DatabaseFinding(false, "§SCHEMA", $"The database {target.Database} lacks something the app uses: {sql.Message} Restore the database from a backup of the one the app was generated from, or run its schema and routine scripts.");
            }
        }

""";

    private const string PostgresExplain = """
        if (error is Npgsql.PostgresException pg)
        {
            switch (pg.SqlState)
            {
                case "28P01" or "28000":
                    return new DatabaseFinding(false, "§LOGIN", $"PostgreSQL at {target.Server} refused the login of {target.Account}: {pg.MessageText}. Check the user name in the connection string, the password in the "
                        + $"environment variable PGPASSWORD, and that pg_hba.conf lets this computer in.{SettingNote}");
                case "3D000":
                    return new DatabaseFinding(false, "§MISSING", $"There is no database {target.Database} on {target.Server}. Create it and restore the backup (pg_restore), or name the right database.{SettingNote}");
                case "42P01" or "42883" or "3F000":
                    return new DatabaseFinding(false, "§SCHEMA", $"The database {target.Database} lacks something the app uses: {pg.MessageText}. Restore the database from a backup of the one the app was generated from, or run its schema and routine scripts.");
            }
        }
        if (error is Npgsql.NpgsqlException)
            return new DatabaseFinding(false, "§UNREACHABLE", $"PostgreSQL could not be reached at {target.Server}: {error.Message} Check that its service (postgresql-x64 and the version, in services.msc) runs, "
                + $"that it listens on the port of the connection string (5432 unless changed), and that pg_hba.conf lets this computer in.{ElsewhereNote(target)}{SettingNote}");

""";

    private const string MySqlExplain = """
        if (error is MySqlConnector.MySqlException my)
        {
            switch (my.Number)
            {
                case 1045:
                    return new DatabaseFinding(false, "§LOGIN", $"MySQL at {target.Server} refused the login of {target.Account}. Check the user name in the connection string, the password in the environment variable MYSQL_PWD, "
                        + $"and that the account may connect from this computer.{SettingNote}");
                case 1044 or 1049:
                    return new DatabaseFinding(false, "§MISSING", $"The database {target.Database} cannot be opened on {target.Server}: it is not there, or {target.Account} may not use it. Create it and restore the backup, "
                        + $"or GRANT the account its rights.{SettingNote}");
                case 1146 or 1305:
                    return new DatabaseFinding(false, "§SCHEMA", $"The database {target.Database} lacks something the app uses: {my.Message} Restore the database from a backup of the one the app was generated from, or run its schema and routine scripts.");
                case 1042 or 2002 or 2003 or 2005 or 2013 or 0:
                    return new DatabaseFinding(false, "§UNREACHABLE", $"MySQL could not be reached at {target.Server}: {my.Message} Check that its service (MySQL80 in services.msc) runs and listens on the port of the "
                        + $"connection string (3306 unless changed).{ElsewhereNote(target)}{SettingNote}");
            }
        }

""";

    private const string SignInPeople = """
        try
        {
            var (people, _) = await SignInData.CountAsync(context, cancellationToken);
            findings.Add(people > 0
                ? new DatabaseFinding(true, null, $"{people} {(people == 1 ? "person has" : "people have")} a password and can sign in.")
                : new DatabaseFinding(false, "§NOPEOPLE", "Nobody can sign in yet: no person in the user table has a password. §NOPEOPLETEXT"));
        }
        catch (DbException error)
        {
            findings.Add(Explain(error, target));
        }

""";

    private const string SignInWithTenants = """
        try
        {
            var (people, tenants) = await SignInData.CountAsync(context, cancellationToken);
            findings.Add(people > 0
                ? new DatabaseFinding(true, null, $"{people} {(people == 1 ? "person has" : "people have")} a password and can sign in.")
                : new DatabaseFinding(false, "§NOPEOPLE", "Nobody can sign in yet: no person in the user table has a password; a first tenant is made with the first administrator when the tenant table is empty. §NOPEOPLETEXT"));
            if (people > 0)
                findings.Add(tenants > 0
                    ? new DatabaseFinding(true, null, $"{tenants} active {(tenants == 1 ? "tenant" : "tenants")}.")
                    : new DatabaseFinding(false, "§NOTENANT", "There is no active tenant, so nobody can work in one: mark a tenant active, or add one and make the people its members."));
        }
        catch (DbException error)
        {
            findings.Add(Explain(error, target));
        }

""";
}
