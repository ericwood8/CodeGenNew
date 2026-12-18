"""Plays an app against auth0_mock.py: PKCE, the person pick, the code trade and the refusals. No tenant, no network but the loopback.

  python auth0_mock_check.py

Exit code 1 when a check fails.
"""
import base64
import hashlib
import hmac
import json
import secrets
import sys
import threading
import urllib.error
import urllib.request
from urllib.parse import parse_qs, urlencode, urlparse

import auth0_mock

KEY = "k" * 40
DOMAIN, AUDIENCE, CLIENT = "demo.example.auth0.com", "https://api.demo.test", "demo-client"
ROLE = "https://demo.test/roles"
CALLBACK = "http://localhost:5173/callback"

failures = 0


def check(name, ok):
    global failures
    print(("PASS  " if ok else "FAIL  ") + name)
    failures += 0 if ok else 1


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


opener = urllib.request.build_opener(NoRedirect)


def get(url):
    try:
        return opener.open(url)
    except urllib.error.HTTPError as error:
        return error


def post_json(url, body):
    request = urllib.request.Request(url, json.dumps(body).encode(), {"Content-Type": "application/json", "Origin": "http://localhost:5173"})
    try:
        return opener.open(request)
    except urllib.error.HTTPError as error:
        return error


def decode(jwt):
    part = jwt.split(".")[1]
    return json.loads(base64.urlsafe_b64decode(part + "=" * (-len(part) % 4)))


def signature_ok(jwt):
    head, body, signature = jwt.split(".")
    mac = hmac.new(KEY.encode(), f"{head}.{body}".encode(), hashlib.sha256).digest()
    return base64.urlsafe_b64encode(mac).rstrip(b"=").decode() == signature


def authorize_query(verifier, state):
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).rstrip(b"=").decode()
    return urlencode({"response_type": "code", "client_id": CLIENT, "redirect_uri": CALLBACK, "scope": "openid profile email", "audience": AUDIENCE,
                      "code_challenge": challenge, "code_challenge_method": "S256", "state": state})


tenant = auth0_mock.Tenant(DOMAIN, AUDIENCE, KEY, ROLE, "employeeId", auth0_mock.DEFAULT_USERS)
server = auth0_mock.make_server(tenant, 0)
base = f"http://127.0.0.1:{server.server_address[1]}"
threading.Thread(target=server.serve_forever, daemon=True).start()
auth0_mock.Handler.log_message = lambda *a: None

verifier, state = secrets.token_urlsafe(40), secrets.token_urlsafe(12)
page = get(f"{base}/authorize?{authorize_query(verifier, state)}")
text = page.read().decode()
check("the authorize page lists the demo people", page.status == 200 and "Dana Admin" in text and "Casey Clerk" in text)
check("a request with the wrong audience is refused", get(f"{base}/authorize?{authorize_query(verifier, state)}&audience=https://other".replace("&audience=https://other", "")).status == 200
      and get(f"{base}/authorize?" + authorize_query(verifier, state).replace(urlencode({"audience": AUDIENCE}), urlencode({"audience": "https://other"}))).status == 400)
check("a request without PKCE is refused", get(f"{base}/authorize?response_type=code&client_id=x&redirect_uri={CALLBACK}&state=s").status == 400)

picked = get(f"{base}/authorize?{authorize_query(verifier, state)}&mock_user=1")
back = urlparse(picked.headers["Location"])
answer = {k: v[0] for k, v in parse_qs(back.query).items()}
check("picking a person redirects back with a code and the state", picked.status == 302 and back.geturl().startswith(CALLBACK) and answer["state"] == state and answer["code"])

tokens = post_json(f"{base}/oauth/token", {"grant_type": "authorization_code", "client_id": CLIENT, "code_verifier": verifier, "code": answer["code"], "redirect_uri": CALLBACK})
body = json.loads(tokens.read())
access, identity = decode(body["access_token"]), decode(body["id_token"])
check("the code trades for tokens, with CORS for the app's origin", tokens.status == 200 and tokens.headers["Access-Control-Allow-Origin"] == "http://localhost:5173")
check("the access token is signed with the test key and made for the API", signature_ok(body["access_token"]) and access["aud"] == AUDIENCE and access["iss"] == f"https://{DOMAIN}/")
check("the access token carries the role and owner claims of the person", access[ROLE] == ["Clerk"] and access["employeeId"] == "2")
check("the ID token carries the name", identity["name"] == "Casey Clerk" and body["expires_in"] == 3600)
check("a code is spent once", post_json(f"{base}/oauth/token", {"grant_type": "authorization_code", "client_id": CLIENT, "code_verifier": verifier, "code": answer["code"], "redirect_uri": CALLBACK}).status == 403)

second = get(f"{base}/authorize?{authorize_query(verifier, state)}&mock_user=0").headers["Location"]
code = parse_qs(urlparse(second).query)["code"][0]
check("a wrong verifier is refused", post_json(f"{base}/oauth/token", {"grant_type": "authorization_code", "client_id": CLIENT, "code_verifier": "not-the-verifier", "code": code, "redirect_uri": CALLBACK}).status == 403)
third = get(f"{base}/authorize?{authorize_query(verifier, state)}&mock_user=0").headers["Location"]
code = parse_qs(urlparse(third).query)["code"][0]
check("another redirect address is refused", post_json(f"{base}/oauth/token", {"grant_type": "authorization_code", "client_id": CLIENT, "code_verifier": verifier, "code": code, "redirect_uri": "http://evil.test/callback"}).status == 403)

form = urllib.request.Request(f"{base}/authorize/choose", (authorize_query(verifier, state) + "&deny=1").encode(), {"Content-Type": "application/x-www-form-urlencoded"})
try:
    denied = opener.open(form)
except urllib.error.HTTPError as error:
    denied = error
check("Deny returns access_denied with the state", "error=access_denied" in denied.headers["Location"] and f"state={state}" in denied.headers["Location"])
check("logout returns to returnTo", get(f"{base}/v2/logout?client_id={CLIENT}&returnTo=http://localhost:5173/").headers["Location"] == "http://localhost:5173/")
preflight = urllib.request.Request(f"{base}/oauth/token", method="OPTIONS", headers={"Origin": "http://localhost:5173"})
check("the preflight of the token call is answered", opener.open(preflight).status == 204)

server.shutdown()
sys.exit(1 if failures else 0)
