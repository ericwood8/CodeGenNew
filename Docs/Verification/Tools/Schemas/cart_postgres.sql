-- The tables of cart_run.py for PostgreSQL (see cart_run.py). Dropped and made again on every run.
-- PGPASSWORD=... psql -h localhost -U <login> -d <database> -v ON_ERROR_STOP=1 -f cart_postgres.sql
DROP TABLE IF EXISTS "ShopCartItemArchive";
DROP TABLE IF EXISTS "ShopCartArchive";
DROP TABLE IF EXISTS "ShopStockReservation";
DROP TABLE IF EXISTS "ShopStockLedger";
DROP TABLE IF EXISTS "ShopStockLevel";
DROP TABLE IF EXISTS "ShopListItem";
DROP TABLE IF EXISTS "ShopList";
DROP TABLE IF EXISTS "ShopCartItem";
DROP TABLE IF EXISTS "ShopCart";
DROP TABLE IF EXISTS "ShopOrderLine";
DROP TABLE IF EXISTS "ShopOrder";
DROP TABLE IF EXISTS "ShopPrice";
DROP TABLE IF EXISTS "ShopPriceList";
DROP TABLE IF EXISTS "ShopProduct";
DROP TABLE IF EXISTS "ShopBuyer";
CREATE TABLE "ShopBuyer" (
    "ShopBuyerId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Name" VARCHAR(60) NOT NULL
);
CREATE TABLE "ShopProduct" (
    "ShopProductId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ItemNumber" VARCHAR(30) NOT NULL,
    "Upc" VARCHAR(30) NULL,
    "Description" VARCHAR(60) NOT NULL,
    "ListPrice" DECIMAL(12,2) NULL,
    "MinimumOrderQuantity" INTEGER NULL,
    "OrderMultiple" INTEGER NULL
);
CREATE TABLE "ShopPriceList" (
    "ShopPriceListId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Name" VARCHAR(60) NOT NULL,
    "CurrencyCode" CHAR(3) NOT NULL,
    "ValidFrom" DATE NOT NULL,
    "ValidTo" DATE NULL
);
CREATE TABLE "ShopPrice" (
    "ShopPriceId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopPriceListId" INTEGER NOT NULL REFERENCES "ShopPriceList" ("ShopPriceListId"),
    "ShopProductId" INTEGER NOT NULL REFERENCES "ShopProduct" ("ShopProductId"),
    "MinQuantity" INTEGER NOT NULL,
    "UnitPrice" DECIMAL(12,2) NOT NULL
);
CREATE TABLE "ShopOrder" (
    "ShopOrderId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopBuyerId" INTEGER NOT NULL REFERENCES "ShopBuyer" ("ShopBuyerId"),
    "Status" VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK ("Status" IN ('draft', 'placed', 'shipped', 'cancelled')),
    "CurrencyCode" CHAR(3) NOT NULL DEFAULT 'USD',
    "PlacedOn" timestamp NULL,
    "Total" DECIMAL(12,2) NOT NULL DEFAULT 0
);
CREATE TABLE "ShopOrderLine" (
    "ShopOrderLineId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopOrderId" INTEGER NOT NULL REFERENCES "ShopOrder" ("ShopOrderId"),
    "ShopProductId" INTEGER NOT NULL REFERENCES "ShopProduct" ("ShopProductId"),
    "ItemNumber" VARCHAR(30) NOT NULL,
    "Description" VARCHAR(60) NOT NULL,
    "Quantity" INTEGER NOT NULL,
    "UnitPrice" DECIMAL(12,2) NOT NULL
);
CREATE TABLE "ShopCart" (
    "ShopCartId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopBuyerId" INTEGER NULL REFERENCES "ShopBuyer" ("ShopBuyerId"),
    "SessionKey" VARCHAR(64) NULL,
    "CurrencyCode" CHAR(3) NOT NULL DEFAULT 'USD',
    "Status" VARCHAR(12) NOT NULL DEFAULT 'open',
    "CreatedOn" timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "LastTouchedOn" timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "ShopOrderId" INTEGER NULL REFERENCES "ShopOrder" ("ShopOrderId")
);
CREATE TABLE "ShopCartItem" (
    "ShopCartItemId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopCartId" INTEGER NOT NULL REFERENCES "ShopCart" ("ShopCartId"),
    "ShopProductId" INTEGER NOT NULL REFERENCES "ShopProduct" ("ShopProductId"),
    "Quantity" INTEGER NOT NULL,
    "UnitPrice" DECIMAL(12,2) NOT NULL,
    "AddedOn" timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE ("ShopCartId", "ShopProductId")
);
CREATE TABLE "ShopStockLevel" (
    "ShopStockLevelId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopProductId" INTEGER NOT NULL UNIQUE REFERENCES "ShopProduct" ("ShopProductId"),
    "OnHand" INTEGER NOT NULL DEFAULT 0,
    "Reserved" INTEGER NOT NULL DEFAULT 0,
    "ReorderLevel" INTEGER NOT NULL DEFAULT 0
);
CREATE TABLE "ShopStockLedger" (
    "ShopStockLedgerId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopProductId" INTEGER NOT NULL REFERENCES "ShopProduct" ("ShopProductId"),
    "Kind" VARCHAR(12) NOT NULL,
    "Quantity" INTEGER NOT NULL,
    "OccurredOn" timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "Reference" VARCHAR(60) NULL,
    "ExpiresOn" timestamp NULL
);
CREATE TABLE "ShopStockReservation" (
    "ShopStockReservationId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopProductId" INTEGER NOT NULL REFERENCES "ShopProduct" ("ShopProductId"),
    "Quantity" INTEGER NOT NULL,
    "Status" VARCHAR(10) NOT NULL DEFAULT 'held',
    "Reference" VARCHAR(60) NULL,
    "CreatedOn" timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "ExpiresOn" timestamp NOT NULL,
    "ResolvedOn" timestamp NULL
);
CREATE TABLE "ShopCartArchive" (
    "ShopCartId" INTEGER NOT NULL PRIMARY KEY,
    "ShopBuyerId" INTEGER NULL,
    "SessionKey" VARCHAR(64) NULL,
    "CurrencyCode" CHAR(3) NOT NULL,
    "Status" VARCHAR(12) NOT NULL,
    "CreatedOn" timestamp NOT NULL,
    "LastTouchedOn" timestamp NOT NULL,
    "ShopOrderId" INTEGER NULL,
    "ArchivedOn" timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE "ShopCartItemArchive" (
    "ShopCartItemId" INTEGER NOT NULL PRIMARY KEY,
    "ShopCartId" INTEGER NOT NULL,
    "ShopProductId" INTEGER NOT NULL,
    "Quantity" INTEGER NOT NULL,
    "UnitPrice" DECIMAL(12,2) NOT NULL,
    "AddedOn" timestamp NOT NULL,
    "ArchivedOn" timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE "ShopList" (
    "ShopListId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopBuyerId" INTEGER NOT NULL REFERENCES "ShopBuyer" ("ShopBuyerId"),
    "Name" VARCHAR(60) NOT NULL
);
CREATE TABLE "ShopListItem" (
    "ShopListItemId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ShopListId" INTEGER NOT NULL REFERENCES "ShopList" ("ShopListId"),
    "ShopProductId" INTEGER NOT NULL REFERENCES "ShopProduct" ("ShopProductId"),
    "Quantity" INTEGER NOT NULL
);

INSERT INTO "ShopBuyer" ("Name") VALUES ('Ace'), ('Bolt Bros');
INSERT INTO "ShopProduct" ("ItemNumber", "Upc", "Description", "ListPrice", "MinimumOrderQuantity", "OrderMultiple") VALUES
    ('WIRE-1', '111', 'Wire', 2.00, 10, 5), ('BOLT-1', '222', 'Bolt', 0.50, NULL, NULL), ('NUT-x2', NULL, 'Nut', 0.25, NULL, NULL),
    ('NOPRICE', NULL, 'Unpriced', NULL, NULL, NULL), ('TWIN', NULL, 'Twin one', 1.00, NULL, NULL), ('TWIN', NULL, 'Twin two', 1.00, NULL, NULL);
INSERT INTO "ShopPriceList" ("Name", "CurrencyCode", "ValidFrom", "ValidTo") VALUES ('Dollars', 'USD', '2000-01-01', NULL);
INSERT INTO "ShopPrice" ("ShopPriceListId", "ShopProductId", "MinQuantity", "UnitPrice") VALUES (1, 2, 1, 0.40), (1, 2, 100, 0.30);
INSERT INTO "ShopOrder" ("ShopBuyerId") VALUES (1), (2);
INSERT INTO "ShopOrderLine" ("ShopOrderId", "ShopProductId", "ItemNumber", "Description", "Quantity", "UnitPrice") VALUES (1, 1, 'WIRE-1', 'Wire', 20, 1.00), (1, 3, 'NUT-x2', 'Nut', 4, 0.10), (1, 4, 'NOPRICE', 'Unpriced', 1, 9.00), (2, 2, 'BOLT-1', 'Bolt', 1, 1.00);
INSERT INTO "ShopList" ("ShopBuyerId", "Name") VALUES (1, 'Restock'), (2, 'Theirs');
INSERT INTO "ShopListItem" ("ShopListId", "ShopProductId", "Quantity") VALUES (1, 2, 100), (1, 3, 8), (2, 1, 10);
