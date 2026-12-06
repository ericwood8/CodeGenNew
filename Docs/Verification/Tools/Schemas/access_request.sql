-- The order tables of order_track.sql without their rows, and a user, password reset, asset and applicant table, for AccessRequestTables=AccessApplicant, CreditApplicationAsset=ShopAsset:1, ApiAuth and UserTable=ShopUser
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
CREATE TABLE ShopUser (
    ShopUserId INTEGER PRIMARY KEY AUTOINCREMENT,
    Login VARCHAR(120) NOT NULL UNIQUE,
    PasswordHash VARCHAR(200) NOT NULL DEFAULT 'x',
    ShopBuyerId INTEGER NULL REFERENCES ShopBuyer (ShopBuyerId),
    IsAdministrator BOOLEAN NOT NULL DEFAULT 0
);
CREATE TABLE PasswordReset (
    PasswordResetId INTEGER PRIMARY KEY AUTOINCREMENT,
    TokenHash VARCHAR(64) NOT NULL,
    ExpiresOn DATETIME NOT NULL,
    UsedOn DATETIME NULL,
    ShopUserId INTEGER NOT NULL REFERENCES ShopUser (ShopUserId)
);
CREATE TABLE ShopAsset (
    ShopAssetId INTEGER PRIMARY KEY AUTOINCREMENT,
    FileName VARCHAR(200) NOT NULL,
    MimeType VARCHAR(100) NOT NULL,
    Size INTEGER NOT NULL,
    StorageKey VARCHAR(200) NOT NULL,
    Caption VARCHAR(200) NULL
);
CREATE TABLE AccessApplicant (
    AccessApplicantId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    Email VARCHAR(120) NOT NULL,
    Company VARCHAR(40) NULL,
    Phone VARCHAR(30) NULL,
    Status VARCHAR(12) NOT NULL DEFAULT 'pending'
);
