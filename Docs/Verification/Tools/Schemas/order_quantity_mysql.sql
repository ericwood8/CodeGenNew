-- The tables of order_quantity_run.py for MySQL in snake case (generated with NamingStyle=Pascal): OrderQuantityTables=RuleOrderLine,RuleCartItem with PriceListTables=RulePrice (see order_quantity_run.py). Can be run again.
-- MYSQL_PWD=... mysql -h 127.0.0.1 -u <login> <database> < order_quantity_mysql.sql
CREATE TABLE IF NOT EXISTS rule_product (
    rule_product_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(60) NOT NULL,
    minimum_order_quantity DECIMAL(12,3) NULL,
    order_multiple DECIMAL(12,3) NULL
);
CREATE TABLE IF NOT EXISTS rule_order (
    rule_order_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    reference VARCHAR(30) NOT NULL
);
CREATE TABLE IF NOT EXISTS rule_order_line (
    rule_order_line_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    rule_order_id INT NOT NULL,
    rule_product_id INT NOT NULL,
    quantity INT NOT NULL,
    notes VARCHAR(100) NULL,
    CONSTRAINT fk_rule_order_line_order FOREIGN KEY (rule_order_id) REFERENCES rule_order (rule_order_id),
    CONSTRAINT fk_rule_order_line_product FOREIGN KEY (rule_product_id) REFERENCES rule_product (rule_product_id)
);
CREATE TABLE IF NOT EXISTS rule_cart_item (
    rule_cart_item_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    rule_product_id INT NULL,
    quantity DECIMAL(12,3) NULL,
    notes VARCHAR(100) NULL,
    CONSTRAINT fk_rule_cart_item_product FOREIGN KEY (rule_product_id) REFERENCES rule_product (rule_product_id)
);
INSERT INTO rule_product (name, minimum_order_quantity, order_multiple)
    SELECT * FROM (SELECT 'Wire' AS name, 250 AS low, 250 AS step UNION ALL SELECT 'Bolt', 10, 4 UNION ALL SELECT 'Conduit', NULL, 2.5 UNION ALL SELECT 'Nut', 5, NULL UNION ALL SELECT 'Plain', NULL, NULL) AS seed
    WHERE NOT EXISTS (SELECT 1 FROM (SELECT 1 FROM rule_product) AS held);
INSERT INTO rule_order (reference) SELECT seed.reference FROM (SELECT 'A1' AS reference) AS seed WHERE NOT EXISTS (SELECT 1 FROM (SELECT 1 FROM rule_order) AS held);
-- price rows with a rule of their own, and the currency of an order or a cart line (the two columns are added once: MySQL has no ADD COLUMN IF NOT EXISTS)
SET @add = (SELECT IF(COUNT(*) = 0, 'ALTER TABLE rule_order ADD COLUMN currency_code CHAR(3) NULL', 'DO 0') FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'rule_order' AND column_name = 'currency_code');
PREPARE adding FROM @add; EXECUTE adding; DEALLOCATE PREPARE adding;
SET @add = (SELECT IF(COUNT(*) = 0, 'ALTER TABLE rule_cart_item ADD COLUMN currency_code CHAR(3) NULL', 'DO 0') FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'rule_cart_item' AND column_name = 'currency_code');
PREPARE adding FROM @add; EXECUTE adding; DEALLOCATE PREPARE adding;
CREATE TABLE IF NOT EXISTS rule_price_list (
    rule_price_list_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(60) NOT NULL,
    currency_code CHAR(3) NOT NULL,
    customer_group VARCHAR(20) NULL,
    valid_from DATE NOT NULL,
    valid_to DATE NULL
);
CREATE TABLE IF NOT EXISTS rule_price (
    rule_price_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    rule_price_list_id INT NOT NULL,
    rule_product_id INT NOT NULL,
    min_quantity INT NOT NULL,
    unit_price DECIMAL(12,2) NOT NULL,
    minimum_order_quantity DECIMAL(12,3) NULL,
    order_multiple DECIMAL(12,3) NULL,
    CONSTRAINT fk_rule_price_list FOREIGN KEY (rule_price_list_id) REFERENCES rule_price_list (rule_price_list_id),
    CONSTRAINT fk_rule_price_product FOREIGN KEY (rule_product_id) REFERENCES rule_product (rule_product_id)
);
INSERT INTO rule_order (reference, currency_code)
    SELECT seed.reference, seed.code FROM (SELECT 'Dollars' AS reference, 'USD' AS code UNION ALL SELECT 'Euros', 'EUR') AS seed
    WHERE NOT EXISTS (SELECT 1 FROM (SELECT 1 FROM rule_order WHERE reference = 'Dollars') AS held);
INSERT INTO rule_price_list (name, currency_code, customer_group, valid_from, valid_to)
    SELECT * FROM (SELECT 'Dollars' AS n, 'USD' AS c, NULL AS g, '2020-01-01' AS f, NULL AS t UNION ALL SELECT 'Old dollars', 'USD', NULL, '2001-01-01', '2001-12-31' UNION ALL SELECT 'Trade dollars', 'USD', 'trade', '2020-01-01', NULL) AS seed
    WHERE NOT EXISTS (SELECT 1 FROM (SELECT 1 FROM rule_price_list) AS held);
INSERT INTO rule_price (rule_price_list_id, rule_product_id, min_quantity, unit_price, minimum_order_quantity, order_multiple)
    SELECT l.rule_price_list_id, p.rule_product_id, v.step_break, v.price, v.low, v.step
    FROM (SELECT 'Dollars' AS list, 'Wire' AS product, 1 AS step_break, 5.00 AS price, 500 AS low, 500 AS step UNION ALL SELECT 'Dollars', 'Plain', 1, 2.00, NULL, NULL UNION ALL SELECT 'Dollars', 'Plain', 100, 1.50, 20, 20
          UNION ALL SELECT 'Old dollars', 'Bolt', 1, 1.00, 1000, 1000 UNION ALL SELECT 'Trade dollars', 'Nut', 1, 1.00, 900, NULL UNION ALL SELECT 'Dollars', 'Nut', 1, 1.00, NULL, NULL) AS v
    INNER JOIN rule_price_list l ON l.name = v.list INNER JOIN rule_product p ON p.name = v.product
    WHERE NOT EXISTS (SELECT 1 FROM (SELECT 1 FROM rule_price) AS held);
