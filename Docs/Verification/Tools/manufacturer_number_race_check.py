"""Sends the same new manufacturer and catalog number many times at the same moment to a running API generated with ManufacturerNumberTables.

  python manufacturer_number_race_check.py <base url> [route-of-the-product] [requests] [rounds]

The product table needs its unique index on the two columns. Each round sends `requests` (default 20) creates of one pair at once: exactly one must be saved (201) and every other one refused with the
409 of the rule (manufacturer-number-taken), whether the rule's own read or the unique index stopped it. Then two products are changed to one free pair at the same moment: one change is saved and the
other gets the same 409. With ApiAuth set API_USER and API_PASSWORD. The script adds products and leaves them, so use a scratch or test database.
Over SQLite the ASP.NET API can answer 201 for an insert SQLite rolled back, for any table, so run this against SQL Server, PostgreSQL or MySQL."""
import concurrent.futures
import os
import sys
import uuid

import httpx

base = sys.argv[1].rstrip("/")
PRODUCTS = sys.argv[2] if len(sys.argv) > 2 else "/api/manufacturerproducts"
count = int(sys.argv[3]) if len(sys.argv) > 3 else 20
rounds = int(sys.argv[4]) if len(sys.argv) > 4 else 3
headers = {}
if os.environ.get("API_USER"):
    login = httpx.post(base + "/api/auth/login", json={"userName": os.environ["API_USER"], "password": os.environ["API_PASSWORD"]}, timeout=60)
    login.raise_for_status()
    body = login.json()
    headers["Authorization"] = "Bearer " + next(body[k] for k in ("token", "accessToken", "access_token") if k in body)
main = httpx.Client(base_url=base, timeout=120, headers=headers)
maker = "R" + uuid.uuid4().hex[:7].upper()
failures = []


def check(label, ok, detail=""):
    print(("ok   " if ok else "FAIL ") + label + ("" if ok else "  " + str(detail)[:600]))
    if not ok:
        failures.append(label)


def body_of(number):
    return {"manufacturerCode": maker, "catalogNumber": number, "description": "Race", "isActive": True}


def send(method, path, body):
    with httpx.Client(base_url=base, timeout=120, headers=headers) as client:
        reply = client.request(method, path, json=body)
        return reply.status_code, reply.text


def taken(answer):
    return answer[0] == 409 and "manufacturer-number-taken" in answer[1]


for turn in range(1, rounds + 1):
    number = f"RACE{turn}"
    with concurrent.futures.ThreadPoolExecutor(max_workers=count) as pool:
        answers = list(pool.map(lambda _: send("POST", PRODUCTS, body_of(number)), range(count)))
    saved = [text for code, text in answers if code == 201]
    others = [(code, text[:200]) for code, text in answers if code != 201 and not taken((code, text))]
    check(f"round {turn}: exactly one of {count} creates is saved", len(saved) == 1, [code for code, _ in answers])
    check(f"round {turn}: every other one is the 409 of the rule", not others, others[:3])
    held = main.get(PRODUCTS + "/by-number", params={"value": number, "manufacturer": maker}).json()
    check(f"round {turn}: one product holds the pair", len(held) == 1, held)

    rows = [main.post(PRODUCTS, json=body_of(f"{letter}{turn}")).json() for letter in "AB"]
    target = f"MOVE{turn}"
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
        moved = list(pool.map(lambda row: send("PUT", f"{PRODUCTS}/{row['manufacturerProductId']}", {**row, "catalogNumber": target}), rows))
    codes = sorted(code for code, _ in moved)
    check(f"round {turn}: two changes to one free pair, one saved and one refused", codes in ([200, 409], [204, 409]) and any(taken(a) for a in moved), moved)

print("FAILED: " + ", ".join(failures) if failures else "OK")
sys.exit(1 if failures else 0)
