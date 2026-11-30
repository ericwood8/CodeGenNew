-- Orders with lines and their shipments, for ShipmentTables=Shipment:ShipmentItem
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
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    Note VARCHAR(100) NULL,
    UNIQUE (ShipmentId, SalesOrderLineId)
);
INSERT INTO SalesOrder (CustomerName, Status) VALUES ('Northwind', 'placed'), ('Contoso', 'draft');
INSERT INTO SalesOrderLine (SalesOrderId, ItemNumber, Description, Quantity, UnitPrice) VALUES (1, 'A-1', 'Anvil', 10, 25.00), (1, 'B-2', 'Bellows', 4, 12.50), (2, 'A-1', 'Anvil', 2, 25.00);
