CREATE TABLE Cargo (
    CargoId INTEGER PRIMARY KEY AUTOINCREMENT,
    Label VARCHAR(40) NOT NULL,
    StorageTempMinC DECIMAL(5,1) NULL,
    Note VARCHAR(40) NULL,
    StorageTempMaxC DECIMAL(5,1) NULL,
    SpeedMax INTEGER NULL,
    SpeedMin INTEGER NULL,
    MinFico INTEGER NULL,
    MaxFico INTEGER NULL,
    MinimumMargin DECIMAL(9,2) NULL,
    MaximumDiscount DECIMAL(9,2) NULL,
    ValidFrom DATETIME NULL,
    ValidTo DATETIME NULL
);
