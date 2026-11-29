-- manufacturer_numbers.sql with a tenant table: a product and its old numbers belong to a tenant, and the pair of manufacturer code and catalog number is unique within one (TenantTable=Tenant, ApiAuth=true)
CREATE TABLE Tenant (
    TenantId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    Slug VARCHAR(30) NULL,
    Region VARCHAR(30) NULL,
    Notes VARCHAR(100) NULL,
    IsActive BOOLEAN NOT NULL DEFAULT 1
);
INSERT INTO Tenant (Name) VALUES ('North'), ('South');
CREATE TABLE ManufacturerProduct (
    ManufacturerProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    ManufacturerCode VARCHAR(10) NOT NULL,
    CatalogNumber VARCHAR(40) NOT NULL,
    Description VARCHAR(200) NOT NULL,
    ItemNumber VARCHAR(30) NULL,
    Upc VARCHAR(14) NULL,
    AlternatePartNumber VARCHAR(40) NULL
);
CREATE UNIQUE INDEX UX_ManufacturerProduct_Pair ON ManufacturerProduct (TenantId, ManufacturerCode, CatalogNumber);
CREATE TABLE ManufacturerProductNumber (
    ManufacturerProductNumberId INTEGER PRIMARY KEY AUTOINCREMENT,
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    ManufacturerProductId INTEGER NOT NULL REFERENCES ManufacturerProduct (ManufacturerProductId),
    NumberType VARCHAR(20) NOT NULL,
    NumberValue VARCHAR(40) NOT NULL,
    Notes VARCHAR(100) NULL
);
