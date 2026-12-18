from pathlib import Path
import sqlite3,json
base=Path(__file__).resolve().parents[1]
db=sqlite3.connect(':memory:')
db.executescript((base/'db/001.sql').read_text())
c=json.loads((base/'config/vampiro.json').read_text())
assert c['mode']=='observe' and c['drain']['baseBps']==200
db.execute("insert into profile(account_id,race,stage) values(1,'vampiro','inicial')")
db.execute("insert into mutation values('a',1,'choose',0,0)")
for sql in ["update profile set blood=-1","update profile set blood=101","insert into ability values(2,'frenzy',1)","insert into mutation values('a',1,'test',1,1)","insert into mutation values('b',1,'test',1,0)"]:
    try: db.execute(sql)
    except sqlite3.IntegrityError: continue
    raise AssertionError(sql)
assert db.execute('select blood from profile').fetchone()==(50,)
print('SQLite y configuración inicial OK')
