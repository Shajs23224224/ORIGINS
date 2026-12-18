-- Migración incremental. Requiere esquema 2 validado y transacción del anfitrión.
ALTER TABLE ability ADD COLUMN rank INTEGER NOT NULL DEFAULT 1 CHECK(rank BETWEEN 0 AND 10000);
ALTER TABLE mutation ADD COLUMN digest TEXT CHECK(digest IS NULL OR length(digest)=64);

CREATE TABLE progress(
 account_id INTEGER PRIMARY KEY REFERENCES profile ON DELETE CASCADE,
 registered TEXT CHECK(registered IS NULL OR length(registered)<=128),
 level INTEGER NOT NULL DEFAULT 1 CHECK(level BETWEEN 1 AND 100),
 free_points INTEGER NOT NULL DEFAULT 0 CHECK(free_points BETWEEN 0 AND 1000000),
 determination INTEGER NOT NULL DEFAULT 0 CHECK(determination BETWEEN 0 AND 1000000),
 created_utc INTEGER NOT NULL DEFAULT 0 CHECK(created_utc>=0),
 seen_utc INTEGER NOT NULL DEFAULT 0 CHECK(seen_utc>=created_utc),
 visits INTEGER NOT NULL DEFAULT 0 CHECK(visits>=0),
 played_ms INTEGER NOT NULL DEFAULT 0 CHECK(played_ms>=0),
 alive_ms INTEGER NOT NULL DEFAULT 0 CHECK(alive_ms BETWEEN 0 AND played_ms),
 visit_key TEXT CHECK(visit_key IS NULL OR length(visit_key)=32),
 visit_ms INTEGER NOT NULL DEFAULT 0 CHECK(visit_ms BETWEEN 0 AND played_ms),
 visit_alive_ms INTEGER NOT NULL DEFAULT 0 CHECK(visit_alive_ms BETWEEN 0 AND visit_ms)
) STRICT;
INSERT INTO progress(account_id,played_ms,alive_ms)
 SELECT account_id,online_ms,online_ms FROM profile;

CREATE TABLE attribute(
 account_id INTEGER NOT NULL REFERENCES profile ON DELETE CASCADE,
 code TEXT NOT NULL CHECK(length(trim(code)) BETWEEN 1 AND 32),
 points INTEGER NOT NULL CHECK(points BETWEEN 0 AND 1000000),
 PRIMARY KEY(account_id,code)
) STRICT;
PRAGMA user_version=3;
