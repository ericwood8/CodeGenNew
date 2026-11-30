-- Parcel orders with lines and their shipments (ShipmentTables=Parcel:ParcelItem), made afresh: live_shipment_run.py applies this before each stack.
IF SCHEMA_ID('ship') IS NULL EXEC('CREATE SCHEMA ship');
DROP TABLE IF EXISTS ship.ParcelItem;
DROP TABLE IF EXISTS ship.Parcel;
DROP TABLE IF EXISTS ship.ParcelOrderLine;
DROP TABLE IF EXISTS ship.ParcelOrder;
CREATE TABLE ship.ParcelOrder (
    ParcelOrderId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerName VARCHAR(60) NOT NULL,
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'placed', 'part-shipped', 'shipped', 'cancelled')),
    PlacedOn DATETIME NULL,
    Notes VARCHAR(200) NULL
);
CREATE TABLE ship.ParcelOrderLine (
    ParcelOrderLineId INT IDENTITY(1,1) PRIMARY KEY,
    ParcelOrderId INT NOT NULL,
    ItemNumber VARCHAR(30) NOT NULL,
    Description VARCHAR(60) NOT NULL,
    Quantity INT NOT NULL CHECK (Quantity > 0),
    FOREIGN KEY (ParcelOrderId) REFERENCES ship.ParcelOrder (ParcelOrderId)
);
CREATE TABLE ship.Parcel (
    ParcelId INT IDENTITY(1,1) PRIMARY KEY,
    ParcelOrderId INT NOT NULL,
    Carrier VARCHAR(40) NOT NULL,
    TrackingNumber VARCHAR(80) NULL,
    ShippedOn DATETIME NULL,
    Status VARCHAR(12) NOT NULL DEFAULT 'packing' CHECK (Status IN ('packing', 'shipped', 'delivered', 'returned')),
    FOREIGN KEY (ParcelOrderId) REFERENCES ship.ParcelOrder (ParcelOrderId)
);
CREATE TABLE ship.ParcelItem (
    ParcelItemId INT IDENTITY(1,1) PRIMARY KEY,
    ParcelId INT NOT NULL,
    ParcelOrderLineId INT NOT NULL,
    Quantity INT NOT NULL CHECK (Quantity > 0),
    Note VARCHAR(100) NULL,
    UNIQUE (ParcelId, ParcelOrderLineId),
    FOREIGN KEY (ParcelId) REFERENCES ship.Parcel (ParcelId),
    FOREIGN KEY (ParcelOrderLineId) REFERENCES ship.ParcelOrderLine (ParcelOrderLineId)
);
INSERT INTO ship.ParcelOrder (CustomerName, Status) VALUES ('Northwind', 'placed'), ('Contoso', 'draft');
INSERT INTO ship.ParcelOrderLine (ParcelOrderId, ItemNumber, Description, Quantity) VALUES (1, 'A-1', 'Anvil', 10), (1, 'B-2', 'Bellows', 4), (2, 'A-1', 'Anvil', 2);
