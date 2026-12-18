-- Esquema de observación. Bootstrap controla la transacción y comprueba su identidad.
CREATE TABLE profile(
 account_id INTEGER PRIMARY KEY CHECK(account_id>0),
 race TEXT NOT NULL CHECK(length(trim(race)) BETWEEN 1 AND 32),
 stage TEXT NOT NULL CHECK(length(trim(stage)) BETWEEN 1 AND 32),
 xp INTEGER NOT NULL DEFAULT 0 CHECK(xp>=0),
 blood INTEGER NOT NULL DEFAULT 50 CHECK(blood BETWEEN 0 AND 100),
 online_ms INTEGER NOT NULL DEFAULT 0 CHECK(online_ms BETWEEN 0 AND 59999),
 revision INTEGER NOT NULL DEFAULT 0 CHECK(revision>=0)
) STRICT;
CREATE TABLE ability(
 account_id INTEGER NOT NULL REFERENCES profile ON DELETE CASCADE,
 code TEXT NOT NULL CHECK(length(trim(code)) BETWEEN 1 AND 64),
 ready_utc INTEGER NOT NULL CHECK(ready_utc>=0),
 PRIMARY KEY(account_id,code)
) STRICT;
CREATE TABLE mutation(
 operation_id TEXT PRIMARY KEY CHECK(length(trim(operation_id)) BETWEEN 1 AND 128),
 account_id INTEGER NOT NULL REFERENCES profile,
 kind TEXT NOT NULL CHECK(length(trim(kind)) BETWEEN 1 AND 64),
 created_utc INTEGER NOT NULL CHECK(created_utc>=0),
 revision INTEGER NOT NULL CHECK(revision>=0),
 UNIQUE(account_id,revision)
) STRICT;
PRAGMA application_id=0x4f524947;
PRAGMA user_version=2;
