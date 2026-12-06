-- SQLite. Branches with their address, hours, phone, email and map link, and a table of support messages, for BranchTables=Branch and SupportMessageTable=SupportMessage
CREATE TABLE Branch (
    BranchId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    Address VARCHAR(120) NULL,
    Hours VARCHAR(80) NULL,
    Phone VARCHAR(30) NULL,
    Email VARCHAR(120) NULL,
    MapUrl VARCHAR(200) NULL
);
CREATE TABLE SupportMessage (
    SupportMessageId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(30) NOT NULL,
    Email VARCHAR(60) NOT NULL,
    Subject VARCHAR(20) NULL,
    Message VARCHAR(100) NOT NULL,
    CreatedOn DATETIME NOT NULL
);
INSERT INTO Branch (Name, Address, Hours, Phone, Email, MapUrl) VALUES
    ('Stuart', '2 Dock Rd', 'Mon to Fri 7 to 5', '555-0102', NULL, 'https://maps.example.test/stuart'),
    ('Dallas', '1 Main St', 'Mon to Fri 6 to 6', '555-0100', 'dallas@example.test', 'https://maps.example.test/dallas');
