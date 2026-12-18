-- Reloj exclusivo del vampiro activo. El reloj histórico de v3 incluye otras razas y observación.
ALTER TABLE progress ADD COLUMN blood_clock_ms INTEGER NOT NULL DEFAULT 0 CHECK(blood_clock_ms BETWEEN 0 AND 59999);
ALTER TABLE progress ADD COLUMN visit_blood_ms INTEGER NOT NULL DEFAULT 0 CHECK(visit_blood_ms BETWEEN 0 AND visit_alive_ms);
PRAGMA user_version=4;
