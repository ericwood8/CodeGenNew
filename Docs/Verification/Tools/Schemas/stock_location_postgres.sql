-- The tables of stock_location.sql for PostgreSQL, in the schema stockloc (generate with --schema stockloc), for
-- StockLocationTables=ItemLocationStock:StockLocationId  and  TreeTables=StockLocation
-- PGPASSWORD=... psql -h localhost -U <login> -d <database> -f stock_location_postgres.sql      Can be run again.
CREATE SCHEMA IF NOT EXISTS stockloc;
CREATE TABLE IF NOT EXISTS stockloc."StockItem" (
    "StockItemId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Name" varchar(60) NOT NULL
);
CREATE TABLE IF NOT EXISTS stockloc."StockWarehouse" (
    "StockWarehouseId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Name" varchar(60) NOT NULL
);
CREATE TABLE IF NOT EXISTS stockloc."StockLocation" (
    "StockLocationId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "StockWarehouseId" integer NOT NULL REFERENCES stockloc."StockWarehouse" ("StockWarehouseId"),
    "Code" varchar(20) NOT NULL,
    "ParentStockLocationId" integer NULL REFERENCES stockloc."StockLocation" ("StockLocationId"),
    "Name" varchar(80) NOT NULL,
    "Latitude" numeric(9,6) NULL CHECK ("Latitude" BETWEEN -90 AND 90),
    "Longitude" numeric(9,6) NULL CHECK ("Longitude" BETWEEN -180 AND 180),
    UNIQUE ("StockWarehouseId", "Code")
);
CREATE TABLE IF NOT EXISTS stockloc."StockLot" (
    "StockLotId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ItemId" integer NOT NULL REFERENCES stockloc."StockItem" ("StockItemId"),
    "LotNumber" varchar(40) NOT NULL,
    UNIQUE ("ItemId", "LotNumber")
);
CREATE TABLE IF NOT EXISTS stockloc."ItemLocationStock" (
    "ItemLocationStockId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ItemId" integer NOT NULL REFERENCES stockloc."StockItem" ("StockItemId"),
    "StockLocationId" integer NOT NULL REFERENCES stockloc."StockLocation" ("StockLocationId"),
    "OnHand" integer NOT NULL DEFAULT 0,
    "Reserved" integer NOT NULL DEFAULT 0,
    "MinQuantity" integer NOT NULL DEFAULT 0,
    "MaxQuantity" integer NULL,
    "ReorderQuantity" integer NOT NULL DEFAULT 0,
    "LeadTimeDays" integer NULL,
    UNIQUE ("ItemId", "StockLocationId"),
    CHECK ("OnHand" - "Reserved" >= 0),
    CHECK ("MaxQuantity" IS NULL OR "MaxQuantity" >= "MinQuantity")
);
CREATE TABLE IF NOT EXISTS stockloc."LocationStockLedger" (
    "LocationStockLedgerId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ItemId" integer NOT NULL REFERENCES stockloc."StockItem" ("StockItemId"),
    "StockLocationId" integer NOT NULL REFERENCES stockloc."StockLocation" ("StockLocationId"),
    "LotId" integer NULL REFERENCES stockloc."StockLot" ("StockLotId"),
    "Kind" varchar(12) NOT NULL CHECK ("Kind" IN ('receipt', 'sale', 'return', 'adjustment', 'reservation', 'release', 'transfer-out', 'transfer-in')),
    "Quantity" integer NOT NULL,
    "TransferGroup" uuid NULL,
    "Reference" varchar(60) NULL,
    "OccurredOn" timestamp NOT NULL DEFAULT now()
);
CREATE TABLE IF NOT EXISTS stockloc."LocationStockReservation" (
    "LocationStockReservationId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ItemId" integer NOT NULL REFERENCES stockloc."StockItem" ("StockItemId"),
    "StockLocationId" integer NOT NULL REFERENCES stockloc."StockLocation" ("StockLocationId"),
    "Quantity" integer NOT NULL CHECK ("Quantity" > 0),
    "Status" varchar(10) NOT NULL DEFAULT 'held' CHECK ("Status" IN ('held', 'committed', 'released', 'expired')),
    "Reference" varchar(60) NULL,
    "CreatedOn" timestamp NOT NULL DEFAULT now(),
    "ExpiresOn" timestamp NOT NULL,
    "ResolvedOn" timestamp NULL
);
