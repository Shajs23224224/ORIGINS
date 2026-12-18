-- Contadores de Vampiro Primordial: sin atribuir progreso histórico.
ALTER TABLE progress ADD COLUMN absorbed_hp INTEGER NOT NULL DEFAULT 0 CHECK(absorbed_hp >= 0);
ALTER TABLE progress ADD COLUMN blood_moons INTEGER NOT NULL DEFAULT 0 CHECK(blood_moons BETWEEN 0 AND 2147483647);
PRAGMA user_version=6;
