namespace CodeGenNew.Core.Desktop;

/// <summary> The Auth0 sign-in of a desktop app (WinUI3, Uno), written into the app as <c>Auth0Desktop.cs</c>: Authorization Code with PKCE in the system browser, the answer caught on a loopback address, the tokens traded for
/// the person's name, roles and owner id. Auth0 does not allow a web view for the password and a desktop app has no address of its own, so the browser comes back to <c>http://127.0.0.1:port/callback</c>. </summary>
public static class Auth0DesktopCode
{
    public static string Text(string ns, ProjectSettings project) =>
        TemplateText.FillAll(Template, ("§NS", ns), ("§DOMAIN", project.Auth0Domain), ("§AUDIENCE", project.Auth0Audience), ("§CLIENTID", project.Auth0ClientId),
            ("§PORT", project.Auth0DesktopPort.ToString()), ("§ROLECLAIM", project.AuthRoleClaim), ("§OWNERCLAIM", project.AuthOwnerClaim));

    private const string Template = """
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace §NS;

/// <summary> Who signed in at Auth0: the access token the API checks, when it ends, the name (from the ID token) and the roles and owner id (claims of the access token, added by an Auth0 Action). </summary>
public sealed record Auth0Session(string AccessToken, DateTime? ExpiresUtc, string Name, string? Role, string[] Roles, long? OwnerId);

/// <summary> A sign-in that did not complete; <see cref="Status"/> is the answer of Auth0, or 400 when the answer does not match the request. </summary>
public sealed class Auth0SignInException(string message, int status = 400) : Exception(message)
{
    public int Status => status;
}

/// <summary> Authorization Code with PKCE in the system browser. The domain, client id and audience are public values; no secret is used or kept, and the tokens stay in memory. </summary>
public sealed class Auth0Desktop
{
    public const string Domain = "§DOMAIN";
    public const string ClientId = "§CLIENTID";
    public const string Audience = "§AUDIENCE";
    public const int Port = §PORT;
    private const string RoleClaim = "§ROLECLAIM";
    private const string OwnerClaim = "§OWNERCLAIM";

    public static readonly TimeSpan WaitForBrowser = TimeSpan.FromMinutes(5);

    private readonly HttpClient _http;
    private readonly Func<string, Task> _openBrowser;

    /// <param name="handler"> A handler for the call to Auth0 (null: the real one); the tests give a fake. </param>
    /// <param name="openBrowser"> Opens an address in the system browser (null: the shell does); the tests give a fake. </param>
    public Auth0Desktop(HttpMessageHandler? handler = null, Func<string, Task>? openBrowser = null)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _openBrowser = openBrowser ?? OpenWithShell;
    }

    public static string CallbackUrl => $"http://127.0.0.1:{Port}/callback";

    public static string LoggedOutUrl => $"http://127.0.0.1:{Port}/loggedout";

    private static Task OpenWithShell(string url)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        return Task.CompletedTask;
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string RandomText(int length) => Base64Url(RandomNumberGenerator.GetBytes(length));

    public static string NewVerifier() => RandomText(48);

    public static string NewState() => RandomText(16);

    /// <summary> The Auth0 address that starts a sign-in on the loopback address. </summary>
    public static string AuthorizeUrl(string verifier, string state) => AuthorizeUrl(CallbackUrl, verifier, state);

    /// <summary> The Auth0 address that starts a sign-in that comes back to <paramref name="callback"/> (the browser head of Uno comes back to its own page). </summary>
    public static string AuthorizeUrl(string callback, string verifier, string state)
    {
        string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var query = new Dictionary<string, string>
        {
            ["response_type"] = "code", ["client_id"] = ClientId, ["redirect_uri"] = callback, ["scope"] = "openid profile email", ["audience"] = Audience,
            ["code_challenge"] = challenge, ["code_challenge_method"] = "S256", ["state"] = state
        };
        return $"https://{Domain}/authorize?" + string.Join("&", query.Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value)}"));
    }

    /// <summary> Opens the browser on the Auth0 login page, waits for it to come back to the loopback address, and trades the code for the tokens. </summary>
    public async Task<Auth0Session> SignInAsync(CancellationToken cancellationToken = default)
    {
        string verifier = RandomText(48), state = RandomText(16);
        var answer = await WaitForAnswerAsync(AuthorizeUrl(verifier, state), "/callback", cancellationToken);
        if (answer.TryGetValue("error", out string? refused))
            throw new Auth0SignInException(answer.GetValueOrDefault("error_description") ?? refused);
        if (!answer.TryGetValue("code", out string? code) || answer.GetValueOrDefault("state") != state)
            throw new Auth0SignInException("The sign-in answer does not match the request that was sent. Sign in again.");

        return await ExchangeCodeAsync(code, verifier, CallbackUrl, cancellationToken);
    }

    /// <summary> Trades the code of an answer for the tokens. </summary>
    public async Task<Auth0Session> ExchangeCodeAsync(string code, string verifier, string redirectUri, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync($"https://{Domain}/oauth/token", new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code", ["client_id"] = ClientId, ["code_verifier"] = verifier, ["code"] = code, ["redirect_uri"] = redirectUri
        }, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new Auth0SignInException($"The sign-in answered {(int)response.StatusCode}.", (int)response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return SessionFrom(body.RootElement);
    }

    /// <summary> The Auth0 address that ends its session and returns to <paramref name="returnTo"/>. </summary>
    public static string LogoutUrl(string returnTo) => $"https://{Domain}/v2/logout?client_id={Uri.EscapeDataString(ClientId)}&returnTo={Uri.EscapeDataString(returnTo)}";

    /// <summary> Ends the Auth0 session in the browser and waits briefly for it to come back, so a later sign-in asks for the password again. </summary>
    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        string url = LogoutUrl(LoggedOutUrl);
        using var give = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        give.CancelAfter(TimeSpan.FromSeconds(30));
        try { await WaitForAnswerAsync(url, "/loggedout", give.Token); }
        catch (OperationCanceledException) { }
    }

    // a small listener on the loopback address (no administrator right is needed): one request, the answer page, done
    private async Task<Dictionary<string, string>> WaitForAnswerAsync(string url, string path, CancellationToken cancellationToken)
    {
        var listener = new TcpListener(IPAddress.Loopback, Port);
        listener.Start();
        try
        {
            await _openBrowser(url);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            wait.CancelAfter(WaitForBrowser);
            while (true)
            {
                using var client = await listener.AcceptTcpClientAsync(wait.Token);
                var stream = client.GetStream();
                var buffer = new byte[8192];
                int read = await stream.ReadAsync(buffer, wait.Token);
                string requestLine = Encoding.ASCII.GetString(buffer, 0, read).Split("\r\n", 2)[0];
                string[] parts = requestLine.Split(' ');
                string target = parts.Length > 1 ? parts[1] : "";
                string page = target.StartsWith(path, StringComparison.Ordinal)
                    ? "<html><body style=\"font-family:sans-serif\"><p>Done. You can close this window and go back to the app.</p></body></html>"
                    : "<html><body></body></html>";
                byte[] bytes = Encoding.UTF8.GetBytes(page);
                string head = $"HTTP/1.1 {(target.StartsWith(path, StringComparison.Ordinal) ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), wait.Token);
                await stream.WriteAsync(bytes, wait.Token);
                if (!target.StartsWith(path, StringComparison.Ordinal))
                    continue;   // a favicon or a stray request: keep waiting for the real one
                int mark = target.IndexOf('?');
                var values = new Dictionary<string, string>();
                foreach (string pair in mark < 0 ? [] : target[(mark + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] kv = pair.Split('=', 2);
                    values[Uri.UnescapeDataString(kv[0])] = kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : "";
                }
                return values;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new Auth0SignInException("The browser did not come back in time. Sign in again.");
        }
        finally
        {
            listener.Stop();
        }
    }

    /// <summary> The claims of a JWT, read without checking it (the API checks it); an empty object when the text is not a JWT. </summary>
    public static JsonElement Claims(string? jwt)
    {
        try
        {
            string? part = jwt?.Split('.').ElementAtOrDefault(1);
            if (part is null)
                return default;
            part = part.Replace('-', '+').Replace('_', '/');
            part = part.PadRight(part.Length + (4 - part.Length % 4) % 4, '=');
            return JsonDocument.Parse(Convert.FromBase64String(part)).RootElement.Clone();
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return default;
        }
    }

    private static JsonElement? Claim(JsonElement claims, string name) =>
        claims.ValueKind == JsonValueKind.Object && claims.TryGetProperty(name, out var value) ? value : null;

    internal static Auth0Session SessionFrom(JsonElement answer)
    {
        string access = answer.GetProperty("access_token").GetString() ?? "";
        var accessClaims = Claims(access);
        var identity = Claims(answer.TryGetProperty("id_token", out var id) ? id.GetString() : null);
        var held = Claim(accessClaims, RoleClaim);
        string[] roles = held is { ValueKind: JsonValueKind.Array } list ? [.. list.EnumerateArray().Select(r => r.GetString() ?? "").Where(r => r.Length > 0)]
            : held is { ValueKind: JsonValueKind.String } one && one.GetString() is { Length: > 0 } text ? [text] : [];
        string name = new[] { "name", "nickname", "email" }.Select(n => Claim(identity, n)?.GetString()).FirstOrDefault(n => !string.IsNullOrEmpty(n))
            ?? Claim(accessClaims, "sub")?.GetString() ?? "Signed in";
        long? owner = Claim(accessClaims, OwnerClaim) is { } o ? o.ValueKind == JsonValueKind.Number ? o.GetInt64() : long.TryParse(o.GetString(), out long parsed) ? parsed : null : null;
        double? seconds = answer.TryGetProperty("expires_in", out var expires) ? expires.GetDouble()
            : Claim(accessClaims, "exp") is { ValueKind: JsonValueKind.Number } exp ? exp.GetDouble() - DateTimeOffset.UtcNow.ToUnixTimeSeconds() : null;
        return new Auth0Session(access, seconds is { } s ? DateTime.UtcNow.AddSeconds(s) : null, name, roles.FirstOrDefault(), roles, owner);
    }
}
""";

