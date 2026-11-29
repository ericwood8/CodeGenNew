-- The tenant-limited tables of manufacturer_tenant_run.py for SQL Server, in a maker schema: TenantTable=MakerTenant, ManufacturerNumberTables=TenantProduct. Can be run again.
-- sqlcmd -S <server> -d <test database> -E -b -I -i manufacturer_tenants_sqlserver.sql
IF SCHEMA_ID('maker') IS NULL EXEC('CREATE SCHEMA maker');
GO
IF OBJECT_ID('maker.MakerTenant', 'U') IS NULL
CREATE TABLE maker.MakerTenant (
    MakerTenantId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MakerTenant PRIMARY KEY,
    Name VARCHAR(60) NOT NULL,
    Slug VARCHAR(30) NULL,
    Region VARCHAR(30) NULL,
    Notes VARCHAR(100) NULL,
    IsActive BIT NOT NULL CONSTRAINT DF_MakerTenant_IsActive DEFAULT 1
);
GO
IF NOT EXISTS (SELECT 1 FROM maker.MakerTenant)
    INSERT INTO maker.MakerTenant (Name) VALUES ('North'), ('South');
GO
IF OBJECT_ID('maker.TenantProduct', 'U') IS NULL
CREATE TABLE maker.TenantProduct (
    TenantProductId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_TenantProduct PRIMARY KEY,
    MakerTenantId INT NOT NULL CONSTRAINT FK_TenantProduct_MakerTenant REFERENCES maker.MakerTenant (MakerTenantId),
    ManufacturerCode VARCHAR(10) NOT NULL,
    CatalogNumber VARCHAR(40) NOT NULL,
    Description VARCHAR(200) NOT NULL,
    ItemNumber VARCHAR(30) NULL,
    Upc VARCHAR(14) NULL,
    AlternatePartNumber VARCHAR(40) NULL,
    CONSTRAINT UQ_TenantProduct_Pair UNIQUE (MakerTenantId, ManufacturerCode, CatalogNumber)
);
GO
IF OBJECT_ID('maker.TenantProductNumber', 'U') IS NULL
CREATE TABLE maker.TenantProductNumber (
    TenantProductNumberId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_TenantProductNumber PRIMARY KEY,
    MakerTenantId INT NOT NULL CONSTRAINT FK_TenantProductNumber_MakerTenant REFERENCES maker.MakerTenant (MakerTenantId),
    TenantProductId INT NOT NULL CONSTRAINT FK_TenantProductNumber_TenantProduct REFERENCES maker.TenantProduct (TenantProductId),
    NumberType VARCHAR(20) NOT NULL,
    NumberValue VARCHAR(40) NOT NULL,
    Notes VARCHAR(100) NULL
);
GO
