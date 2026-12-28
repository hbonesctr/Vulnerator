CREATE TABLE IF NOT EXISTS GroupsNIST_Controls (
    GroupNIST_Control_ID INTEGER PRIMARY KEY,
    Group_ID INTEGER NOT NULL,
    NIST_Control_ID INTEGER NOT NULL,
    IsSelected NVARCHAR (5) NOT NULL,
    Inheritable NVARCHAR (5),
    IsInherited NVARCHAR (5),
    InheritedFrom NVARCHAR (100),
    ImplementationStatus NVARCHAR (25),
    ImplementationDate DATETIME,
    ImplementationNotes NVARCHAR (2000),
    UNIQUE (Group_ID, NIST_Control_ID) ON CONFLICT IGNORE,
    FOREIGN KEY (Group_ID) REFERENCES Groups(Group_ID),
    FOREIGN KEY (NIST_Control_ID) REFERENCES NIST_Controls(NIST_Control_ID)
);