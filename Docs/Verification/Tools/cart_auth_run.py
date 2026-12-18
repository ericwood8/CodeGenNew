"""Plays the cart with a sign-in over a scratch SQLite copy of Schemas/cart.sql plus a user table, for the ASP.NET, Python and Rust APIs.

  python cart_auth_run.py [--kind person|owner|parent|tenant|host|hidden|hiddentenant] [--stack api,python,rust] [--port 5199] [--python <python with the generated requirements>] [--no-generate]
  python cart_auth_run.py --kind hidden --database mssql --host <server> --db InvoiceSystem_test --stack api,python
  python cart_auth_run.py --kind hidden --database pg|mysql --host <host> --db <database> --user <login>        (password in PGPASSWORD or MYSQL_PWD)

A live database (hidden only) gets the tables of Schemas/cart_sqlserver.sql (a cartplay schema, Windows authentication), cart_postgres.sql or cart_mysql.sql, dropped and made again for each stack, with the
customer groups and the user table, which is dropped again at the end. Rust does not read SQL Server.

person: CartUserBuyerColumn (a person who is a customer reaches only that customer's carts) and anonymous carts beside the sign-in.
owner: a product table limited to an owner (OwnedTables): a person buys only their owner's products.
parent: buyers and suppliers have an owner, so carts, orders, lists and products are owned through them.
tenant: every cart table belongs to a tenant; a person of one tenant reaches no cart, product or order of the other.
host: the tenant tables with anonymous carts; a visitor's tenant is the one the host name (north.localhost) names.
hidden: HiddenPriceText, PriceViewRoles and PriceGroupColumn: the same requests signed out, as a buyer of a customer group, as staff with and without the role.
hiddentenant: hidden prices over tenant tables with a tenant per host name and a role per membership: a buyer or a role of one tenant shows no price of another.

The administrator's name and password are made up for the run; the other people are rows that copy the administrator's password hash. Prints one line per check."""
import argparse
import os
import re
import secrets
import shutil
import socket
import sqlite3
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import httpx

from common import cli_dir, cli_exe, home, run
from live_inbound_run import KINDS as PROVIDERS, PASSWORDS, STACKS
from live_party_run import TOOLS
from manufacturer_tenant_run import database_environment
from rate_auth_run import serve

CARTS = "/api/shopcarts"
SETTINGS = ["CartTable=ShopCart", "CartOrderTable=ShopOrder", "CartOrderLineTable=ShopOrderLine", "SavedListTables=ShopList:ShopListItem",
            "PriceListTables=ShopPrice:ShopPriceListId:ShopProductId:MinQuantity:UnitPrice:ShopPriceList", "AccessMode=Ef", "ApiAuth=true", "AuthProvider=Local", "UserTable=ShopUser", "UserNameColumn=Login", "UserAdminColumn=IsAdministrator"]
KINDS = {
    "person": ["CartUserBuyerColumn=ShopBuyerId", "CartAnonymous=true", "StockTables=ShopStockLevel:ShopProductId"],
    "owner": ["OwnedTables=ShopProduct:SellerId", "UserOwnerColumn=SellerId", "OwnedChildren=false"],
    "parent": ["OwnedTables=ShopBuyer:SellerId,ShopSupplier:SellerId", "UserOwnerColumn=SellerId"],
    "tenant": ["TenantTable=Tenant", "TenantMembership=UserTenant:ShopUserId:MemberTenantId"],
    "host": ["TenantTable=Tenant", "TenantMembership=UserTenant:ShopUserId:MemberTenantId", "TenantHostColumn=Slug", "CartAnonymous=true"],
    "hidden": ["PriceColumns=ShopProduct.ListPrice,ShopOrder.Total,ShopOrderLine.UnitPrice", "OData=true", "ApiCsv=true", "Dashboard=true", "CartUserBuyerColumn=ShopBuyerId", "CartAnonymous=true", "HiddenPriceText=Call for price", "PriceViewRoles=Pricing", "PriceGroupColumn=ShopBuyer.CustomerGroup", "UserRoleColumn=Role",
               "PriceListTables=ShopPrice:ShopPriceListId:ShopProductId:MinQuantity:UnitPrice:ShopPriceList:CurrencyCode:ValidFrom:ValidTo:CustomerGroup"],
}
KINDS["hiddentenant"] = KINDS["hidden"] + ["TenantTable=Tenant", "TenantMembership=UserTenant:ShopUserId:MemberTenantId:Role", "TenantHostColumn=Slug"]
USERS = """
CREATE TABLE ShopUser (
    ShopUserId INTEGER PRIMARY KEY AUTOINCREMENT,
    Login VARCHAR(30) NOT NULL UNIQUE,
    PasswordHash VARCHAR(200) NOT NULL DEFAULT 'x',
    ShopBuyerId INTEGER NULL REFERENCES ShopBuyer (ShopBuyerId),
    SellerId INTEGER NULL,
    IsAdministrator BOOLEAN NOT NULL DEFAULT 0
);
"""
TENANT_TABLES = ["ShopBuyer", "ShopProduct", "ShopPriceList", "ShopPrice", "ShopOrder", "ShopOrderLine", "ShopCart", "ShopCartItem", "ShopList", "ShopListItem"]


