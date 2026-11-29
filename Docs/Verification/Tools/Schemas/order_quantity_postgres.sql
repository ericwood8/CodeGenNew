-- The tables of order_quantity_run.py for PostgreSQL: OrderQuantityTables=RuleOrderLine,RuleCartItem with PriceListTables=RulePrice (see order_quantity_run.py). Can be run again.
-- PGPASSWORD=... psql -h localhost -U <login> -d <database> -f order_quantity_postgres.sql
CREATE TABLE IF NOT EXISTS "RuleProduct" (
    "RuleProductId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Name" varchar(60) NOT NULL,
    "MinimumOrderQuantity" numeric(12,3) NULL,
    "OrderMultiple" numeric(12,3) NULL
);
CREATE TABLE IF NOT EXISTS "RuleOrder" (
    "RuleOrderId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Reference" varchar(30) NOT NULL
);
CREATE TABLE IF NOT EXISTS "RuleOrderLine" (
    "RuleOrderLineId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "RuleOrderId" integer NOT NULL REFERENCES "RuleOrder" ("RuleOrderId"),
    "RuleProductId" integer NOT NULL REFERENCES "RuleProduct" ("RuleProductId"),
    "Quantity" integer NOT NULL,
    "Notes" varchar(100) NULL
);
CREATE TABLE IF NOT EXISTS "RuleCartItem" (
    "RuleCartItemId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "RuleProductId" integer NULL REFERENCES "RuleProduct" ("RuleProductId"),
    "Quantity" numeric(12,3) NULL,
    "Notes" varchar(100) NULL
);
INSERT INTO "RuleProduct" ("Name", "MinimumOrderQuantity", "OrderMultiple")
    SELECT * FROM (VALUES ('Wire', 250::numeric, 250::numeric), ('Bolt', 10, 4), ('Conduit', NULL, 2.5), ('Nut', 5, NULL), ('Plain', NULL, NULL)) AS seed WHERE NOT EXISTS (SELECT 1 FROM "RuleProduct");
INSERT INTO "RuleOrder" ("Reference") SELECT 'A1' WHERE NOT EXISTS (SELECT 1 FROM "RuleOrder");
-- price rows with a rule of their own, and the currency of an order or a cart line
ALTER TABLE "RuleOrder" ADD COLUMN IF NOT EXISTS "CurrencyCode" char(3) NULL;
ALTER TABLE "RuleCartItem" ADD COLUMN IF NOT EXISTS "CurrencyCode" char(3) NULL;
CREATE TABLE IF NOT EXISTS "RulePriceList" (
    "RulePriceListId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "Name" varchar(60) NOT NULL,
    "CurrencyCode" char(3) NOT NULL,
    "CustomerGroup" varchar(20) NULL,
    "ValidFrom" date NOT NULL,
    "ValidTo" date NULL
);
CREATE TABLE IF NOT EXISTS "RulePrice" (
    "RulePriceId" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "RulePriceListId" integer NOT NULL REFERENCES "RulePriceList" ("RulePriceListId"),
    "RuleProductId" integer NOT NULL REFERENCES "RuleProduct" ("RuleProductId"),
    "MinQuantity" integer NOT NULL,
    "UnitPrice" numeric(12,2) NOT NULL,
    "MinimumOrderQuantity" numeric(12,3) NULL,
    "OrderMultiple" numeric(12,3) NULL
);
INSERT INTO "RuleOrder" ("Reference", "CurrencyCode")
    SELECT * FROM (VALUES ('Dollars', 'USD'), ('Euros', 'EUR')) AS seed WHERE NOT EXISTS (SELECT 1 FROM "RuleOrder" WHERE "Reference" = 'Dollars');
INSERT INTO "RulePriceList" ("Name", "CurrencyCode", "CustomerGroup", "ValidFrom", "ValidTo")
    SELECT * FROM (VALUES ('Dollars', 'USD', NULL, DATE '2020-01-01', NULL::date), ('Old dollars', 'USD', NULL, DATE '2001-01-01', DATE '2001-12-31'), ('Trade dollars', 'USD', 'trade', DATE '2020-01-01', NULL)) AS seed
    WHERE NOT EXISTS (SELECT 1 FROM "RulePriceList");
INSERT INTO "RulePrice" ("RulePriceListId", "RuleProductId", "MinQuantity", "UnitPrice", "MinimumOrderQuantity", "OrderMultiple")
    SELECT l."RulePriceListId", p."RuleProductId", v.step_break, v.price, v.low, v.step
    FROM (VALUES ('Dollars', 'Wire', 1, 5.00, 500::numeric, 500::numeric), ('Dollars', 'Plain', 1, 2.00, NULL, NULL), ('Dollars', 'Plain', 100, 1.50, 20, 20), ('Old dollars', 'Bolt', 1, 1.00, 1000, 1000),
                 ('Trade dollars', 'Nut', 1, 1.00, 900, NULL), ('Dollars', 'Nut', 1, 1.00, NULL, NULL)) AS v(list, product, step_break, price, low, step)
    INNER JOIN "RulePriceList" l ON l."Name" = v.list INNER JOIN "RuleProduct" p ON p."Name" = v.product
    WHERE NOT EXISTS (SELECT 1 FROM "RulePrice");
