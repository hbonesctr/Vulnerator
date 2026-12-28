INSERT INTO
    Overlays
SELECT
    NULL, 'Classified'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Classified');

INSERT INTO
    Overlays
SELECT
    NULL, 'CDS Access'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'CDS Access');

INSERT INTO
    Overlays
SELECT
    NULL, 'CDS Multilevel'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'CDS Multilevel');

INSERT INTO
    Overlays
SELECT
    NULL, 'CDS Transfer'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'CDS Transfer');

INSERT INTO
    Overlays
SELECT
    NULL, 'Intelligence A'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Intelligence A');

INSERT INTO
    Overlays
SELECT
    NULL, 'Intelligence B'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Intelligence B');

INSERT INTO
    Overlays
SELECT
    NULL, 'Intelligence C'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Intelligence C');

INSERT INTO
    Overlays
SELECT
    NULL, 'NC3'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'NC3');

INSERT INTO
    Overlays
SELECT
    NULL, 'Privacy Low'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Privacy Low');

INSERT INTO
    Overlays
SELECT
    NULL, 'Privacy High'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Privacy High');

INSERT INTO
    Overlays
SELECT
    NULL, 'Privacy Moderate'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Privacy Moderate');

INSERT INTO
    Overlays
SELECT
    NULL, 'Privacy PHI'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Privacy PHI');

INSERT INTO
    Overlays
SELECT
    NULL, 'Space'
WHERE NOT EXISTS (SELECT 1 FROM Overlays WHERE OverlayName = 'Space');
