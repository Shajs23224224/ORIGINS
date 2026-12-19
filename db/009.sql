-- Expand level range while preserving every stored field.
ALTER TABLE progress RENAME TO old_progress;
CREATE TABLE progress(
 account_id INTEGER PRIMARY KEY REFERENCES profile ON DELETE CASCADE,
 registered TEXT CHECK(registered IS NULL OR length(registered)<=128),
 level INTEGER NOT NULL DEFAULT 1 CHECK(level BETWEEN 1 AND 10000),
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
, blood_clock_ms INTEGER NOT NULL DEFAULT 0 CHECK(blood_clock_ms BETWEEN 0 AND 59999), visit_blood_ms INTEGER NOT NULL DEFAULT 0 CHECK(visit_blood_ms BETWEEN 0 AND visit_alive_ms), evolution_branch INTEGER NOT NULL DEFAULT 0 CHECK(evolution_branch BETWEEN 0 AND 5), kills_total INTEGER NOT NULL DEFAULT 0 CHECK(kills_total BETWEEN 0 AND 1000000), elite_kills INTEGER NOT NULL DEFAULT 0 CHECK(elite_kills BETWEEN 0 AND kills_total), boss_kills INTEGER NOT NULL DEFAULT 0 CHECK(boss_kills BETWEEN 0 AND kills_total), miniboss_kills INTEGER NOT NULL DEFAULT 0 CHECK(miniboss_kills BETWEEN 0 AND kills_total), mission_flags INTEGER NOT NULL DEFAULT 0 CHECK(mission_flags BETWEEN 0 AND 7), absorbed_hp INTEGER NOT NULL DEFAULT 0 CHECK(absorbed_hp >= 0), blood_moons INTEGER NOT NULL DEFAULT 0 CHECK(blood_moons BETWEEN 0 AND 2147483647), lunar_nights INTEGER NOT NULL DEFAULT 0 CHECK(lunar_nights >= 0), genetic_quality INTEGER NOT NULL DEFAULT 1 CHECK(genetic_quality BETWEEN 0 AND 6)) STRICT;
INSERT INTO progress(account_id,registered,level,free_points,determination,created_utc,seen_utc,visits,played_ms,alive_ms,visit_key,visit_ms,visit_alive_ms,blood_clock_ms,visit_blood_ms,evolution_branch,kills_total,elite_kills,boss_kills,miniboss_kills,mission_flags,absorbed_hp,blood_moons,lunar_nights,genetic_quality) SELECT account_id,registered,level,free_points,determination,created_utc,seen_utc,visits,played_ms,alive_ms,visit_key,visit_ms,visit_alive_ms,blood_clock_ms,visit_blood_ms,evolution_branch,kills_total,elite_kills,boss_kills,miniboss_kills,mission_flags,absorbed_hp,blood_moons,lunar_nights,genetic_quality FROM old_progress;
DROP TABLE old_progress;
PRAGMA user_version=9;
