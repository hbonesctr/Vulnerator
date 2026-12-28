INSERT INTO
    ConfidentialityLevels
SELECT
    NULL, 'High'
WHERE NOT EXISTS (SELECT 1 FROM ConfidentialityLevels WHERE ConfidentialityLevel = 'High');

INSERT INTO
    ConfidentialityLevels
SELECT
    NULL, 'Moderate'
WHERE NOT EXISTS (SELECT 1 FROM ConfidentialityLevels WHERE ConfidentialityLevel = 'Moderate');

INSERT INTO
    ConfidentialityLevels
SELECT
    NULL, 'Low'
WHERE NOT EXISTS (SELECT 1 FROM ConfidentialityLevels WHERE ConfidentialityLevel = 'Low');
