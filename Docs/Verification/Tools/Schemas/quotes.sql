-- Quotes for QuoteTables=SalesQuote:SalesQuoteLine:SalesOrder:SalesOrderLine (SELLER side: a customer asks us for a price) and RfqTables=RequestForQuotation:RequestForQuotationLine:Quotation:QuotationLine:PurchaseOrder:PurchaseOrderLine
-- (BUYER side: we ask several suppliers). The tables are those of InvoiceSystemTableShapes.sql in SQLite, without their unique constraints on a pair (the generated add-and-remove tests add a row for the first parents again).
CREATE TABLE Customer (
    CustomerId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerName VARCHAR(60) NOT NULL,
    AccountNumber VARCHAR(20) NOT NULL DEFAULT '',
    City VARCHAR(40) NULL,
    Phone VARCHAR(30) NULL,
    Notes VARCHAR(200) NULL
);
CREATE TABLE Party (
    PartyId INTEGER PRIMARY KEY AUTOINCREMENT,
    LegalName VARCHAR(100) NOT NULL,
    TradingName VARCHAR(100) NULL,
    City VARCHAR(40) NULL,
    CountryCode CHAR(2) NULL,
    Phone VARCHAR(30) NULL,
    IsActive BOOLEAN NOT NULL DEFAULT 1
);
CREATE TABLE Item (
    ItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemNumber VARCHAR(30) NOT NULL,
    ItemDescription VARCHAR(80) NOT NULL,
    ListPrice DECIMAL(12,2) NOT NULL DEFAULT 0,
    IsTaxable BOOLEAN NOT NULL DEFAULT 1
);
CREATE TABLE SalesOrder (
    SalesOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerId INTEGER NOT NULL REFERENCES Customer (CustomerId),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft',
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    PlacedOn DATETIME NULL,
    Total DECIMAL(12,2) NOT NULL DEFAULT 0,
    Notes VARCHAR(500) NULL
);
CREATE TABLE SalesOrderLine (
    SalesOrderLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    SalesOrderId INTEGER NOT NULL REFERENCES SalesOrder (SalesOrderId),
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    ItemNumber VARCHAR(30) NOT NULL,
    ItemDescription VARCHAR(80) NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    TaxRate DECIMAL(5,2) NOT NULL DEFAULT 0,
    Quantity INTEGER NOT NULL,
    LineTotal DECIMAL(12,2) NULL
);
CREATE TABLE PurchaseOrder (
    PurchaseOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
    SupplierPartyId INTEGER NOT NULL REFERENCES Party (PartyId),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'placed', 'received', 'cancelled')),
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    PlacedOn DATETIME NULL,
    Total DECIMAL(12,2) NOT NULL DEFAULT 0,
    Notes VARCHAR(500) NULL
);
CREATE TABLE PurchaseOrderLine (
    PurchaseOrderLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    PurchaseOrderId INTEGER NOT NULL REFERENCES PurchaseOrder (PurchaseOrderId),
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    UnitPrice DECIMAL(12,2) NOT NULL CHECK (UnitPrice >= 0),
    LineTotal DECIMAL(12,2) NULL
);
CREATE TABLE SalesQuote (
    SalesQuoteId INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerId INTEGER NOT NULL REFERENCES Customer (CustomerId),
    PreviousSalesQuoteId INTEGER NULL REFERENCES SalesQuote (SalesQuoteId),
    RevisionNo INTEGER NOT NULL DEFAULT 1 CHECK (RevisionNo > 0),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'submitted', 'accepted', 'rejected', 'expired', 'superseded')),
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    QuotedOn DATE NOT NULL DEFAULT CURRENT_DATE,
    ValidUntil DATE NULL,
    AcceptedOn DATE NULL,
    SalesOrderId INTEGER NULL REFERENCES SalesOrder (SalesOrderId),
    Notes VARCHAR(500) NULL,
    CHECK ((Status = 'accepted' AND AcceptedOn IS NOT NULL) OR (Status <> 'accepted' AND AcceptedOn IS NULL))
);
CREATE TABLE SalesQuoteLine (
    SalesQuoteLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    SalesQuoteId INTEGER NOT NULL REFERENCES SalesQuote (SalesQuoteId),
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0),
    UnitPrice DECIMAL(12,2) NOT NULL CHECK (UnitPrice >= 0)
);
CREATE TABLE RequestForQuotation (
    RequestForQuotationId INTEGER PRIMARY KEY AUTOINCREMENT,
    Title VARCHAR(120) NOT NULL,
    Status VARCHAR(10) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'sent', 'closed', 'cancelled')),
    IssuedOn DATE NULL,
    RespondBy DATE NULL
);
CREATE TABLE RequestForQuotationLine (
    RequestForQuotationLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    RequestForQuotationId INTEGER NOT NULL REFERENCES RequestForQuotation (RequestForQuotationId),
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    Quantity INTEGER NOT NULL CHECK (Quantity > 0)
);
CREATE TABLE Quotation (
    QuotationId INTEGER PRIMARY KEY AUTOINCREMENT,
    RequestForQuotationId INTEGER NOT NULL REFERENCES RequestForQuotation (RequestForQuotationId),
    SupplierPartyId INTEGER NOT NULL REFERENCES Party (PartyId),
    RevisionNo INTEGER NOT NULL DEFAULT 1 CHECK (RevisionNo > 0),
    Status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (Status IN ('draft', 'submitted', 'accepted', 'rejected', 'expired', 'superseded')),
    CurrencyCode CHAR(3) NOT NULL DEFAULT 'USD',
    ValidUntil DATE NULL,
    AcceptedOn DATE NULL,
    PurchaseOrderId INTEGER NULL REFERENCES PurchaseOrder (PurchaseOrderId),
    CHECK ((Status = 'accepted' AND AcceptedOn IS NOT NULL) OR (Status <> 'accepted' AND AcceptedOn IS NULL))
);
CREATE TABLE QuotationLine (
    QuotationLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    QuotationId INTEGER NOT NULL REFERENCES Quotation (QuotationId),
    RequestForQuotationLineId INTEGER NOT NULL REFERENCES RequestForQuotationLine (RequestForQuotationLineId),
    UnitPrice DECIMAL(12,2) NOT NULL CHECK (UnitPrice >= 0),
    LeadTimeDays INTEGER NULL CHECK (LeadTimeDays IS NULL OR LeadTimeDays >= 0)
);

