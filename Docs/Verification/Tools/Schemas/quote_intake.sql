-- SQLite. The catalog of product_page.sql and the seller quote tables of quotes.sql over its Product table, for QuoteTables=SalesQuote:SalesQuoteLine:SalesOrder:SalesOrderLine and QuoteRequestTable=SalesQuote:
-- the customer of a quote may be NULL and the status may be requested, which is what a Request a Quote form writes.
-- SQLite. The catalog with a category tree, a UPC and a picture, for FacetTables=ProductAttribute, TreeTables=Category:ParentId and ProductPage=true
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
    PictureUrl VARCHAR(200) NULL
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

CREATE TABLE Customer (
    CustomerId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerName VARCHAR(60) NOT NULL
);
CREATE TABLE SalesOrder (
    SalesOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerId INTEGER NOT NULL REFERENCES Customer (CustomerId),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft',
    Total DECIMAL(12,2) NOT NULL DEFAULT 0
);
CREATE TABLE SalesOrderLine (
    SalesOrderLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    SalesOrderId INTEGER NOT NULL REFERENCES SalesOrder (SalesOrderId),
    ProductId INTEGER NOT NULL REFERENCES Product (ProductId),
    UnitPrice DECIMAL(12,2) NOT NULL,
    Quantity INTEGER NOT NULL
);
CREATE TABLE SalesQuote (
    SalesQuoteId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerId INTEGER NULL REFERENCES Customer (CustomerId),
    PreviousSalesQuoteId INTEGER NULL REFERENCES SalesQuote (SalesQuoteId),
    RevisionNo INTEGER NOT NULL DEFAULT 1 CHECK (RevisionNo > 0),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'submitted', 'accepted', 'rejected', 'expired', 'superseded', 'requested')),
    ValidUntil DATE NULL,
    AcceptedOn DATE NULL,
    SalesOrderId INTEGER NULL REFERENCES SalesOrder (SalesOrderId),
    ContactName VARCHAR(80) NULL,
    ContactEmail VARCHAR(120) NULL,
    Company VARCHAR(80) NULL,
    Phone VARCHAR(30) NULL,
    Notes VARCHAR(500) NULL
);
CREATE TABLE SalesQuoteLine (
    SalesQuoteLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    SalesQuoteId INTEGER NOT NULL REFERENCES SalesQuote (SalesQuoteId),
    ProductId INTEGER NOT NULL REFERENCES Product (ProductId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    UnitPrice DECIMAL(12,2) NOT NULL CHECK (UnitPrice >= 0)
);
INSERT INTO Customer (CustomerName) VALUES ('Acme Electric');
