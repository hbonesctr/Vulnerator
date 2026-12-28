CREATE TABLE IF NOT EXISTS SecurityAssessmentProcedures (
    SecurityAssessmentProcedure_ID INTEGER PRIMARY KEY,
    Background NVARCHAR (4000),
    Scope NVARCHAR (4000) NOT NULL,
    TestConfiguration NVARCHAR (2000) NOT NULL,
    LogisticsSupport NVARCHAR (1000) NOT NULL,
    Security NVARCHAR (1000) NOT NULL
);