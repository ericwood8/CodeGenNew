"""Writes Schemas/storefront_availability.sql: product_cart.sql with a lead time, an order minimum and a featured flag on Product and the stock tables of catalog_stock.sql, so the availability sentence can be seen on the list, the home strips and the cart lines.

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


if __name__ == "__main__":
    main()
