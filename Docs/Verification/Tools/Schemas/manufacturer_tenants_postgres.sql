-- The tenant-limited tables of manufacturer_tenant_run.py for PostgreSQL: TenantTable=MakerTenant, TenantColumn=MakerTenantId, ManufacturerNumberTables=TenantProduct. Can be run again.
-- PGPASSWORD=... psql -h localhost -U <login> -d <database> -f manufacturer_tenants_postgres.sql
CREATE TABLE IF NOT EXISTS "MakerTenant" (
    "MakerTenantId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Name" varchar(60) NOT NULL,
    "Slug" varchar(30) NULL,
    "Region" varchar(30) NULL,
    "Notes" varchar(100) NULL,
    "IsActive" boolean NOT NULL DEFAULT true
);
INSERT INTO "MakerTenant" ("Name") SELECT name FROM (VALUES ('North'), ('South')) AS seed(name) WHERE NOT EXISTS (SELECT 1 FROM "MakerTenant");
CREATE TABLE IF NOT EXISTS "TenantProduct" (
    "TenantProductId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "MakerTenantId" integer NOT NULL REFERENCES "MakerTenant" ("MakerTenantId"),
    "ManufacturerCode" varchar(10) NOT NULL,
    "CatalogNumber" varchar(40) NOT NULL,
    "Description" varchar(200) NOT NULL,
    "ItemNumber" varchar(30) NULL,
    "Upc" varchar(14) NULL,
    "AlternatePartNumber" varchar(40) NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS "UX_TenantProduct_Pair" ON "TenantProduct" ("MakerTenantId", "ManufacturerCode", "CatalogNumber");
CREATE TABLE IF NOT EXISTS "TenantProductNumber" (
    "TenantProductNumberId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "MakerTenantId" integer NOT NULL REFERENCES "MakerTenant" ("MakerTenantId"),
    "TenantProductId" integer NOT NULL REFERENCES "TenantProduct" ("TenantProductId"),
    "NumberType" varchar(20) NOT NULL,
    "NumberValue" varchar(40) NOT NULL,
    "Notes" varchar(100) NULL
);