def tenants():
    """The tenant and membership tables, and every cart table in the first tenant."""
    text = """
CREATE TABLE Tenant (TenantId INTEGER PRIMARY KEY AUTOINCREMENT, Name VARCHAR(60) NOT NULL, Slug VARCHAR(20) NULL);
CREATE TABLE UserTenant (UserTenantId INTEGER PRIMARY KEY AUTOINCREMENT, ShopUserId INTEGER NOT NULL REFERENCES ShopUser (ShopUserId), MemberTenantId INTEGER NOT NULL REFERENCES Tenant (TenantId), Role VARCHAR(20) NULL, Since INTEGER NOT NULL DEFAULT 2026);
INSERT INTO Tenant (Name, Slug) VALUES ('North', 'north'), ('South', 'south');
"""
    return text + "".join(f"ALTER TABLE {table} ADD COLUMN TenantId INTEGER NOT NULL DEFAULT 1 REFERENCES Tenant (TenantId);\n" for table in TENANT_TABLES)


def schema(kind):
    text = (TOOLS / "Schemas" / "cart.sql").read_text(encoding="utf-8") + USERS
    if kind == "hiddentenant":
        return schema("hidden") + tenants()
    if kind == "hidden":
        text = text.replace("IsAdministrator BOOLEAN NOT NULL DEFAULT 0\n);", "IsAdministrator BOOLEAN NOT NULL DEFAULT 0,\n    Role VARCHAR(20) NULL\n);")
        # the first buyer is a wholesale customer, with a price list of their group
        return text + """
ALTER TABLE ShopBuyer ADD COLUMN CustomerGroup VARCHAR(20) NULL;
ALTER TABLE ShopPriceList ADD COLUMN CustomerGroup VARCHAR(20) NULL;
UPDATE ShopBuyer SET CustomerGroup = 'wholesale' WHERE ShopBuyerId = 1;
INSERT INTO ShopPriceList (Name, CurrencyCode, ValidFrom, CustomerGroup) VALUES ('Wholesale', 'USD', '2000-01-01', 'wholesale');
INSERT INTO ShopPrice (ShopPriceListId, ShopProductId, MinQuantity, UnitPrice) VALUES (2, 2, 1, 0.20);
"""
    if kind == "parent":
        # buyers and suppliers have an owner; carts, orders and lists belong to their buyer's, products to their supplier's
        text = "CREATE TABLE ShopSupplier (ShopSupplierId INTEGER PRIMARY KEY AUTOINCREMENT, Name VARCHAR(60) NOT NULL, SellerId INTEGER NOT NULL);\n" + text
        text = text.replace("CREATE TABLE ShopProduct (", "CREATE TABLE ShopProduct (\n    ShopSupplierId INTEGER NOT NULL DEFAULT 1 REFERENCES ShopSupplier (ShopSupplierId),", 1)
        text = text.replace("CREATE TABLE ShopBuyer (", "CREATE TABLE ShopBuyer (\n    SellerId INTEGER NOT NULL DEFAULT 7,", 1)
        text = text.replace("ShopBuyerId INTEGER NULL REFERENCES ShopBuyer (ShopBuyerId),\n    SessionKey", "ShopBuyerId INTEGER NOT NULL REFERENCES ShopBuyer (ShopBuyerId),\n    SessionKey")
        text = text.replace("INSERT INTO ShopBuyer (Name)", "INSERT INTO ShopSupplier (Name, SellerId) VALUES ('Own', 7), ('Other', 8);\nINSERT INTO ShopBuyer (Name)", 1)
        return text + "UPDATE ShopBuyer SET SellerId = 8 WHERE ShopBuyerId = 2;\nUPDATE ShopProduct SET ShopSupplierId = 2 WHERE ShopProductId = 3;\n"
    if kind in ("person", "owner"):
        return text + "ALTER TABLE ShopProduct ADD COLUMN SellerId INTEGER NOT NULL DEFAULT 7;\nUPDATE ShopProduct SET SellerId = 8 WHERE ShopProductId = 3;\n"
    return text + tenants()


LIVE_TABLES = "ShopBuyer,ShopProduct,ShopPriceList,ShopPrice,ShopOrder,ShopOrderLine,ShopCart,ShopCartItem,ShopList,ShopListItem,ShopUser"


