ALTER TABLE progress ADD COLUMN lunar_nights INTEGER NOT NULL DEFAULT 0 CHECK(lunar_nights >= 0);
PRAGMA user_version=7;
