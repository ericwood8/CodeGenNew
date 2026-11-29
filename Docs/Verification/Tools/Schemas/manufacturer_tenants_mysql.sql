-- The tenant-limited tables of manufacturer_tenant_run.py for MySQL in snake case (generated with NamingStyle=Pascal): TenantTable=MakerTenant, TenantColumn=MakerTenantId, ManufacturerNumberTables=TenantProduct.
-- MYSQL_PWD=... mysql -h 127.0.0.1 -u <login> <database> < manufacturer_tenants_mysql.sql      Can be run again.
CREATE TABLE IF NOT EXISTS maker_tenant (
    maker_tenant_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(60) NOT NULL,
    slug VARCHAR(30) NULL,
    region VARCHAR(30) NULL,
    notes VARCHAR(100) NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE
);
INSERT INTO maker_tenant (name) SELECT seed.name FROM (SELECT 'North' AS name UNION ALL SELECT 'South') AS seed WHERE NOT EXISTS (SELECT 1 FROM (SELECT 1 FROM maker_tenant) AS held);
CREATE TABLE IF NOT EXISTS tenant_product (
    tenant_product_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    maker_tenant_id INT NOT NULL,
    manufacturer_code VARCHAR(10) NOT NULL,
    catalog_number VARCHAR(40) NOT NULL,
    description VARCHAR(200) NOT NULL,
    item_number VARCHAR(30) NULL,
    upc VARCHAR(14) NULL,
    alternate_part_number VARCHAR(40) NULL,
    CONSTRAINT fk_tenant_product_tenant FOREIGN KEY (maker_tenant_id) REFERENCES maker_tenant (maker_tenant_id),
    CONSTRAINT ux_tenant_product_pair UNIQUE (maker_tenant_id, manufacturer_code, catalog_number)
);
CREATE TABLE IF NOT EXISTS tenant_product_number (
    tenant_product_number_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    maker_tenant_id INT NOT NULL,
    tenant_product_id INT NOT NULL,
    number_type VARCHAR(20) NOT NULL,
    number_value VARCHAR(40) NOT NULL,
    notes VARCHAR(100) NULL,
    CONSTRAINT fk_tenant_product_number_tenant FOREIGN KEY (maker_tenant_id) REFERENCES maker_tenant (maker_tenant_id),
    CONSTRAINT fk_tenant_product_number_product FOREIGN KEY (tenant_product_id) REFERENCES tenant_product (tenant_product_id)
);