class Live:
    """A live SQL Server, PostgreSQL or MySQL database holding the tables of the hidden kind, written with the database's own client."""

    def __init__(self, args):
        self.args = args

    def name(self, word):
        """A table or column as the database writes it."""
        if self.args.kind == "mssql":
            return word
        if self.args.kind == "pg":
            return f'"{word}"'
        return re.sub(r"(?<!^)(?=[A-Z])", "_", word).lower()

    def table(self, word):
        return ("cartplay." if self.args.kind == "mssql" else "") + self.name(word)

    def sql(self, text=None, file=None):
        args = self.args
        if args.kind == "mssql":
            command = ["sqlcmd", "-S", args.host, "-d", args.db, "-E", "-C", "-b", "-I", *(["-i", str(file)] if file else ["-Q", text])]
        elif args.kind == "pg":
            command = [shutil.which("psql") or r"C:\Program Files\PostgreSQL\18\bin\psql.exe", "-h", args.host, "-U", args.user, "-d", args.db, "-q", "-v", "ON_ERROR_STOP=1",
                       *(["-f", str(file)] if file else ["-c", text])]
        else:
            command = [shutil.which("mysql") or r"C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe", "-h", args.host, "-u", args.user, args.db, "-e", "source " + file.as_posix() if file else text]
        result = subprocess.run(command, capture_output=True, text=True)
        if result.returncode != 0:
            raise SystemExit("the database refused: " + (result.stderr or result.stdout)[-1500:])

    def drop_users(self):
        self.sql(f"DROP TABLE IF EXISTS {self.table('ShopUser')}")

    def load(self):
        """Drops and makes the tables again."""
        t, n = self.table, self.name
        self.drop_users()  # it refers to the buyers, which the schema file drops
        self.sql(file=TOOLS / "Schemas" / {"mssql": "cart_sqlserver.sql", "pg": "cart_postgres.sql", "mysql": "cart_mysql.sql"}[self.args.kind])
        identity = {"mssql": "INT IDENTITY(1,1) NOT NULL PRIMARY KEY", "pg": "integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY", "mysql": "INT NOT NULL AUTO_INCREMENT PRIMARY KEY"}[self.args.kind]
        flag = "BIT NOT NULL DEFAULT 0" if self.args.kind == "mssql" else "BOOLEAN NOT NULL DEFAULT FALSE"
        for table in ("ShopBuyer", "ShopPriceList"):
            self.sql(f"ALTER TABLE {t(table)} ADD {n('CustomerGroup')} VARCHAR(20) NULL")
        self.sql(f"CREATE TABLE {t('ShopUser')} ({n('ShopUserId')} {identity}, {n('Login')} VARCHAR(30) NOT NULL UNIQUE, {n('PasswordHash')} VARCHAR(200) NOT NULL DEFAULT 'x', "
                 f"{n('ShopBuyerId')} INT NULL, {n('IsAdministrator')} {flag}, {n('Role')} VARCHAR(20) NULL, FOREIGN KEY ({n('ShopBuyerId')}) REFERENCES {t('ShopBuyer')} ({n('ShopBuyerId')}))")
        self.sql(f"UPDATE {t('ShopBuyer')} SET {n('CustomerGroup')} = 'wholesale' WHERE {n('ShopBuyerId')} = 1")
        self.sql(f"INSERT INTO {t('ShopPriceList')} ({n('Name')}, {n('CurrencyCode')}, {n('ValidFrom')}, {n('CustomerGroup')}) VALUES ('Wholesale', 'USD', '2000-01-01', 'wholesale')")
        self.sql(f"INSERT INTO {t('ShopPrice')} ({n('ShopPriceListId')}, {n('ShopProductId')}, {n('MinQuantity')}, {n('UnitPrice')}) VALUES (2, 2, 1, 0.20)")

    def add_person(self, name, buyer, role):
        """A person with the administrator's password hash; the values are the run's own words and numbers."""
        n, users = self.name, self.table("ShopUser")
        yes, no = ("1", "0") if self.args.kind == "mssql" else ("TRUE", "FALSE")
        group = "NULL" if role is None else f"'{role}'"
        self.sql(f"INSERT INTO {users} ({n('Login')}, {n('PasswordHash')}, {n('ShopBuyerId')}, {n('IsAdministrator')}, {n('Role')}) "
                 f"SELECT '{name}', {n('PasswordHash')}, {'NULL' if buyer is None else int(buyer)}, {no}, {group} FROM {users} WHERE {n('IsAdministrator')} = {yes}")


def login(base, name, password):
    token = httpx.post(base + "/api/auth/login", json={"userName": name, "password": password}, timeout=60).raise_for_status().json()["token"]
    return httpx.Client(base_url=base, timeout=120, headers={"Authorization": "Bearer " + token})


