"""Plays the child rows (one-to-one extensions and a child list) of Schemas/extensions.sql over HTTP, signed in as a tenant's administrator: a plain table, the user table and a tenant-owned table whose extension points at another tenant-owned table.

python extension_scoped_check.py <base url>

API_USER and API_PASSWORD are the sign-in of a member of tenant 1 (ada in the schema). The rows the check adds stay, so point it at a scratch copy."""
import os
import sys
import uuid

import httpx

base = sys.argv[1]
client = httpx.Client(base_url=base, timeout=30)
login = client.post("/api/auth/login", json={"userName": os.environ["API_USER"], "password": os.environ["API_PASSWORD"]})
login.raise_for_status()
body = login.json()
client.headers["Authorization"] = "Bearer " + next(body[k] for k in ("token", "accessToken", "access_token") if k in body)
failures = []
tag = uuid.uuid4().hex[:6]


def check(label, ok, detail=""):
    print(("ok   " if ok else "FAIL ") + label + ("" if ok else "  " + str(detail)[:300]))
    if not ok:
        failures.append(label)


def read(route, key):
    response = client.get(f"/api/{route}/{key}")
    return response.json() if response.status_code == 200 else None


def said(response):
    return (response.status_code, response.text)


# a plain table
profile = {"preferredLanguage": "fr", "preferredCurrency": "EUR", "loyaltyPoints": 5, "marketingOptIn": True}
customer = {"customerId": 0, "name": "Ext " + tag, "email": None, "city": None, "phone": None, "notes": None}
made = client.post("/api/customers", json={**customer, "customerProfile": profile})
check("create with the profile object", made.status_code == 201, said(made))
key = made.json()["customerId"]
customer["customerId"] = key
row = read("customerprofiles", key)
check("the profile row was written under the customer's key", bool(row) and row["preferredLanguage"] == "fr" and row["loyaltyPoints"] == 5, row)

changed = client.put(f"/api/customers/{key}", json={**customer, "customerProfile": {**profile, "preferredLanguage": "de", "loyaltyPoints": 9}})
row = read("customerprofiles", key)
check("an object changes the row", changed.is_success and row and row["preferredLanguage"] == "de" and row["loyaltyPoints"] == 9, said(changed))

left = client.put(f"/api/customers/{key}", json={**customer, "name": "Left " + tag})
row = read("customerprofiles", key)
check("a body without the property leaves the row alone", left.is_success and row and row["preferredLanguage"] == "de", said(left))

bad = client.put(f"/api/customers/{key}", json={**customer, "name": "Rolled back " + tag, "customerProfile": {**profile, "loyaltyPoints": "many"}})
name = read("customers", key)["name"]
check("a bad object is refused and the customer's own change rolls back", bad.status_code == 400 and name == "Left " + tag, (said(bad), name))

refused = client.delete(f"/api/customers/{key}")
check("a customer that has a profile follows the foreign key's rule", refused.status_code in (400, 409) and read("customers", key) is not None, said(refused))

removed = client.put(f"/api/customers/{key}", json={**customer, "customerProfile": None})
check("null removes the row", removed.is_success and read("customerprofiles", key) is None, said(removed))
again = client.put(f"/api/customers/{key}", json={**customer, "customerProfile": profile})
check("an object adds it again", again.is_success and read("customerprofiles", key) is not None, said(again))
client.put(f"/api/customers/{key}", json={**customer, "customerProfile": None})
gone = client.delete(f"/api/customers/{key}")
check("the customer is deleted once it has no profile", gone.is_success and read("customers", key) is None, said(gone))

# a tenant-owned table
organization = {"organizationId": 0, "tenantId": 0, "name": "Org " + tag, "city": None, "phone": None, "notes": None, "isActive": True}
extra = {"tenantId": 2, "regionId": 1, "website": "https://example.test", "industry": "Tools", "employeeCount": 3}
made = client.post("/api/organizations", json={**organization, "organizationProfile": extra})
check("create a tenant-owned row with its extension", made.status_code == 201, said(made))
key = made.json()["organizationId"]
organization = {**made.json()}
organization.pop("organizationProfile", None)
row = read("organizationprofiles", key)
check("the extension belongs to the caller's tenant, whatever the body says", bool(row) and row["tenantId"] == 1 and row["regionId"] == 1, row)

foreign = client.put(f"/api/organizations/{key}", json={**organization, "name": "Rolled back " + tag, "organizationProfile": {**extra, "regionId": 2}})
row, name = read("organizationprofiles", key), read("organizations", key)["name"]
check("an extension cannot point at another tenant's row, and nothing is saved", foreign.status_code == 400 and "related-row-missing" in foreign.text and row["regionId"] == 1 and name == "Org " + tag, (said(foreign), row, name))

new_foreign = client.post("/api/organizations", json={**organization, "organizationId": 0, "name": "Never " + tag, "organizationProfile": {**extra, "regionId": 2}})
names = [o["name"] for o in client.get("/api/organizations").json()]
check("nor on create", new_foreign.status_code == 400 and "Never " + tag not in names, (said(new_foreign), names))

