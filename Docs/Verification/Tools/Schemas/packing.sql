-- Orders with lines and their shipments, and the packing units that hold what each ships, for ShipmentTables=Shipment:ShipmentItem, TreeTables=HandlingUnit:ParentHandlingUnitId and PackingTables=HandlingUnit:HandlingUnitItem
CREATE TABLE SalesOrder (
    SalesOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerName VARCHAR(60) NOT NULL,
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'placed', 'part-shipped', 'shipped', 'cancelled')),
    PlacedOn DATETIME NULL,
    Notes VARCHAR(200) NULL
);
CREATE TABLE SalesOrderLine (
    SalesOrderLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    SalesOrderId INTEGER NOT NULL REFERENCES SalesOrder (SalesOrderId),
    ItemNumber VARCHAR(30) NOT NULL,
    Description VARCHAR(60) NOT NULL,
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    UnitPrice DECIMAL(12,2) NOT NULL
);
CREATE TABLE Shipment (
    ShipmentId INTEGER PRIMARY KEY AUTOINCREMENT,
    SalesOrderId INTEGER NOT NULL REFERENCES SalesOrder (SalesOrderId),
    Carrier VARCHAR(40) NOT NULL,
    TrackingNumber VARCHAR(80) NULL,
    ShippedOn DATETIME NULL,
    Status VARCHAR(12) NOT NULL DEFAULT 'packing' CHECK (Status IN ('packing', 'shipped', 'delivered', 'returned'))
);
CREATE TABLE ShipmentItem (
    ShipmentItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShipmentId INTEGER NOT NULL REFERENCES Shipment (ShipmentId),
    SalesOrderLineId INTEGER NOT NULL REFERENCES SalesOrderLine (SalesOrderLineId),
    Quantity INTEGER NOT NULL CHECK (Quantity >= 0),
    Note VARCHAR(100) NULL,
    UNIQUE (ShipmentId, SalesOrderLineId)
);
CREATE TABLE HandlingUnit (
    HandlingUnitId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShipmentId INTEGER NULL REFERENCES Shipment (ShipmentId),
    ParentHandlingUnitId INTEGER NULL REFERENCES HandlingUnit (HandlingUnitId),
    UnitType VARCHAR(10) NOT NULL CHECK (UnitType IN ('pallet', 'carton', 'box', 'container')),
    Code VARCHAR(30) NOT NULL UNIQUE,
    LengthCm DECIMAL(8,2) NULL,
    WidthCm DECIMAL(8,2) NULL,
    HeightCm DECIMAL(8,2) NULL,
    WeightKg DECIMAL(10,3) NULL CHECK (WeightKg IS NULL OR WeightKg >= 0),
    SealNumber VARCHAR(30) NULL,
    AllowsHazardous BIT NOT NULL DEFAULT 1,
    CHECK (ParentHandlingUnitId IS NULL OR ParentHandlingUnitId <> HandlingUnitId)
);
CREATE TABLE HandlingUnitItem (
    HandlingUnitItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    HandlingUnitId INTEGER NOT NULL REFERENCES HandlingUnit (HandlingUnitId),
    ShipmentItemId INTEGER NOT NULL REFERENCES ShipmentItem (ShipmentItemId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    IsHazardous BIT NOT NULL DEFAULT 0,
    StorageTempMinC DECIMAL(5,1) NULL,
    StorageTempMaxC DECIMAL(5,1) NULL,
    UNIQUE (HandlingUnitId, ShipmentItemId),
    CHECK (StorageTempMinC IS NULL OR StorageTempMaxC IS NULL OR StorageTempMinC <= StorageTempMaxC)
);
INSERT INTO SalesOrder (CustomerName, Status) VALUES ('Northwind', 'placed');
INSERT INTO SalesOrderLine (SalesOrderId, ItemNumber, Description, Quantity, UnitPrice) VALUES (1, 'A-1', 'Anvil', 10, 25.00), (1, 'B-2', 'Bellows', 4, 12.50);
INSERT INTO Shipment (SalesOrderId, Carrier, Status) VALUES (1, 'UPS', 'packing');
INSERT INTO ShipmentItem (ShipmentId, SalesOrderLineId, Quantity) VALUES (1, 1, 10), (1, 2, 4);
