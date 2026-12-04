-- SQLite. The catalog with a category tree and the stock of each product, for FacetTables=ProductAttribute, TreeTables=Category:ParentId, StockTables=StockLevel:ItemId:OnHand:Reserved:StockLedger:StockReservation:ReorderLevel and FacetListControls=true
CREATE TABLE Category (
    CategoryId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    ParentId INTEGER NULL REFERENCES Category (CategoryId),
    SortOrder INTEGER NOT NULL DEFAULT 0,
    Notes VARCHAR(200) NULL
);
CREATE TABLE Product (
    ProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    CatalogNumber VARCHAR(40) NOT NULL UNIQUE,
    Name VARCHAR(120) NOT NULL,
    Description VARCHAR(255) NULL,
    Manufacturer VARCHAR(60) NOT NULL,
    UnitOfMeasure VARCHAR(10) NULL,
    Notes VARCHAR(200) NULL,
    CategoryId INTEGER NULL REFERENCES Category (CategoryId)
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

INSERT INTO Category (Name, ParentId) VALUES ('Wire and Cable', NULL), ('Conduit', NULL), ('Building Wire', 1), ('Armored Cable', 1), ('Romex', 3), ('Steel Conduit', 2), ('Lighting', NULL);

INSERT INTO Product (CatalogNumber, Name, Description, Manufacturer, CategoryId) VALUES
 ('NM-B-14/2', 'Building Wire NM-B Romex 14-2 AWG Copper White 100 Ft', 'Non-metallic sheathed cable', 'Southwire', 5),
 ('NM-B-12/2', 'Building Wire NM-B Romex 12-2 AWG Copper Yellow 250 Ft', 'Non-metallic sheathed cable', 'Southwire', 5),
 ('THHN-12', 'Building Wire THHN 12 AWG Copper Black 500 Ft', NULL, 'Southwire', 3),
 ('MC12/2', 'Armored Cable Aluminum MC 12-2 AWG 2 Conductor Solid', 'Metal clad cable', 'AFC Cable', 4),
 ('EMT-3/4', 'EMT Steel Conduit Straight 3/4 In 10 Ft Galvanized', 'Electrical metallic tubing', 'Allied Tube', 6),
 ('EMT-1', 'EMT Steel Conduit Straight 1 In 10 Ft Galvanized', 'Electrical metallic tubing', 'Allied Tube', 6),
 ('LED-A19-9', 'LED Lamp A19 9 Watt 120 Volt', NULL, 'Sylvania', 7),
 ('SW-1221', 'Toggle Switch 15 Amp 120 Volt White', NULL, 'Pass and Seymour', NULL);

INSERT INTO ProductAttribute (ProductId, Name, Value, NumberValue) VALUES
 (1, 'Material', 'Copper', NULL), (1, 'Color', 'White', NULL),
 (2, 'Material', 'Copper', NULL), (2, 'Color', 'Yellow', NULL),
 (3, 'Material', 'Copper', NULL), (3, 'Color', 'Black', NULL),
 (4, 'Material', 'Aluminum', NULL),
 (5, 'Material', 'Steel', NULL), (6, 'Material', 'Steel', NULL),
 (7, 'Voltage', '120 V', 120), (8, 'Voltage', '120 V', 120);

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

-- the first four products have stock: 50 on hand (in stock), 8 (low), 20 with 15 reserved (low), 5 all reserved (out); the others have none (out)
INSERT INTO StockLevel (ItemId, OnHand, Reserved, ReorderLevel) VALUES (1, 50, 0, 10), (2, 8, 0, 10), (3, 20, 15, 10), (4, 5, 5, 10);
