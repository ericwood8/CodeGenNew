-- The tables of manufacturer_numbers.sql for PostgreSQL, for ManufacturerNumberTables=ManufacturerProduct (generate with OnlyTables=ManufacturerProduct,ManufacturerProductNumber).
-- PGPASSWORD=... psql -h localhost -U <login> -d <database> -f manufacturer_numbers_postgres.sql      Can be run again.
CREATE TABLE IF NOT EXISTS "ManufacturerProduct" (
    "ManufacturerProductId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ManufacturerCode" varchar(10) NOT NULL,
    "CatalogNumber" varchar(40) NOT NULL,
    "Description" varchar(200) NOT NULL,
    "ItemNumber" varchar(30) NULL,
    "Upc" varchar(14) NULL,
    "AlternatePartNumber" varchar(40) NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS "UX_ManufacturerProduct_Pair" ON "ManufacturerProduct" ("ManufacturerCode", "CatalogNumber");
CREATE TABLE IF NOT EXISTS "ManufacturerProductNumber" (
    "ManufacturerProductNumberId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ManufacturerProductId" integer NOT NULL REFERENCES "ManufacturerProduct" ("ManufacturerProductId"),
    "NumberType" varchar(20) NOT NULL,
    "NumberValue" varchar(40) NOT NULL,
    "Notes" varchar(100) NULL
);
