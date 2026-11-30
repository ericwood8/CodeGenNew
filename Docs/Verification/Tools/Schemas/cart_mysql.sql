-- The tables of cart_run.py for MySQL in snake case (generated with NamingStyle=Pascal; see cart_run.py). Dropped and made again on every run.
-- MYSQL_PWD=... mysql -h 127.0.0.1 -u <login> <database> < cart_mysql.sql
DROP TABLE IF EXISTS shop_cart_item_archive;
DROP TABLE IF EXISTS shop_cart_archive;
DROP TABLE IF EXISTS shop_stock_reservation;
DROP TABLE IF EXISTS shop_stock_ledger;
DROP TABLE IF EXISTS shop_stock_level;
DROP TABLE IF EXISTS shop_list_item;
DROP TABLE IF EXISTS shop_list;
DROP TABLE IF EXISTS shop_cart_item;
DROP TABLE IF EXISTS shop_cart;
DROP TABLE IF EXISTS shop_order_line;
DROP TABLE IF EXISTS shop_order;
DROP TABLE IF EXISTS shop_price;
DROP TABLE IF EXISTS shop_price_list;
DROP TABLE IF EXISTS shop_product;
DROP TABLE IF EXISTS shop_buyer;
CREATE TABLE shop_buyer (
    shop_buyer_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(60) NOT NULL
);
CREATE TABLE shop_product (
    shop_product_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    item_number VARCHAR(30) NOT NULL,
    upc VARCHAR(30) NULL,
    description VARCHAR(60) NOT NULL,
    list_price DECIMAL(12,2) NULL,
    minimum_order_quantity INT NULL,
    order_multiple INT NULL
);
CREATE TABLE shop_price_list (
    shop_price_list_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(60) NOT NULL,
    currency_code CHAR(3) NOT NULL,
    valid_from DATE NOT NULL,
    valid_to DATE NULL
);
CREATE TABLE shop_price (
    shop_price_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_price_list_id INT NOT NULL,
    shop_product_id INT NOT NULL,
    min_quantity INT NOT NULL,
    unit_price DECIMAL(12,2) NOT NULL,
    FOREIGN KEY (shop_price_list_id) REFERENCES shop_price_list (shop_price_list_id),
    FOREIGN KEY (shop_product_id) REFERENCES shop_product (shop_product_id)
);
CREATE TABLE shop_order (
    shop_order_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_buyer_id INT NOT NULL,
    status VARCHAR(12) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'placed', 'shipped', 'cancelled')),
    currency_code CHAR(3) NOT NULL DEFAULT 'USD',
    placed_on DATETIME NULL,
    total DECIMAL(12,2) NOT NULL DEFAULT 0,
    FOREIGN KEY (shop_buyer_id) REFERENCES shop_buyer (shop_buyer_id)
);
CREATE TABLE shop_order_line (
    shop_order_line_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_order_id INT NOT NULL,
    shop_product_id INT NOT NULL,
    item_number VARCHAR(30) NOT NULL,
    description VARCHAR(60) NOT NULL,
    quantity INT NOT NULL,
    unit_price DECIMAL(12,2) NOT NULL,
    FOREIGN KEY (shop_order_id) REFERENCES shop_order (shop_order_id),
    FOREIGN KEY (shop_product_id) REFERENCES shop_product (shop_product_id)
);
CREATE TABLE shop_cart (
    shop_cart_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_buyer_id INT NULL,
    session_key VARCHAR(64) NULL,
    currency_code CHAR(3) NOT NULL DEFAULT 'USD',
    status VARCHAR(12) NOT NULL DEFAULT 'open',
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    last_touched_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    shop_order_id INT NULL,
    FOREIGN KEY (shop_buyer_id) REFERENCES shop_buyer (shop_buyer_id),
    FOREIGN KEY (shop_order_id) REFERENCES shop_order (shop_order_id)
);
CREATE TABLE shop_cart_item (
    shop_cart_item_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_cart_id INT NOT NULL,
    shop_product_id INT NOT NULL,
    quantity INT NOT NULL,
    unit_price DECIMAL(12,2) NOT NULL,
    added_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (shop_cart_id, shop_product_id),
    FOREIGN KEY (shop_cart_id) REFERENCES shop_cart (shop_cart_id),
    FOREIGN KEY (shop_product_id) REFERENCES shop_product (shop_product_id)
);
CREATE TABLE shop_stock_level (
    shop_stock_level_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_product_id INT NOT NULL UNIQUE,
    on_hand INT NOT NULL DEFAULT 0,
    reserved INT NOT NULL DEFAULT 0,
    reorder_level INT NOT NULL DEFAULT 0,
    FOREIGN KEY (shop_product_id) REFERENCES shop_product (shop_product_id)
);
CREATE TABLE shop_stock_ledger (
    shop_stock_ledger_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_product_id INT NOT NULL,
    kind VARCHAR(12) NOT NULL,
    quantity INT NOT NULL,
    occurred_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    reference VARCHAR(60) NULL,
    expires_on DATETIME NULL,
    FOREIGN KEY (shop_product_id) REFERENCES shop_product (shop_product_id)
);
CREATE TABLE shop_stock_reservation (
    shop_stock_reservation_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_product_id INT NOT NULL,
    quantity INT NOT NULL,
    status VARCHAR(10) NOT NULL DEFAULT 'held',
    reference VARCHAR(60) NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_on DATETIME NOT NULL,
    resolved_on DATETIME NULL,
    FOREIGN KEY (shop_product_id) REFERENCES shop_product (shop_product_id)
);
CREATE TABLE shop_cart_archive (
    shop_cart_id INT NOT NULL PRIMARY KEY,
    shop_buyer_id INT NULL,
    session_key VARCHAR(64) NULL,
    currency_code CHAR(3) NOT NULL,
    status VARCHAR(12) NOT NULL,
    created_on DATETIME NOT NULL,
    last_touched_on DATETIME NOT NULL,
    shop_order_id INT NULL,
    archived_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE shop_cart_item_archive (
    shop_cart_item_id INT NOT NULL PRIMARY KEY,
    shop_cart_id INT NOT NULL,
    shop_product_id INT NOT NULL,
    quantity INT NOT NULL,
    unit_price DECIMAL(12,2) NOT NULL,
    added_on DATETIME NOT NULL,
    archived_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE shop_list (
    shop_list_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_buyer_id INT NOT NULL,
    name VARCHAR(60) NOT NULL,
    FOREIGN KEY (shop_buyer_id) REFERENCES shop_buyer (shop_buyer_id)
);
CREATE TABLE shop_list_item (
    shop_list_item_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_list_id INT NOT NULL,
    shop_product_id INT NOT NULL,
    quantity INT NOT NULL,
    FOREIGN KEY (shop_list_id) REFERENCES shop_list (shop_list_id),
    FOREIGN KEY (shop_product_id) REFERENCES shop_product (shop_product_id)
);

INSERT INTO shop_buyer (name) VALUES ('Ace'), ('Bolt Bros');
INSERT INTO shop_product (item_number, upc, description, list_price, minimum_order_quantity, order_multiple) VALUES
    ('WIRE-1', '111', 'Wire', 2.00, 10, 5), ('BOLT-1', '222', 'Bolt', 0.50, NULL, NULL), ('NUT-x2', NULL, 'Nut', 0.25, NULL, NULL),
    ('NOPRICE', NULL, 'Unpriced', NULL, NULL, NULL), ('TWIN', NULL, 'Twin one', 1.00, NULL, NULL), ('TWIN', NULL, 'Twin two', 1.00, NULL, NULL);
INSERT INTO shop_price_list (name, currency_code, valid_from, valid_to) VALUES ('Dollars', 'USD', '2000-01-01', NULL);
INSERT INTO shop_price (shop_price_list_id, shop_product_id, min_quantity, unit_price) VALUES (1, 2, 1, 0.40), (1, 2, 100, 0.30);
INSERT INTO shop_order (shop_buyer_id) VALUES (1), (2);
INSERT INTO shop_order_line (shop_order_id, shop_product_id, item_number, description, quantity, unit_price) VALUES (1, 1, 'WIRE-1', 'Wire', 20, 1.00), (1, 3, 'NUT-x2', 'Nut', 4, 0.10), (1, 4, 'NOPRICE', 'Unpriced', 1, 9.00), (2, 2, 'BOLT-1', 'Bolt', 1, 1.00);
INSERT INTO shop_list (shop_buyer_id, name) VALUES (1, 'Restock'), (2, 'Theirs');
INSERT INTO shop_list_item (shop_list_id, shop_product_id, quantity) VALUES (1, 2, 100), (1, 3, 8), (2, 1, 10);
