-- cart_custom.sql with an Employee table for the sign-in (Auth=true, ApiAuth=true, UserTable=Employee), so the shell has a top bar: the cart link with its count and the return to the cart after a visitor signs in.
-- Buyers, products, carts with custom lines and orders, for CartTable=ShopCart, CartOrderTable=ShopOrder, CartAnonymous=true and QuickOrderCustomLines=true.
-- Notes on the cart item and the order line are for CartItemNoteColumn=Notes.
-- Every cart line and order line has a product (no QuickOrderCustomLines), so the visitor shop page builds on Blazor.
CREATE TABLE Employee (
    EmployeeId INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName VARCHAR(40) NOT NULL,
    Login VARCHAR(30) NOT NULL,
    PasswordHash VARCHAR(200) NOT NULL DEFAULT 'x',
    IsAdministrator BOOLEAN NOT NULL DEFAULT 0
);
CREATE TABLE ShopBuyer (
    ShopBuyerId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL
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
    CustomName VARCHAR(20) NULL,
    CustomManufacturer VARCHAR(20) NULL,
    CustomNote VARCHAR(80) NULL,
    Notes VARCHAR(60) NULL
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
    CustomName VARCHAR(20) NULL,
    CustomManufacturer VARCHAR(20) NULL,
    CustomNote VARCHAR(80) NULL,
    CustomImage VARCHAR(200) NULL,
    Notes VARCHAR(60) NULL
);

CREATE TABLE ShopList (
    ShopListId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopBuyerId INTEGER NOT NULL REFERENCES ShopBuyer (ShopBuyerId),
    Name VARCHAR(40) NOT NULL
);
CREATE TABLE ShopListItem (
    ShopListItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ShopListId INTEGER NOT NULL REFERENCES ShopList (ShopListId),
    ShopProductId INTEGER NOT NULL REFERENCES ShopProduct (ShopProductId),
    Quantity INTEGER NOT NULL
);

INSERT INTO ShopBuyer (Name) VALUES ('Ace'), ('Bolt Bros');
INSERT INTO ShopProduct (ItemNumber, Description, ListPrice) VALUES ('WIRE-1', 'Wire', 2.00);
