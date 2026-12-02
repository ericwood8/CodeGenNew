-- Items with identifiers, related items, lots, serial numbers and a stock ledger that names the lot, for LotTables=Lot:SerialNumber and IdentifierTables=ItemIdentifier
CREATE TABLE Item (
    ItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemNumber VARCHAR(30) NOT NULL,
    ItemDescription VARCHAR(80) NOT NULL,
    UnitOfMeasure VARCHAR(10) NOT NULL DEFAULT 'each',
    ListPrice DECIMAL(12,2) NOT NULL DEFAULT 0,
    ShelfLifeDays INTEGER NULL
);
CREATE TABLE ItemIdentifier (
    ItemIdentifierId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    SchemeCode VARCHAR(20) NOT NULL,
    IdentifierValue VARCHAR(60) NOT NULL,
    Note VARCHAR(80) NULL,
    UNIQUE (SchemeCode, IdentifierValue)
);
CREATE TABLE ItemRelation (
    ItemRelationId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    RelatedItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    RelationType VARCHAR(12) NOT NULL,
    Note VARCHAR(80) NULL,
    UNIQUE (ItemId, RelatedItemId, RelationType)
);
CREATE TABLE Lot (
    LotId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    LotNumber VARCHAR(40) NOT NULL,
    ManufacturedOn DATE NULL,
    BestBefore DATE NULL,
    Note VARCHAR(80) NULL,
    UNIQUE (ItemId, LotNumber)
);
CREATE TABLE SalesInvoiceLine (
    LineId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    Quantity INTEGER NOT NULL DEFAULT 1,
    ItemPrice DECIMAL(12,2) NOT NULL DEFAULT 0,
    Note VARCHAR(80) NULL
);
CREATE TABLE SerialNumber (
    SerialNumberId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    LotId INTEGER NULL REFERENCES Lot (LotId),
    Serial VARCHAR(60) NOT NULL,
    Status VARCHAR(10) NOT NULL DEFAULT 'in-stock',
    SalesInvoiceLineId INTEGER NULL REFERENCES SalesInvoiceLine (LineId),
    UNIQUE (ItemId, Serial)
);
CREATE TABLE StockLedger (
    StockLedgerId INTEGER PRIMARY KEY AUTOINCREMENT,
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    Kind VARCHAR(12) NOT NULL,
    Quantity INTEGER NOT NULL,
    OccurredOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    Reference VARCHAR(60) NULL,
    LotId INTEGER NULL REFERENCES Lot (LotId)
);
INSERT INTO Item (ItemNumber, ItemDescription) VALUES ('MILK-1L', 'Milk, one litre'), ('PUMP-9', 'Pump, nine bar'), ('HOSE-2', 'Hose, two metre');
CREATE TABLE ClassificationScheme (
    ClassificationSchemeId INTEGER PRIMARY KEY AUTOINCREMENT,
    Code VARCHAR(20) NOT NULL UNIQUE,
    Name VARCHAR(80) NOT NULL,
    Version VARCHAR(20) NULL
);
CREATE TABLE ClassificationCategory (
    ClassificationCategoryId INTEGER PRIMARY KEY AUTOINCREMENT,
    ClassificationSchemeId INTEGER NOT NULL REFERENCES ClassificationScheme (ClassificationSchemeId),
    ParentCategoryId INTEGER NULL REFERENCES ClassificationCategory (ClassificationCategoryId),
    Code VARCHAR(20) NOT NULL,
    Name VARCHAR(120) NOT NULL,
    UNIQUE (ClassificationSchemeId, Code)
);
CREATE TABLE ItemClassification (
    ItemId INTEGER NOT NULL REFERENCES Item (ItemId),
    ClassificationCategoryId INTEGER NOT NULL REFERENCES ClassificationCategory (ClassificationCategoryId),
    PRIMARY KEY (ItemId, ClassificationCategoryId)
);
INSERT INTO ClassificationScheme (Code, Name, Version) VALUES ('UNSPSC', 'United Nations Standard Products and Services Code', '23'), ('HS', 'Harmonized System', '2022');
INSERT INTO ClassificationCategory (ClassificationSchemeId, ParentCategoryId, Code, Name) VALUES
    (1, NULL, '43000000', 'Information Technology'), (1, 1, '43210000', 'Computer Equipment'), (1, 2, '43211500', 'Computers'), (2, NULL, '8413', 'Pumps for liquids');
INSERT INTO ItemClassification (ItemId, ClassificationCategoryId) VALUES (1, 3), (2, 2), (3, 4);
