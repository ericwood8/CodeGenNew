-- Schemas/cart.sql with units of measure: a table of units and the pack levels of two products, and the unit columns on the cart and order lines, for UnitTables=ShopItemUnit and UnitLineTables=ShopCartItem,ShopOrderLine,ShopListItem
-- Buyers, products with prices and order rules, carts, orders and saved lists, for CartTable=ShopCart, CartOrderTable=ShopOrder, SavedListTables=ShopList:ShopListItem,
-- OrderQuantityTables=ShopCartItem,ShopOrderLine and PriceListTables=ShopPrice:ShopPriceListId:ShopProductId:MinQuantity:UnitPrice:ShopPriceList
CREATE TABLE ShopBuyer (
    ShopBuyerId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE ShopProduct (
    ShopProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemNumber VARCHAR(30) NOT NULL,
    Upc VARCHAR(30) NULL,
    Description VARCHAR(60) NOT NULL,
    ListPrice DECIMAL(12,2) NULL,
    MinimumOrderQuantity INTEGER NULL,
    OrderMultiple INTEGER NULL,
    IsDecimalAllowed BOOLEAN NOT NULL DEFAULT 0
);
CREATE TABLE ShopPriceList (
    ShopPriceListId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    CurrencyCode CHAR(3) NOT NULL,
    ValidFrom DATE NOT NULL,
    ValidTo DATE NULL
);
CREATE TABLE ShopPrice (
    ShopPriceId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopPriceListId INTEGER NOT NULL REFERENCES ShopPriceList (ShopPriceListId),
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    MinQuantity INTEGER NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL
);
CREATE TABLE ShopOrder (
    ShopOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopBuyerId INTEGER NOT NULL REFERENCES ShopBuyer (ShopBuyerId),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'placed', 'shipped', 'cancelled')),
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
    UnitPrice DECIMAL(12,2) NOT NULL,
    ShopUnitOfMeasureId INTEGER NULL REFERENCES ShopUnitOfMeasure (ShopUnitOfMeasureId),
    UnitQuantity DECIMAL(18,4) NULL,
    PackPrice DECIMAL(12,4) NULL
);
CREATE TABLE ShopCart (
    ShopCartId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopBuyerId INTEGER NULL REFERENCES ShopBuyer (ShopBuyerId),
    SessionKey VARCHAR(64) NULL,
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
    ShopUnitOfMeasureId INTEGER NULL REFERENCES ShopUnitOfMeasure (ShopUnitOfMeasureId),
    UnitQuantity DECIMAL(18,4) NULL,
    PackPrice DECIMAL(12,4) NULL,
    UNIQUE (ShopCartId, ShopProductId)
);
CREATE TABLE ShopList (
    ShopListId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopBuyerId INTEGER NOT NULL REFERENCES ShopBuyer (ShopBuyerId),
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE ShopListItem (
    ShopListItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopListId INTEGER NOT NULL REFERENCES ShopList (ShopListId),
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    Quantity INTEGER NOT NULL,
    ShopUnitOfMeasureId INTEGER NULL REFERENCES ShopUnitOfMeasure (ShopUnitOfMeasureId),
    UnitQuantity DECIMAL(18,4) NULL
);
CREATE TABLE ShopStockLevel (
    ShopStockLevelId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopProductId INTEGER NOT NULL UNIQUE REFERENCES ShopProduct (ShopProductId),
    OnHand INTEGER NOT NULL DEFAULT 0,
    Reserved INTEGER NOT NULL DEFAULT 0,
    ReorderLevel INTEGER NOT NULL DEFAULT 0
);
CREATE TABLE ShopStockLedger (
    ShopStockLedgerId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    Kind VARCHAR(12) NOT NULL,
    Quantity INTEGER NOT NULL,
    OccurredOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    Reference VARCHAR(60) NULL,
    ExpiresOn DATETIME NULL
);
CREATE TABLE ShopStockReservation (
    ShopStockReservationId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    Quantity INTEGER NOT NULL,
    Status VARCHAR(10) NOT NULL DEFAULT 'held',
    Reference VARCHAR(60) NULL,
    CreatedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ExpiresOn DATETIME NOT NULL,
    ResolvedOn DATETIME NULL
);
CREATE TABLE ShopCartArchive (
    ShopCartId INTEGER NOT NULL PRIMARY KEY,
    ShopBuyerId INTEGER NULL,
    SessionKey VARCHAR(64) NULL,
    CurrencyCode CHAR(3) NOT NULL,
    Status VARCHAR(12) NOT NULL,
    CreatedOn DATETIME NOT NULL,
    LastTouchedOn DATETIME NOT NULL,
    ShopOrderId INTEGER NULL,
    ArchivedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE ShopCartItemArchive (
    ShopCartItemId INTEGER NOT NULL PRIMARY KEY,
    ShopCartId INTEGER NOT NULL,
    ShopProductId INTEGER NOT NULL,
    Quantity INTEGER NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    AddedOn DATETIME NOT NULL,
    ArchivedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);


CREATE TABLE ShopUnitOfMeasure (
    ShopUnitOfMeasureId INTEGER PRIMARY KEY AUTOINCREMENT,
    Code VARCHAR(10) NOT NULL UNIQUE,
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE ShopItemUnit (
    ShopItemUnitId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    ShopUnitOfMeasureId INTEGER NOT NULL REFERENCES ShopUnitOfMeasure (ShopUnitOfMeasureId),
    BaseQuantity DECIMAL(18,4) NOT NULL,
    IsBase BOOLEAN NOT NULL DEFAULT 0,
    UNIQUE (ShopProductId, ShopUnitOfMeasureId)
);

INSERT INTO ShopBuyer (Name) VALUES ('Ace'), ('Bolt Bros');
INSERT INTO ShopProduct (ItemNumber, Upc, Description, ListPrice, MinimumOrderQuantity, OrderMultiple) VALUES
    ('WIRE-1', '111', 'Wire', 2.00, 10, 5), ('BOLT-1', '222', 'Bolt', 0.50, NULL, NULL), ('NUT-x2', NULL, 'Nut', 0.25, NULL, NULL),
    ('NOPRICE', NULL, 'Unpriced', NULL, NULL, NULL), ('TWIN', NULL, 'Twin one', 1.00, NULL, NULL), ('TWIN', NULL, 'Twin two', 1.00, NULL, NULL);
INSERT INTO ShopPriceList (Name, CurrencyCode, ValidFrom, ValidTo) VALUES ('Dollars', 'USD', '2000-01-01', NULL);
INSERT INTO ShopPrice (ShopPriceListId, ShopProductId, MinQuantity, UnitPrice) VALUES (1, 2, 1, 0.40), (1, 2, 100, 0.30);
INSERT INTO ShopOrder (ShopBuyerId) VALUES (1), (2);
INSERT INTO ShopOrderLine (ShopOrderId, ShopProductId, ItemNumber, Description, Quantity, UnitPrice) VALUES (1, 1, 'WIRE-1', 'Wire', 20, 1.00), (1, 3, 'NUT-x2', 'Nut', 4, 0.10), (1, 4, 'NOPRICE', 'Unpriced', 1, 9.00), (2, 2, 'BOLT-1', 'Bolt', 1, 1.00);
INSERT INTO ShopList (ShopBuyerId, Name) VALUES (1, 'Restock'), (2, 'Theirs');
INSERT INTO ShopListItem (ShopListId, ShopProductId, Quantity) VALUES (1, 2, 100), (1, 3, 8), (2, 1, 10);

INSERT INTO ShopUnitOfMeasure (Code, Name) VALUES ('EA', 'Each'), ('CS', 'Case'), ('BX', 'Box');
INSERT INTO ShopItemUnit (ShopProductId, ShopUnitOfMeasureId, BaseQuantity, IsBase) VALUES (1, 1, 1, 1), (1, 2, 12, 0), (2, 1, 1, 1), (2, 3, 25, 0);
INSERT INTO ShopList (ShopBuyerId, Name) VALUES (1, 'In cases');
INSERT INTO ShopListItem (ShopListId, ShopProductId, Quantity, ShopUnitOfMeasureId, UnitQuantity) VALUES (3, 1, 120, 2, 10), (3, 2, 100, 3, 4), (3, 3, 8, NULL, NULL);
