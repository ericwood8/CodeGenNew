-- SQLite. product_cart.sql with a lead time, an order minimum and a featured flag on Product and the stock tables of catalog_stock.sql (written by make_storefront_availability_schema.py)
-- product_page.sql with a Customer, a Cart and its CartItem, for CartTable=Cart on the product page: the Details flyout of the desktop lists and the product page of the web have a quantity box and Add to cart.
-- SQLite. The catalog with a category tree, a UPC and a picture, for FacetTables=ProductAttribute, TreeTables=Category:ParentId and ProductPage=true
CREATE TABLE Customer (
    CustomerId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL
);
CREATE TABLE Cart (
    CartId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerId INTEGER NULL REFERENCES Customer (CustomerId),
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    Status VARCHAR(12) NOT NULL DEFAULT 'open',
    CreatedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    LastTouchedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE CartItem (
    CartItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    CartId INTEGER NOT NULL REFERENCES Cart (CartId),
    ProductId INTEGER NOT NULL REFERENCES Product (ProductId),
    Quantity INTEGER NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    AddedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE Category (
    CategoryId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    ParentId INTEGER NULL REFERENCES Category (CategoryId),
    SortOrder INTEGER NOT NULL DEFAULT 0,
    Notes VARCHAR(200) NULL
);
CREATE TABLE Product (
    ProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    CatalogNumber VARCHAR(40) NOT NULL,
    Name VARCHAR(120) NOT NULL,
    Description VARCHAR(255) NULL,
    Manufacturer VARCHAR(60) NOT NULL,
    CategoryId INTEGER NULL REFERENCES Category (CategoryId),
    Upc VARCHAR(14) NULL,
    PictureUrl VARCHAR(200) NULL,
    LeadTimeDays INTEGER NULL,
    MinimumOrderQuantity DECIMAL(12, 2) NULL,
    IsFeatured BIT NOT NULL DEFAULT 0
);
CREATE TABLE ProductAttribute (
    ProductAttributeId INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId INTEGER NOT NULL REFERENCES Product (ProductId),
    Name VARCHAR(40) NOT NULL,
    Value VARCHAR(80) NULL,
    NumberValue DECIMAL(18, 4) NULL
);
CREATE TABLE ProductDocument (
    ProductDocumentId INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId INTEGER NOT NULL REFERENCES Product (ProductId),
    Name VARCHAR(120) NOT NULL,
    Kind VARCHAR(40) NULL,
    Url VARCHAR(255) NOT NULL
);
CREATE TABLE PriceList (
    PriceListId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(80) NOT NULL,
    CurrencyCode VARCHAR(3) NOT NULL,
    ValidFrom DATE NOT NULL,
    ValidTo DATE NULL
);
CREATE TABLE PriceListItem (
    PriceListItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    PriceListId INTEGER NOT NULL REFERENCES PriceList (PriceListId),
    ProductId INTEGER NOT NULL REFERENCES Product (ProductId),
    MinQuantity DECIMAL(18, 3) NOT NULL,
    Price DECIMAL(18, 4) NOT NULL
);
CREATE UNIQUE INDEX UX_PriceListItem_Break ON PriceListItem (PriceListId, ProductId, MinQuantity);
CREATE UNIQUE INDEX UX_Product_Manufacturer_CatalogNumber ON Product (Manufacturer, CatalogNumber);
CREATE INDEX IX_ProductAttribute_Product_Name ON ProductAttribute (ProductId, Name);
CREATE INDEX IX_ProductAttribute_Name_Value ON ProductAttribute (Name, Value);

INSERT INTO Category (Name, ParentId) VALUES ('Wire and Cable', NULL), ('Conduit', NULL), ('Building Wire', 1), ('Armored Cable', 1), ('Romex', 3), ('Steel Conduit', 2), ('Lighting', NULL);

INSERT INTO Product (CatalogNumber, Name, Description, Manufacturer, CategoryId, Upc, PictureUrl) VALUES
 ('NM-B-14/2', 'Building Wire NM-B Romex 14-2 AWG Copper White 100 Ft', 'Non-metallic sheathed cable', 'Southwire', 5, '012345678905', 'https://example.test/nm14.png'),
 ('NM-B-12/2', 'Building Wire NM-B Romex 12-2 AWG Copper Yellow 250 Ft', 'Non-metallic sheathed cable', 'Southwire', 5, '012345678912', NULL),
 ('THHN-12', 'Building Wire THHN 12 AWG Copper Black 500 Ft', NULL, 'Southwire', 3, NULL, NULL),
 ('MC12/2', 'Armored Cable Aluminum MC 12-2 AWG 2 Conductor Solid', 'Metal clad cable', 'AFC Cable', 4, NULL, NULL),
 ('EMT-3/4', 'EMT Steel Conduit Straight 3/4 In 10 Ft Galvanized', 'Electrical metallic tubing', 'Allied Tube', 6, NULL, NULL),
 ('EMT-1', 'EMT Steel Conduit Straight 1 In 10 Ft Galvanized', 'Electrical metallic tubing', 'Allied Tube', 6, NULL, NULL),
 ('LED-A19-9', 'LED Lamp A19 9 Watt 120 Volt', NULL, 'Sylvania', 7, NULL, NULL),
 ('SW-1221', 'Toggle Switch 15 Amp 120 Volt White', NULL, 'Pass and Seymour', NULL, NULL, NULL);

INSERT INTO ProductAttribute (ProductId, Name, Value, NumberValue) VALUES
 (1, 'Material', 'Copper', NULL), (1, 'Color', 'White', NULL),
 (2, 'Material', 'Copper', NULL), (2, 'Color', 'Yellow', NULL),
 (3, 'Material', 'Copper', NULL), (3, 'Color', 'Black', NULL),
 (4, 'Material', 'Aluminum', NULL),
 (5, 'Material', 'Steel', NULL), (6, 'Material', 'Steel', NULL),
 (7, 'Voltage', '120 V', 120), (8, 'Voltage', '120 V', 120);

INSERT INTO ProductDocument (ProductId, Name, Kind, Url) VALUES
 (1, 'NM-B 14/2 data sheet', 'Spec Sheet', 'https://example.test/docs/nm14.pdf'),
 (1, 'Installation guide', 'Guide', 'https://example.test/docs/install.pdf'),
 (1, 'Approvals', NULL, 'https://example.test/docs/approvals.pdf');

INSERT INTO PriceList (Name, CurrencyCode, ValidFrom, ValidTo) VALUES ('Standard', 'USD', '2020-01-01', NULL);
INSERT INTO PriceListItem (PriceListId, ProductId, MinQuantity, Price) VALUES (1, 1, 5, 4.5), (1, 1, 50, 4), (1, 3, 5, 2.25);

INSERT INTO Customer (Name) VALUES ('Ace'), ('Bolt Bros');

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


-- product 1 has 50 on hand (in stock, minimum 5), 2 has 8 on hand and a minimum of 10 (not covered, no lead time: call), 3 has nothing and 5 days lead time, the rest have no stock row
UPDATE Product SET MinimumOrderQuantity = 5, IsFeatured = 1 WHERE ProductId = 1;
UPDATE Product SET MinimumOrderQuantity = 10, IsFeatured = 1 WHERE ProductId = 2;
UPDATE Product SET LeadTimeDays = 5 WHERE ProductId = 3;
INSERT INTO StockLevel (ItemId, OnHand, Reserved, ReorderLevel) VALUES (1, 50, 0, 10), (2, 8, 0, 10), (3, 5, 5, 10);


-- the branches of AvailabilityBranchColumn: the host name names the branch, a branch with ShowAvailability off says nothing of availability. The sign-in tables are what the tenant host lookup needs.
CREATE TABLE Tenant (
    TenantId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(80) NOT NULL,
    Slug VARCHAR(40) NOT NULL UNIQUE,
    IsActive BOOLEAN NOT NULL DEFAULT 1,
    CreatedOn DATETIME NOT NULL,
    ShowAvailability BIT NOT NULL DEFAULT 1
);
CREATE TABLE Employee (
    EmployeeId INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName VARCHAR(40) NOT NULL,
    Login VARCHAR(30) NOT NULL,
    PasswordHash VARCHAR(200) NOT NULL DEFAULT 'x',
    IsManager BOOLEAN NOT NULL DEFAULT 0,
    IsAdministrator BOOLEAN NOT NULL DEFAULT 0
);
CREATE TABLE EmployeeTenant (
    EmployeeTenantId INTEGER PRIMARY KEY AUTOINCREMENT,
    EmployeeId INTEGER NOT NULL REFERENCES Employee (EmployeeId),
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    Role VARCHAR(30) NULL
);
INSERT INTO Tenant (Name, Slug, IsActive, CreatedOn, ShowAvailability) VALUES ('Dallas', 'dallas', 1, '2026-01-05 09:00:00', 1), ('Frisco', 'frisco', 1, '2026-01-05 09:00:00', 0);
INSERT INTO Employee (FullName, Login, IsManager, IsAdministrator) VALUES ('Ada Lovelace', 'ada', 1, 0), ('Pat Platform', 'pat', 0, 1);
INSERT INTO EmployeeTenant (EmployeeId, TenantId, Role) VALUES (1, 1, 'Administrator');
