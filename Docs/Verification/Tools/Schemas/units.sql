-- Items with units of measure and pack levels for UnitTables=ItemUnit. Item 1 (milk) is not sold in fractions, items 2 (pump) and 3 (hose) are.
CREATE TABLE Item (
    ItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemNumber VARCHAR(30) NOT NULL,
    ItemDescription VARCHAR(80) NOT NULL,
    IsDecimalAllowed BOOLEAN NOT NULL DEFAULT 0,
    ListPrice DECIMAL(12,2) NOT NULL DEFAULT 0,
    MinimumOrderQuantity INTEGER NULL,
    OrderMultiple INTEGER NULL
);
CREATE TABLE UnitOfMeasure (
    UnitOfMeasureId INTEGER PRIMARY KEY AUTOINCREMENT,
    Code VARCHAR(10) NOT NULL UNIQUE,
    Name VARCHAR(60) NOT NULL,
    Kind VARCHAR(10) NOT NULL
);
CREATE TABLE ItemUnit (
    ItemUnitId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    UnitOfMeasureId INTEGER NOT NULL REFERENCES UnitOfMeasure (UnitOfMeasureId),
    BaseQuantity DECIMAL(18,4) NOT NULL,
    IsBase BOOLEAN NOT NULL DEFAULT 0,
    IsSalesDefault BOOLEAN NOT NULL DEFAULT 0,
    IsPurchaseDefault BOOLEAN NOT NULL DEFAULT 0,
    Gtin VARCHAR(14) NULL,
    UNIQUE (ItemId, UnitOfMeasureId)
);
INSERT INTO Item (ItemNumber, ItemDescription, IsDecimalAllowed, ListPrice, OrderMultiple) VALUES ('MILK-1L', 'Milk, one litre', 0, 2.00, NULL), ('PUMP-9', 'Pump, nine bar', 1, 90.00, NULL), ('HOSE-2', 'Hose, two metre', 1, 12.50, 4);
INSERT INTO UnitOfMeasure (Code, Name, Kind) VALUES ('EA', 'Each', 'count'), ('CS', 'Case', 'count'), ('PL', 'Pallet', 'count'), ('KG', 'Kilogram', 'weight'), ('G', 'Gram', 'weight');
INSERT INTO ItemUnit (ItemId, UnitOfMeasureId, BaseQuantity, IsBase, Gtin) VALUES (1, 1, 1, 1, NULL), (1, 2, 12, 0, '10012345678902'), (1, 3, 480, 0, NULL), (2, 4, 1, 1, NULL), (2, 5, 0.001, 0, NULL), (3, 1, 1, 1, NULL);
CREATE TABLE ItemIdentifier (
    ItemIdentifierId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    SchemeCode VARCHAR(20) NOT NULL,
    IdentifierValue VARCHAR(60) NOT NULL,
    Note VARCHAR(80) NULL,
    UNIQUE (SchemeCode, IdentifierValue)
);
INSERT INTO ItemIdentifier (ItemId, SchemeCode, IdentifierValue) VALUES (2, 'GTIN', '00012345678905');
CREATE TABLE OrderLine (
    OrderLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    UnitOfMeasureId INTEGER NULL REFERENCES UnitOfMeasure (UnitOfMeasureId),
    UnitQuantity DECIMAL(18,4) NULL,
    UnitPrice DECIMAL(12,2) NOT NULL DEFAULT 0,
    PackPrice DECIMAL(18,4) NULL,
    Quantity INTEGER NOT NULL DEFAULT 1,
    Note VARCHAR(80) NULL
);
CREATE TABLE ShipLine (
    ShipLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    OrderLineId INTEGER NOT NULL REFERENCES OrderLine (OrderLineId),
    UnitOfMeasureId INTEGER NULL REFERENCES UnitOfMeasure (UnitOfMeasureId),
    UnitQuantity DECIMAL(18,4) NULL,
    Quantity INTEGER NOT NULL DEFAULT 1,
    Note VARCHAR(80) NULL
);
CREATE TABLE ShipPack (
    ShipPackId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShipLineId INTEGER NOT NULL REFERENCES ShipLine (ShipLineId),
    UnitOfMeasureId INTEGER NULL REFERENCES UnitOfMeasure (UnitOfMeasureId),
    UnitQuantity DECIMAL(18,4) NULL,
    Quantity INTEGER NOT NULL DEFAULT 1,
    Note VARCHAR(80) NULL
);
