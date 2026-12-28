CREATE TABLE IF NOT EXISTS GroupsAssetTesting (
    GroupAssetTesting_ID INTEGER PRIMARY KEY,
    Group_ID INTEGER NOT NULL,
    Hardware_ID INTEGER NOT NULL,
    -- 0: the asset has no imported results
    VulnerabilitySource_ID INTEGER NOT NULL,
    IsCompleted NVARCHAR (5) NOT NULL,
    CompletionDate DATETIME,
    UNIQUE (Group_ID, Hardware_ID, VulnerabilitySource_ID) ON CONFLICT IGNORE,
    FOREIGN KEY (Group_ID) REFERENCES Groups(Group_ID),
    FOREIGN KEY (Hardware_ID) REFERENCES Hardware(Hardware_ID)
);