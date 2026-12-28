CREATE TABLE IF NOT EXISTS CciImplementationGuidance (
    CCI_Number             NVARCHAR (25) PRIMARY KEY,
    ImplementationGuidance TEXT NOT NULL,
    ImportedOn             DATETIME
);
