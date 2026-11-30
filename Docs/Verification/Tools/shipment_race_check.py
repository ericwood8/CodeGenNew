"""Sends "ship the open lines" of one order many times at once to a running API over a fresh copy of the parcel tables: exactly one may make a shipment, and the order's quantities end up shipped once.

    python shipment_race_check.py <base url> [requests]
"""
import json
import sys
import urllib.error
import urllib.request
from concurrent.futures import ThreadPoolExecutor


def call(method, url, body=None):
    request = urllib.request.Request(url, method=method, data=None if body is None else json.dumps(body).encode(), headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=60) as response:
            return response.status, json.loads(response.read().decode() or "null")
    except urllib.error.HTTPError as error:
        return error.code, error.read().decode()[:300]


def main():
    base = sys.argv[1].rstrip("/")
    requests = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 20
    with ThreadPoolExecutor(max_workers=requests) as pool:
        answers = list(pool.map(lambda _: call("POST", f"{base}/api/parcels/ship-open?order=1&carrier=UPS"), range(requests)))
    made = sum(1 for status, _ in answers if status == 201)
    _, order = call("GET", f"{base}/api/parcels/open?order=1")
    allocated = [(line["ordered"], line["allocated"]) for line in order["lines"]]
    ok = made == 1 and all(ordered == got for ordered, got in allocated) and all(status in (201, 409, 503) for status, _ in answers)
    print(("ok   " if ok else "FAIL ") + f"{requests} at once: {made} shipment made, ordered and allocated {allocated}, statuses {sorted({s for s, _ in answers})}")
    if not ok:
        print([a for a in answers if a[0] not in (201, 409)][:3])

    # then many shipments each ask for the whole of one line at once, by an ordinary save of an item: only one fits
    for row in call("GET", f"{base}/api/parcelitems")[1]:
        call("DELETE", f"{base}/api/parcelitems/{row['parcelItemId']}")
    parcels = [call("POST", f"{base}/api/parcels", {"parcelOrderId": 1, "carrier": "Local", "status": "packing"})[1]["parcelId"] for _ in range(requests)]
    with ThreadPoolExecutor(max_workers=requests) as pool:
        saves = list(pool.map(lambda parcel: call("POST", f"{base}/api/parcelitems", {"parcelId": parcel, "parcelOrderLineId": 1, "quantity": 10}), parcels))
    stored = sum(row["quantity"] for row in call("GET", f"{base}/api/parcelitems")[1] if row["parcelOrderLineId"] == 1)
    fits = stored == 10 and sum(1 for status, _ in saves if status == 201) == 1
    print(("ok   " if fits else "FAIL ") + f"{requests} saves at once of the whole line: {stored} of 10 on shipments, statuses {sorted({s for s, _ in saves})}")
    if not fits:
        print([a for a in saves if a[0] not in (201, 409)][:3])
    sys.exit(0 if ok and fits else 1)


if __name__ == "__main__":
    main()
