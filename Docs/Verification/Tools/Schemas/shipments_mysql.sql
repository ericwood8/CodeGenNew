-- Parcel orders with lines and their shipments (ShipmentTables=Parcel:ParcelItem), made afresh: live_shipment_run.py applies this before each stack.
DROP TABLE IF EXISTS parcel_item;
DROP TABLE IF EXISTS parcel;
DROP TABLE IF EXISTS parcel_order_line;
DROP TABLE IF EXISTS parcel_order;
CREATE TABLE parcel_order (
    parcel_order_id INT AUTO_INCREMENT PRIMARY KEY,
    customer_name VARCHAR(60) NOT NULL,
    status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'placed', 'part-shipped', 'shipped', 'cancelled')),
    placed_on DATETIME NULL,
    notes VARCHAR(200) NULL
);
CREATE TABLE parcel_order_line (
    parcel_order_line_id INT AUTO_INCREMENT PRIMARY KEY,
    parcel_order_id INT NOT NULL,
    item_number VARCHAR(30) NOT NULL,
    description VARCHAR(60) NOT NULL,
    quantity INT NOT NULL CHECK (quantity > 0),
    FOREIGN KEY (parcel_order_id) REFERENCES parcel_order (parcel_order_id)
);
CREATE TABLE parcel (
    parcel_id INT AUTO_INCREMENT PRIMARY KEY,
    parcel_order_id INT NOT NULL,
    carrier VARCHAR(40) NOT NULL,
    tracking_number VARCHAR(80) NULL,
    shipped_on DATETIME NULL,
    status VARCHAR(12) NOT NULL DEFAULT 'packing' CHECK (status IN ('packing', 'shipped', 'delivered', 'returned')),
    FOREIGN KEY (parcel_order_id) REFERENCES parcel_order (parcel_order_id)
);
CREATE TABLE parcel_item (
    parcel_item_id INT AUTO_INCREMENT PRIMARY KEY,
    parcel_id INT NOT NULL,
    parcel_order_line_id INT NOT NULL,
    quantity INT NOT NULL CHECK (quantity > 0),
    note VARCHAR(100) NULL,
    UNIQUE (parcel_id, parcel_order_line_id),
    FOREIGN KEY (parcel_id) REFERENCES parcel (parcel_id),
    FOREIGN KEY (parcel_order_line_id) REFERENCES parcel_order_line (parcel_order_line_id)
);
INSERT INTO parcel_order (customer_name, status) VALUES ('Northwind', 'placed'), ('Contoso', 'draft');
INSERT INTO parcel_order_line (parcel_order_id, item_number, description, quantity) VALUES (1, 'A-1', 'Anvil', 10), (1, 'B-2', 'Bellows', 4), (2, 'A-1', 'Anvil', 2);