INSERT INTO Customer (CustomerName, AccountNumber) VALUES ('Ace Hardware', 'C-1'), ('Birch Supply', 'C-2');
INSERT INTO Party (LegalName) VALUES ('Our own company'), ('Acme Fasteners'), ('Beta Bolts'), ('Gamma Gaskets');
INSERT INTO Item (ItemNumber, ItemDescription, ListPrice) VALUES ('BOLT-1', 'Bolt, hex head', 1.00), ('NUT-1', 'Nut, hex', 0.50), ('WASHER-1', 'Washer, flat', 0.10);

-- seller side: 1 a draft with two lines, 2 a submitted quote whose validity has passed, 3 a draft to revise, 4 a draft with no lines
INSERT INTO SalesQuote (CustomerId, RevisionNo, Status, QuotedOn, ValidUntil, Notes) VALUES
    (1, 1, 'draft', '2026-11-01', '2099-12-31', 'first'), (1, 1, 'submitted', '2019-11-01', '2020-01-01', 'old'), (2, 1, 'draft', '2026-11-01', '2099-12-31', 'to revise'), (2, 1, 'draft', '2026-11-01', '2099-12-31', 'empty');
INSERT INTO SalesQuoteLine (SalesQuoteId, ItemId, Quantity, UnitPrice) VALUES (1, 1, 100, 0.90), (1, 2, 40, 0.45), (2, 1, 10, 1.00), (3, 1, 5, 1.00), (3, 3, 50, 0.08);

-- buyer side: request 1 for 200 bolts and 50 nuts, three suppliers answer; supplier 3 had a first quotation that it replaced
INSERT INTO RequestForQuotation (Title, Status, IssuedOn, RespondBy) VALUES ('Spring hardware restock', 'sent', '2026-11-01', '2099-12-31'), ('Washers', 'sent', '2026-11-01', '2099-12-31');
INSERT INTO RequestForQuotationLine (RequestForQuotationId, ItemId, Quantity) VALUES (1, 1, 200), (1, 2, 50), (2, 3, 1000);
INSERT INTO Quotation (RequestForQuotationId, SupplierPartyId, RevisionNo, Status, ValidUntil) VALUES
    (1, 2, 1, 'draft', '2099-12-31'), (1, 3, 1, 'superseded', '2099-12-31'), (1, 3, 2, 'submitted', '2099-12-31'), (1, 4, 1, 'submitted', '2099-12-31');
INSERT INTO QuotationLine (QuotationId, RequestForQuotationLineId, UnitPrice, LeadTimeDays) VALUES
    (1, 1, 9.80, 14), (1, 2, 21.00, 14), (2, 1, 9.90, 10), (2, 2, 20.90, 10), (3, 1, 9.40, 10), (3, 2, 20.50, 10), (4, 1, 10.10, 21);