    /// <summary> WinUI3 reads the database itself, so Auth0 only says who the person is: the name, the role and the owner id of the token. The window and the screens read them from <c>DesktopSession</c>. </summary>
    public static string WinUi3Session(string ns) => TemplateText.FillAll(WinUi3SessionText, ("§NS", ns));

    public static string WinUi3LoginXaml(string viewNamespace) => TemplateText.FillAll(WinUi3LoginXamlText, ("§NS", viewNamespace));

    public static string WinUi3LoginCode(string viewNamespace, string servicesNamespace) => TemplateText.FillAll(WinUi3LoginCodeText, ("§NS", viewNamespace), ("§SERVICES", servicesNamespace));

    private const string WinUi3SessionText = """
namespace §NS;

/// <summary> Who is signed in: the name from the ID token, and the role and owner id from the access token (an Auth0 Action adds them). </summary>
public sealed record SignedInUser(string Name, string? Role, int? OwnerId, string[]? Roles = null);

/// <summary> The person signed in to the app. The screens ask for their role: the menu lists the screens the role may read and the buttons that write show to the roles that may write (ReadRoles and WriteRoles). </summary>
public static class DesktopSession
{
    public static SignedInUser? User { get; set; }

    public static bool HasRole(IEnumerable<string> roles) => User is { } user && roles.Any(r => r == user.Role || user.Roles?.Contains(r) == true);
}
""";

