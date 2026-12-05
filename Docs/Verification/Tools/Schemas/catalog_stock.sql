-- SQLite. The catalog of catalog.sql with the stock of each product, for FacetTables=ProductAttribute, StockTables=StockLevel:ItemId:OnHand:Reserved:StockLedger:StockReservation:ReorderLevel and FacetListControls=true
CREATE TABLE Product (
    ProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    CatalogNumber VARCHAR(40) NOT NULL UNIQUE,
    Name VARCHAR(120) NOT NULL,
    Description VARCHAR(255) NULL,
    Manufacturer VARCHAR(60) NOT NULL,
    UnitOfMeasure VARCHAR(10) NULL,
    Notes VARCHAR(200) NULL,
    LeadTimeDays INTEGER NULL,
    MinimumOrderQuantity DECIMAL(12, 2) NULL,
    IsFeatured BIT NOT NULL DEFAULT 0
);
CREATE TABLE ProductAttribute (
    ProductAttributeId INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId INTEGER NOT NULL REFERENCES Product (ProductId),
    Name VARCHAR(40) NOT NULL,
    Value VARCHAR(80) NULL,
    NumberValue DECIMAL(18, 4) NULL
);
CREATE INDEX IX_ProductAttribute_Product_Name ON ProductAttribute (ProductId, Name);
CREATE INDEX IX_ProductAttribute_Name_Value ON ProductAttribute (Name, Value);
CREATE TABLE StockLevel (
    StockLevelId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL UNIQUE REFERENCES Product (ProductId),
    OnHand INTEGER NOT NULL DEFAULT 0,
    Reserved INTEGER NOT NULL DEFAULT 0,
    ReorderLevel INTEGER NOT NULL DEFAULT 0,
    CHECK (OnHand - Reserved >= 0)
);
CREATE TABLE StockLedger (
    StockLedgerId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Product (ProductId),
    Kind VARCHAR(12) NOT NULL CHECK (Kind IN ('receipt', 'sale', 'return', 'adjustment', 'reservation', 'release')),
    Quantity INTEGER NOT NULL,
    OccurredOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    Reference VARCHAR(60) NULL,
    ExpiresOn DATETIME NULL
);
CREATE TABLE StockReservation (
    StockReservationId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Product (ProductId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    Status VARCHAR(10) NOT NULL DEFAULT 'held' CHECK (Status IN ('held', 'committed', 'released', 'expired')),
    Reference VARCHAR(60) NULL,
    CreatedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ExpiresOn DATETIME NOT NULL,
    ResolvedOn DATETIME NULL
);
CREATE INDEX IX_StockLedger_Item ON StockLedger (ItemId, OccurredOn);
CREATE INDEX IX_StockReservation_Expiry ON StockReservation (Status, ExpiresOn);

-- LeadTimeDays is for AvailabilityBadges: D (nothing available) has 5 days, E (no stock row) has none, and A has 1 day that is not shown while it is in stock
-- the order minimum: A needs 5 (50 are available), B needs 10 (8 are available: not covered, no lead time: call), C needs 5 (exactly 5 are available: covered); A and D are featured on the home page
INSERT INTO Product (CatalogNumber, Name, Description, Manufacturer, LeadTimeDays, MinimumOrderQuantity, IsFeatured) VALUES
 ('WIRE-A', 'Wire A', NULL, 'Southwire', 1, 5, 1),
 ('WIRE-B', 'Wire B', NULL, 'Southwire', NULL, 10, 0),
 ('WIRE-C', 'Wire C', NULL, 'AFC Cable', NULL, 5, 0),
 ('WIRE-D', 'Wire D', NULL, 'AFC Cable', 5, NULL, 1),
 ('WIRE-E', 'Wire E', NULL, 'Ideal', NULL, NULL, 0);

INSERT INTO ProductAttribute (ProductId, Name, Value, NumberValue) VALUES
 (1, 'Material', 'Copper', NULL), (2, 'Material', 'Copper', NULL), (3, 'Material', 'Aluminum', NULL), (4, 'Material', 'Copper', NULL), (5, 'Material', 'Copper', NULL);

-- A: 50 on hand, 0 reserved, reorder 10 (in stock); B: 8 on hand, 0 reserved, reorder 10 (low); C: 20 on hand, 15 reserved, reorder 10 (low: 5 available);
-- D: 5 on hand, 5 reserved (out); E has no stock row (out)
INSERT INTO StockLevel (ItemId, OnHand, Reserved, ReorderLevel) VALUES (1, 50, 0, 10), (2, 8, 0, 10), (3, 20, 15, 10), (4, 5, 5, 10);
