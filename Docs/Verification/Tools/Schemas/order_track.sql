-- Buyers with an email, products, carts, orders with lines and their shipments, for CartTable=ShopCart, CartOrderTable=ShopOrder, ShipmentTables=ShopShipment:ShopShipmentItem and OrderTrackEmail=Email
CREATE TABLE ShopBuyer (
    ShopBuyerId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    Email VARCHAR(120) NULL
);
CREATE TABLE ShopProduct (
    ShopProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemNumber VARCHAR(30) NOT NULL,
    Description VARCHAR(60) NOT NULL,
    ListPrice DECIMAL(12,2) NULL
);
CREATE TABLE ShopOrder (
    ShopOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopBuyerId INTEGER NOT NULL REFERENCES ShopBuyer (ShopBuyerId),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'placed', 'part-shipped', 'shipped', 'cancelled')),
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    PlacedOn DATETIME NULL,
    Total DECIMAL(12,2) NOT NULL DEFAULT 0
);
CREATE TABLE ShopOrderLine (
    ShopOrderLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopOrderId INTEGER NOT NULL REFERENCES ShopOrder (ShopOrderId),
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    ItemNumber VARCHAR(30) NOT NULL,
    Description VARCHAR(60) NOT NULL,
    Quantity INTEGER NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL
);
CREATE TABLE ShopCart (
    ShopCartId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopBuyerId INTEGER NOT NULL REFERENCES ShopBuyer (ShopBuyerId),
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    Status VARCHAR(12) NOT NULL DEFAULT 'open',
    CreatedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    LastTouchedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ShopOrderId INTEGER NULL REFERENCES ShopOrder (ShopOrderId)
);
CREATE TABLE ShopCartItem (
    ShopCartItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopCartId INTEGER NOT NULL REFERENCES ShopCart (ShopCartId),
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    Quantity INTEGER NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    AddedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (ShopCartId, ShopProductId)
);
CREATE TABLE ShopShipment (
    ShopShipmentId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopOrderId INTEGER NOT NULL REFERENCES ShopOrder (ShopOrderId),
    Carrier VARCHAR(40) NOT NULL,
    TrackingNumber VARCHAR(80) NULL,
    ShippedOn DATETIME NULL,
    Status VARCHAR(12) NOT NULL DEFAULT 'packing' CHECK (Status IN ('packing', 'shipped', 'delivered', 'returned', 'cancelled'))
);
CREATE TABLE ShopShipmentItem (
    ShopShipmentItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopShipmentId INTEGER NOT NULL REFERENCES ShopShipment (ShopShipmentId),
    ShopOrderLineId INTEGER NOT NULL REFERENCES ShopOrderLine (ShopOrderLineId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    UNIQUE (ShopShipmentId, ShopOrderLineId)
);
INSERT INTO ShopBuyer (Name, Email) VALUES ('Ann Electric', 'Ann@Example.test'), ('Bob Wiring', 'bob@example.test'), ('No Mail Co', NULL);
INSERT INTO ShopProduct (ItemNumber, Description, ListPrice) VALUES ('WIRE-1', 'Wire 12 AWG', 1.50), ('BOLT-1', 'Bolt', 0.25);
INSERT INTO ShopOrder (ShopBuyerId, Status, CurrencyCode, PlacedOn, Total) VALUES (1, 'placed', 'USD', '2026-11-20 09:30:00', 40.00), (2, 'shipped', 'USD', '2026-11-18 14:00:00', 15.00);
INSERT INTO ShopOrderLine (ShopOrderId, ShopProductId, ItemNumber, Description, Quantity, UnitPrice) VALUES (1, 1, 'WIRE-1', 'Wire 12 AWG', 20, 1.50), (1, 2, 'BOLT-1', 'Bolt', 40, 0.25), (2, 1, 'WIRE-1', 'Wire 12 AWG', 10, 1.50);
INSERT INTO ShopShipment (ShopOrderId, Carrier, TrackingNumber, ShippedOn, Status) VALUES (2, 'UPS', '1Z999', '2026-11-19 10:00:00', 'shipped');
INSERT INTO ShopShipmentItem (ShopShipmentId, ShopOrderLineId, Quantity) VALUES (1, 3, 10);
