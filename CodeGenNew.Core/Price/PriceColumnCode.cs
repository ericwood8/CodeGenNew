using System.Text;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rust;

namespace CodeGenNew.Core.Price;

/// <summary> The API filter of <c>PriceColumns</c> for the three APIs. For a caller without a price role it takes the columns out of every JSON answer of the routes that can hold them, and refuses a request that filters or sorts by one or asks for a file. </summary>
public static class PriceColumnCode
{
    // the query values that name columns; a filter or sort by a hidden price would tell it
    private const string Operators = "$filter $orderby $apply $compute $expand sort sortby orderby";

    public static string CSharp(DatabaseModel database, ProjectSettings project)
    {
        var routes = new StringBuilder();
        foreach (var route in PriceColumnPlan.Routes(database, project))
            routes.Append($"        [\"{route.Segment}\"] = [{string.Join(", ", route.Names.Select(CSharpText.Quote))}],\n");
        return CSharpText_
            .Replace("§ROUTES", routes.ToString().TrimEnd('\n'))
            .Replace("§ROLES", WriteRolePlan.Literal(WriteRolePlan.PriceViewFor(project)))
            .Replace("§EXEMPT", PriceColumnPlan.ExemptPattern(database, project))
            .Replace("§OPERATORS", string.Join(", ", Operators.Split(' ').Select(CSharpText.Quote)))
            .Replace("§STATUS", HttpStatus.Forbidden.ToString())
            .Replace("§TYPE", PriceHiddenWords.Type)
            .Replace("§TITLE", PriceHiddenWords.Title)
            .Replace("§TEXT", CSharpText.Quote(project.HiddenPriceText));
    }

    private const string CSharpText_ = """"

/// <summary> PriceColumns: a caller without a price role gets the rows without the price columns, and may not filter or sort by one or take a file of them. </summary>
public static class HiddenPriceColumns
{
    private static readonly Dictionary<string, string[]> Routes = new(StringComparer.OrdinalIgnoreCase)
    {
§ROUTES
    };
    private static readonly string[] Roles = [§ROLES];
    private static readonly string[] Operators = [§OPERATORS];
    private static readonly System.Text.RegularExpressions.Regex Exempt = new(@"§EXEMPT", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static string Plain(string name) => name.Replace("_", "").ToLowerInvariant();

    private static IResult Refused() => Results.Problem(statusCode: §STATUS, type: "§TYPE", title: "§TITLE", detail: §TEXT);

    public static async Task InvokeAsync(HttpContext http, Func<Task> next)
    {
        string path = http.Request.Path.Value ?? "";
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !(parts[0].Equals("api", StringComparison.OrdinalIgnoreCase) || parts[0].Equals("odata", StringComparison.OrdinalIgnoreCase))
            || !Routes.TryGetValue(parts[1].Split('(')[0], out var names) || Exempt.IsMatch(path) || http.User.Identity?.IsAuthenticated != true || RoleGate.Allows(http.User, Roles))
        {
            await next();
            return;
        }
        bool asks = http.Request.Query.Any(q => names.Any(n => Plain(q.Key).Contains(n) || Operators.Contains(q.Key.ToLowerInvariant()) && Plain(q.Value.ToString()).Contains(n)));
        if (asks)
        {
            await Refused().ExecuteAsync(http);
            return;
        }
        var body = http.Response.Body;
        using var held = new MemoryStream();
        http.Response.Body = held;
        try
        {
            await next();
        }
        finally
        {
            http.Response.Body = body;
        }
        if (held.Length == 0)
            return;
        byte[] answer = held.ToArray();
        if (http.Response.StatusCode is >= 200 and < 300)
        {
            if (http.Response.ContentType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true)
            {
                http.Response.Clear();
                await Refused().ExecuteAsync(http);
                return;
            }
            var node = System.Text.Json.Nodes.JsonNode.Parse(answer);
            Strip(node, names);
            answer = System.Text.Encoding.UTF8.GetBytes(node?.ToJsonString() ?? "null");
        }
        http.Response.ContentLength = answer.Length;
        await body.WriteAsync(answer);
    }

    private static void Strip(System.Text.Json.Nodes.JsonNode? node, string[] names)
    {
        if (node is System.Text.Json.Nodes.JsonObject row)
        {
            foreach (string key in row.Select(p => p.Key).ToList())
            {
                if (names.Contains(Plain(key)))
                    row.Remove(key);
                else
                    Strip(row[key], names);
            }
        }
        else if (node is System.Text.Json.Nodes.JsonArray rows)
        {
            foreach (var item in rows)
                Strip(item, names);
        }
    }
}
"""";

