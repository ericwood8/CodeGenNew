"""A stand-in for an Auth0 tenant, to click through a generated app that signs in through Auth0 without a tenant.

  python auth0_mock.py --domain customerportal-demo.example.auth0.com --audience https://customerportal.api --key <32+ characters> [--port 9099]
                       [--role-claim https://example.com/roles] [--owner-claim employeeId] [--users users.json]

It answers what a generated app asks of Auth0: /authorize (a page that lists demo people to sign in as, or `mock_user=0` in the address to pick the first without the page), /oauth/token (checks the
code, the redirect address and the PKCE verifier, and answers an access token and an ID token), /v2/logout (returns to returnTo) and an empty /.well-known/jwks.json. The tokens are signed HS256 with --key
(or the environment variable Auth0__TestSigningKey): the API accepts them only when it runs with the same Auth0__TestSigningKey and APP_ENV=Development, which is how the generated tests sign in. A real
tenant signs RS256 and the API then reads the tenant's key set, which this does not serve. Point the React app at it with VITE_AUTH0_ORIGIN=http://localhost:<port>. It listens on 127.0.0.1 only and is for
development: it asks for no password and keeps nothing.
"""
import argparse
import base64
import hashlib
import hmac
import html
import json
import os
import secrets
import sys
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlencode, urlparse

DEFAULT_USERS = [
    {"name": "Dana Admin", "email": "dana.admin@example.test", "roles": ["Administrator"], "owner": 1},
    {"name": "Casey Clerk", "email": "casey.clerk@example.test", "roles": ["Clerk"], "owner": 2},
]
CODE_SECONDS = 60
TOKEN_SECONDS = 3600


