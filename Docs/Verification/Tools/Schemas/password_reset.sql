-- People with an email, a token table for reset codes and a mail queue, for ApiAuth=true, UserTable=Employee, TokenTables=PasswordReset:CodeHash:ExpiresOn:UsedOn, QueueTables=Mail,
-- PasswordResetTable=PasswordReset, PasswordResetEmail=Email and PasswordResetQueue=Mail:ToAddress:Body
CREATE TABLE Employee (
    EmployeeId INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName VARCHAR(40) NOT NULL,
    Login VARCHAR(30) NOT NULL,
    Email VARCHAR(80) NULL,
    PasswordHash VARCHAR(200) NOT NULL DEFAULT 'x',
    IsManager BOOLEAN NOT NULL DEFAULT 0,
    IsAdministrator BOOLEAN NOT NULL DEFAULT 0
);
CREATE TABLE PasswordReset (
    PasswordResetId INTEGER PRIMARY KEY AUTOINCREMENT,
    EmployeeId INTEGER NOT NULL REFERENCES Employee (EmployeeId),
    CodeHash VARCHAR(64) NOT NULL,
    CreatedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ExpiresOn DATETIME NOT NULL,
    UsedOn DATETIME NULL
);
CREATE TABLE Mail (
    MailId INTEGER PRIMARY KEY AUTOINCREMENT,
    ToAddress VARCHAR(120) NOT NULL,
    Body VARCHAR(400) NOT NULL,
    Status VARCHAR(12) NOT NULL DEFAULT 'pending',
    RetryCount INTEGER NOT NULL DEFAULT 0,
    CreatedOn DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ClaimedOn DATETIME NULL,
    ProcessedOn DATETIME NULL,
    LastError VARCHAR(200) NULL
);
INSERT INTO Employee (FullName, Login, Email, IsManager, IsAdministrator) VALUES
    ('Admin Person', 'admin', 'Admin@Example.test', 1, 1),
    ('Ann Electric', 'ann', 'ann@example.test', 0, 0),
    ('Cy Shared', 'cy', 'shared@example.test', 0, 0),
    ('Dee Shared', 'dee', 'shared@example.test', 0, 0),
    ('No Mail', 'nomail', NULL, 0, 0);
