-- SQLite. Products with a category tree, for SuggestTables=Product and TreeTables=Category:ParentId
CREATE TABLE Category (
    CategoryId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name VARCHAR(60) NOT NULL,
    ParentId INTEGER NULL REFERENCES Category (CategoryId),
    SortOrder INTEGER NOT NULL DEFAULT 0,
    Notes VARCHAR(200) NULL
);
CREATE TABLE Product (
    ProductId INTEGER PRIMARY KEY AUTOINCREMENT,
    CatalogNumber VARCHAR(40) NOT NULL,
    Name VARCHAR(120) NOT NULL,
    Manufacturer VARCHAR(60) NULL,
    PictureUrl VARCHAR(200) NULL,
    CategoryId INTEGER NOT NULL REFERENCES Category (CategoryId)
);

INSERT INTO Category (Name, ParentId) VALUES ('Wire and Cable', NULL), ('Conduit', NULL), ('Wire Connectors', 1), ('Lighting', NULL), ('Cable Ties_100%', 1);

INSERT INTO Product (CatalogNumber, Name, Manufacturer, PictureUrl, CategoryId) VALUES
 ('NM-B-14/2', 'Building Wire NM-B Romex 14-2 AWG Copper', 'Southwire', 'pictures/nm-b-14-2.jpg', 1),
 ('NM-B-12/2', 'Building Wire NM-B Romex 12-2 AWG Copper', 'Southwire', NULL, 1),
 ('EMT-3/4', 'EMT Steel Conduit 3/4 In 10 Ft', 'Allied Tube', 'pictures/emt.jpg', 2),
 ('EMT-1', 'EMT Steel Conduit 1 In 10 Ft', 'Allied Tube', NULL, 2),
 ('WN-22', 'Wire Nut Yellow Pack 100', 'Ideal', NULL, 3),
 ('LED-A19-9', 'LED Lamp A19 9 Watt', 'Sylvania', NULL, 4),
 ('TIE-100', 'Cable Tie 8 In Black', NULL, NULL, 5),
 ('PCT-10', 'Ten percent_off tag 100%', 'Southwire', NULL, 5);