def b64url(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode()


def sign(claims, key):
    head = b64url(json.dumps({"alg": "HS256", "typ": "JWT"}, separators=(",", ":")).encode())
    body = b64url(json.dumps(claims, separators=(",", ":")).encode())
    mac = hmac.new(key.encode(), f"{head}.{body}".encode(), hashlib.sha256).digest()
    return f"{head}.{body}.{b64url(mac)}"


def challenge_of(verifier):
    return b64url(hashlib.sha256(verifier.encode()).digest())


class Tenant:
    def __init__(self, domain, audience, key, role_claim, owner_claim, users):
        self.domain, self.audience, self.key = domain, audience, key
        self.role_claim, self.owner_claim, self.users = role_claim, owner_claim, users
        self.codes = {}

    @property
    def issuer(self):
        return f"https://{self.domain}/"

    def authorize_problem(self, query):
        if query.get("response_type") != "code":
            return "response_type must be code"
        for name in ("client_id", "redirect_uri", "code_challenge", "state"):
            if not query.get(name):
                return f"{name} is missing"
        if query.get("code_challenge_method") != "S256":
            return "code_challenge_method must be S256"
        if query.get("audience") not in (None, "", self.audience):
            return f"audience {query.get('audience')} is not the API of this tenant ({self.audience})"
        return None

    def issue_code(self, query, user_index):
        self.codes = {c: v for c, v in self.codes.items() if v["expires"] > time.time()}
        code = secrets.token_urlsafe(24)
        self.codes[code] = {"challenge": query["code_challenge"], "redirect_uri": query["redirect_uri"], "client_id": query["client_id"], "user": user_index, "expires": time.time() + CODE_SECONDS}
        return code

    def tokens_for(self, grant, verifier, client_id, redirect_uri):
        entry = self.codes.pop(grant, None)
        if entry is None or entry["expires"] < time.time():
            return None, "The code is unknown, used or expired."
        if entry["client_id"] != client_id or entry["redirect_uri"] != redirect_uri:
            return None, "The client or the redirect address is not the one of the request."
        if not verifier or not hmac.compare_digest(challenge_of(verifier), entry["challenge"]):
            return None, "The code verifier does not match the code challenge."
        user = self.users[entry["user"]]
        now = int(time.time())
        sub = f"auth0|mock-{entry['user']}"
        access = {"iss": self.issuer, "aud": self.audience, "sub": sub, "iat": now, "nbf": now, "exp": now + TOKEN_SECONDS, "azp": client_id, self.role_claim: user["roles"]}
        if user.get("owner") is not None:
            access[self.owner_claim] = str(user["owner"])
        identity = {"iss": self.issuer, "aud": client_id, "sub": sub, "iat": now, "exp": now + TOKEN_SECONDS, "name": user["name"], "email": user.get("email", "")}
        return {"access_token": sign(access, self.key), "id_token": sign(identity, self.key), "token_type": "Bearer", "expires_in": TOKEN_SECONDS}, None


def page(title, body):
    return (f"<!doctype html><meta charset=utf-8><title>{html.escape(title)}</title><style>body{{font-family:sans-serif;max-width:480px;margin:48px auto;padding:0 16px}}"
            "button{display:block;width:100%;margin:8px 0;padding:10px;font-size:1em;cursor:pointer}.note{color:#666;font-size:.85em}</style>" + body).encode()


class Handler(BaseHTTPRequestHandler):
    tenant = None

    def log_message(self, fmt, *args):
        sys.stderr.write("mock-auth0 " + fmt % args + "\n")

    def send(self, status, body=b"", content_type="text/html; charset=utf-8", headers=None):
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        origin = self.headers.get("Origin")
        if origin:
            self.send_header("Access-Control-Allow-Origin", origin)
            self.send_header("Vary", "Origin")
        for name, value in (headers or {}).items():
            self.send_header(name, value)
        self.end_headers()
        self.wfile.write(body)

    def redirect(self, url):
        self.send(302, b"", headers={"Location": url})

    def do_OPTIONS(self):
        self.send(204, headers={"Access-Control-Allow-Methods": "POST, OPTIONS", "Access-Control-Allow-Headers": "Content-Type, Authorization", "Access-Control-Max-Age": "600"})

    def do_GET(self):
        url = urlparse(self.path)
        query = {k: v[0] for k, v in parse_qs(url.query).items()}
        t = self.tenant
        if url.path == "/authorize":
            return self.authorize(t, query)
        if url.path == "/v2/logout":
            return_to = query.get("returnTo")
            return self.redirect(return_to) if return_to else self.send(200, page("Signed out", "<h1>Signed out</h1>"))
        if url.path == "/.well-known/jwks.json":
            return self.send(200, b'{"keys":[]}', "application/json")
        if url.path == "/":
            rows = "".join(f"<li>{html.escape(u['name'])}: {html.escape(', '.join(u['roles']))}</li>" for u in t.users)
            return self.send(200, page("Mock Auth0", f"<h1>Mock Auth0</h1><p>Tenant <b>{html.escape(t.domain)}</b>, API <b>{html.escape(t.audience)}</b>.</p><ul>{rows}</ul>"
                                       "<p class=note>A stand-in for development: it asks for no password. Tokens are signed HS256 with the test key.</p>"))
        self.send(404, page("Not found", "<h1>Not found</h1>"))

    def authorize(self, t, query):
        problem = t.authorize_problem(query)
        if problem:
            return self.send(400, page("Mock Auth0", f"<h1>Bad request</h1><p>{html.escape(problem)}</p>"))
        if "mock_user" in query:
            index = int(query["mock_user"]) if query["mock_user"].isdigit() and int(query["mock_user"]) < len(t.users) else 0
            return self.back(t, query, index)
        fields = "".join(f'<input type=hidden name="{html.escape(k)}" value="{html.escape(v)}">' for k, v in query.items())
        buttons = "".join(f'<button name=user value={i}>Sign in as {html.escape(u["name"])} ({html.escape(", ".join(u["roles"]))})</button>' for i, u in enumerate(t.users))
        body = (f"<h1>Mock Auth0</h1><p>The app <b>{html.escape(query['client_id'])}</b> asks to sign you in to <b>{html.escape(t.audience)}</b>.</p>"
                f'<form method=post action="/authorize/choose">{fields}{buttons}<button name=deny value=1>Deny</button></form>'
                "<p class=note>A stand-in for the Auth0 login page: pick who you are, no password.</p>")
        self.send(200, page("Mock Auth0", body))

    def back(self, t, query, index):
        code = t.issue_code(query, index)
        self.redirect(query["redirect_uri"] + ("&" if "?" in query["redirect_uri"] else "?") + urlencode({"code": code, "state": query["state"]}))

    def do_POST(self):
        url = urlparse(self.path)
        length = int(self.headers.get("Content-Length") or 0)
        raw = self.rfile.read(length).decode() if length else ""
        t = self.tenant
        if url.path == "/authorize/choose":
            form = {k: v[0] for k, v in parse_qs(raw).items()}
            if t.authorize_problem(form):
                return self.send(400, page("Mock Auth0", "<h1>Bad request</h1>"))
            if "deny" in form:
                return self.redirect(form["redirect_uri"] + ("&" if "?" in form["redirect_uri"] else "?") + urlencode({"error": "access_denied", "error_description": "The person denied the request.", "state": form["state"]}))
            return self.back(t, form, int(form.get("user", "0")))
        if url.path == "/oauth/token":
            try:
                body = json.loads(raw) if "json" in (self.headers.get("Content-Type") or "") else {k: v[0] for k, v in parse_qs(raw).items()}
            except ValueError:
                body = {}
            if body.get("grant_type") != "authorization_code":
                return self.send(400, json.dumps({"error": "unsupported_grant_type"}).encode(), "application/json")
            tokens, problem = t.tokens_for(body.get("code"), body.get("code_verifier"), body.get("client_id"), body.get("redirect_uri"))
            if tokens is None:
                return self.send(403, json.dumps({"error": "invalid_grant", "error_description": problem}).encode(), "application/json")
            return self.send(200, json.dumps(tokens).encode(), "application/json")
        self.send(404, page("Not found", "<h1>Not found</h1>"))


def make_server(tenant, port):
    handler = type("MockHandler", (Handler,), {"tenant": tenant})
    return ThreadingHTTPServer(("127.0.0.1", port), handler)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--domain", required=True)
    parser.add_argument("--audience", required=True)
    parser.add_argument("--key", default=os.environ.get("Auth0__TestSigningKey", ""))
    parser.add_argument("--port", type=int, default=9099)
    parser.add_argument("--role-claim", default="role")
    parser.add_argument("--owner-claim", default="employeeId")
    parser.add_argument("--users", help="a JSON file: a list of {name, email, roles, owner}")
    args = parser.parse_args()
    if len(args.key) < 32:
        sys.exit("The test key must be 32 characters or more: --key, or the environment variable Auth0__TestSigningKey (the same one the API runs with).")
    users = json.load(open(args.users, encoding="utf-8")) if args.users else DEFAULT_USERS
    tenant = Tenant(args.domain.replace("https://", "").rstrip("/"), args.audience, args.key, args.role_claim, args.owner_claim, users)
    server = make_server(tenant, args.port)
    print(f"mock Auth0 for {tenant.domain} (API {tenant.audience}) on http://localhost:{args.port}/", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