theirs = client.put("/api/organizations/2", json={**organization, "organizationId": 2, "organizationProfile": extra})
check("another tenant's row takes no extension", theirs.status_code == 404, said(theirs))

# a Name and IsActive table: its child list and extension are saved with it, and a refused name saves nothing
current = read("organizations", key)
current.pop("organizationProfile", None)


def contacts():
    rows = client.get("/api/organizationcontacts").json()
    return sorted((c for c in rows if c["organizationId"] == key), key=lambda c: c["organizationContactId"])


def names():
    return [c["fullName"] for c in contacts()]


def contact(name, **more):
    # the tenant and the parent's key in the body are not believed
    return {"organizationContactId": 0, "organizationId": 2, "tenantId": 2, "regionId": 1, "fullName": name, "phone": None, **more}


def put(lists, **row):
    return client.put(f"/api/organizations/{key}", json={**current, **row, "organizationContacts": lists})


saved = put([contact("First " + tag), contact("Second " + tag)])
rows = contacts()
check("child rows are added with their parent", saved.is_success and names() == ["First " + tag, "Second " + tag], (said(saved), rows))
check("each belongs to the caller's tenant", all(r["tenantId"] == 1 for r in rows), rows)
first = rows[0]["organizationContactId"]

saved = put([contact("Changed " + tag, organizationContactId=first)])
check("a listed row is changed and a row left out is removed", saved.is_success and names() == ["Changed " + tag] and contacts()[0]["organizationContactId"] == first, (said(saved), contacts()))
saved = client.put(f"/api/organizations/{key}", json=current)
check("a body without the list leaves the rows alone", saved.is_success and names() == ["Changed " + tag], (said(saved), names()))

stray = put([contact("Stray " + tag, organizationContactId=first + 1000)], name="Never " + tag)
check("a row that is not the parent's is refused and nothing is saved", stray.status_code == 400 and "invalid-rows" in stray.text and names() == ["Changed " + tag] and read("organizations", key)["name"] != "Never " + tag, (said(stray), names()))
twice = put([contact("A " + tag, organizationContactId=first), contact("B " + tag, organizationContactId=first)])
check("a key listed twice is refused", twice.status_code == 400 and names() == ["Changed " + tag], (said(twice), names()))
broken = put([contact("Broken " + tag, regionId="north")])
check("a row that cannot be read is refused", broken.status_code == 400 and names() == ["Changed " + tag], (said(broken), names()))
foreign = put([contact("Theirs " + tag, regionId=2)])
check("a child row cannot point at another tenant's row", foreign.status_code == 400 and "related-row-missing" in foreign.text and names() == ["Changed " + tag], (said(foreign), names()))
moved = put([contact("Moved " + tag, organizationContactId=first, regionId=2)])
check("nor be changed to", moved.status_code == 400 and contacts()[0]["regionId"] == 1, (said(moved), contacts()))

taken = put([], name="North sales", organizationProfile={**extra, "industry": "Never"})
row = read("organizationprofiles", key)
check("a name another active row has is refused and nothing is saved", taken.status_code == 409 and row["industry"] == "Tools" and names() == ["Changed " + tag], (said(taken), row, names()))
twice = client.post("/api/organizations", json={**organization, "organizationId": 0, "name": "North sales", "organizationProfile": extra})
check("nor on create", twice.status_code == 409, said(twice))
made = client.post("/api/organizations", json={**organization, "organizationId": 0, "name": "Listed " + tag, "organizationContacts": [contact("New " + tag)]})
new_key = made.json().get("organizationId") if made.status_code == 201 else None
mine = [c["fullName"] for c in client.get("/api/organizationcontacts").json() if c["organizationId"] == new_key]
check("a create saves its list under the new key", mine == ["New " + tag], (said(made), mine))
cleared = put([])
check("an empty list removes every row", cleared.is_success and names() == [], (said(cleared), names()))

# the user table
me = next(p for p in client.get("/api/employees").json() if p["login"] == os.environ["API_USER"])
key = me["employeeId"]
me.pop("employeeProfile", None)
saved = client.put(f"/api/employees/{key}", json={**me, "employeeProfile": {"preferredLanguage": "es", "timeZone": "UTC", "emailNotifications": False, "about": "A person " + tag}})
row = read("employeeprofiles", key)
check("a person is saved with their profile", saved.is_success and bool(row) and row["preferredLanguage"] == "es" and row["emailNotifications"] is False, said(saved))
still = client.post("/api/auth/login", json={"userName": os.environ["API_USER"], "password": os.environ["API_PASSWORD"]})
check("and still signs in with the same password", still.status_code == 200, said(still))
removed = client.put(f"/api/employees/{key}", json={**me, "employeeProfile": None})
check("null removes the person's profile", removed.is_success and read("employeeprofiles", key) is None, said(removed))

print(len(failures), "failed" if failures else "all ok")
sys.exit(1 if failures else 0)
