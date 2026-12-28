INSERT INTO
    AvailabilityLevels
SELECT
    NULL, 'High'
WHERE NOT EXISTS (SELECT 1 FROM AvailabilityLevels WHERE AvailabilityLevel = 'High');

INSERT INTO
    AvailabilityLevels
SELECT
    NULL, 'Moderate'
WHERE NOT EXISTS (SELECT 1 FROM AvailabilityLevels WHERE AvailabilityLevel = 'Moderate');

INSERT INTO
    AvailabilityLevels
SELECT
    NULL, 'Low'
WHERE NOT EXISTS (SELECT 1 FROM AvailabilityLevels WHERE AvailabilityLevel = 'Low');
