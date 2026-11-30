-- The tables of cart_run.py for SQL Server, in a cartplay schema (see cart_run.py). Dropped and made again on every run.
-- sqlcmd -S <server> -d <test database> -E -b -I -i cart_sqlserver.sql
IF SCHEMA_ID('cartplay') IS NULL EXEC('CREATE SCHEMA cartplay');
GO
DROP TABLE IF EXISTS cartplay.ShopCartItemArchive;
DROP TABLE IF EXISTS cartplay.ShopCartArchive;
DROP TABLE IF EXISTS cartplay.ShopStockReservation;
DROP TABLE IF EXISTS cartplay.ShopStockLedger;
DROP TABLE IF EXISTS cartplay.ShopStockLevel;
DROP TABLE IF EXISTS cartplay.ShopListItem;
DROP TABLE IF EXISTS cartplay.ShopList;
DROP TABLE IF EXISTS cartplay.ShopCartItem;
DROP TABLE IF EXISTS cartplay.ShopCart;
DROP TABLE IF EXISTS cartplay.ShopOrderLine;
DROP TABLE IF EXISTS cartplay.ShopOrder;
DROP TABLE IF EXISTS cartplay.ShopPrice;
DROP TABLE IF EXISTS cartplay.ShopPriceList;
DROP TABLE IF EXISTS cartplay.ShopProduct;
DROP TABLE IF EXISTS cartplay.ShopBuyer;
CREATE TABLE cartplay.ShopBuyer (
    ShopBuyerId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE cartplay.ShopProduct (
    ShopProductId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ItemNumber VARCHAR(30) NOT NULL,
    Upc VARCHAR(30) NULL,
    Description VARCHAR(60) NOT NULL,
    ListPrice DECIMAL(12,2) NULL,
    MinimumOrderQuantity INT NULL,
    OrderMultiple INT NULL
);
CREATE TABLE cartplay.ShopPriceList (
    ShopPriceListId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name VARCHAR(60) NOT NULL,
    CurrencyCode CHAR(3) NOT NULL,
    ValidFrom DATE NOT NULL,
    ValidTo DATE NULL
);
CREATE TABLE cartplay.ShopPrice (
    ShopPriceId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopPriceListId INT NOT NULL REFERENCES cartplay.ShopPriceList (ShopPriceListId),
    ShopProductId INT NOT NULL REFERENCES cartplay.ShopProduct (ShopProductId),
    MinQuantity INT NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL
);
CREATE TABLE cartplay.ShopOrder (
    ShopOrderId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopBuyerId INT NOT NULL REFERENCES cartplay.ShopBuyer (ShopBuyerId),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'placed', 'shipped', 'cancelled')),
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    PlacedOn DATETIME NULL,
    Total DECIMAL(12,2) NOT NULL DEFAULT 0
);
CREATE TABLE cartplay.ShopOrderLine (
    ShopOrderLineId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopOrderId INT NOT NULL REFERENCES cartplay.ShopOrder (ShopOrderId),
    ShopProductId INT NOT NULL REFERENCES cartplay.ShopProduct (ShopProductId),
    ItemNumber VARCHAR(30) NOT NULL,
    Description VARCHAR(60) NOT NULL,
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL
);
CREATE TABLE cartplay.ShopCart (
    ShopCartId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopBuyerId INT NULL REFERENCES cartplay.ShopBuyer (ShopBuyerId),
    SessionKey VARCHAR(64) NULL,
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    Status VARCHAR(12) NOT NULL DEFAULT 'open',
    CreatedOn DATETIME NOT NULL DEFAULT GETDATE(),
    LastTouchedOn DATETIME NOT NULL DEFAULT GETDATE(),
    ShopOrderId INT NULL REFERENCES cartplay.ShopOrder (ShopOrderId)
);
CREATE TABLE cartplay.ShopCartItem (
    ShopCartItemId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopCartId INT NOT NULL REFERENCES cartplay.ShopCart (ShopCartId),
    ShopProductId INT NOT NULL REFERENCES cartplay.ShopProduct (ShopProductId),
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    AddedOn DATETIME NOT NULL DEFAULT GETDATE(),
    UNIQUE (ShopCartId, ShopProductId)
);
CREATE TABLE cartplay.ShopStockLevel (
    ShopStockLevelId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopProductId INT NOT NULL UNIQUE REFERENCES cartplay.ShopProduct (ShopProductId),
    OnHand INT NOT NULL DEFAULT 0,
    Reserved INT NOT NULL DEFAULT 0,
    ReorderLevel INT NOT NULL DEFAULT 0
);
CREATE TABLE cartplay.ShopStockLedger (
    ShopStockLedgerId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopProductId INT NOT NULL REFERENCES cartplay.ShopProduct (ShopProductId),
    Kind VARCHAR(12) NOT NULL,
    Quantity INT NOT NULL,
    OccurredOn DATETIME NOT NULL DEFAULT GETDATE(),
    Reference VARCHAR(60) NULL,
    ExpiresOn DATETIME NULL
);
CREATE TABLE cartplay.ShopStockReservation (
    ShopStockReservationId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopProductId INT NOT NULL REFERENCES cartplay.ShopProduct (ShopProductId),
    Quantity INT NOT NULL,
    Status VARCHAR(10) NOT NULL DEFAULT 'held',
    Reference VARCHAR(60) NULL,
    CreatedOn DATETIME NOT NULL DEFAULT GETDATE(),
    ExpiresOn DATETIME NOT NULL,
    ResolvedOn DATETIME NULL
);
CREATE TABLE cartplay.ShopCartArchive (
    ShopCartId INT NOT NULL PRIMARY KEY,
    ShopBuyerId INT NULL,
    SessionKey VARCHAR(64) NULL,
    CurrencyCode CHAR(3) NOT NULL,
    Status VARCHAR(12) NOT NULL,
    CreatedOn DATETIME NOT NULL,
    LastTouchedOn DATETIME NOT NULL,
    ShopOrderId INT NULL,
    ArchivedOn DATETIME NOT NULL DEFAULT GETDATE()
);
CREATE TABLE cartplay.ShopCartItemArchive (
    ShopCartItemId INT NOT NULL PRIMARY KEY,
    ShopCartId INT NOT NULL,
    ShopProductId INT NOT NULL,
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    AddedOn DATETIME NOT NULL,
    ArchivedOn DATETIME NOT NULL DEFAULT GETDATE()
);
CREATE TABLE cartplay.ShopList (
    ShopListId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopBuyerId INT NOT NULL REFERENCES cartplay.ShopBuyer (ShopBuyerId),
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE cartplay.ShopListItem (
    ShopListItemId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShopListId INT NOT NULL REFERENCES cartplay.ShopList (ShopListId),
    ShopProductId INT NOT NULL REFERENCES cartplay.ShopProduct (ShopProductId),
    Quantity INT NOT NULL
);

INSERT INTO cartplay.ShopBuyer (Name) VALUES ('Ace'), ('Bolt Bros');
INSERT INTO cartplay.ShopProduct (ItemNumber, Upc, Description, ListPrice, MinimumOrderQuantity, OrderMultiple) VALUES
    ('WIRE-1', '111', 'Wire', 2.00, 10, 5), ('BOLT-1', '222', 'Bolt', 0.50, NULL, NULL), ('NUT-x2', NULL, 'Nut', 0.25, NULL, NULL),
    ('NOPRICE', NULL, 'Unpriced', NULL, NULL, NULL), ('TWIN', NULL, 'Twin one', 1.00, NULL, NULL), ('TWIN', NULL, 'Twin two', 1.00, NULL, NULL);
INSERT INTO cartplay.ShopPriceList (Name, CurrencyCode, ValidFrom, ValidTo) VALUES ('Dollars', 'USD', '2000-01-01', NULL);
INSERT INTO cartplay.ShopPrice (ShopPriceListId, ShopProductId, MinQuantity, UnitPrice) VALUES (1, 2, 1, 0.40), (1, 2, 100, 0.30);
INSERT INTO cartplay.ShopOrder (ShopBuyerId) VALUES (1), (2);
INSERT INTO cartplay.ShopOrderLine (ShopOrderId, ShopProductId, ItemNumber, Description, Quantity, UnitPrice) VALUES (1, 1, 'WIRE-1', 'Wire', 20, 1.00), (1, 3, 'NUT-x2', 'Nut', 4, 0.10), (1, 4, 'NOPRICE', 'Unpriced', 1, 9.00), (2, 2, 'BOLT-1', 'Bolt', 1, 1.00);
INSERT INTO cartplay.ShopList (ShopBuyerId, Name) VALUES (1, 'Restock'), (2, 'Theirs');
INSERT INTO cartplay.ShopListItem (ShopListId, ShopProductId, Quantity) VALUES (1, 2, 100), (1, 3, 8), (2, 1, 10);
