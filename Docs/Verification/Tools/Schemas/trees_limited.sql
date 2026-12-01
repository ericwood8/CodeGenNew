-- Trees limited to a tenant (Section) and to an owner (Note), for TenantTable=Tenant, TenantMembership=EmployeeTenant:EmployeeId:TenantId:Role, UserTable=Employee,
-- OwnedTables=Note and TreeTables=Section,Note:ParentNoteId (with ApiAuth)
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

CREATE TABLE Section (
    SectionId INTEGER PRIMARY KEY AUTOINCREMENT,
    TenantId INTEGER NOT NULL REFERENCES Tenant (TenantId),
    Name VARCHAR(80) NOT NULL,
    Code VARCHAR(20) NULL,
    Notes VARCHAR(200) NULL,
    ParentSectionId INTEGER NULL REFERENCES Section (SectionId)
);

CREATE TABLE Note (
    NoteId INTEGER PRIMARY KEY AUTOINCREMENT,
    EmployeeId INTEGER NOT NULL REFERENCES Employee (EmployeeId),
    Title VARCHAR(80) NOT NULL,
    Body VARCHAR(200) NULL,
    Pinned BOOLEAN NOT NULL DEFAULT 0,
    ParentNoteId INTEGER NULL REFERENCES Note (NoteId)
);

INSERT INTO Tenant (Name, Slug, IsActive, CreatedOn) VALUES
    ('Northwind Traders', 'northwind', 1, '2026-01-05 09:00:00'), ('Contoso Services', 'contoso', 1, '2026-02-10 09:00:00'), ('Fabrikam Retired', 'fabrikam', 0, '2025-03-01 09:00:00');
INSERT INTO Employee (FullName, Login, IsManager, IsAdministrator) VALUES ('Ada Lovelace', 'ada', 1, 0), ('Grace Hopper', 'grace', 0, 0), ('Pat Platform', 'pat', 0, 1);
INSERT INTO EmployeeTenant (EmployeeId, TenantId, Role) VALUES (1, 1, 'Administrator'), (1, 2, 'Employee'), (2, 2, 'Administrator');
INSERT INTO Section (TenantId, Name, ParentSectionId) VALUES (1, 'North root', NULL), (1, 'North leaf', 1), (2, 'Contoso root', NULL);
INSERT INTO Note (EmployeeId, Title, ParentNoteId) VALUES (1, 'Ada root', NULL), (1, 'Ada leaf', 1), (2, 'Grace root', NULL);