    public static string Python(DatabaseModel database, ProjectSettings project)
    {
        var routes = new StringBuilder();
        foreach (var route in PriceColumnPlan.Routes(database, project))
            routes.Append($"    {RustNames.Str(route.Segment)}: ({string.Join(", ", route.Names.Select(RustNames.Str))},),\n");
        var roles = WriteRolePlan.PriceViewFor(project);
        string sees = PermissionTables.IsConfigured(project)
            ? "any(r.startswith(\"@\") and r[1:] in user.permissions or r == user.role or r in user.roles for r in PRICE_ROLES)"
            : "user.role in PRICE_ROLES";
        return PythonText
            .Replace("§ROUTES", routes.ToString().TrimEnd('\n'))
            .Replace("§ROLES", string.Join(", ", roles.Select(RustNames.Str)))
            .Replace("§SEES", sees)
            .Replace("§EXEMPT", PriceColumnPlan.ExemptPattern(database, project))
            .Replace("§OPERATORS", string.Join(", ", Operators.Split(' ').Select(RustNames.Str)))
            .Replace("§STATUS", HttpStatus.Forbidden.ToString())
            .Replace("§TYPE", PriceHiddenWords.Type)
            .Replace("§TITLE", PriceHiddenWords.Title)
            .Replace("§TEXT", RustNames.Str(project.HiddenPriceText));
    }

    private const string PythonText = """"
"""PriceColumns: a caller without a price role gets the rows without the price columns, and may not filter or sort by one or take a file of them. Generated by PY_Mod."""
import json
import re

from fastapi import Request, Response
from fastapi.routing import APIRoute

from app.auth import require_user
from app.support import ApiError

PRICE_ROUTES = {
§ROUTES
}
PRICE_ROLES = (§ROLES,)
OPERATORS = (§OPERATORS,)
EXEMPT = re.compile(r"§EXEMPT", re.IGNORECASE)


def _plain(name: str) -> str:
    return name.replace("_", "").lower()


def _refused() -> ApiError:
    return ApiError(§STATUS, "§TITLE", problem_type="§TYPE", detail=§TEXT)


def _strip(value, names):
    if isinstance(value, dict):
        return {key: _strip(item, names) for key, item in value.items() if _plain(key) not in names}
    if isinstance(value, list):
        return [_strip(item, names) for item in value]
    return value


def _names(request: Request):
    """The columns to leave out for this caller; empty when the route has none or the caller sees prices."""
    parts = [part for part in request.url.path.split("/") if part]
    if len(parts) < 2 or parts[0].lower() not in ("api", "odata"):
        return ()
    names = PRICE_ROUTES.get(parts[1].split("(")[0].lower(), ())
    if not names or EXEMPT.search(request.url.path):
        return ()
    try:
        user = require_user(request)
    except ApiError:
        return ()   # the route refuses the caller itself
    return () if §SEES else names


class HidePriceRoute(APIRoute):
    def get_route_handler(self):
        handle = super().get_route_handler()

        async def filtered(request: Request) -> Response:
            names = _names(request)
            if not names:
                return await handle(request)
            for key, value in request.query_params.multi_items():
                if any(n in _plain(key) or key.lower() in OPERATORS and n in _plain(value) for n in names):
                    raise _refused()
            response = await handle(request)
            if not 200 <= response.status_code < 300:
                return response
            body = getattr(response, "body", None)
            if body == b"":
                return response
            if body is None or "json" not in response.headers.get("content-type", ""):
                raise _refused()
            headers = {key: value for key, value in response.headers.items() if key.lower() not in ("content-length", "content-type")}
            return Response(json.dumps(_strip(json.loads(body), names)), response.status_code, headers, "application/json")

        return filtered


def hide_price_columns(routers) -> None:
    """Called by app/routes/__init__.py before main.py includes the routers, which keeps each route's class."""
    for router in routers:
        for route in router.routes:
            if isinstance(route, APIRoute) and not isinstance(route, HidePriceRoute):
                route.__class__ = HidePriceRoute
"""";

    public static string Rust(DatabaseModel database, ProjectSettings project)
    {
        var routes = new StringBuilder();
        foreach (var route in PriceColumnPlan.Routes(database, project))
            routes.Append($"        {RustNames.Str(route.Segment)} => &[{string.Join(", ", route.Names.Select(RustNames.Str))}],\n");
        var roles = WriteRolePlan.PriceViewFor(project);
        string sees = PermissionTables.IsConfigured(project)
            ? "PRICE_ROLES.iter().any(|entry| match entry.strip_prefix('@') {\n        Some(permission) => user.permissions.iter().any(|held| held == permission),\n        None => user.role.as_deref() == Some(*entry) || user.roles.iter().any(|held| held == entry),\n    })"
            : "user.role.as_deref().is_some_and(|role| PRICE_ROLES.contains(&role))";
        return RustText
            .Replace("§ROUTES", routes.ToString().TrimEnd('\n'))
            .Replace("§ROLES", string.Join(", ", roles.Select(RustNames.Str)))
            .Replace("§SEES", sees)
            .Replace("§EXEMPT", ExemptRust(database, project))
            .Replace("§OPERATORS", string.Join(", ", Operators.Split(' ').Select(RustNames.Str)))
            .Replace("§STATUS", HttpStatus.Forbidden.ToString())
            .Replace("§TYPE", PriceHiddenWords.Type)
            .Replace("§TITLE", PriceHiddenWords.Title)
            .Replace("§TEXT", RustNames.Str(project.HiddenPriceText));
    }

    // the generated Rust API has no regular expressions, so the exempt routes are matched by their parts
    private static string ExemptRust(DatabaseModel database, ProjectSettings project)
    {
        var arms = new List<string>();
        if (Cart.CartPlan.For(database, project) is { } cart)
        {
            string at = RustNames.Str(ApiRequests.Route(cart.Cart)["/api/".Length..]);
            arms.Add($"[\"api\", {at}, \"mine\" | \"choices\" | \"catalog\" | \"open\" | \"open-anonymous\" | \"expire\"]");
            arms.Add($"[\"api\", {at}, _, \"view\" | \"quick-order\" | \"reorder\" | \"add-list\" | \"checkout\" | \"claim\"]");
            arms.Add($"[\"api\", {at}, _, \"products\", _]");
        }
        arms.AddRange(PriceListPlan.Entries(project).Select(e => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(e.Table))).OfType<TableModel>()
            .Select(t => $"[\"api\", {RustNames.Str(ApiRequests.Route(t)["/api/".Length..])}, \"price\"]"));
        return arms.Count == 0 ? "false" : $"matches!(parts, {string.Join(" | ", arms)})";
    }

    private const string RustText = """"

const PRICE_ROLES: &[&str] = &[§ROLES];
const OPERATORS: &[&str] = &[§OPERATORS];

fn price_names(segment: &str) -> &'static [&'static str] {
    match segment {
§ROUTES
        _ => &[],
    }
}

