-- Products with a smallest order quantity and a multiple, price rows that can state a rule of their own, and two line tables (whole and decimal quantities), for
-- OrderQuantityTables=RuleOrderLine,RuleCartItem and PriceListTables=RulePrice:RulePriceListId:RuleProductId:MinQuantity:UnitPrice:RulePriceList:CurrencyCode:ValidFrom:ValidTo:CustomerGroup
CREATE TABLE RuleProduct (
    RuleProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    MinimumOrderQuantity DECIMAL(12,3) NULL,
    OrderMultiple DECIMAL(12,3) NULL
);
CREATE TABLE RulePriceList (
    RulePriceListId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    CurrencyCode CHAR(3) NOT NULL,
    CustomerGroup VARCHAR(20) NULL,
    ValidFrom DATE NOT NULL,
    ValidTo DATE NULL
);
CREATE TABLE RulePrice (
    RulePriceId INTEGER PRIMARY KEY AUTOINCREMENT,
    RulePriceListId INTEGER NOT NULL REFERENCES RulePriceList (RulePriceListId),
    RuleProductId INTEGER NOT NULL REFERENCES RuleProduct (RuleProductId),
    MinQuantity INTEGER NOT NULL,
    UnitPrice DECIMAL(12,2) NOT NULL,
    MinimumOrderQuantity DECIMAL(12,3) NULL,
    OrderMultiple DECIMAL(12,3) NULL
);
CREATE TABLE RuleOrder (
    RuleOrderId INTEGER PRIMARY KEY AUTOINCREMENT,
    Reference VARCHAR(30) NOT NULL,
    CurrencyCode CHAR(3) NULL
);
CREATE TABLE RuleOrderLine (
    RuleOrderLineId INTEGER PRIMARY KEY AUTOINCREMENT,
    RuleOrderId INTEGER NOT NULL REFERENCES RuleOrder (RuleOrderId),
    RuleProductId INTEGER NOT NULL REFERENCES RuleProduct (RuleProductId),
    Quantity INTEGER NOT NULL,
    Notes VARCHAR(100) NULL
);
CREATE TABLE RuleCartItem (
    RuleCartItemId INTEGER PRIMARY KEY AUTOINCREMENT,
    RuleProductId INTEGER NULL REFERENCES RuleProduct (RuleProductId),
    Quantity DECIMAL(12,3) NULL,
    CurrencyCode CHAR(3) NULL,
    Notes VARCHAR(100) NULL
);
INSERT INTO RuleProduct (Name, MinimumOrderQuantity, OrderMultiple) VALUES ('Wire', 250, 250), ('Bolt', 10, 4), ('Conduit', NULL, 2.5), ('Nut', 5, NULL), ('Plain', NULL, NULL);
INSERT INTO RuleOrder (Reference) VALUES ('A1');
INSERT INTO RuleOrder (Reference, CurrencyCode) VALUES ('Dollars', 'USD'), ('Euros', 'EUR');
-- of these only the open USD list with no group counts: the expired one, the group's one and the break without a rule do not
INSERT INTO RulePriceList (Name, CurrencyCode, CustomerGroup, ValidFrom, ValidTo) VALUES ('Dollars', 'USD', NULL, '2020-01-01', NULL), ('Old dollars', 'USD', NULL, '2001-01-01', '2001-12-31'), ('Trade dollars', 'USD', 'trade', '2020-01-01', NULL);
INSERT INTO RulePrice (RulePriceListId, RuleProductId, MinQuantity, UnitPrice, MinimumOrderQuantity, OrderMultiple) VALUES
    (1, 1, 1, 5.00, 500, 500), (1, 5, 1, 2.00, NULL, NULL), (1, 5, 100, 1.50, 20, 20), (2, 2, 1, 1.00, 1000, 1000), (3, 4, 1, 1.00, 900, NULL), (1, 4, 1, 1.00, NULL, NULL);