def checks(kind, stack, base, database, password):
    failures = []

    def check(label, ok, detail=""):
        print(stack, kind, "ok  " if ok else "FAIL", label, "" if ok else str(detail)[:400])
        if not ok:
            failures.append(label)

    def problem(reply, status, kind_, words=""):
        return reply.status_code == status and kind_ in reply.text and words in reply.json().get("detail", "")

    def write(sql, *values):
        with sqlite3.connect(database) as db:
            return db.execute(sql, values).lastrowid

    live = database if isinstance(database, Live) else None
    hashed = None if live else sqlite3.connect(database).execute("SELECT PasswordHash FROM ShopUser").fetchone()[0]

    def person(name, buyer=None, seller=None, role=None):
        if live:
            return live.add_person(name, buyer, role)
        key = write("INSERT INTO ShopUser (Login, PasswordHash, ShopBuyerId, SellerId, IsAdministrator) VALUES (?, ?, ?, ?, 0)", name, hashed, buyer, seller)
        if role:
            write("UPDATE ShopUser SET Role = ? WHERE ShopUserId = ?", role, key)
        return key

    anonymous = httpx.Client(base_url=base, timeout=120)
    check("a customer's cart needs a sign-in", anonymous.post(f"{CARTS}/open", params={"customer": 1}).status_code == 401)

    def put(client, cart, product, quantity=10, headers=None):
        return client.put(f"{CARTS}/{cart}/products/{product}", json={"quantity": quantity}, headers=headers)

    if kind == "person":
        person("buyer", buyer=1)
        admin, buyer = login(base, os.environ["API_USER"], password), login(base, "buyer", password)
        check("an administrator is no customer", admin.get(f"{CARTS}/mine").json() == {"customer": None})
        check("a person who is a customer is told which", buyer.get(f"{CARTS}/mine").json() == {"customer": 1})
        mine = buyer.post(f"{CARTS}/open")
        check("and opens that customer's cart without naming it", mine.status_code == 200 and mine.json()["customer"] == 1, mine.text)
        check("another customer is not found", problem(buyer.post(f"{CARTS}/open", params={"customer": 2}), 404, "cart-unknown")
              and problem(buyer.get(f"{CARTS}/choices", params={"customer": 2}), 404, "cart-unknown"))
        theirs = admin.post(f"{CARTS}/open", params={"customer": 2}).json()["id"]
        check("nor another customer's cart", problem(buyer.get(f"{CARTS}/{theirs}/view"), 404, "cart-unknown") and problem(put(buyer, theirs, 1), 404, "cart-unknown"))
        cart = mine.json()["id"]
        check("their own cart is filled", put(buyer, cart, 1).status_code == 200, put(buyer, cart, 1).text)
        guest = anonymous.post(f"{CARTS}/open-anonymous")
        check("a visitor gets a cart without a sign-in", guest.status_code == 200, guest.text)
        key, visit = {"X-Cart-Session": guest.json()["session"]}, guest.json()["cart"]["id"]
        filled = put(anonymous, visit, 2, 5, key)
        check("and fills it with the key", filled.status_code == 200, filled.text)
        check("but reaches no customer's cart", problem(anonymous.get(f"{CARTS}/{cart}/view"), 404, "cart-unknown"))
        check("and a visitor takes no cart for a customer", anonymous.post(f"{CARTS}/{visit}/claim", params={"customer": 1}, headers=key).status_code == 401)
        claimed = buyer.post(f"{CARTS}/{visit}/claim", headers=key)
        check("the customer who signs in takes the visitor's cart into the open one", claimed.status_code == 200 and claimed.json()["cart"]["id"] == cart
              and {row["product"] for row in claimed.json()["cart"]["lines"]} == {1, 2}, claimed.text)
        check("a visitor searches the catalog without a sign-in", anonymous.get(f"{CARTS}/catalog", params={"search": "wire"}).status_code == 200)
        answers = [anonymous.get(f"{CARTS}/catalog") for _ in range(70)]
        check("and too many requests from one address are refused", answers[-1].status_code == 429 and "cart-too-many" in answers[-1].text, (answers[-1].status_code, answers[-1].text))
        check("while a signed-in person is not counted", buyer.get(f"{CARTS}/catalog").status_code == 200)
    elif kind == "hidden":
        person("buyer", buyer=1)
        person("retail", buyer=2)
        person("clerk")
        person("pricing", role="Pricing")
        admin, buyer, retail, clerk, staff = (login(base, name, password) for name in (os.environ["API_USER"], "buyer", "retail", "clerk", "pricing"))

        def offered(client, number):
            reply = client.get(f"{CARTS}/catalog", params={"search": number})
            return reply.status_code, [(row.get("price"), row.get("priceText")) for row in reply.json() if row["number"] == number]

        def asked(client, **more):
            return client.get("/api/shopprices/price", params={"item": 2, "currency": "USD", **more})

        def amount(reply):
            body = reply.json()
            return float(body.get("unitPrice", body.get("UnitPrice", -1)))

        check("a visitor sees the products with the text in place of the price", offered(anonymous, "BOLT-1") == (200, [(None, "Call for price")]), offered(anonymous, "BOLT-1"))
        refused = anonymous.post(f"{CARTS}/open-anonymous")
        check("and gets no cart", problem(refused, 403, "price-hidden", "Call for price"), refused.text)
        added = put(anonymous, 1, 2, 1, {"X-Cart-Session": "none"})
        check("nor adds a priced item", problem(added, 403, "price-hidden", "Call for price"), added.text)
        check("nor looks a price up", asked(anonymous).status_code == 401, asked(anonymous).text)
        check("a buyer signed in sees the price of their group", offered(buyer, "BOLT-1")[1][0][0] == 0.2, offered(buyer, "BOLT-1"))
        check("another buyer sees the ordinary price", offered(retail, "BOLT-1")[1][0][0] == 0.4, offered(retail, "BOLT-1"))
        check("the lookup answers a buyer with their group's list", asked(buyer).status_code == 200 and amount(asked(buyer)) == 0.2, asked(buyer).text)
        check("whatever group they ask for", amount(asked(retail, group="wholesale")) == 0.4 and amount(asked(buyer, group="other")) == 0.2, asked(retail, group="wholesale").text)
        check("but a buyer does not read the price rows", buyer.get("/api/shopprices").status_code == 403 and buyer.get("/api/shoppricelists").status_code == 403, buyer.get("/api/shopprices").text)
        mine = buyer.post(f"{CARTS}/open")
        check("a buyer opens their cart", mine.status_code == 200, mine.text)
        filled = put(buyer, mine.json()["id"], 2, 1)
        check("and it is filled at their group's price", filled.status_code == 200 and float(filled.json()["lines"][0]["unitPrice"]) == 0.2, filled.text)
        bought = buyer.post(f"{CARTS}/{mine.json()['id']}/checkout")
        check("and checked out", bought.status_code == 200, bought.text)
        for label, reply in (("the lookup", asked(clerk)), ("a cart", clerk.post(f"{CARTS}/open", params={"customer": 1}))):
            check(f"staff without the role are refused {label}", problem(reply, 403, "price-hidden", "Call for price"), reply.text)
        check("and see the text in the catalog", offered(clerk, "BOLT-1") == (200, [(None, "Call for price")]), offered(clerk, "BOLT-1"))
        check("staff with the role see prices", offered(staff, "BOLT-1")[1][0][0] == 0.4 and asked(staff).status_code == 200, offered(staff, "BOLT-1"))
        check("ask any group", amount(asked(staff, group="wholesale")) == 0.2, asked(staff, group="wholesale").text)
        check("and read the price rows", staff.get("/api/shopprices").status_code == 200 and admin.get("/api/shopprices").status_code == 200, staff.get("/api/shopprices").text)
        theirs = staff.post(f"{CARTS}/open", params={"customer": 1}).json()["id"]
        check("a customer's cart is priced at that customer's group, whoever fills it", float(put(staff, theirs, 2, 1).json()["lines"][0]["unitPrice"]) == 0.2, put(staff, theirs, 2, 1).text)

        # PriceColumns: the price columns of the ordinary routes and the dashboard
        def has(reply, *names):
            text = reply.text.lower().replace("_", "")
            return reply.status_code == 200 and any(f'"{name}"' in text for name in names)

        for label, client in (("staff without the role", clerk), ("a buyer", buyer)):
            for path, name in (("shopproducts", "listprice"), ("shopproducts/2", "listprice"), ("shoporders", "total"), ("shoporderlines", "unitprice")):
                reply = client.get("/api/" + path)
                check(f"{label} reads {path} without {name}", reply.status_code == 200 and len(reply.json()) > 0 and not has(reply, name), reply.text)
        for path, name in (("shopproducts", "listprice"), ("shopproducts/2", "listprice"), ("shoporders", "total"), ("shoporderlines", "unitprice")):
            check(f"staff with the role reads {name} of {path}", has(staff.get("/api/" + path), name), staff.get("/api/" + path).text)
        searched = clerk.get("/api/shopproducts/search", params={"pageNumber": 1, "pageSize": 20})
        check("the search of products has no price either", searched.status_code == 200 and not has(searched, "listprice"), searched.text)
        row = clerk.get("/api/shopproducts/2").json()
        check("and may not change a product", clerk.put("/api/shopproducts/2", json=row).status_code == 403 and buyer.put("/api/shopproducts/2", json=row).status_code == 403, clerk.put("/api/shopproducts/2", json=row).text)
        check("the price is still stored", float(staff.get("/api/shopproducts/2").json().get("listPrice", -1)) == 0.5, staff.get("/api/shopproducts/2").text)
        file = clerk.get("/api/shopproducts/export.csv")
        check("nor takes a file of them", problem(file, 403, "price-hidden") and staff.get("/api/shopproducts/export.csv").status_code == 200, file.text)
        if stack == "api":
            read = clerk.get("/odata/shopproducts")
            check("OData leaves the price out", read.status_code == 200 and not has(read, "listprice") and has(staff.get("/odata/shopproducts"), "listprice"), read.text)
            for query in ({"$filter": "ListPrice gt 1"}, {"$orderby": "listPrice desc"}, {"$apply": "aggregate(ListPrice with max as m)"}):
                reply = clerk.get("/odata/shopproducts", params=query)
                check(f"and refuses {next(iter(query))} on it", problem(reply, 403, "price-hidden"), reply.text)
        seen = {w["id"] for w in clerk.get("/api/dashboard").json()["widgets"]}
        full = {w["id"] for w in staff.get("/api/dashboard").json()["widgets"]}
        money = {i for i in full if "money" in i or ("shop-order" in i and ("trend" in i or "top-by" in i))}
        check("the dashboard leaves out the sums of prices", len(full - seen) > 0 and seen < full, (sorted(full - seen), sorted(full)))
    elif kind == "hiddentenant":
        write("INSERT INTO ShopBuyer (Name, TenantId) VALUES ('Southern', 2)")
        write("INSERT INTO ShopProduct (ItemNumber, Description, ListPrice, TenantId) VALUES ('SOUTH-1', 'Southern wire', 4, 2)")

        def member(name, buyer=None, **tenants):
            key = person(name, buyer=buyer)
            for tenant, role in tenants.items():
                write("INSERT INTO UserTenant (ShopUserId, MemberTenantId, Role) VALUES (?, ?, ?)", key, {"north": 1, "south": 2}[tenant], role or None)

        member("buyer", buyer=1, north="")
        member("southern", buyer=3, south="")
        member("clerk", north="")
        member("pricing", north="Pricing")
        member("visiting", north="Pricing", south="")
        member("traveller", buyer=1, north="", south="")

        def sign_in(name, tenant=None):
            client = login(base, name, password)
            if tenant:
                token = client.post("/api/auth/switch-tenant", json={"tenantId": tenant}).raise_for_status().json()["token"]
                client.headers["Authorization"] = "Bearer " + token
            return client

        def offered(client, number, **more):
            reply = client.get(f"{CARTS}/catalog", params={"search": number}, **more)
            return reply.status_code, [(row.get("price"), row.get("priceText")) for row in reply.json() if row["number"] == number] if reply.status_code == 200 else reply.text

        def asked(client, item=2):
            return client.get("/api/shopprices/price", params={"item": item, "currency": "USD"})

        def hidden(client, number):
            return offered(client, number) == (200, [(None, "Call for price")])

        southern_item = sqlite3.connect(database).execute("SELECT ShopProductId FROM ShopProduct WHERE ItemNumber = 'SOUTH-1'").fetchone()[0]
        north_host, south_host = {"Host": "north.localhost"}, {"Host": "south.localhost"}
        shown = offered(anonymous, "BOLT-1", headers=north_host)
        check("a visitor of a tenant sees the text", shown == (200, [(None, "Call for price")]), shown)
        shown = offered(anonymous, "SOUTH-1", headers=south_host)
        check("and the other tenant's visitor too", shown == (200, [(None, "Call for price")]), shown)
        refused = anonymous.post(f"{CARTS}/open-anonymous", headers=north_host)
        check("and gets no cart", problem(refused, 403, "price-hidden", "Call for price"), refused.text)
        buyer, south, clerk, staff = sign_in("buyer"), sign_in("southern"), sign_in("clerk"), sign_in("pricing")
        check("a buyer sees the price of their group in their tenant", offered(buyer, "BOLT-1")[1][0][0] == 0.2, offered(buyer, "BOLT-1"))
        check("a buyer of the other tenant sees its price", offered(south, "SOUTH-1")[1][0][0] == 4, offered(south, "SOUTH-1"))
        check("and none of the first tenant's products", offered(south, "BOLT-1") == (200, []), offered(south, "BOLT-1"))
        check("a person of the tenant without the role sees the text", hidden(clerk, "BOLT-1") and problem(asked(clerk), 403, "price-hidden"), offered(clerk, "BOLT-1"))
        check("a person with the role in the tenant sees prices", offered(staff, "BOLT-1")[1][0][0] == 0.4 and asked(staff).status_code == 200, offered(staff, "BOLT-1"))
        home, away = sign_in("visiting"), sign_in("visiting", tenant=2)
        check("a role held in one tenant shows its prices", offered(home, "BOLT-1")[1][0][0] == 0.4, offered(home, "BOLT-1"))
        check("and none of the tenant where the person has no role", hidden(away, "SOUTH-1") and problem(asked(away, southern_item), 403, "price-hidden"), (offered(away, "SOUTH-1"), asked(away, southern_item).text))
        home, away = sign_in("traveller"), sign_in("traveller", tenant=2)
        check("a customer of one tenant sees their price there", offered(home, "BOLT-1")[1][0][0] == 0.2, offered(home, "BOLT-1"))
        check("but no price in a tenant where they are no customer", hidden(away, "SOUTH-1"), offered(away, "SOUTH-1"))
        check("nor looks one up there", problem(asked(away, southern_item), 403, "price-hidden"), asked(away, southern_item).text)
        opened = away.post(f"{CARTS}/open")
        check("nor opens a cart there", problem(opened, 403, "price-hidden"), opened.text)
        mine = buyer.post(f"{CARTS}/open")
        filled = put(buyer, mine.json()["id"], 2, 1) if mine.status_code == 200 else mine
        check("the buyer's cart is filled at their group's price", filled.status_code == 200 and float(filled.json()["lines"][0]["unitPrice"]) == 0.2, filled.text)
    elif kind == "owner":
        person("seller", seller=7)
        admin, seller = login(base, os.environ["API_USER"], password), login(base, "seller", password)
        cart = seller.post(f"{CARTS}/open", params={"customer": 1}).json()["id"]
        check("a product of the caller's owner is added", put(seller, cart, 1).status_code == 200, put(seller, cart, 1).text)
        check("a product of another owner is not found", problem(put(seller, cart, 3), 404, "cart-unknown"), put(seller, cart, 3).text)
        pasted = seller.post(f"{CARTS}/{cart}/quick-order", json={"text": "NUT-x2,2\nBOLT-1,100"})
        check("nor matched by its number", pasted.status_code == 200 and [row["reason"] for row in pasted.json()["unmatched"]] == ["No product has this number."], pasted.text)
        check("the administrator buys every product", put(admin, cart, 3).status_code == 200, put(admin, cart, 3).text)
        refused = seller.post(f"{CARTS}/{cart}/checkout")
        check("and the seller does not check out a line they may not buy", problem(refused, 400, "cart-invalid"), refused.text)
    elif kind == "parent":
        person("seller", seller=7)
        admin, seller = login(base, os.environ["API_USER"], password), login(base, "seller", password)
        mine = seller.post(f"{CARTS}/open", params={"customer": 1})
        check("a cart of the seller's own customer is opened", mine.status_code == 200, mine.text)
        cart = mine.json()["id"]
        check("another seller's customer is not found", problem(seller.post(f"{CARTS}/open", params={"customer": 2}), 404, "cart-unknown"))
        theirs = admin.post(f"{CARTS}/open", params={"customer": 2}).json()["id"]
        check("nor that customer's cart", problem(seller.get(f"{CARTS}/{theirs}/view"), 404, "cart-unknown") and problem(put(seller, theirs, 1), 404, "cart-unknown"))
        check("nor its orders and lists", seller.get(f"{CARTS}/choices", params={"customer": 2}).json() == {"orders": [], "lists": []})
        check("a product of the seller's supplier is added", put(seller, cart, 1).status_code == 200, put(seller, cart, 1).text)
        check("a product of another's supplier is not found", problem(put(seller, cart, 3), 404, "cart-unknown"), put(seller, cart, 3).text)
        check("a saved list of the customer is added", seller.post(f"{CARTS}/{cart}/add-list", params={"list": 1}).status_code == 200)
        bought = seller.post(f"{CARTS}/{cart}/checkout")
        check("and the cart checked out", bought.status_code == 200, bought.text)
        check("the order is among the customer's", bought.json().get("order") in [row["id"] for row in seller.get(f"{CARTS}/choices", params={"customer": 1}).json()["orders"]])
    elif kind == "host":
        for name, tenant in (("north", 1), ("south", 2)):
            write("INSERT INTO UserTenant (ShopUserId, MemberTenantId) VALUES (?, ?)", person(name), tenant)
        write("INSERT INTO ShopProduct (ItemNumber, Description, ListPrice, TenantId) VALUES ('SOUTH-1', 'Southern wire', 4, 2)")
        southern = sqlite3.connect(database).execute("SELECT ShopProductId FROM ShopProduct WHERE ItemNumber = 'SOUTH-1'").fetchone()[0]
        north, south = login(base, "north", password), login(base, "south", password)
        north_host, south_host = {"Host": "north.localhost"}, {"Host": "south.localhost"}
        offered = anonymous.get(f"{CARTS}/catalog", headers=north_host)
        check("a visitor sees the products of the host's tenant", offered.status_code == 200 and "WIRE-1" in offered.text and "SOUTH-1" not in offered.text, offered.text)
        theirs = anonymous.get(f"{CARTS}/catalog", headers=south_host)
        check("and another host's tenant sells its own", theirs.status_code == 200 and [row["number"] for row in theirs.json()] == ["SOUTH-1"], theirs.text)
        nowhere = anonymous.get(f"{CARTS}/catalog")
        check("a host that names no tenant has no shop", nowhere.status_code == 404 and "no shop" in nowhere.text, nowhere.text)
        guest = anonymous.post(f"{CARTS}/open-anonymous", headers=north_host)
        check("a visitor gets a cart", guest.status_code == 200, guest.text)
        key, visit = guest.json()["session"], guest.json()["cart"]["id"]
        here, there = {**north_host, "X-Cart-Session": key}, {**south_host, "X-Cart-Session": key}
        check("in the host's tenant", sqlite3.connect(database).execute("SELECT TenantId FROM ShopCart WHERE ShopCartId = ?", (visit,)).fetchone() == (1,))
        filled = put(anonymous, visit, 1, 10, here)
        check("which is filled with that tenant's products", filled.status_code == 200, filled.text)
        check("and not with another's", problem(put(anonymous, visit, southern, 1, here), 404, "cart-unknown"), put(anonymous, visit, southern, 1, here).text)
        check("with its line in the tenant too", sqlite3.connect(database).execute("SELECT DISTINCT TenantId FROM ShopCartItem WHERE ShopCartId = ?", (visit,)).fetchall() == [(1,)])
        check("the key opens nothing on another tenant's host", problem(anonymous.get(f"{CARTS}/{visit}/view", headers=there), 404, "cart-unknown"))
        check("and another tenant's person does not take the cart", problem(south.post(f"{CARTS}/{visit}/claim", params={"customer": 1}, headers={"X-Cart-Session": key}), 404, "cart-unknown"))
        claimed = north.post(f"{CARTS}/{visit}/claim", params={"customer": 1}, headers={"X-Cart-Session": key})
        check("the tenant's own person does", claimed.status_code == 200 and claimed.json()["cart"]["customer"] == 1, claimed.text)
    else:
        for name, tenant in (("north", 1), ("south", 2)):
            key = person(name)
            write("INSERT INTO UserTenant (ShopUserId, MemberTenantId) VALUES (?, ?)", key, tenant)
        write("INSERT INTO ShopBuyer (Name, TenantId) VALUES ('Southern', 2)")
        north, south = login(base, "north", password), login(base, "south", password)
        mine = north.post(f"{CARTS}/open", params={"customer": 1})
        check("a cart is opened in the caller's tenant", mine.status_code == 200, mine.text)
        cart = mine.json()["id"]
        check("another tenant finds neither the customer nor the cart", problem(south.post(f"{CARTS}/open", params={"customer": 1}), 404, "cart-unknown")
              and problem(south.get(f"{CARTS}/{cart}/view"), 404, "cart-unknown") and problem(put(south, cart, 1), 404, "cart-unknown"))
        theirs = south.post(f"{CARTS}/open", params={"customer": 3}).json()["id"]
        check("nor the other tenant's products", problem(put(south, theirs, 1), 404, "cart-unknown"), put(south, theirs, 1).text)
        check("nor its orders and lists", south.get(f"{CARTS}/choices", params={"customer": 1}).json() == {"orders": [], "lists": []}
              and problem(south.post(f"{CARTS}/{theirs}/reorder", params={"order": 1}), 404, "cart-unknown"))
        check("the tenant's own products are added", put(north, cart, 1).status_code == 200 and north.post(f"{CARTS}/{cart}/add-list", params={"list": 1}).status_code == 200, put(north, cart, 1).text)
        bought = north.post(f"{CARTS}/{cart}/checkout")
        check("and checked out", bought.status_code == 200, bought.text)
        stamps = sqlite3.connect(database).execute("SELECT DISTINCT TenantId FROM ShopCart WHERE ShopCartId = ? UNION SELECT TenantId FROM ShopCartItem WHERE ShopCartId = ? UNION SELECT TenantId FROM ShopOrder WHERE ShopOrderId = ? "
                                                   "UNION SELECT TenantId FROM ShopOrderLine WHERE ShopOrderId = ?", (cart, cart, bought.json().get("order"), bought.json().get("order"))).fetchall()
        check("with every new row in that tenant", stamps == [(1,)], stamps)
    return failures


