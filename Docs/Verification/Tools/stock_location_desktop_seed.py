"""Seeds a scratch copy of Schemas/stock_location.sql for winui3_stock_location_check.ps1: item 1 with 10 on hand, 4 reserved and a minimum of 8 at location 1, and nothing at location 2.

python stock_location_desktop_seed.py <scratch sqlite file>
"""
import sqlite3
import sys

with sqlite3.connect(sys.argv[1]) as db:
    for table in ("LocationStockReservation", "LocationStockLedger", "ItemLocationStock", "StockLot", "StockLocation", "StockWarehouse", "StockItem"):
        db.execute(f"DELETE FROM {table}")
    db.execute("INSERT INTO StockItem (StockItemId, Name) VALUES (1, 'Widget')")
    db.execute("INSERT INTO StockWarehouse (StockWarehouseId, Name) VALUES (1, 'Main')")
    db.execute("INSERT INTO StockLocation (StockLocationId, StockWarehouseId, Code, Name) VALUES (1, 1, 'N', 'North'), (2, 1, 'S', 'South')")
    db.execute("INSERT INTO ItemLocationStock (ItemId, StockLocationId, OnHand, Reserved, MinQuantity) VALUES (1, 1, 10, 4, 8)")
    db.execute("INSERT INTO LocationStockLedger (ItemId, StockLocationId, Kind, Quantity, OccurredOn) VALUES (1, 1, 'receipt', 10, '2027-03-02 09:00:00')")
    db.execute("INSERT INTO LocationStockLedger (ItemId, StockLocationId, Kind, Quantity, OccurredOn) VALUES (1, 1, 'reservation', 4, '2027-03-02 09:05:00')")
    db.execute("INSERT INTO LocationStockReservation (ItemId, StockLocationId, Quantity, Status, CreatedOn, ExpiresOn) VALUES (1, 1, 4, 'held', '2027-03-02 09:05:00', '2099-01-01 00:00:00')")
print("seeded")
