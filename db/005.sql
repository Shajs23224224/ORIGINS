-- Fase 9: progreso verificado desde la actualización; no inventar bajas históricas.
ALTER TABLE progress ADD COLUMN evolution_branch INTEGER NOT NULL DEFAULT 0 CHECK(evolution_branch BETWEEN 0 AND 5);
ALTER TABLE progress ADD COLUMN kills_total INTEGER NOT NULL DEFAULT 0 CHECK(kills_total BETWEEN 0 AND 1000000);
ALTER TABLE progress ADD COLUMN elite_kills INTEGER NOT NULL DEFAULT 0 CHECK(elite_kills BETWEEN 0 AND kills_total);
ALTER TABLE progress ADD COLUMN boss_kills INTEGER NOT NULL DEFAULT 0 CHECK(boss_kills BETWEEN 0 AND kills_total);
ALTER TABLE progress ADD COLUMN miniboss_kills INTEGER NOT NULL DEFAULT 0 CHECK(miniboss_kills BETWEEN 0 AND kills_total);
ALTER TABLE progress ADD COLUMN mission_flags INTEGER NOT NULL DEFAULT 0 CHECK(mission_flags BETWEEN 0 AND 7);
PRAGMA user_version=5;