def play(kind, stack, work, database, port, python, base_environment=None):
    if isinstance(database, Live):
        database.load()
    else:
        with sqlite3.connect(database) as db:
            db.execute("PRAGMA foreign_keys = OFF")
            for (name,) in db.execute("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'").fetchall():
                db.execute(f'DROP TABLE "{name}"')
            db.executescript(schema(kind))
    user, password = "zz_" + secrets.token_hex(3), secrets.token_urlsafe(18)
    environment = dict(base_environment or os.environ, Jwt__Key=secrets.token_urlsafe(48), ASPNETCORE_ENVIRONMENT="Development")
    command, folder, env = serve(stack, work, port, python, environment)
    log = work / f"serve_{stack}.log"
    with open(log, "w") as out:
        server = subprocess.Popen(command, cwd=folder, env=env, stdout=out, stderr=subprocess.STDOUT)
        try:
            deadline = time.time() + 600
            while time.time() < deadline and server.poll() is None:
                try:
                    socket.create_connection(("localhost", port), timeout=1).close()
                    break
                except OSError:
                    time.sleep(2)
            if server.poll() is not None:
                print(stack, "the server stopped:", "\n".join(log.read_text(errors="replace").splitlines()[-15:]))
                return True
            time.sleep(2)
            base = f"http://localhost:{port}"
            httpx.post(base + "/api/auth/first-person", json={"userName": user, "password": password}, timeout=60).raise_for_status()
            os.environ["API_USER"] = user
            return bool(checks(kind, stack, base, database, password))
        finally:
            subprocess.run(["taskkill", "/PID", str(server.pid), "/T", "/F"], capture_output=True)


