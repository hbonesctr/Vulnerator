CREATE TABLE IF NOT EXISTS Locations (
    Location_ID INTEGER PRIMARY KEY,
    LocationName NVARCHAR (200) NOT NULL,
    StreetAddressOne NVARCHAR (200) NOT NULL,
    StreeAddressTwo NVARCHAR (200) NOT NULL,
    BuildingNumber NVARCHAR (25),
    FloorNumber NVARCHAR (25),
    RoomNumber NVARCHAR (25),
    City NVARCHAR (50),
    State NVARCHAR (25),
    Country NVARCHAR (100) NOT NULL,
    ZipCode NVARCHAR (10),
    APO_FPO NVARCHAR (200),
    OSS_AccreditationDate DATETIME
);