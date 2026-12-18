using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Auth0Uno.App.Services;

static string B64(object value) => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(value)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
static string Jwt(object claims) => $"{B64(new { alg = "RS256" })}.{B64(claims)}.sig";

int failures = 0;
void Check(string name, bool ok) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}"); if (!ok) failures++; }

// a fake browser: reads the authorize address like Auth0 would, then comes back to the loopback address with what the test says
Task Browser(string url, Func<Dictionary<string, string>, string> comeBack, List<string>? seen = null)
{
    seen?.Add(url);
    _ = Task.Run(() => Visit(url, comeBack));
    return Task.CompletedTask;   // a real browser opens and returns at once
}

async Task Visit(string url, Func<Dictionary<string, string>, string> comeBack)
{
    var uri = new Uri(url);
    var query = uri.Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => Uri.UnescapeDataString(p[0]), p => Uri.UnescapeDataString(p[1]));
    using var client = new HttpClient();
    if (uri.AbsolutePath.StartsWith("/v2/logout"))
    {
        await client.GetAsync(query["returnTo"]);
        return;
    }
    await client.GetAsync($"http://127.0.0.1:{Auth0Desktop.Port}/favicon.ico");   // a stray request first
    await client.GetAsync(query["redirect_uri"] + comeBack(query));
}

var access = Jwt(new Dictionary<string, object> { ["sub"] = "auth0|1", ["role"] = new[] { "Clerk", "Administrator" }, ["employeeId"] = "42", ["exp"] = 4102444800L });
var token = JsonSerializer.Serialize(new { access_token = access, id_token = Jwt(new { name = "Pat" }), expires_in = 3600 });
var ok = new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(token, Encoding.UTF8, "application/json") });

var seen = new List<string>();
var desktop = new Auth0Desktop(ok, url => Browser(url, q => $"?code=thecode&state={Uri.EscapeDataString(q["state"])}", seen));
var session = await desktop.SignInAsync();
Check("signs in and reads the name", session.Name == "Pat");
Check("reads the roles of the access token", session.Roles.SequenceEqual(["Clerk", "Administrator"]) && session.Role == "Clerk");
Check("reads the owner id", session.OwnerId == 42);
Check("keeps the access token for the API", session.AccessToken == access);
Check("knows when it ends", session.ExpiresUtc is { } e && e > DateTime.UtcNow.AddMinutes(50));
Check("the authorize address has PKCE, the audience and the loopback callback", seen[0].Contains("code_challenge_method=S256") && seen[0].Contains("audience=https%3A%2F%2Fapi.test.example") && seen[0].Contains("redirect_uri=http%3A%2F%2F127.0.0.1%3A54321%2Fcallback"));
Check("the token call carries the code and a verifier, and no secret", ok.Bodies[0].Contains("\"code\":\"thecode\"") && ok.Bodies[0].Contains("code_verifier") && !ok.Bodies[0].Contains("client_secret"));

async Task<string> Fails(Func<string, Func<Dictionary<string, string>, string>> make, Handler handler)
{
    try { await new Auth0Desktop(handler, url => Browser(url, make(url))).SignInAsync(); return ""; }
    catch (Auth0SignInException ex) { return ex.Message; }
}
var untouched = new Handler(_ => throw new InvalidOperationException("Auth0 must not be called"));
string wrongState = await Fails(_ => _ => "?code=c&state=other", untouched);
Check("refuses a state that is not the one sent, without calling Auth0", wrongState.Contains("does not match") && untouched.Bodies.Count == 0);
string denied = await Fails(_ => _ => "?error=access_denied&error_description=Not+allowed", untouched);
Check("reports what Auth0 said when it refused the person", denied == "Not allowed");
string refused = await Fails(_ => q => $"?code=c&state={Uri.EscapeDataString(q["state"])}", new Handler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
Check("stays signed out when Auth0 refuses the code", refused.Contains("401"));

var again = await new Auth0Desktop(ok, url => Browser(url, q => $"?code=c&state={Uri.EscapeDataString(q["state"])}")).SignInAsync();
Check("the port is free again for the next sign-in", again.Name == "Pat");

var logoutSeen = new List<string>();
await new Auth0Desktop(ok, url => Browser(url, _ => "", logoutSeen)).SignOutAsync();
Check("signing out opens the Auth0 logout address and waits for it to come back", logoutSeen[0].Contains("/v2/logout") && logoutSeen[0].Contains("loggedout"));

Check("claims of text that is not a JWT are empty", Auth0Desktop.Claims("nope").ValueKind == JsonValueKind.Undefined);
return failures;

class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<string> Bodies { get; } = [];
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
        return answer(request);
    }
}

