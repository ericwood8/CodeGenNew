"""Another writer for the race of the WinUI3 product dialog (ManufacturerNumberTables): takes the write lock of a SQLite file, holds it for a while and then adds a product with this manufacturer and
catalog number and commits. winui3_manufacturer_race_check.ps1 starts it just before it presses Save.

python manufacturer_rival_writer.py <sqlite file> <manufacturer code> <catalog number> <seconds>
python manufacturer_rival_writer.py <sqlite file> seed"""
import sqlite3
import sys
import time

path = sys.argv[1]
connection = sqlite3.connect(path, isolation_level=None, timeout=30)
add = "INSERT INTO ManufacturerProduct (ManufacturerCode, CatalogNumber, Description) VALUES (?, ?, ?)"
if sys.argv[2] == "seed":
    connection.execute("DELETE FROM ManufacturerProduct")
    connection.execute(add, ("SQD", "QO120", "Breaker"))
else:
    maker, number, seconds = sys.argv[2], sys.argv[3], float(sys.argv[4])
    connection.execute("BEGIN IMMEDIATE")
    print("locked", flush=True)
    time.sleep(seconds)
    connection.execute(add, (maker, number, "Rival"))
    connection.execute("COMMIT")
    print("committed", flush=True)
