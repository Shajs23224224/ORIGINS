"""Auditoría diferencial. Usa bases efímeras nuevas, sin tocar el servidor."""
from pathlib import Path
import sqlite3
base = Path(__file__).resolve().parents[1]
cases = [
    ("ID negativo", "insert into profile(account_id,race,stage) values(-10,'vampiro','inicial')"),
    ("revisión negativa", "update profile set revision=-1"),
    ("XP de texto", "update profile set xp='abc'"),
    ("etapa vacía", "update profile set stage='  '"),
    ("instante negativo", "insert into ability values(1,'x',-1)"),
    ("clave vacía", "insert into mutation values('',1,'x',1,0)"),
]
for name, sql in cases:
    result = []
    for version in ['001','002']:
        db = sqlite3.connect(':memory:')
        db.execute("PRAGMA foreign_keys=on")
        db.executescript((base/'db'/f'{version}.sql').read_text())
        db.execute("insert into profile(account_id,race,stage) values (1,'vampiro','inicial')")
        try:
            db.execute(sql)
        except sqlite3.IntegrityError:
            result.append('rechazado')
        else:
            result.append('admitido')
        finally:
            db.close()
    if result != ['admitido','rechazado']:
        raise AssertionError((name, result))
    print(f'{name} | 0.1 {result[0]} | 0.2 {result[1]}')
