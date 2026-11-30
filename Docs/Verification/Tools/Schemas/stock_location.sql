-- SQLite. Stock for each item and location, with its ledger, its holds and a tree of locations, for
-- StockLocationTables=ItemLocationStock:StockLocationId  and  TreeTables=StockLocation
CREATE TABLE StockItem (
    StockItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE StockWarehouse (
    StockWarehouseId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE StockLocation (
    StockLocationId INTEGER PRIMARY KEY AUTOINCREMENT,
    StockWarehouseId INTEGER NOT NULL REFERENCES StockWarehouse (StockWarehouseId),
    Code VARCHAR(20) NOT NULL,
    ParentStockLocationId INTEGER NULL REFERENCES StockLocation (StockLocationId),
    Name VARCHAR(80) NOT NULL,
    Latitude DECIMAL(9,6) NULL CHECK (Latitude IS NULL OR Latitude BETWEEN -90 AND 90),
    Longitude DECIMAL(9,6) NULL CHECK (Longitude IS NULL OR Longitude BETWEEN -180 AND 180),
    UNIQUE (StockWarehouseId, Code)
);
CREATE TABLE StockLot (
    StockLotId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES StockItem (StockItemId),
    LotNumber VARCHAR(40) NOT NULL,
    UNIQUE (ItemId, LotNumber)
);
CREATE TABLE ItemLocationStock (
    ItemLocationStockId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES StockItem (StockItemId),
    StockLocationId INTEGER NOT NULL REFERENCES StockLocation (StockLocationId),
    OnHand INTEGER NOT NULL DEFAULT 0,
    Reserved INTEGER NOT NULL DEFAULT 0,
    MinQuantity INTEGER NOT NULL DEFAULT 0,
    MaxQuantity INTEGER NULL,
    ReorderQuantity INTEGER NOT NULL DEFAULT 0,
    LeadTimeDays INTEGER NULL,
    UNIQUE (ItemId, StockLocationId),
    CHECK (OnHand - Reserved >= 0),
    CHECK (MaxQuantity IS NULL OR MaxQuantity >= MinQuantity)
);
CREATE TABLE LocationStockLedger (
    LocationStockLedgerId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES StockItem (StockItemId),
    StockLocationId INTEGER NOT NULL REFERENCES StockLocation (StockLocationId),
    Kind VARCHAR(12) NOT NULL CHECK (Kind IN ('receipt', 'sale', 'return', 'adjustment', 'reservation', 'release', 'transfer-out', 'transfer-in')),
    Quantity INTEGER NOT NULL,
    LotId INTEGER NULL REFERENCES StockLot (StockLotId),
    TransferGroup VARCHAR(36) NULL,
    Reference VARCHAR(60) NULL,
    OccurredOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE LocationStockReservation (
    LocationStockReservationId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES StockItem (StockItemId),
    StockLocationId INTEGER NOT NULL REFERENCES StockLocation (StockLocationId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    Status VARCHAR(10) NOT NULL DEFAULT 'held' CHECK (Status IN ('held', 'committed', 'released', 'expired')),
    Reference VARCHAR(60) NULL,
    CreatedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ExpiresOn DATETIME NOT NULL,
    ResolvedOn DATETIME NULL
);
CREATE INDEX IX_LocationStockLedger_Item ON LocationStockLedger (ItemId, StockLocationId, OccurredOn);
CREATE INDEX IX_LocationStockReservation_Expiry ON LocationStockReservation (Status, ExpiresOn);
