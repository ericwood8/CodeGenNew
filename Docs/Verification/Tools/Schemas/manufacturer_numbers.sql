-- A product addressed by manufacturer code and catalog number, with item number, UPC and alternate part number, and a table of old and alternate numbers, for ManufacturerNumberTables=ManufacturerProduct
CREATE TABLE ManufacturerProduct (
    ManufacturerProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    ManufacturerCode VARCHAR(10) NOT NULL,
    CatalogNumber VARCHAR(40) NOT NULL,
    Description VARCHAR(200) NOT NULL,
    ItemNumber VARCHAR(30) NULL,
    Upc VARCHAR(14) NULL,
    AlternatePartNumber VARCHAR(40) NULL
);
CREATE UNIQUE INDEX UX_ManufacturerProduct_Pair ON ManufacturerProduct (ManufacturerCode, CatalogNumber);
CREATE TABLE ManufacturerProductNumber (
    ManufacturerProductNumberId INTEGER PRIMARY KEY AUTOINCREMENT,
    ManufacturerProductId INTEGER NOT NULL REFERENCES ManufacturerProduct (ManufacturerProductId),
    NumberType VARCHAR(20) NOT NULL,
    NumberValue VARCHAR(40) NOT NULL,
    Notes VARCHAR(100) NULL
);
