namespace CodeGenNew.Core;

/// <summary> What <c>AuthProvider=Auth0</c> needs and cannot serve: the three public values, and the settings that only the local sign-in has. A reason is a message for the person; generation stops while any is left. </summary>
public static class AuthProviderPlan
{
    public const string UnknownProvider = "AuthProvider must be Auth0 or Local.";

    /// <summary> The issuer and audience a token must carry: the Auth0 tenant and API, or the generated API's own. The generated tests make their tokens with these. </summary>
    public static string TokenIssuer(ProjectSettings project) => project.UsesAuth0 ? $"https://{project.Auth0Domain}/" : $"{project.ProjectName ?? "MyApp"}.Api";

    public static string TokenAudience(ProjectSettings project) => project.UsesAuth0 ? project.Auth0Audience : project.ProjectName ?? "MyApp";

    /// <summary> What to say when the API asks every caller to sign in and a front end that calls it is generated without sign-in: its calls get 401. Null when they agree.
    /// WinUI3 is left out: it reads the database itself. </summary>
    public static string? MissingFrontEndSignIn(ProjectSettings project, IEnumerable<string> stacks)
    {
        if (!project.ApiAuth || project.Auth)
            return null;
        var callers = stacks.Where(s => new[] { "React", "Angular", "Blazor", "Uno" }.Any(s.EqualsIgnoreCase)).ToList();
        return callers.Count == 0 ? null
            : $"ApiAuth is on and Auth is off: the {string.Join(" and ", callers)} app has no sign-in page and sends no token, so the API answers its calls with 401 Unauthorized. Set Auth=true and regenerate with the essentials replaced.";
    }

    public static List<string> Problems(ProjectSettings project)
    {
        var problems = new List<string>();
        if (!project.ApiAuth && !project.Auth)
            return problems;
        if (project.AuthProvider is not (ProjectSettings.AuthProviderAuth0 or ProjectSettings.AuthProviderLocal))
        {
            problems.Add($"{UnknownProvider} It says '{project.AuthProvider}'.");
            return problems;
        }
        if (!project.UsesAuth0)
            return problems;

        const string fix = "set the value, or AuthProvider=Local for the API's own sign-in";
        if (project.Auth0Domain.Length == 0)
            problems.Add($"AuthProvider=Auth0 needs Auth0Domain (the tenant domain, for example dev-abc123.eu.auth0.com): {fix}.");
        if (project.Auth0Audience.Length == 0)
            problems.Add($"AuthProvider=Auth0 needs Auth0Audience (the identifier of the Auth0 API): {fix}.");
        if (project.Auth0DesktopPort is < 1024 or > 65535)
            problems.Add("Auth0DesktopPort must be a port from 1024 to 65535.");
        if (project.Auth && project.Auth0ClientId.Length == 0)
            problems.Add($"AuthProvider=Auth0 with Auth needs Auth0ClientId (the client id of the Auth0 application): {fix}.");

        var localOnly = new (string Setting, bool Set)[]
        {
            ("UserTable", project.UserTable is not null),
            ("PasswordResetTable", project.PasswordResetTable.Length > 0),
            ("TokenTables", project.TokenTables.Length > 0),
            ("TenantTable", project.TenantTable is not null),
            ("PermissionTables", PermissionTables.IsConfigured(project))
        };
        foreach (var (setting, set) in localOnly.Where(x => x.Set))
            problems.Add($"{setting} belongs to the local sign-in (the people, their passwords and their tokens are the API's); with AuthProvider=Auth0 Auth0 holds them. Remove {setting} or use AuthProvider=Local.");

        return problems;
    }
}
