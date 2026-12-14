"""Writes Schemas/storefront_availability.sql and Schemas/storefront_branch.sql (the same shop with a Tenant table whose rows are branches, one of them with the availability switch off): product_cart.sql with a lead time, an order minimum and a featured flag on Product and the stock tables of catalog_stock.sql, so the availability sentence can be seen on the list, the home strips and the cart lines.

  python make_storefront_availability_schema.py
"""
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
SCHEMAS = TOOLS / "Schemas"


def text(name):
    return (SCHEMAS / name).read_text(encoding="utf-8").replace("\r\n", "\n")


def main():
    cart = text("product_cart.sql")
    stock = text("catalog_stock.sql")
    cart = cart.replace("    PictureUrl VARCHAR(200) NULL\n);", "    PictureUrl VARCHAR(200) NULL,\n    LeadTimeDays INTEGER NULL,\n    MinimumOrderQuantity DECIMAL(12, 2) NULL,\n    IsFeatured BIT NOT NULL DEFAULT 0\n);", 1)
    start = stock.index("CREATE TABLE StockLevel")
    end = stock.index("-- LeadTimeDays is for AvailabilityBadges")
    tables = stock[start:end]
    seed = """
-- product 1 has 50 on hand (in stock, minimum 5), 2 has 8 on hand and a minimum of 10 (not covered, no lead time: call), 3 has nothing and 5 days lead time, the rest have no stock row
UPDATE Product SET MinimumOrderQuantity = 5, IsFeatured = 1 WHERE ProductId = 1;
UPDATE Product SET MinimumOrderQuantity = 10, IsFeatured = 1 WHERE ProductId = 2;
UPDATE Product SET LeadTimeDays = 5 WHERE ProductId = 3;
INSERT INTO StockLevel (ItemId, OnHand, Reserved, ReorderLevel) VALUES (1, 50, 0, 10), (2, 8, 0, 10), (3, 5, 5, 10);
"""
    (SCHEMAS / "storefront_availability.sql").write_text("-- SQLite. product_cart.sql with a lead time, an order minimum and a featured flag on Product and the stock tables of catalog_stock.sql (written by make_storefront_availability_schema.py)\n" + cart + "\n" + tables + seed, encoding="utf-8", newline="\n")
    print("written", SCHEMAS / "storefront_availability.sql")
    branch = """

-- the branches of AvailabilityBranchColumn: the host name names the branch, a branch with ShowAvailability off says nothing of availability. The sign-in tables are what the tenant host lookup needs.
CREATE TABLE Tenant (
    TenantId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(80) NOT NULL,
    Slug VARCHAR(40) NOT NULL UNIQUE,
    IsActive BOOLEAN NOT NULL DEFAULT 1,
    CreatedOn DATETIME NOT NULL,
    ShowAvailability BIT NOT NULL DEFAULT 1
);
CREATE TABLE Employee (
    EmployeeId INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName VARCHAR(40) NOT NULL,
    Login VARCHAR(30) NOT NULL,
    PasswordHash VARCHAR(200) NOT NULL DEFAULT 'x',
    IsManager BOOLEAN NOT NULL DEFAULT 0,
    IsAdministrator BOOLEAN NOT NULL DEFAULT 0
);
CREATE TABLE EmployeeTenant (
    EmployeeTenantId INTEGER PRIMARY KEY AUTOINCREMENT,
    EmployeeId INTEGER NOT NULL REFERENCES Employee (EmployeeId),
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    Role VARCHAR(30) NULL
);
INSERT INTO Tenant (Name, Slug, IsActive, CreatedOn, ShowAvailability) VALUES ('Dallas', 'dallas', 1, '2026-01-05 09:00:00', 1), ('Frisco', 'frisco', 1, '2026-01-05 09:00:00', 0);
INSERT INTO Employee (FullName, Login, IsManager, IsAdministrator) VALUES ('Ada Lovelace', 'ada', 1, 0), ('Pat Platform', 'pat', 0, 1);
INSERT INTO EmployeeTenant (EmployeeId, TenantId, Role) VALUES (1, 1, 'Administrator');
"""
    first = (SCHEMAS / "storefront_availability.sql").read_text(encoding="utf-8").replace("\r\n", "\n")
    (SCHEMAS / "storefront_branch.sql").write_text(first.rstrip("\n") + "\n" + branch, encoding="utf-8")
    print("written", SCHEMAS / "storefront_branch.sql")


if __name__ == "__main__":
    main()
