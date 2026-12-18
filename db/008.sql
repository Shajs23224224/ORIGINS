ALTER TABLE progress ADD COLUMN genetic_quality INTEGER NOT NULL DEFAULT 1 CHECK(genetic_quality BETWEEN 0 AND 6);
PRAGMA user_version=8;
