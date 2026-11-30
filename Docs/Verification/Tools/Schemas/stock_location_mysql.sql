-- The tables of stock_location.sql for MySQL in snake case (generate with NamingStyle=Pascal and OnlyTables=stock_item,stock_warehouse,stock_location,stock_lot,item_location_stock,location_stock_ledger,location_stock_reservation).
-- stock_item is shared with stock_mysql.sql.      MYSQL_PWD=... mysql -h 127.0.0.1 -u <login> <database> < stock_location_mysql.sql      Can be run again.
CREATE TABLE IF NOT EXISTS stock_item (
    stock_item_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(60) NOT NULL
);
CREATE TABLE IF NOT EXISTS stock_warehouse (
    stock_warehouse_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(60) NOT NULL
);
CREATE TABLE IF NOT EXISTS stock_location (
    stock_location_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    stock_warehouse_id INT NOT NULL,
    code VARCHAR(20) NOT NULL,
    parent_stock_location_id INT NULL,
    name VARCHAR(80) NOT NULL,
    latitude DECIMAL(9,6) NULL,
    longitude DECIMAL(9,6) NULL,
    UNIQUE KEY uq_stock_location_code (stock_warehouse_id, code),
    CONSTRAINT fk_stock_location_warehouse FOREIGN KEY (stock_warehouse_id) REFERENCES stock_warehouse (stock_warehouse_id),
    CONSTRAINT fk_stock_location_parent FOREIGN KEY (parent_stock_location_id) REFERENCES stock_location (stock_location_id),
    CONSTRAINT ck_stock_location_latitude CHECK (latitude BETWEEN -90 AND 90),
    CONSTRAINT ck_stock_location_longitude CHECK (longitude BETWEEN -180 AND 180)
);
CREATE TABLE IF NOT EXISTS stock_lot (
    stock_lot_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    item_id INT NOT NULL,
    lot_number VARCHAR(40) NOT NULL,
    UNIQUE KEY uq_stock_lot (item_id, lot_number),
    CONSTRAINT fk_stock_lot_item FOREIGN KEY (item_id) REFERENCES stock_item (stock_item_id)
);
CREATE TABLE IF NOT EXISTS item_location_stock (
    item_location_stock_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    item_id INT NOT NULL,
    stock_location_id INT NOT NULL,
    on_hand INT NOT NULL DEFAULT 0,
    reserved INT NOT NULL DEFAULT 0,
    min_quantity INT NOT NULL DEFAULT 0,
    max_quantity INT NULL,
    reorder_quantity INT NOT NULL DEFAULT 0,
    lead_time_days INT NULL,
    UNIQUE KEY uq_item_location_stock (item_id, stock_location_id),
    CONSTRAINT fk_item_location_stock_item FOREIGN KEY (item_id) REFERENCES stock_item (stock_item_id),
    CONSTRAINT fk_item_location_stock_location FOREIGN KEY (stock_location_id) REFERENCES stock_location (stock_location_id),
    CONSTRAINT ck_item_location_stock_available CHECK (on_hand - reserved >= 0),
    CONSTRAINT ck_item_location_stock_range CHECK (max_quantity IS NULL OR max_quantity >= min_quantity)
);
CREATE TABLE IF NOT EXISTS location_stock_ledger (
    location_stock_ledger_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    item_id INT NOT NULL,
    stock_location_id INT NOT NULL,
    lot_id INT NULL,
    kind VARCHAR(12) NOT NULL,
    quantity INT NOT NULL,
    transfer_group VARCHAR(36) NULL,
    reference VARCHAR(60) NULL,
    occurred_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_location_stock_ledger_item FOREIGN KEY (item_id) REFERENCES stock_item (stock_item_id),
    CONSTRAINT fk_location_stock_ledger_location FOREIGN KEY (stock_location_id) REFERENCES stock_location (stock_location_id),
    CONSTRAINT fk_location_stock_ledger_lot FOREIGN KEY (lot_id) REFERENCES stock_lot (stock_lot_id),
    CONSTRAINT ck_location_stock_ledger_kind CHECK (kind IN ('receipt', 'sale', 'return', 'adjustment', 'reservation', 'release', 'transfer-out', 'transfer-in'))
);
CREATE TABLE IF NOT EXISTS location_stock_reservation (
    location_stock_reservation_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    item_id INT NOT NULL,
    stock_location_id INT NOT NULL,
    quantity INT NOT NULL,
    status VARCHAR(10) NOT NULL DEFAULT 'held',
    reference VARCHAR(60) NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_on DATETIME NOT NULL,
    resolved_on DATETIME NULL,
    CONSTRAINT fk_location_stock_reservation_item FOREIGN KEY (item_id) REFERENCES stock_item (stock_item_id),
    CONSTRAINT fk_location_stock_reservation_location FOREIGN KEY (stock_location_id) REFERENCES stock_location (stock_location_id),
    CONSTRAINT ck_location_stock_reservation_quantity CHECK (quantity > 0),
    CONSTRAINT ck_location_stock_reservation_status CHECK (status IN ('held', 'committed', 'released', 'expired'))
);
