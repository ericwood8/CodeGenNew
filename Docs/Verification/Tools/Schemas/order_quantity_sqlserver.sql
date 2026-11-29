-- The tables of order_quantity_run.py for SQL Server, in an orderrule schema: OrderQuantityTables=RuleOrderLine,RuleCartItem with PriceListTables=RulePrice (see order_quantity_run.py). Can be run again.
-- sqlcmd -S <server> -d <test database> -E -b -I -i order_quantity_sqlserver.sql
IF SCHEMA_ID('orderrule') IS NULL EXEC('CREATE SCHEMA orderrule');
GO
IF OBJECT_ID('orderrule.RuleProduct', 'U') IS NULL
CREATE TABLE orderrule.RuleProduct (
    RuleProductId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RuleProduct PRIMARY KEY,
    Name VARCHAR(60) NOT NULL,
    MinimumOrderQuantity DECIMAL(12,3) NULL,
    OrderMultiple DECIMAL(12,3) NULL
);
IF OBJECT_ID('orderrule.RuleOrder', 'U') IS NULL
CREATE TABLE orderrule.RuleOrder (
    RuleOrderId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RuleOrder PRIMARY KEY,
    Reference VARCHAR(30) NOT NULL
);
IF OBJECT_ID('orderrule.RuleOrderLine', 'U') IS NULL
CREATE TABLE orderrule.RuleOrderLine (
    RuleOrderLineId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RuleOrderLine PRIMARY KEY,
    RuleOrderId INT NOT NULL CONSTRAINT FK_RuleOrderLine_RuleOrder REFERENCES orderrule.RuleOrder (RuleOrderId),
    RuleProductId INT NOT NULL CONSTRAINT FK_RuleOrderLine_RuleProduct REFERENCES orderrule.RuleProduct (RuleProductId),
    Quantity INT NOT NULL,
    Notes VARCHAR(100) NULL
);
IF OBJECT_ID('orderrule.RuleCartItem', 'U') IS NULL
CREATE TABLE orderrule.RuleCartItem (
    RuleCartItemId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RuleCartItem PRIMARY KEY,
    RuleProductId INT NULL CONSTRAINT FK_RuleCartItem_RuleProduct REFERENCES orderrule.RuleProduct (RuleProductId),
    Quantity DECIMAL(12,3) NULL,
    Notes VARCHAR(100) NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM orderrule.RuleProduct)
    INSERT INTO orderrule.RuleProduct (Name, MinimumOrderQuantity, OrderMultiple) VALUES ('Wire', 250, 250), ('Bolt', 10, 4), ('Conduit', NULL, 2.5), ('Nut', 5, NULL), ('Plain', NULL, NULL);
IF NOT EXISTS (SELECT 1 FROM orderrule.RuleOrder)
    INSERT INTO orderrule.RuleOrder (Reference) VALUES ('A1');
GO
-- price rows with a rule of their own, and the currency of an order or a cart line
IF COL_LENGTH('orderrule.RuleOrder', 'CurrencyCode') IS NULL ALTER TABLE orderrule.RuleOrder ADD CurrencyCode CHAR(3) NULL;
IF COL_LENGTH('orderrule.RuleCartItem', 'CurrencyCode') IS NULL ALTER TABLE orderrule.RuleCartItem ADD CurrencyCode CHAR(3) NULL;
IF OBJECT_ID('orderrule.RulePriceList', 'U') IS NULL
CREATE TABLE orderrule.RulePriceList (
    RulePriceListId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RulePriceList PRIMARY KEY,
    Name VARCHAR(60) NOT NULL,
    CurrencyCode CHAR(3) NOT NULL,
    CustomerGroup VARCHAR(20) NULL,
    ValidFrom DATE NOT NULL,
    ValidTo DATE NULL
);
IF OBJECT_ID('orderrule.RulePrice', 'U') IS NULL
CREATE TABLE orderrule.RulePrice (
    RulePriceId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RulePrice PRIMARY KEY,
    RulePriceListId INT NOT NULL CONSTRAINT FK_RulePrice_RulePriceList REFERENCES orderrule.RulePriceList (RulePriceListId),
    RuleProductId INT NOT NULL CONSTRAINT FK_RulePrice_RuleProduct REFERENCES orderrule.RuleProduct (RuleProductId),
    MinQuantity INT NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    MinimumOrderQuantity DECIMAL(12,3) NULL,
    OrderMultiple DECIMAL(12,3) NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM orderrule.RuleOrder WHERE Reference = 'Dollars')
    INSERT INTO orderrule.RuleOrder (Reference, CurrencyCode) VALUES ('Dollars', 'USD'), ('Euros', 'EUR');
IF NOT EXISTS (SELECT 1 FROM orderrule.RulePriceList)
BEGIN
    INSERT INTO orderrule.RulePriceList (Name, CurrencyCode, CustomerGroup, ValidFrom, ValidTo) VALUES ('Dollars', 'USD', NULL, '2020-01-01', NULL), ('Old dollars', 'USD', NULL, '2001-01-01', '2001-12-31'), ('Trade dollars', 'USD', 'trade', '2020-01-01', NULL);
    INSERT INTO orderrule.RulePrice (RulePriceListId, RuleProductId, MinQuantity, UnitPrice, MinimumOrderQuantity, OrderMultiple)
        SELECT l.RulePriceListId, p.RuleProductId, v.StepBreak, v.Price, v.Low, v.Step
        FROM (VALUES ('Dollars', 'Wire', 1, 5.00, 500, 500), ('Dollars', 'Plain', 1, 2.00, NULL, NULL), ('Dollars', 'Plain', 100, 1.50, 20, 20), ('Old dollars', 'Bolt', 1, 1.00, 1000, 1000),
                     ('Trade dollars', 'Nut', 1, 1.00, 900, NULL), ('Dollars', 'Nut', 1, 1.00, NULL, NULL)) AS v(ListName, Product, StepBreak, Price, Low, Step)
        INNER JOIN orderrule.RulePriceList l ON l.Name = v.ListName INNER JOIN orderrule.RuleProduct p ON p.Name = v.Product;
END
GO
