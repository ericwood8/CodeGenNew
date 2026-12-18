using CodeGenNew.Core;
using CodeGenNew.Core.Settings;

namespace CodeGenNew.Tests;

/// <summary> AuthProvider=Auth0 (the default) or Local: who signs people in when ApiAuth or Auth is on. The setting, what it refuses, and what the C# API and the React app write for Auth0. </summary>
[TestClass]
public class AuthProviderTests
{
    private static readonly (string, string)[] Tenant =
    [
        ("Auth0Domain", "acme.eu.auth0.com"), ("Auth0Audience", "https://api.acme.test"), ("Auth0ClientId", "client123")
    ];

    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    private static async Task<string> Render(string template, params (string Key, string Value)[] values)
    {
        var result = await Repo.Cache.RunAsync(Repo.Template(template), Project(values));
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    [TestMethod]
    public void The_provider_is_Auth0_unless_the_project_says_Local_and_never_turns_sign_in_on()
    {
        Assert.AreEqual("Auth0", Project().AuthProvider);
        Assert.AreEqual("Auth0", Project(("AuthProvider", "auth0")).AuthProvider);
        Assert.AreEqual("Local", Project(("AuthProvider", " local ")).AuthProvider);
        Assert.AreEqual("Mine", Project(("AuthProvider", "Mine")).AuthProvider);

        Assert.IsFalse(Project(("AuthProvider", "Auth0")).UsesAuth0, "no ApiAuth and no Auth: no sign-in");
        Assert.AreEqual(0, Project(("AuthProvider", "Auth0")).ImpliedEssentialsGroups.Count());
        Assert.IsTrue(Project(("ApiAuth", "true")).UsesAuth0);
        Assert.IsTrue(Project(("Auth", "true")).UsesAuth0);
        Assert.IsFalse(Project(("ApiAuth", "true"), ("AuthProvider", "Local")).UsesAuth0);
    }

    [TestMethod]
    public void The_desktop_port_defaults_and_must_be_a_usable_port()
    {
        Assert.AreEqual(54321, Project().Auth0DesktopPort);
        Assert.AreEqual(55555, Project(("Auth0DesktopPort", "55555")).Auth0DesktopPort);
        Assert.AreEqual("Auth0", ProjectSettingGroups.TabOf("Auth0DesktopPort"));
        Assert.HasCount(1, AuthProviderPlan.Problems(Project(new[] { ("ApiAuth", "true"), ("Auth0DesktopPort", "80") }.Concat(Tenant).ToArray())));
    }

    [TestMethod]
    public void The_domain_is_kept_without_a_scheme_or_a_closing_slash()
    {
        Assert.AreEqual("acme.eu.auth0.com", Project(("Auth0Domain", "https://acme.eu.auth0.com/")).Auth0Domain);
        Assert.AreEqual("", Project().Auth0Domain);
    }

    [TestMethod]
    public void The_four_settings_are_known_documented_and_on_one_tab()
    {
        foreach (string key in new[] { "AuthProvider", "Auth0Domain", "Auth0ClientId", "Auth0Audience" })
        {
            Assert.Contains(key, ProjectSettings.Keys);
            Assert.AreEqual("Auth0", ProjectSettingGroups.TabOf(key), key);
            Assert.IsTrue(ProjectSettingsHints.All.ContainsKey(key), key);
        }
    }

    [TestMethod]
    public void Generation_is_refused_with_the_missing_values_named_and_Local_or_no_sign_in_needs_none()
    {
        var stacks = new[] { "Api", "React" };
        Assert.HasCount(0, AuthProviderPlan.Problems(Project()));
        Assert.HasCount(0, AuthProviderPlan.Problems(Project(("ApiAuth", "true"), ("AuthProvider", "Local"))));
        Assert.HasCount(0, AuthProviderPlan.Problems(Project(("ApiAuth", "true"), ("Auth", "true"), ("AuthProvider", "Auth0"), Tenant[0], Tenant[1], Tenant[2])));

        string all = string.Join(" | ", AuthProviderPlan.Problems(Project(("ApiAuth", "true"), ("Auth", "true"))));
        StringAssert.Contains(all, "Auth0Domain");
        StringAssert.Contains(all, "Auth0Audience");
        StringAssert.Contains(all, "Auth0ClientId");

        string apiOnly = string.Join(" | ", AuthProviderPlan.Problems(Project(("ApiAuth", "true"))));
        Assert.DoesNotContain("Auth0ClientId", apiOnly, "the client id belongs to the UI sign-in");
        Assert.HasCount(1, AuthProviderPlan.Problems(Project(("ApiAuth", "true"), ("AuthProvider", "Mine"))));
    }

    [TestMethod]
    public void Settings_that_only_the_local_sign_in_has_are_refused_for_Auth0()
    {
        var withTenant = Project(new[] { ("ApiAuth", "true"), ("UserTable", "Employee"), ("TokenTables", "Session"), ("PasswordResetTable", "PasswordReset") }.Concat(Tenant).ToArray());
        string problems = string.Join(" | ", AuthProviderPlan.Problems(withTenant));
        foreach (string setting in new[] { "UserTable", "TokenTables", "PasswordResetTable" })
            StringAssert.Contains(problems, setting);

        Assert.HasCount(0, AuthProviderPlan.Problems(Project(new[] { ("ApiAuth", "true"), ("Auth", "true") }.Concat(Tenant).ToArray())), "every stack is written for Auth0");
    }

    [TestMethod]
    public void The_token_issuer_and_audience_follow_the_provider()
    {
        var auth0 = Project(new[] { ("ApiAuth", "true") }.Concat(Tenant).ToArray());
        Assert.AreEqual("https://acme.eu.auth0.com/", AuthProviderPlan.TokenIssuer(auth0));
        Assert.AreEqual("https://api.acme.test", AuthProviderPlan.TokenAudience(auth0));
        var local = Project(("ApiAuth", "true"), ("AuthProvider", "Local"));
        Assert.AreEqual("Acme.Api", AuthProviderPlan.TokenIssuer(local));
        Assert.AreEqual("Acme", AuthProviderPlan.TokenAudience(local));
    }

    [TestMethod]
    public async Task The_API_checks_the_Auth0_token_and_has_no_login_route_password_check_or_key_of_its_own()
    {
        string auth = await Render("API_EssentialJwt_v1.tt", new[] { ("ApiAuth", "true") }.Concat(Tenant).ToArray());
        Expect.Contains(auth, "public string Domain { get; set; } = \"acme.eu.auth0.com\";");
        Expect.Contains(auth, "public string Audience { get; set; } = \"https://api.acme.test\";");
        Expect.Contains(auth, "options.Authority = auth0.Authority;");
        Expect.Contains(auth, "Auth0:TestSigningKey is for tests and is not accepted in production");
        Expect.Contains(auth, "builder.Environment.IsProduction()");
        Expect.Contains(auth, "class ClaimsOwnerScope");
        foreach (string local in new[] { "/api/auth/login", "PasswordService", "IUserDirectory", "Jwt:Key", "BootstrapDirectory", "LoginThrottle" })
            Expect.DoesNotContain(auth, local);

        string kept = await Render("API_EssentialJwt_v1.tt", ("ApiAuth", "true"), ("AuthProvider", "Local"));
        Expect.Contains(kept, "/api/auth/login");
        Expect.DoesNotContain(kept, "Auth0");
    }

    [TestMethod]
    public async Task The_API_tests_sign_with_the_test_key_and_the_Auth0_issuer()
    {
        string fixture = await Render("API_EssentialTests_v1.tt", new[] { ("ApiAuth", "true"), ("ApiTests", "true") }.Concat(Tenant).ToArray());
        Expect.Contains(fixture, "Auth0__TestSigningKey");
        Expect.Contains(fixture, "Issuer = \"https://acme.eu.auth0.com/\"");
        Expect.Contains(fixture, "Audience = \"https://api.acme.test\"");
        Expect.DoesNotContain(fixture, "Bootstrap__AdminPassword");
        Expect.DoesNotContain(fixture, "PostAsJsonAsync(\"/api/auth/login\", new { userName = AdminUserName");
    }

    [TestMethod]
    public async Task The_front_ends_and_APIs_written_for_Auth0_use_it_with_PKCE_keep_the_token_in_memory_and_have_no_password_box()
    {
        var settings = new[] { ("ApiAuth", "true"), ("Auth", "true") }.Concat(Tenant).ToArray();
        string auth = await Render("TSX_EssentialAuth_v1.tt", settings);
        Expect.Contains(auth, "code_challenge_method: 'S256'");
        Expect.Contains(auth, "${ORIGIN}/oauth/token");
        Expect.Contains(auth, "${ORIGIN}/v2/logout?");
        Expect.Contains(auth, "src/pages/AuthCallbackPage.tsx");
        Expect.Contains(auth, "type=\"button\" onClick={start}>Sign in with Auth0");
        Expect.DoesNotContain(auth, "type=\"password\"");
        Expect.DoesNotContain(auth, "/api/auth/login");
        Expect.DoesNotContain(auth, "sessionStorage.setItem(storageKey");

        string angular = await Render("TS_EssentialAuth_v1.tt", settings);
        Expect.Contains(angular, "code_challenge_method: 'S256'");
        Expect.Contains(angular, "https://${AUTH0_DOMAIN}/oauth/token");
        Expect.Contains(angular, "auth-callback.component.ts");
        Expect.Contains(angular, "Sign in with Auth0");
        Expect.DoesNotContain(angular, "ngModel");
        Expect.DoesNotContain(angular, "autocomplete=\"current-password\"");
        Expect.DoesNotContain(angular, "api/auth/login");
        Expect.DoesNotContain(angular, "sessionStorage.setItem(storageKey");
        Expect.Contains(await Render("TS_EssentialAuth_v1.tt", ("ApiAuth", "true"), ("Auth", "true"), ("AuthProvider", "Local")), "api/auth/login");

        string python = await Render("PY_EssentialAuth_v1.tt", new[] { ("ApiAuth", "true") }.Concat(Tenant).ToArray());
        Expect.Contains(python, "PyJWKClient(f\"{ISSUER}.well-known/jwks.json\"");
        Expect.Contains(python, "algorithms=[\"RS256\"]");
        Expect.Contains(python, "def check_configuration()");
        Expect.Contains(python, "is for tests and is not accepted in production");
        foreach (string word in new[] { "hash_password", "/api/auth/login", "Jwt__Key", "Bootstrap__" })
            Expect.DoesNotContain(python, word);
        Expect.Contains(await Render("PY_EssentialAuth_v1.tt", ("ApiAuth", "true"), ("AuthProvider", "Local")), "/api/auth/login");

        string rust = await Render("RS_EssentialAuth_v1.tt", new[] { ("ApiAuth", "true") }.Concat(Tenant).ToArray());
        Expect.Contains(rust, "jwk::JwkSet");
        Expect.Contains(rust, "Algorithm::RS256");
        Expect.Contains(rust, "pub fn check_configuration()");
        Expect.Contains(rust, "is for tests and is not accepted in production");
        foreach (string word in new[] { "hash_password", "/api/auth/login", "Jwt__Key", "Bootstrap__" })
            Expect.DoesNotContain(rust, word);
        Expect.Contains(await Render("RS_EssentialAuth_v1.tt", ("ApiAuth", "true"), ("AuthProvider", "Local")), "/api/auth/login");

        string uno = await Render("UNO_EssentialAuth_v1.tt", new[] { ("ApiAuth", "true"), ("Auth", "true"), ("Auth0DesktopPort", "55555") }.Concat(Tenant).ToArray());
        Expect.Contains(uno, "public const int Port = 55555;");
        Expect.Contains(uno, "code_challenge_method");
        Expect.Contains(uno, "new TcpListener(IPAddress.Loopback, Port)");
        Expect.Contains(uno, "Sign in with Auth0");
        Expect.Contains(uno, "#if __WASM__");
        Expect.Contains(uno, "public async Task<bool> CompleteFromBrowserAsync()");
        Expect.Contains(uno, "Uno.Foundation.WebAssemblyRuntime.InvokeJS");
        Expect.Contains(uno, "public async Task SignOutAsync()");
        foreach (string word in new[] { "PasswordBox", "/api/auth/login", "client_secret" })
            Expect.DoesNotContain(uno, word);
        Expect.Contains(await Render("UNO_EssentialAuth_v1.tt", ("ApiAuth", "true"), ("Auth", "true"), ("AuthProvider", "Local")), "/api/auth/login");

        var winui3Pieces = CodeGenNew.Core.Desktop.Auth0DesktopCode.WinUi3Session("Acme.Repositories") + CodeGenNew.Core.Desktop.Auth0DesktopCode.WinUi3LoginXaml("Acme.Views") + CodeGenNew.Core.Desktop.Auth0DesktopCode.WinUi3LoginCode("Acme.Views", "Acme.Repositories");
        Expect.Contains(winui3Pieces, "public sealed record SignedInUser(string Name, string? Role, int? OwnerId, string[]? Roles = null);");
        Expect.Contains(winui3Pieces, "Sign in with Auth0");
        Expect.Contains(winui3Pieces, "new Auth0Desktop().SignInAsync()");
        Expect.DoesNotContain(winui3Pieces, "PasswordBox");

        string local = await Render("TSX_EssentialAuth_v1.tt", ("ApiAuth", "true"), ("Auth", "true"), ("AuthProvider", "Local"));
        Expect.Contains(local, "/api/auth/login");
        Expect.DoesNotContain(local, "AuthCallbackPage");
    }
}
