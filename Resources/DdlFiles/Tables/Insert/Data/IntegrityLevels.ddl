INSERT INTO
    IntegrityLevels
SELECT
    NULL, 'High'
WHERE NOT EXISTS (SELECT 1 FROM IntegrityLevels WHERE IntegrityLevel = 'High');

INSERT INTO
    IntegrityLevels
SELECT
    NULL, 'Moderate'
WHERE NOT EXISTS (SELECT 1 FROM IntegrityLevels WHERE IntegrityLevel = 'Moderate');

INSERT INTO
    IntegrityLevels
SELECT
    NULL, 'Low'
WHERE NOT EXISTS (SELECT 1 FROM IntegrityLevels WHERE IntegrityLevel = 'Low');