    private const string WinUi3LoginXamlText = """
<UserControl
    x:Class="§NS.LoginView"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

    <Grid Background="{ThemeResource ApplicationPageBackgroundThemeBrush}">
        <StackPanel Width="320" HorizontalAlignment="Center" VerticalAlignment="Center" Spacing="12">
            <TextBlock Text="Sign in" Style="{ThemeResource TitleTextBlockStyle}" />
            <TextBlock Text="A browser window opens on the Auth0 login page. Come back here when you are done." TextWrapping="Wrap" Style="{ThemeResource CaptionTextBlockStyle}" Opacity="0.7" />
            <InfoBar x:Name="Problem" Severity="Error" IsOpen="False" IsClosable="False" />
            <Button x:Name="SignInButton" Content="Sign in with Auth0" Style="{ThemeResource AccentButtonStyle}" Click="OnSignInClick" />
        </StackPanel>
    </Grid>
</UserControl>
""";

    private const string WinUi3LoginCodeText = """
using §SERVICES;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace §NS;

public sealed partial class LoginView : UserControl
{
    private readonly Action<SignedInUser> _signedIn;

    public LoginView(Action<SignedInUser> signedIn)
    {
        _signedIn = signedIn;
        InitializeComponent();
    }

    private async void OnSignInClick(object sender, RoutedEventArgs e)
    {
        SignInButton.IsEnabled = false;
        Problem.IsOpen = false;
        try
        {
            var signed = await new Auth0Desktop().SignInAsync();
            _signedIn(new SignedInUser(signed.Name, signed.Role, signed.OwnerId is { } owner ? (int)owner : null, signed.Roles));
        }
        catch (Auth0SignInException ex)
        {
            Show(ex.Message);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Net.Sockets.SocketException or InvalidOperationException)
        {
            Show("The Auth0 sign-in could not be started. Check the domain and client id of the project, and that the callback address is allowed in Auth0.");
        }
        finally
        {
            SignInButton.IsEnabled = true;
        }
    }

    private void Show(string message)
    {
        Problem.Message = message;
        Problem.IsOpen = true;
    }
}
""";
}
