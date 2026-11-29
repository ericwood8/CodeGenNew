"""Plays the rules of ManufacturerNumberTables over HTTP against a running generated API (ASP.NET, Python or Rust) on an empty copy of Schemas/manufacturer_numbers.sql.

  python manufacturer_number_check.py http://localhost:5080 [route-of-the-product] [route-of-the-numbers]

With ApiAuth set API_USER and API_PASSWORD. Two writers at the same moment are manufacturer_number_race_check.py.
"""
import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

BASE = sys.argv[1].rstrip("/")
PRODUCTS = sys.argv[2] if len(sys.argv) > 2 else "/api/manufacturerproducts"
NUMBERS = sys.argv[3] if len(sys.argv) > 3 else "/api/manufacturerproductnumbers"
FAILED = []
HEADERS = {"Content-Type": "application/json"}


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


OPENER = urllib.request.build_opener(NoRedirect)


def call(method, path, body=None):
    request = urllib.request.Request(BASE + path, method=method, data=None if body is None else json.dumps(body).encode(), headers=HEADERS)
    try:
        with OPENER.open(request, timeout=30) as response:
            text = response.read().decode()
            return response.status, json.loads(text) if text else None, response.headers
    except urllib.error.HTTPError as error:
        text = error.read().decode()
        try:
            data = json.loads(text) if text else None
        except ValueError:
            data = text
        return error.code, data, error.headers


def check(what, passed, detail=""):
    print(("ok   " if passed else "FAIL ") + what + ("" if passed else f": {detail}"))
    if not passed:
        FAILED.append(what)


def sign_in():
    if os.environ.get("API_USER"):
        status, body, _ = call("POST", "/api/auth/login", {"userName": os.environ["API_USER"], "password": os.environ["API_PASSWORD"]})
        token = next((body[k] for k in ("token", "accessToken", "access_token") if isinstance(body, dict) and k in body), None)
        if token is None:
            sys.exit(f"the sign-in was refused: {status} {body}")
        HEADERS["Authorization"] = "Bearer " + token


def product(maker, number, **more):
    return {"manufacturerCode": maker, "catalogNumber": number, "description": "Test", "isActive": True, **more}


def main():
    for _ in range(60):
        try:
            call("GET", PRODUCTS)
            break
        except OSError:
            time.sleep(1)
    sign_in()

    run = str(int(time.time()))[-5:]
    maker, other = "SQ" + run, "EA" + run
    status, first, _ = call("POST", PRODUCTS, product(f"  {maker} ", " QO120 ", itemNumber="IT-1" + run, upc="UPC" + run, alternatePartNumber="ALT" + run))
    check("a product is added and its pair trimmed", status == 201 and first["manufacturerCode"] == maker and first["catalogNumber"] == "QO120", (status, first))
    key = first.get("manufacturerProductId")
    status, body, _ = call("POST", PRODUCTS, product(maker.lower(), "qo120"))
    check("the pair repeated in another case is refused", status == 409 and str(body.get("type", "")).endswith("manufacturer-number-taken"), (status, body))
    status, second, _ = call("POST", PRODUCTS, product(other, "QO120"))
    check("the same number of another manufacturer is added", status == 201, (status, second))
    status, third, _ = call("POST", PRODUCTS, product(maker, "A/1 2"))
    check("a number with a slash and a space is added", status == 201, (status, third))
    status, body, _ = call("PUT", f"{PRODUCTS}/{third['manufacturerProductId']}", {**third, "catalogNumber": "QO120"})
    check("a change into another product's pair is refused", status == 409, (status, body))
    status, body, _ = call("PUT", f"{PRODUCTS}/{key}", {**first, "description": "Changed"})
    check("a product keeps its own pair on a change", status in (200, 204), (status, body))
    status, body, _ = call("POST", NUMBERS, {"manufacturerProductId": key, "numberType": "Replaced", "numberValue": "OLD/" + run})
    check("an old number is added", status == 201, (status, body))

    def found(query):
        status, rows, _ = call("GET", f"{PRODUCTS}/by-number?{query}")
        return status, [r["manufacturerProductId"] for r in rows] if status == 200 else rows

    for label, value in (("catalog number", "qo120"), ("item number", "it-1" + run), ("UPC", "upc" + run), ("alternate part number", "alt" + run), ("old number", "old%2F" + run)):
        status, ids = found(f"value={value}&manufacturer={maker}")
        check(f"by-number finds the product by its {label}", status == 200 and ids == [key], (status, ids))
    status, ids = found("value=QO120")
    check("by-number without a manufacturer finds both makers", status == 200 and {key, second["manufacturerProductId"]} <= set(ids), (status, ids))
    status, ids = found("value=nothing" + run)
    check("by-number answers an empty list for an unknown number", status == 200 and ids == [], (status, ids))
    status, body = found("value=%20")
    check("by-number without a value is refused", status == 400, (status, body))

    status, body, _ = call("GET", f"{PRODUCTS}/by-manufacturer/{maker.lower()}/qo120")
    check("the address answers the product", status == 200 and body["manufacturerProductId"] == key, (status, body))
    status, body, _ = call("GET", f"{PRODUCTS}/by-manufacturer/{maker}/{urllib.parse.quote('A/1 2', safe='')}")
    check("a number with a slash is addressed", status == 200 and body["manufacturerProductId"] == third["manufacturerProductId"], (status, body))
    for label, value in (("old number", "OLD/" + run), ("item number", "IT-1" + run)):
        status, body, headers = call("GET", f"{PRODUCTS}/by-manufacturer/{maker}/{urllib.parse.quote(value, safe='')}")
        location = headers.get("Location", "")
        check(f"the {label} redirects to the current pair", status == 307 and location.endswith(f"/by-manufacturer/{maker}/QO120"), (status, location, body))
    status, body, _ = call("GET", f"{PRODUCTS}/by-manufacturer/{other}/{urllib.parse.quote('OLD/' + run, safe='')}")
    check("an old number of another manufacturer is not found", status == 404, (status, body))

    print("FAILED: " + ", ".join(FAILED) if FAILED else "all passed")
    sys.exit(1 if FAILED else 0)


main()
