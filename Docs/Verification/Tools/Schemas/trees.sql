-- Self-referencing trees: an ordinary one (Category), a name and active one (Region) and one with child rows, so its screen is a master-detail (Folder), for
-- TreeTables=Category:ParentCategoryId:3,Region,Folder
CREATE TABLE Category (
    CategoryId INTEGER PRIMARY KEY AUTOINCREMENT, Name VARCHAR(60) NOT NULL, Description VARCHAR(200) NULL, Code VARCHAR(20) NULL, SortOrder INTEGER NOT NULL DEFAULT 0, ParentCategoryId INTEGER NULL REFERENCES Category (CategoryId));
CREATE TABLE Region (RegionId INTEGER PRIMARY KEY AUTOINCREMENT, Name VARCHAR(60) NOT NULL, IsActive BIT NOT NULL DEFAULT 1, Code VARCHAR(10) NULL, Notes VARCHAR(100) NULL, ParentRegionId INTEGER NULL REFERENCES Region (RegionId));
CREATE TABLE Folder (FolderId INTEGER PRIMARY KEY AUTOINCREMENT, Title VARCHAR(60) NOT NULL, Code VARCHAR(20) NULL, Notes VARCHAR(200) NULL, Quota INTEGER NOT NULL DEFAULT 0, ParentFolderId INTEGER NULL REFERENCES Folder (FolderId));
CREATE TABLE FolderFile (FolderFileId INTEGER PRIMARY KEY AUTOINCREMENT, FolderId INTEGER NOT NULL REFERENCES Folder (FolderId), FileName VARCHAR(80) NOT NULL, Size INTEGER NOT NULL DEFAULT 0, Notes VARCHAR(100) NULL, Version INTEGER NOT NULL DEFAULT 1);
INSERT INTO Category (Name, ParentCategoryId) VALUES ('Hardware', NULL), ('Software', NULL), ('Tools', 1), ('Fasteners', 1), ('Hammers', 3);
INSERT INTO Region (Name, ParentRegionId) VALUES ('North', NULL), ('Lakes', 1);
INSERT INTO Folder (Title, ParentFolderId) VALUES ('Root', NULL), ('Reports', 1);
