-- One-to-one extensions, for EditableChildren=Customer.CustomerProfile,Employee.EmployeeProfile,Organization.OrganizationProfile with ApiAuth, TenantTable=Tenant,
-- TenantMembership=EmployeeTenant:EmployeeId:TenantId:Role and UserTable=Employee: a plain table, the user table and a tenant-owned table with Name and IsActive, which has an ordinary editable child too and whose extension points at another tenant-owned table
CREATE TABLE Tenant (
    TenantId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(80) NOT NULL,
    Slug VARCHAR(40) NOT NULL UNIQUE,
    IsActive BOOLEAN NOT NULL DEFAULT 1,
    CreatedOn DATETIME NOT NULL
);

CREATE TABLE Employee (
    EmployeeId INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName VARCHAR(40) NOT NULL,
    Login VARCHAR(30) NOT NULL,
    PasswordHash VARCHAR(200) NOT NULL DEFAULT 'x',
    IsManager BOOLEAN NOT NULL DEFAULT 0,
    IsAdministrator BOOLEAN NOT NULL DEFAULT 0
);

CREATE TABLE EmployeeTenant (
    EmployeeTenantId INTEGER PRIMARY KEY AUTOINCREMENT,
    EmployeeId INTEGER NOT NULL REFERENCES Employee (EmployeeId),
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    Role VARCHAR(30) NULL
);

CREATE TABLE EmployeeProfile (
    EmployeeId INTEGER NOT NULL PRIMARY KEY REFERENCES Employee (EmployeeId),
    PreferredLanguage VARCHAR(10) NOT NULL,
    TimeZone VARCHAR(50) NULL,
    EmailNotifications BOOLEAN NOT NULL DEFAULT 1,
    About VARCHAR(500) NULL
);

CREATE TABLE Customer (
    CustomerId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(80) NOT NULL,
    Email VARCHAR(100) NULL,
    City VARCHAR(40) NULL,
    Phone VARCHAR(20) NULL,
    Notes VARCHAR(200) NULL
);

CREATE TABLE CustomerProfile (
    CustomerId INTEGER NOT NULL PRIMARY KEY REFERENCES Customer (CustomerId),
    PreferredLanguage VARCHAR(10) NOT NULL,
    PreferredCurrency CHAR(3) NOT NULL,
    LoyaltyPoints INTEGER NOT NULL DEFAULT 0,
    MarketingOptIn BOOLEAN NOT NULL DEFAULT 0
);

CREATE TABLE Region (
    RegionId INTEGER PRIMARY KEY AUTOINCREMENT,
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    Name VARCHAR(80) NOT NULL,
    Code VARCHAR(20) NULL,
    Notes VARCHAR(200) NULL
);

CREATE TABLE Organization (
    OrganizationId INTEGER PRIMARY KEY AUTOINCREMENT,
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    Name VARCHAR(80) NOT NULL,
    City VARCHAR(40) NULL,
    Phone VARCHAR(20) NULL,
    Notes VARCHAR(200) NULL,
    IsActive BOOLEAN NOT NULL DEFAULT 1
);

CREATE TABLE OrganizationContact (
    OrganizationContactId INTEGER PRIMARY KEY AUTOINCREMENT,
    OrganizationId INTEGER NOT NULL REFERENCES Organization (OrganizationId),
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    RegionId INTEGER NULL REFERENCES Region (RegionId),
    FullName VARCHAR(80) NOT NULL,
    Phone VARCHAR(20) NULL
);

CREATE TABLE OrganizationProfile (
    OrganizationId INTEGER NOT NULL PRIMARY KEY REFERENCES Organization (OrganizationId),
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    RegionId INTEGER NULL REFERENCES Region (RegionId),
    Website VARCHAR(200) NULL,
    Industry VARCHAR(40) NULL,
    EmployeeCount INTEGER NULL
);

INSERT INTO Tenant (Name, Slug, IsActive, CreatedOn) VALUES ('Northwind Traders', 'northwind', 1, '2026-01-05 09:00:00'), ('Contoso Services', 'contoso', 1, '2026-02-10 09:00:00');
INSERT INTO Employee (FullName, Login, IsManager, IsAdministrator) VALUES ('Ada Lovelace', 'ada', 1, 0), ('Grace Hopper', 'grace', 1, 0), ('Pat Platform', 'pat', 0, 1);
INSERT INTO EmployeeTenant (EmployeeId, TenantId, Role) VALUES (1, 1, 'Administrator'), (2, 2, 'Administrator');
INSERT INTO Customer (Name, City) VALUES ('Acme', 'Austin'), ('Globex', 'Boston');
INSERT INTO CustomerProfile (CustomerId, PreferredLanguage, PreferredCurrency, LoyaltyPoints, MarketingOptIn) VALUES (1, 'en', 'USD', 10, 1);
INSERT INTO Region (TenantId, Name) VALUES (1, 'North region'), (2, 'Contoso region');
INSERT INTO Organization (TenantId, Name) VALUES (1, 'North sales'), (2, 'Contoso sales');