def live_run(args, stacks):
    server = argparse.Namespace(kind=args.database, host=args.host, db=args.db, user=args.user)
    password = os.environ.get(PASSWORDS.get(args.database, ""), "")
    cli = cli_dir(args.cli_dir)
    if args.database == "mssql" and "rust" in stacks:
        print("rust: the generator refuses Rust over SQL Server (sqlx cannot read it)")
        stacks.remove("rust")
    name = "LiveCartAuth" + args.database.title()
    work = Path(args.dir or Path(tempfile.gettempdir()) / f"live_cart_auth_{args.database}")
    database = Live(server)
    database.load()
    settings = {"ProjectName": name, "Stacks": ",".join(STACKS[s] for s in stacks), "EnumTables": "none", "DatabaseProvider": PROVIDERS[args.database], "DatabaseName": args.db, "OnlyTables": LIVE_TABLES}
    settings.update(item.split("=", 1) for item in SETTINGS + KINDS[args.kind])
    if args.database != "mssql":
        settings["DatabaseUser"] = args.user or ""
    if args.database == "mysql":
        settings["NamingStyle"] = "Pascal"
    failed = False
    try:
        if not args.no_generate:
            shutil.rmtree(work, ignore_errors=True)
            connect = ["--provider", PROVIDERS[args.database], "-S", args.host, "-d", args.db]
            connect += ["-E", "--schema", "cartplay"] if args.database == "mssql" else ["-U", args.user or ""] + (["-P", password] if password else [])
            projects = home(cli) / "Projects"
            projects.mkdir(parents=True, exist_ok=True)
            config = projects / f"{name}.config"
            config.write_text("".join(f"{k}={v}\n" for k, v in settings.items()), encoding="utf-8")
            try:
                result = run([cli_exe(cli), "generate", *connect, "--project", name, "-o", work, "--essentials", "--force"])
            finally:
                config.unlink(missing_ok=True)
            output = result.stdout + result.stderr
            output = output.replace(password, "***") if password else output
            print((result.stdout.strip().splitlines() or [""])[-1])
            print("\n".join(line.strip() for line in output.splitlines() if line.strip().startswith(("Error", "Warning")))[:1500])
            if result.returncode != 0:
                print(output[-1500:])
                return 1
        for stack in stacks:
            failed = play(args.kind, stack, work, database, args.port, args.python, database_environment(server, stack, password)) or failed
    finally:
        database.drop_users()
    print("output:", work)
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--kind", choices=list(KINDS), default="person")
    parser.add_argument("--stack", default="api,python,rust")
    parser.add_argument("--port", type=int, default=5199)
    parser.add_argument("--python", default=sys.executable)
    parser.add_argument("--dir", default=None)
    parser.add_argument("--cli-dir")
    parser.add_argument("--no-generate", action="store_true")
    parser.add_argument("--database", choices=list(PROVIDERS), help="a live database; without it a scratch SQLite copy")
    parser.add_argument("--host")
    parser.add_argument("--db")
    parser.add_argument("--user")
    args = parser.parse_args()
    if args.database:
        if args.kind != "hidden" or not args.host or not args.db:
            parser.error("a live database runs --kind hidden and needs --host and --db")
        return live_run(args, [s.strip() for s in args.stack.split(",") if s.strip()])
    cli_dir(args.cli_dir)
    work = Path(args.dir or Path(tempfile.gettempdir()) / f"cart_auth_{args.kind}")
    name = "CartAuth" + args.kind.title()
    database = work / f"{name}.db"
    stacks = [s.strip() for s in args.stack.split(",") if s.strip()]
    if not args.no_generate:
        work.mkdir(parents=True, exist_ok=True)
        source = TOOLS / "Schemas" / f"cart_auth_{args.kind}.tmp.sql"
        source.write_text(schema(args.kind), encoding="utf-8")
        try:
            command = [sys.executable, str(TOOLS / "new_scratch_project.py"), name, "--schema", source.stem, "--stack", ",".join(stacks), "--dir", str(work), "--build-cli"]
            for setting in SETTINGS + KINDS[args.kind]:
                command += ["--set", setting]
            result = subprocess.run(command, capture_output=True, text=True)
        finally:
            source.unlink(missing_ok=True)
        print((result.stdout.strip().splitlines() or [""])[-1])
        print("\n".join(line.strip() for line in result.stdout.splitlines() if line.strip().startswith(("Error", "Warning")))[:1500])
        if result.returncode != 0:
            print(result.stderr[-1500:] or result.stdout[-1500:])
            return 1
    failed = False
    for stack in stacks:
        failed = play(args.kind, stack, work / "out", database, args.port, args.python) or failed
    print("FAILED" if failed else "ALL OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