fn plain(name: &str) -> String {
    name.replace('_', "").to_lowercase()
}

fn strip(value: &mut serde_json::Value, names: &[&str]) {
    match value {
        serde_json::Value::Object(row) => {
            row.retain(|key, _| !names.contains(&plain(key).as_str()));
            row.values_mut().for_each(|item| strip(item, names));
        }
        serde_json::Value::Array(rows) => rows.iter_mut().for_each(|item| strip(item, names)),
        _ => {}
    }
}

fn refused() -> crate::support::ApiError {
    crate::support::ApiError::Rejected(§STATUS, "§TYPE", "§TITLE", §TEXT.into())
}

/// The columns to leave out for this caller; empty when the route has none or the caller sees prices.
fn names_for(request: &axum::extract::Request) -> &'static [&'static str] {
    let path = request.uri().path().to_lowercase();
    let parts: Vec<&str> = path.split('/').filter(|part| !part.is_empty()).collect();
    let parts = parts.as_slice();
    let [first, segment, ..] = parts else { return &[] };
    if *first != "api" || §EXEMPT {
        return &[];
    }
    let names = price_names(segment);
    let Some(user) = request.extensions().get::<crate::auth::CurrentUser>() else { return &[] };
    let sees = §SEES;
    if sees { &[] } else { names }
}

/// PriceColumns: a caller without a price role gets the rows without the price columns, and may not filter or sort by one or take a file of them.
async fn hide_price_columns(request: axum::extract::Request, next: axum::middleware::Next) -> Result<axum::response::Response, crate::support::ApiError> {
    use axum::http::header;
    let names = names_for(&request);
    if names.is_empty() {
        return Ok(next.run(request).await);
    }
    // the names are letters and digits, so a percent-encoded query still shows them once %24 and %5F are read
    let query = request.uri().query().unwrap_or_default().replace("%24", "$").replace("%5F", "_").replace("%5f", "_");
    for pair in query.split('&') {
        let (key, value) = pair.split_once('=').unwrap_or((pair, ""));
        let operator = OPERATORS.contains(&key.to_lowercase().as_str());
        if names.iter().any(|n| plain(key).contains(n) || operator && plain(value).contains(n)) {
            return Err(refused());
        }
    }
    let response = next.run(request).await;
    if !response.status().is_success() {
        return Ok(response);
    }
    let (mut parts, body) = response.into_parts();
    let bytes = axum::body::to_bytes(body, usize::MAX).await.map_err(|_| refused())?;
    if bytes.is_empty() {
        return Ok(axum::response::Response::from_parts(parts, axum::body::Body::empty()));
    }
    let json = parts.headers.get(header::CONTENT_TYPE).and_then(|value| value.to_str().ok()).is_some_and(|value| value.contains("json"));
    if !json {
        return Err(refused());
    }
    let mut value: serde_json::Value = serde_json::from_slice(&bytes).map_err(|_| refused())?;
    strip(&mut value, names);
    parts.headers.remove(header::CONTENT_LENGTH);
    Ok(axum::response::Response::from_parts(parts, axum::body::Body::from(value.to_string())))
}
"""";
}
