-- The tables of manufacturer_numbers.sql for MySQL in snake case, for ManufacturerNumberTables=ManufacturerProduct (generate with OnlyTables=ManufacturerProduct,ManufacturerProductNumber).
-- MYSQL_PWD=... mysql -h 127.0.0.1 -u <login> <database> < manufacturer_numbers_mysql.sql      Can be run again.
CREATE TABLE IF NOT EXISTS manufacturer_product (
    manufacturer_product_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    manufacturer_code VARCHAR(10) NOT NULL,
    catalog_number VARCHAR(40) NOT NULL,
    description VARCHAR(200) NOT NULL,
    item_number VARCHAR(30) NULL,
    upc VARCHAR(14) NULL,
    alternate_part_number VARCHAR(40) NULL,
    CONSTRAINT ux_manufacturer_product_pair UNIQUE (manufacturer_code, catalog_number)
);
CREATE TABLE IF NOT EXISTS manufacturer_product_number (
    manufacturer_product_number_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    manufacturer_product_id INT NOT NULL,
    number_type VARCHAR(20) NOT NULL,
    number_value VARCHAR(40) NOT NULL,
    notes VARCHAR(100) NULL,
    CONSTRAINT fk_manufacturer_product_number_product FOREIGN KEY (manufacturer_product_id) REFERENCES manufacturer_product (manufacturer_product_id)
);
