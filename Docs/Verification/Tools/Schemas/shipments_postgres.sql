-- Parcel orders with lines and their shipments (ShipmentTables=Parcel:ParcelItem), made afresh: live_shipment_run.py applies this before each stack.
CREATE SCHEMA IF NOT EXISTS shipping;
DROP TABLE IF EXISTS shipping."ParcelItem";
DROP TABLE IF EXISTS shipping."Parcel";
DROP TABLE IF EXISTS shipping."ParcelOrderLine";
DROP TABLE IF EXISTS shipping."ParcelOrder";
CREATE TABLE shipping."ParcelOrder" (
    "ParcelOrderId" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "CustomerName" VARCHAR(60) NOT NULL,
    "Status" VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK ("Status" IN ('draft', 'placed', 'part-shipped', 'shipped', 'cancelled')),
    "PlacedOn" TIMESTAMP NULL,
    "Notes" VARCHAR(200) NULL
);
CREATE TABLE shipping."ParcelOrderLine" (
    "ParcelOrderLineId" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ParcelOrderId" INT NOT NULL,
    "ItemNumber" VARCHAR(30) NOT NULL,
    "Description" VARCHAR(60) NOT NULL,
    "Quantity" INT NOT NULL CHECK ("Quantity" > 0),
    FOREIGN KEY ("ParcelOrderId") REFERENCES shipping."ParcelOrder" ("ParcelOrderId")
);
CREATE TABLE shipping."Parcel" (
    "ParcelId" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ParcelOrderId" INT NOT NULL,
    "Carrier" VARCHAR(40) NOT NULL,
    "TrackingNumber" VARCHAR(80) NULL,
    "ShippedOn" TIMESTAMP NULL,
    "Status" VARCHAR(12) NOT NULL DEFAULT 'packing' CHECK ("Status" IN ('packing', 'shipped', 'delivered', 'returned')),
    FOREIGN KEY ("ParcelOrderId") REFERENCES shipping."ParcelOrder" ("ParcelOrderId")
);
CREATE TABLE shipping."ParcelItem" (
    "ParcelItemId" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ParcelId" INT NOT NULL,
    "ParcelOrderLineId" INT NOT NULL,
    "Quantity" INT NOT NULL CHECK ("Quantity" > 0),
    "Note" VARCHAR(100) NULL,
    UNIQUE ("ParcelId", "ParcelOrderLineId"),
    FOREIGN KEY ("ParcelId") REFERENCES shipping."Parcel" ("ParcelId"),
    FOREIGN KEY ("ParcelOrderLineId") REFERENCES shipping."ParcelOrderLine" ("ParcelOrderLineId")
);
INSERT INTO shipping."ParcelOrder" ("CustomerName", "Status") VALUES ('Northwind', 'placed'), ('Contoso', 'draft');
INSERT INTO shipping."ParcelOrderLine" ("ParcelOrderId", "ItemNumber", "Description", "Quantity") VALUES (1, 'A-1', 'Anvil', 10), (1, 'B-2', 'Bellows', 4), (2, 'A-1', 'Anvil', 2);
