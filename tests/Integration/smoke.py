"""Prueba de aceptación sobre TShock 6.2.1 Linux x64 en una carpeta temporal.
El pequeño cliente solo se conecta por loopback al proceso generado en esta prueba.
"""
import socket, struct, uuid, os, subprocess, time, secrets
import tempfile, shutil, json, sqlite3, re, sys, hashlib
from contextlib import contextmanager
from pathlib import Path
def txt(s):
    b=s.encode()
    assert len(b)<128
    return bytes([len(b)])+b

class Client:
    def __init__(self,port):
        self.s=socket.create_connection(('127.0.0.1', port), timeout=6)
        self.s.settimeout(8)
        self.inp=self.s.makefile('rb')
        self.buff_packets=0
        self.buff_ids=set()
        self.heal_packets=0
        self.picture_types=set()
        self.picture_removals=set()
        self.active_pictures=set()
    def close(self):
        self.inp.close()
        self.s.close()
    def send(self,t,data=b''):
        self.s.sendall(struct.pack('<HB',len(data)+3,t)+data)
    def read(self):
        h=self.inp.read(3)
        if not h: raise EOFError("server closed")
        size,t=struct.unpack('<HB',h)
        data=self.inp.read(size-3)
        if t==55:
            self.buff_packets+=1
            if len(data)>=3: self.buff_ids.add(struct.unpack_from('<H',data,1)[0])
        if t==66: self.heal_packets+=1
        if t==27 and len(data)>=23:
            key=struct.unpack_from("<I",data)[0]
            if key&255==255:
                kind=struct.unpack_from("<H",data,20)[0]
                self.picture_types.add(kind)
                if kind in (410,376): self.active_pictures.add(key)
        if t==29 and len(data)>=12:
            key=struct.unpack_from("<I",data)[0]
            if key&255==255:
                self.picture_removals.add(key)
                self.active_pictures.discard(key)
        if t==2:raise RuntimeError('El servidor de laboratorio rechazó la conexión')
        return t,data
    def waitpacket(self,n,timeout=10):
        end=time.monotonic()+timeout
        while time.monotonic()<end:
            t,d=self.read()
            if t==n:return d
        raise TimeoutError(str(n))
    def waitbuff(self,buff,timeout=10):
        end=time.monotonic()+timeout
        while time.monotonic()<end:
            t,d=self.read()
            if t==55 and len(d)>=7 and struct.unpack_from("<H",d,1)[0]==buff:
                return struct.unpack_from("<BHi",d)
        raise TimeoutError("buff "+str(buff))
    def enter(self,name,identity):
        self.send(1,txt('Terraria326'))
        slot=self.waitpacket(3)[0]
        self.slot=slot
        self.send(4,struct.pack('<BBBfB',slot,0,0,0,1)+txt(name)+bytes(4)+bytes([165]*21)+bytes(3))
        self.send(68,txt(identity))
        self.send(16,struct.pack('<Bhh',slot,100,100))
        self.send(42,struct.pack('<Bhh',slot,20,20))
        self.send(6)
        self.waitpacket(7)
        self.send(8,struct.pack('<iiB',-1,-1,0))
        self.waitpacket(49)
        self.send(12,struct.pack('<Bhhi hhBB',slot,-1,-1,0,0,0,0,1))
    def command(self,msg):
        self.send(82,b'\x01\x00'+txt('Say')+txt(msg))
    def until(self,needle):
        end=time.monotonic()+6
        while time.monotonic()<end:
            t,d=self.read()
            if t==82 and needle.encode() in d:return
        raise TimeoutError(needle)

def check(ok, label):
    if not ok:
        raise AssertionError(label)
    print("OK |", label, flush=True)

def free_port():
    with socket.socket() as listener:
        listener.bind(("127.0.0.1",0))
        return listener.getsockname()[1]

@contextmanager
def run(lab, number, clients):
    port = free_port()
    log = lab / f"test-{number}.log"
    args = ["./TShock.Server","-ip","127.0.0.1","-port",str(port),"-world",str(lab/"demo.wld"),
            "-worldname","OriginsLab","-autocreate","1","-maxplayers","4","-noupnp"]
    with log.open("w") as out:
        server = subprocess.Popen(args, cwd=lab, stdin=subprocess.PIPE, stdout=out, stderr=subprocess.STDOUT,
                                  text=True, env=dict(os.environ, HOME=str(lab/"home"), LANG="en_US.UTF-8"))
        def read():
            return log.read_text(errors="replace")
        def wait(pattern, pos=0, seconds=15):
            deadline=time.monotonic()+seconds
            while time.monotonic()<deadline:
                segment=read()[pos:]
                if re.search(pattern,segment):
                    return segment
                if server.poll() is not None:
                    break
                time.sleep(.08)
            raise RuntimeError(f"Sin respuesta a {pattern}\n{read()[-1500:]}")
        def command(action, expected, immediate=False):
            pos=len(read())
            print(action[1:] if action.startswith("!") else "origins " + action, file=server.stdin, flush=True)
            if immediate: return
            result=wait(expected,pos)
            for line in result.splitlines():
                if line.startswith(("ORIGINS","Simulación","Sesiones","Señales")):
                    print("   ",line,flush=True)
            return result
        @contextmanager
        def connect(name):
            previously = name in clients
            key = clients.setdefault(name, str(uuid.uuid4()))
            # Solo repetir el transporte si se cierra ANTES de recibir la ranura.
            # Nunca repetir autenticación, comandos ni cambios de perfil.
            for attempt in range(3):
                c=Client(port)
                start=len(read())
                try:
                    c.enter(name,key)
                    break
                except EOFError:
                    c.close()
                    if hasattr(c,"slot") or attempt==2 or server.poll() is not None:
                        raise RuntimeError(f"Transporte rechazado antes de autenticación: {name}\n{read()[-1600:]}")
                    time.sleep(2)
                except BaseException:
                    c.close()
                    raise
            joined = False
            try:
                wait(name+" has joined",start)
                joined=True
                if not previously:
                    if name=="OriginsUno":
                        c.command("/perfil")
                        c.until("Inicia sesión")
                        check(True,"el invitado no puede leer un perfil")
                    password=secrets.token_hex(10)
                    c.command("/register "+password)
                    wait(name+" registered an account",start)
                    c.command("/login "+password)
                wait(name+" authenticated successfully",start)
                time.sleep(.35)
                yield c
            finally:
                c.close()
                if joined: wait(name+" has left",start)
                # Separar sesiones de la prueba intensiva de fase 8 y permitir
                # al motor liberar la conexión original antes de reconectar.
                time.sleep(2 if number>=6 else .4)
        try:
            wait("Server started",seconds=450)
            check("Plugin Origins v0.12.31.0" in read() and "TShock 6.2.1.0" in read() and
                  "Terraria Server v1.4.5.8" in read(),f"arranque {number} con TShock 6.2.1 y Terraria 1.4.5.8")
            yield command, connect
        finally:
            if server.poll() is None:
                print("exit",file=server.stdin,flush=True)
                try:
                    server.wait(timeout=45)
                except subprocess.TimeoutExpired:
                    server.kill()
                    server.wait()
                    raise
        check(server.returncode==0 and "Cierre completado" in read(),f"cierre {number} con descarga de Origins")
        check("Exception" not in read(),f"sin excepciones sin controlar en arranque {number}")

def smoke(lab,protection_test=False):
    source=Path(os.environ["TSHOCK_DIR"]).resolve()
    dll=Path(__file__).resolve().parents[2]/"src/bin/Release/net9.0/Origins.dll"
    print("SHA-256",hashlib.sha256(dll.read_bytes()).hexdigest(),flush=True)
    for item in ("TShock.Server","GeoIP.dat"):
        shutil.copy2(source/item,lab/item)
    for item in ("bin","i18n"):
        shutil.copytree(source/item,lab/item)
    plugins=lab/"ServerPlugins"
    plugins.mkdir()
    for p in (source/"ServerPlugins").glob("TShockAPI.*"):
        shutil.copy2(p,plugins/p.name)
    shutil.copy2(dll,plugins/dll.name)
    (lab/"home").mkdir()
    if len(sys.argv)>1 and not sys.argv[1].startswith("--"):
        shutil.copyfile(sys.argv[1],lab/"demo.wld")
    data=lab/"tshock"
    data.mkdir()
    (data/"setup.lock").touch()
    # TShock 6.2.1 reemplaza un bloque SSC incompleto por sus valores predeterminados.
    ssc = {"Settings": {
        "Enabled": True, "ServerSideCharacterSave": 5, "LogonDiscardThreshold": 250,
        "StartingHealth": 100, "StartingMana": 20,
        "StartingInventory": [{"netID":i,"prefix":0,"stack":1,"favorited":False} for i in (-15,-13,-16)],
        "WarnPlayersAboutBypassPermission": True, "KeepPlayerAppearance": False
    }}
    (data/"sscconfig.json").write_text(json.dumps(ssc))
    config=data/"Origins/vampiro.json"
    db=data/"Origins/perfiles.sqlite"
    db.parent.mkdir()
    old=db.parent/"observacion.sqlite"
    old.write_bytes(b"copia aislada de pruebas")
    clients={}
    def sql(query,params=()):
        with sqlite3.connect(db) as con:
            return con.execute(query,params).fetchall()
    def account(name):
        with sqlite3.connect(data/"tshock.sqlite") as con:
            return con.execute("SELECT ID FROM Users WHERE Username=?",(name,)).fetchone()[0]
    if protection_test:
        lab_project=Path(__file__).resolve().parents[1]/"CombatLab/CombatLab.csproj"
        subprocess.run(["dotnet","build",str(lab_project),"-c","Release","-m:1",
                        "-p:UseSharedCompilation=false","-p:RestorePackagesWithLockFile=false"],check=True)
        shutil.copy2(lab_project.parent/"bin/Release/net9.0/Origins.CombatLab.dll",plugins/"Origins.CombatLab.dll")
        if "--necro" in sys.argv:
            name="NecroTest"
            with run(lab,1,clients) as (cmd,connect):
                cmd("!group addperm default origins.skill","Group default has been modified successfully")
                with connect(name) as c:
                    c.command("/raza elegir")
                    c.until("nigromante:")
                    c.command("/Raza elegir Nigromante")
                    c.until("Usa /raza confirmar")
                    c.command("/raza confirmar")
                    c.until("Raza confirmada: nigromante")
                    c.command("/recurso")
                    c.until("Cupo 20 | Nativos 0 | Almas 0")
                    check(True,"Nigromante visible y elegible sin permisos secretos")
                    time.sleep(2.4)
                    c.send(16,struct.pack("<Bhh",c.slot,30,100))
                    cmd("!originslab NecroTest NecroTest minion","MINION [0-9]+ 2000")
                    time.sleep(.7)
                    c.command("/recurso")
                    c.until("Cupo 20 | Nativos 1 | Almas 19")
                    c.until("Almas visibles 19 | Referencia 266 | Efecto 410")
                    c.until("Alma por golpe 10")
                    c.until("Último daño de almas ")
                    check(410 in c.picture_types,"cliente recibe proyectiles visibles de la primera invocación")
                    cmd("!originslab NecroTest NecroTest soul-check","SOUL_CHECK 19 19")
                    check(c.heal_packets>0,"daño efectivo del ejército y paquete de curación")
                    check({110,150}<=c.buff_ids,"Invocación y Embrujado "+str(c.buff_ids))
                    c.command("/habilidad usar legion")
                    c.until("Habilidad enviada")
                    c.command("/recurso")
                    c.until("Cupo 30 | Nativos 1 | Almas 29")
                    check(True,"Legión aumenta el cupo de 20 a 30")
                    cmd("!originslab NecroTest NecroTest minion-imp","MINION_IMP")
                    time.sleep(.6)
                    c.command("/recurso")
                    c.until("Cupo 30 | Nativos 2 | Almas 28")
                    c.until("Almas visibles 28 | Referencia 375 | Efecto 376")
                    check(376 in c.picture_types and c.picture_removals,"referencia más reciente cambia los efectos y retira los antiguos")
                    cmd("!originslab NecroTest NecroTest soul-check","SOUL_CHECK 28 28")
                    cmd("!originslab NecroTest NecroTest minion-clear","MINION_CLEAR")
                    time.sleep(.6)
                    cmd("!originslab NecroTest NecroTest soul-check","SOUL_CHECK 0 0")
                    check(True,"sin esbirros se eliminan todas las apariencias")
                    # Real item definitions/prefix application and real NPC strikes.
                    for prefix,stacks,mode,base,kb,power in (
                        ("normal",1,"pre",6,"2",6),
                        ("ruthless",1,"pre",7,"1.8",7),
                        ("normal",3,"pre",6,"2",12),
                        ("ruthless",3,"pre",7,"1.8",14),
                        ("normal",3,"hard",6,"2",21),
                        ("ruthless",3,"hard",7,"1.8",25),
                    ):
                        cmd(f"!originslab NecroTest NecroTest abigail-{prefix}-{stacks}-{mode}",
                            f"ABIGAIL_FIXTURE {base} KB {kb} PREFIX")
                        time.sleep(.65)
                        c.command("/recurso")
                        c.until(f"Nativos {stacks} | Almas")
                        c.until("Referencia 970 | Efecto 297")
                        c.until(f"Alma por golpe {power} | Retroceso {kb} |")
                        report=cmd("!originslab NecroTest NecroTest abigail-report","ABIGAIL_REPORT")
                        found=re.search(r"ABIGAIL_REPORT (\d+) KB ([0-9.]+) HP (\d+)",report)
                        check(found is not None and int(found[1])>1 and float(found[2])==float(kb)
                              and 0<int(found[3])<20000,
                              f"Abigail {prefix} {stacks} {mode}: daño {power}, retroceso {kb}, {found[0] if found else report[-500:]}")
                    cmd("!originslab NecroTest NecroTest abigail-clear","ABIGAIL_CLEAR")
                    catalog=cmd("!originslab NecroTest NecroTest summon-catalog","SUMMON_CATALOG")
                    match=re.search(r"SUMMON_CATALOG (\d+) (\d+) ERRORS (\d+) UNSUPPORTED (\d+) TYPES ([0-9:,]+)",catalog)
                    check(match is not None and int(match[3])==0 and int(match[4])==0,"catálogo de báculos y centinelas sin omisiones "+catalog[-1200:])
                    entries=[tuple(map(int,row.split(":"))) for row in match[5].split(",")]
                    check(len(entries)==int(match[2]) and int(match[1])>30,"catálogo: "+match[1]+" objetos, "+match[2]+" tipos de invocación")
                    for source,family,visual in entries:
                        cmd(f"!originslab NecroTest NecroTest summon-fixture-{source}",f"SUMMON_FIXTURE {source}")
                        time.sleep(.35)
                        c.command("/recurso")
                        c.until(f"Referencia {family} | Efecto {visual}")
                        check(visual in c.picture_types,f"paquete cosmético para invocación {source} -> {visual}")
                    # A zero-damage snapshot still has visible souls; body and
                    # hidden slot counter must count as one linked summon.
                    cmd("!originslab NecroTest NecroTest summon-zero-963","SUMMON_FIXTURE 963")
                    time.sleep(.35)
                    c.command("/recurso")
                    c.until("Nativos 1 | Almas")
                    c.until("Referencia 970 | Efecto 297")
                    cmd("!originslab NecroTest NecroTest summon-add-970","SUMMON_FIXTURE 970")
                    time.sleep(.35)
                    c.command("/recurso")
                    c.until("Nativos 1 | Almas")
                    c.until("Referencia 970 | Efecto 297")
                    cmd("!originslab NecroTest NecroTest summon-add-375","SUMMON_FIXTURE 375")
                    time.sleep(.35)
                    c.command("/recurso")
                    c.until("Nativos 2 | Almas")
                    c.until("Referencia 375 | Efecto 376")
                    cmd("!originslab NecroTest NecroTest summon-add-963","SUMMON_FIXTURE 963")
                    time.sleep(.35)
                    c.command("/recurso")
                    c.until("Nativos 2 | Almas")
                    c.until("Referencia 375 | Efecto 376")
                    check(True,"cuerpos ligados no duplican unidades ni reemplazan una invocación más reciente")
                    cmd("!originslab NecroTest NecroTest summon-fixture-375","SUMMON_FIXTURE 375")
                    cmd("!originslab NecroTest NecroTest summon-add-390","SUMMON_FIXTURE 390")
                    time.sleep(.35)
                    c.command("/recurso")
                    c.until("Referencia 390 | Efecto 267")
                    cmd("!originslab NecroTest NecroTest summon-morph-391","SUMMON_MORPH 391")
                    time.sleep(.35)
                    c.command("/recurso")
                    c.until("Referencia 390 | Efecto 267")
                    check(True,"una variante de araña mantiene la última elección de báculo")
            check(sql("select race from profile where account_id=?",(account(name),))==[("nigromante",)],"selección persistida")
            ident=account(name)
            sql("update profile set xp=999000,stage='maestro' where account_id=?",(ident,))
            sql("update progress set level=1000 where account_id=?",(ident,))
            sql("update ability set ready_utc=0 where account_id=?",(ident,))
            with run(lab,2,clients) as (cmd,connect):
                with connect(name) as c:
                    c.command("/recurso")
                    c.until("Cupo 250 | Nativos 0 | Almas 0")
                    c.command("/habilidad usar legion")
                    c.until("Habilidad enviada")
                    cmd("!originslab NecroTest NecroTest minion","MINION [0-9]+ 2000")
                    time.sleep(1)
                    c.command("/recurso")
                    c.until("Cupo 375 | Nativos 1 | Almas 374")
                    c.until("Almas visibles 374 | Referencia 266 | Efecto 410")
                    c.until("Cosecha +1%")
                    check(len(c.active_pictures)==374,"el cliente recibió 374 almas distintas además del esbirro nativo")
                    cmd("!originslab NecroTest NecroTest soul-check","SOUL_CHECK 374 374")
                    time.sleep(1.5)
                    c.command("/recurso")
                    c.until("Almas visibles 374 | Referencia 266 | Efecto 410")
                    check(len(c.active_pictures)==374,"374 almas conservadas tras refrescos de identidad")
                    cmd("!originslab NecroTest NecroTest minion-clear","MINION_CLEAR")
                    time.sleep(.6)
                    c.command("/recurso")
                    c.until("Cupo 375 | Nativos 0 | Almas 0")
                    check(len(c.active_pictures)==0,"cliente recibió retirada de las 374 almas")
                    cmd("!originslab NecroTest NecroTest soul-check","SOUL_CHECK 0 0")
                    cmd("!originslab NecroTest NecroTest abigail-ruthless-1-pre","ABIGAIL_FIXTURE 7 KB 1.8 PREFIX")
                    time.sleep(1.1)
                    c.command("/recurso")
                    c.until("Cupo 375 | Nativos 1 | Almas 374")
                    c.until("Almas visibles 374 | Referencia 970 | Efecto 297")
                    c.until("Alma por golpe 7 | Retroceso 1.8 |")
                    report=cmd("!originslab NecroTest NecroTest abigail-report","ABIGAIL_REPORT")
                    hit_count=re.search(r"ABIGAIL_REPORT (\d+) KB 1.8 HP (\d+)",report)
                    check(hit_count is not None and int(hit_count[1])>=280 and 0<int(hit_count[2])<20000,
                          "375 invocaciones, golpes individuales Abigail "+(hit_count[0] if hit_count else report[-500:]))
                    cmd("!originslab NecroTest NecroTest abigail-clear","ABIGAIL_CLEAR")
                    check(True,"Nivel 1000, Legión y Cosecha por baja")
            return
        if "--humanoid" in sys.argv:
            name="AscensoTest"
            prefix="!originslab "+name+" "+name+" "
            with run(lab,1,clients) as (cmd,connect):
                cmd("!group addperm default origins.skill","Group default has been modified successfully")
                with connect(name) as c:
                    c.command("/raza elegir humano")
                    c.until("Usa /raza confirmar")
                    c.command("/raza confirmar")
                    c.until("Raza confirmada: humano")
            id=account(name)
            sql("update profile set xp=49000,stage='maestro' where account_id=?",(id,))
            sql("update progress set level=50,evolution_branch=2,kills_total=250,elite_kills=10,boss_kills=3 where account_id=?",(id,))
            sql("insert into attribute values(?, 'or_stat_adaptabilidad', 75)",(id,))
            with run(lab,2,clients) as (cmd,connect):
                with connect(name) as c:
                    c.command("/perfil")
                    c.until("Humanoid")
                    for i in range(10):
                        npc_log=cmd(prefix+"protection-npc",r"PROTECT_NPC [0-9]+ daño 60")
                        npc=int(re.search(r"PROTECT_NPC (\d+)",npc_log).group(1))
                        c.send(16,struct.pack("<Bhh",c.slot,80,100))
                        c.send(117,struct.pack("<BBhhBBB",c.slot,2,npc,60,1,0,255))
                        time.sleep(.14)
                        c.send(16,struct.pack("<Bhh",c.slot,20,100))
                        time.sleep(.18)
                        c.command("/recurso")
                        c.until(f"Adaptación al daño | {(i+1)*5}%")
                        print("hit",i+1,flush=True)
                        time.sleep(.42)
                    c.send(118,struct.pack("<BBhhBB",c.slot,2,npc,100,1,0))
                    c.waitpacket(12)
                    c.waitpacket(62)
                    c.until("Supervivencia absoluta | 25 HP")
                    c.command("/recurso")
                    c.until("Adaptación al daño | 0%")
                    check(True,"Humanoid: rescate con 25 HP, reaparición, esquive y consumo de adaptación")
            return
        with run(lab,1,clients) as (cmd,connect):
            cmd("!group addperm default origins.skill","Group default has been modified successfully")
            with connect("NecroticoApi") as probe:
                name="NecroticoApi"
                report=cmd(f"!originslab {name} {name} dodge-api","DODGE_API END")
                for method,flag in (("ShadowDodge",2),("NinjaDodge",1),("BrainOfConfusionDodge",4)):
                    check(bool(re.search(rf"DODGE_API {method} FLAG {flag} FRAMES [1-9][0-9]* HP_UNCHANGED True",report)),
                          f"Terraria 1.4.5.8: método nativo {method}, flag {flag}, cuadros de inmunidad y HP intactos: "+report)
            with connect("NecroticoCritico") as undead:
                name="NecroticoCritico"
                prefix="!originslab "+name+" "+name+" "
                undead.command("/raza elegir no_muerto")
                undead.until("Usa /raza confirmar")
                undead.command("/raza confirmar")
                undead.until("Raza confirmada: no_muerto")
                cmd("!originsowner recurso "+name+" 0","OWNER confirmado: recurso")
                def hp(value):
                    undead.send(16,struct.pack("<Bhh",undead.slot,value,100))
                    time.sleep(.35)
                    expected=str(value) if value<=50 else r"(?:5[1-9]|[6-9][0-9]|100)"
                    cmd(prefix+"hp",f"HP {name} {expected}/100")
                def dodge(flag):
                    end=time.monotonic()+6
                    while time.monotonic()<end:
                        t,packet=undead.read()
                        if t==62 and tuple(packet[:2])==(undead.slot,flag): return
                    raise AssertionError("Evento de esquive ausente: "+str(flag))
                hp(51)
                undead.command("/perfil")
                undead.until("Protección necrótica | lista")
                check(59 not in undead.buff_ids,"No muerto: 51% no activa protección")
                hp(50)
                slot,buff,duration=undead.waitbuff(59)
                start=time.monotonic()
                check(slot==undead.slot and buff==59 and duration==1800,"No muerto: 50% envía Protección sagrada")
                # The protocol client never reports buff 59. The server must
                # send Shadow before any incoming attack, without a heal.
                dodge(2)
                check(True,"No muerto: Shadow Dodge preventivo sin armadura")
                report=cmd(prefix+"dodge-state",r"DODGE_STATE [0-9]+ [0-9]+ HP [0-9]+")
                match=re.search(r"DODGE_STATE (\d+) (\d+) HP (\d+)",report)
                check(max(int(match[1]),int(match[2]))>0,"No muerto: cuadros de inmunidad nativos del servidor antes de recibir golpe")
                # A real damage report from this unmodified-protocol test client
                # signals failure of the first method; do not refund any HP.
                npc_log=cmd(prefix+"protection-npc",r"PROTECT_NPC [0-9]+ daño 60")
                npc=int(re.search(r"PROTECT_NPC (\d+)",npc_log).group(1))
                undead.send(117,struct.pack("<BBhhBBB",undead.slot,2,npc,5,1,0,255))
                dodge(1)
                check(True,"No muerto: daño reportado cambia a Ninja Dodge")
                npc_log=cmd(prefix+"protection-npc",r"PROTECT_NPC [0-9]+ daño 60")
                npc=int(re.search(r"PROTECT_NPC (\d+)",npc_log).group(1))
                undead.send(117,struct.pack("<BBhhBBB",undead.slot,2,npc,5,1,0,255))
                dodge(4)
                check(True,"No muerto: segundo daño reportado cambia al Cerebro de la Confusión")
                undead.command("/perfil")
                undead.until("Método de esquive: Cerebro de la Confusión")
                cmd("diagnostico",r"Curación enviada 0 .*sincronizadas 0")
                check(undead.heal_packets==0,"No muerto: ningún paquete de restitución artificial de HP")
                hp(51)
                undead.command("/perfil")
                undead.until("Protección necrótica | activa")
                time.sleep(max(0,15.3-(time.monotonic()-start)))
                cmd("diagnostico",r"Protección necrótica \| activaciones 1")
                hp(50)
                undead.command("/perfil")
                undead.until("Protección necrótica | activa")
                cmd("diagnostico",r"Protección necrótica \| activaciones 2")
                hp(51)
                cmd("!originsowner modo observe","OWNER modo guardado: observe")
                time.sleep(.4)
                undead.command("/perfil")
                undead.until("Protección necrótica | pausada")
                cmd("!originsowner modo active","OWNER modo guardado: active")
                time.sleep(.4)
                undead.command("/perfil")
                undead.until("Protección necrótica | enfriamiento")
                check(True,"No muerto: renovación a 15s y ventana cancelada en modo observe")
            with connect("DemonioFuego") as demon:
                name="DemonioFuego"
                demon.command("/raza elegir demonio")
                demon.until("Usa /raza confirmar")
                demon.command("/raza confirmar")
                demon.until("Raza confirmada: demonio")
                demon.command("/perfil")
                demon.until("Pasiva infernal")
                slot,buff,duration=demon.waitbuff(1)
                check(slot==demon.slot and buff==1 and duration==360,"Demonio nivel 1: Piel de obsidiana nativa por seis segundos")
                cmd("!originsowner recurso "+name+" 0","OWNER confirmado: recurso")
                start=time.monotonic()
                # A renewal past the original six-second lease proves sustained
                # native immunity; the protocol client doesn't emulate lava physics.
                while time.monotonic()-start<6.2:
                    slot,buff,duration=demon.waitbuff(1)
                    check_ok=slot==demon.slot and buff==1 and duration==360
                    if not check_ok: raise AssertionError("Renovación infernal incorrecta")
                check(True,"Demonio: recurso cero y renovación continua más allá del plazo inicial")
                prefix="!originslab "+name+" "+name+" "
                demon.command("/perfil")
                demon.until("Contacto con lava | sin contacto | entradas 0")
                cmd(prefix+"lava-enter","LAVA_CONTACT True")
                time.sleep(.25)
                demon.command("/perfil")
                demon.until("Contacto con lava | detectado; inmunidad reforzada | entradas 1")
                cmd(prefix+"lava-status","LAVA_STATUS True IMMUNE True")
                check(True,"Demonio: piscina natural de lava, inmunidad nativa del servidor y detección real")
                time.sleep(.6)
                demon.command("/perfil")
                demon.until("Contacto con lava | detectado; inmunidad reforzada | entradas 1")
                cmd(prefix+"lava-exit","LAVA_CONTACT False")
                time.sleep(.25)
                demon.command("/perfil")
                demon.until("Contacto con lava | sin contacto | entradas 1")
                cmd(prefix+"lava-enter","LAVA_CONTACT True")
                time.sleep(.25)
                demon.command("/perfil")
                demon.until("Contacto con lava | detectado; inmunidad reforzada | entradas 2")
                cmd(prefix+"lava-status","LAVA_STATUS True IMMUNE True")
                cmd(prefix+"lava-exit","LAVA_CONTACT False")
                check(True,"Demonio: salida y reentrada rearman el refuerzo sin duplicarlo durante el contacto")
            with connect("DemonioFuego") as demon:
                slot,buff,duration=demon.waitbuff(1)
                check(slot==demon.slot and duration==360,"Demonio: inmunidad renovada al reconectar")
                cmd("!originsowner modo observe","OWNER modo guardado: observe")
                time.sleep(.8)
                demon.command("/perfil")
                demon.until("Pasiva infernal | lava, bloques calientes y En llamas | pausada")
                before=demon.buff_packets
                time.sleep(1.2)
                demon.command("/perfil")
                demon.until("Pasiva infernal | lava, bloques calientes y En llamas | pausada")
                check(demon.buff_packets==before,"Demonio: en observe no se renueva la protección")
                cmd("!originsowner modo active","OWNER modo guardado: active")
                slot,buff,duration=demon.waitbuff(1)
                check(slot==demon.slot and duration==360,"Demonio: inmunidad restaurada al activar")
            with connect("DemonioFuerza") as demon:
                name="DemonioFuerza"
                prefix="!originslab "+name+" "+name+" "
                demon.command("/raza elegir demonio")
                demon.until("Usa /raza confirmar")
                demon.command("/raza confirmar")
                demon.until("Raza confirmada: demonio")
                cmd("!originsowner calidad "+name+" comun","OWNER confirmado: calidad")
                def strike_real(mode,expected,boost):
                    info=cmd(prefix+mode,r"DAMAGE_NPC \d+ \d+ 2000")
                    match=re.search(r"DAMAGE_NPC (\d+) (\d+) 2000",info)
                    target,generation=map(int,match.groups())
                    # Terraria 1.4.5.8 NPC strike: index, generation, damage, knockback, direction, crit.
                    demon.send(28,struct.pack("<BBhfBB",target,generation,100,0.,2,0))
                    time.sleep(.4)
                    result=cmd(prefix+"damage-read",r"DAMAGE_READ \d+ \d+")
                    hp=int(re.search(r"DAMAGE_READ \d+ (\d+)",result).group(1))
                    check(hp==2000-expected,f"Golpe real paquete 28: {mode}, HP esperado {2000-expected}, real {hp}")
                    if boost:
                        end=time.monotonic()+8
                        saw_sync=saw_text=False
                        while time.monotonic()<end and not (saw_sync and saw_text):
                            t,payload=demon.read()
                            if t==23 and payload and payload[0]==target:saw_sync=True
                            if t==119 and f"ORIGINS: {expected}".encode() in payload:saw_text=True
                        check(saw_sync and saw_text,"NPC HP y texto de daño sincronizados al atacante")
                    demon.command("/atributos dano")
                    demon.until(f"base 100 | enviado {expected} | HP efectivo {expected}")
                strike_real("damage-surface",100,False)
                cmd("!originsowner puntos "+name+" 99","OWNER confirmado: puntos")
                demon.command("/atributos asignar fuerza 99")
                demon.until("Atributo asignado: fuerza")
                strike_real("damage-surface",159,True)
                strike_real("damage-hell",199,True)
                strike_real("damage-surface",159,True)
                cmd("!originsowner modo observe","OWNER modo guardado: observe")
                strike_real("damage-hell",100,False)
                cmd("!originsowner modo active","OWNER modo guardado: active")
                check(True,"Fuerza 99, Dominio infernal, salida y modo observe probados por el protocolo real")
            with connect("Resistencia7") as vamp:
                name="Resistencia7"
                prefix="!originslab "+name+" "+name+" "
                cmd(prefix+"hp","HP "+name)
                vamp.command("/raza elegir vampiro")
                vamp.until("Usa /raza confirmar")
                vamp.command("/raza confirmar")
                vamp.until("Raza confirmada: vampiro")
                cmd("!originsowner puntos "+name+" 7","OWNER confirmado: puntos")
                vamp.command("/atributos asignar resistencia 7")
                vamp.until("Atributo asignado: resistencia")
                vamp.command("/atributos lista")
                vamp.until("Defensa racial +0.000")
                vamp.until("Resistencia (atributo) 1.750%")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,80,100))
                time.sleep(.3)
                cmd(prefix+"hp","HP "+name+" 80/100")
                npc_log=cmd(prefix+"protection-npc",r"PROTECT_NPC [0-9]+ daño 60")
                npc=int(re.search(r"PROTECT_NPC (\d+)",npc_log).group(1))
                vamp.send(16,struct.pack("<Bhh",vamp.slot,80,100))
                # Packet 117, player, source flags NPC, index, raw damage, direction,
                # PvP/critical flags and immunity group. TShock processes the real Hurt.
                vamp.send(117,struct.pack("<BBhhBBB",vamp.slot,2,npc,60,1,0,255))
                time.sleep(.15)
                hit_log=cmd(prefix+"hp","HP "+name+" [0-9]+/100")
                hp=int(re.search("HP "+name+r" (\d+)/100",hit_log).group(1))
                check(hp==20,"TShock aplica golpe PvE de 60 HP en el motor antes de compensar")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,hp,100))
                packet=vamp.waitpacket(66)
                slot,amount=struct.unpack("<Bh",packet[:3])
                check(slot==vamp.slot and amount==1 and not ({1,5,114}&vamp.buff_ids),"Resistencia 7: 1,75% de 60 HP sin buff nativo")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,hp+amount,100))
                time.sleep(.35)
                cmd(prefix+"hp",f"HP {name} {hp+amount}/100")
                vamp.command("/atributos lista")
                vamp.until("HP protegidos confirmados esta vida: 1")
                check(True,"Resistencia: protección confirmada sin acreditar absorción")
                cmd("!originsowner puntos "+name+" 93","OWNER confirmado: puntos")
                vamp.command("/atributos asignar resistencia 93")
                vamp.until("Atributo asignado: resistencia")
                vamp.command("/atributos lista")
                vamp.until("Resistencia (atributo) 25.000%")
                if 114 not in vamp.buff_ids:
                    buff=vamp.waitpacket(55)
                    check(struct.unpack_from("<H",buff,1)[0]==114,"Paquete Endurance nativo")
                check(114 in vamp.buff_ids and 5 not in vamp.buff_ids,"Resistencia 100: Endurance nativo, sin Piel de hierro")
                # Simular informe del cliente vanilla: 60 bruto, 54 tras Endurance.
                vamp.send(16,struct.pack("<Bhh",vamp.slot,80,100))
                time.sleep(1.1)
                cmd(prefix+"hp","HP "+name+" 80/100")
                npc_log=cmd(prefix+"protection-npc",r"PROTECT_NPC [0-9]+ daño 60")
                npc=int(re.search(r"PROTECT_NPC (\d+)",npc_log).group(1))
                vamp.send(16,struct.pack("<Bhh",vamp.slot,80,100))
                vamp.send(117,struct.pack("<BBhhBBB",vamp.slot,2,npc,60,1,0,255))
                time.sleep(.15)
                hit_log=cmd(prefix+"hp","HP "+name+" [0-9]+/100")
                hp=int(re.search("HP "+name+r" (\d+)/100",hit_log).group(1))
                check(20<=hp<80,"TShock registra segundo golpe PvE")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,26,100))
                packet=vamp.waitpacket(66)
                slot,amount=struct.unpack("<Bh",packet[:3])
                check(slot==vamp.slot and amount==9,"Resistencia 100: 6 HP nativos simulados + 9 compensados = 15 de 60")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,35,100))
                time.sleep(.35)
                vamp.command("/atributos lista")
                vamp.until("HP protegidos confirmados esta vida: 10")
                check(True,"Resistencia 100: residual aplicado una sola vez")
            with connect("NochesVampiro") as vamp:
                name="NochesVampiro"
                prefix="!originslab "+name+" "+name+" "
                cmd(prefix+"calendar-dawn","CALENDAR calendar-dawn")
                vamp.command("/raza elegir vampiro")
                vamp.until("Usa /raza confirmar")
                vamp.command("/raza confirmar")
                vamp.until("Raza confirmada: vampiro")
                aid=account(name)
                def lunar_values():
                    return sql("select lunar_nights,blood_moons from progress where account_id=?",(aid,))
                def lunar_expect(nights,blood):
                    deadline=time.monotonic()+5
                    while time.monotonic()<deadline:
                        if lunar_values()==[(nights,blood)]:return
                        time.sleep(.05)
                    raise AssertionError(f"noches esperadas {(nights,blood)}, reales {lunar_values()}")
                lunar_expect(0,0)
                for repeat in range(3):
                    cmd(prefix+"calendar-dusk","CALENDAR calendar-dusk")
                    lunar_expect(repeat+1,0)
                    cmd(prefix+"calendar-dusk","CALENDAR calendar-dusk")
                    time.sleep(.15)
                    lunar_expect(repeat+1,0)
                    if repeat<2:
                        cmd(prefix+"calendar-dawn","CALENDAR calendar-dawn")
                vamp.command("/recurso")
                vamp.until("Herencia Lunar | 3 noches")
                check(True,"Herencia Lunar: tres anocheceres acreditados sin esperar el amanecer ni duplicar")
            with connect("NochesVampiro") as vamp:
                lunar_expect(3,0)
                cmd(prefix+"calendar-dawn","CALENDAR calendar-dawn")
                cmd(prefix+"calendar-blood","CALENDAR calendar-blood")
                lunar_expect(4,0)
                cmd(prefix+"calendar-dawn","CALENDAR calendar-dawn")
                lunar_expect(4,1)
                check(True,"Herencia Lunar: reinicio de sesión conserva noches y luna de sangre exige amanecer")

            # Prueba de Resiliencia sobre el motor real, con primer atacante separado
            # para que un golpe pequeño no ocupe la ranura de confirmación del humano.
            with connect("ResilienciaAncla") as anchor, connect("ResilienciaHumana") as human:
                name="ResilienciaHumana"
                human.command("/raza elegir humano")
                human.until("Usa /raza confirmar")
                human.command("/raza confirmar")
                human.until("Raza confirmada: humano")
                cmd("!originsowner calidad "+name+" comun","OWNER confirmado: calidad")
                cmd("!originsowner recurso "+name+" 50","OWNER confirmado: recurso")
                human.send(16,struct.pack("<Bhh",human.slot,20,100))
                time.sleep(.35)
                cmd("!originslab ResilienciaAncla "+name+" hp","HP "+name+" 20/100")
                report=cmd("!originslab ResilienciaAncla "+name+" health",r"caso health HP .*finalizado")
                # El laboratorio crea un NPC de 200 HP; último golpe es letal.
                packet=human.waitpacket(66)
                slot,amount=struct.unpack("<Bh",packet[:3])
                check(slot==human.slot and 10<amount<=80,"Resiliencia humana I supera cupo anterior de 10 HP")
                human.send(16,struct.pack("<Bhh",human.slot,20+amount,100))
                time.sleep(.35)
                cmd("!originslab ResilienciaAncla "+name+" hp",f"HP {name} {20+amount}/100")
                check(True,"Resiliencia humana: HP restaurados confirmados en TShock")

            with connect("SuertePrueba") as lucky:
                name="SuertePrueba"
                lucky.command("/raza elegir humano")
                lucky.until("Usa /raza confirmar")
                lucky.command("/raza confirmar")
                lucky.until("Raza confirmada: humano")
                prefix="!originslab "+name+" "+name+" "
                def luck_rolls():
                    output=cmd(prefix+"luck-rolls",r"LUCK_ROLLS [0-9]+ INVALID 0")
                    return int(re.search(r"LUCK_ROLLS ([0-9]+) INVALID 0",output).group(1))
                baseline=luck_rolls()
                cmd("!originsowner puntos "+name+" 100","OWNER confirmado: puntos")
                lucky.command("/atributos asignar suerte 20")
                lucky.until("Atributo asignado: suerte")
                cmd(prefix+"fishing-equip",r"FISHING_EQUIPPED [1-9][0-9]*")
                lucky.command("/atributos pesca")
                lucky.until("Pesca ORIGINS")
                for buff in (257,121,122,123):
                    slot,buff_id,duration=lucky.waitbuff(buff)
                    check(slot==lucky.slot and buff_id==buff and duration==180,
                          f"Pesca/Suerte: paquete nativo {buff} al jugador, renovación corta")
                mid=luck_rolls()
                lucky.command("/atributos asignar suerte 80")
                lucky.until("Atributo asignado: suerte")
                slot,kind,ticks=lucky.waitbuff(257)
                check(slot==lucky.slot and ticks==36600,"Pesca: Lucky superior con 100 puntos")
                top=luck_rolls()
                check(100<baseline<350 and mid>baseline and top>mid*2,
                      f"Suerte real: 0={baseline}, 20={mid}, 100={top} sobre 20000 tiradas; sobrepasa saturación")
                lucky.command("/atributos lista")
                lucky.until("Suerte ORIGINS +5.00")
                cmd("!originsowner modo observe","OWNER modo guardado: observe")
                observed=luck_rolls()
                check(100<observed<350,"Suerte: observe conserva probabilidades originales")
                cmd("!originsowner modo active","OWNER modo guardado: active")
                # Native PvP toggle; activation must no longer reject hostile players.
                lucky.send(30,struct.pack("<BB",lucky.slot,1))
                time.sleep(.4)
                lucky.command("/habilidad usar")
                lucky.until("Habilidad enviada:")
                cmd("!originsowner puntos "+name+" 99900","OWNER confirmado: puntos")
                lucky.command("/atributos asignar suerte 99900")
                lucky.until("Atributo asignado: suerte")
                lucky.command("/atributos lista")
                lucky.until("suerte: 100000/100000")
                check(luck_rolls()>19900,"Suerte extrema: 100000 puntos, PvP habilitado")
            with connect("SangreSuprema") as god:
                name="SangreSuprema"
                god.command("/raza elegir vampiro")
                god.until("Usa /raza confirmar")
                god.command("/raza confirmar")
                god.until("Raza confirmada: vampiro")
                cmd("!originsowner xp "+name+" 99000","OWNER confirmado: xp")
                god.command("/habilidades")
                god.until("Soberanía Carmesí")
                god.waitbuff(117)
                check(True,"Vampiro nivel 100: Ira nativa y pasiva de Soberanía Carmesí")
        return
    with run(lab,1,clients) as (cmd,connect):
        check(config.exists() and db.exists() and "firma enlazada" in (lab/"test-1.log").read_text(), "firma OTAPI enlazada y configuración y SQLite creadas con la DLL sola")
        check(json.loads(config.read_text())["mode"]=="active","active inicial con la DLL sola")
        original=config.read_text()
        cmd("estado","ORIGINS 0.12.31-dev .*active")
        cmd("prueba",r"\+2 HP teóricos")
        before=cmd("diagnostico","errores 0")
        check("SSC activo" in before and "SQLite v9" in before, "SSC activo y esquema 9")
        with connect("OriginsUno") as one:
            one.command("/origins")
            one.until("ORIGINS 0.12.31-dev")
            one.command("/perfil")
            one.until("Raza Sin elegir | Nivel 1 | XP 0")
            one.until("Visitas 1")
            check(sql("select blood,stage from profile")==[(0,'inicial')],"inicio sin raza, sin sangre y con perfil privado")
            first=account("OriginsUno")
            for action in ("diagnostico","recargar","prueba","guardar"):
                one.command("/origins "+action)
                one.until("Permiso requerido")
            check(True,"consulta pública y denegación de cuatro operaciones administrativas")
            with connect("OriginsDos"):
                time.sleep(1.1)
                joined=cmd("diagnostico","errores 0")
                check("Sesiones 2 | entradas 2" in joined and "apariciones 2" in joined and
                      re.search("pulsos [1-9]",joined), "dos cuentas simultáneas, apariciones y pulsos")
                check(sql("select count(*) from progress where visits=1")==[(2,)], "dos perfiles distintos en SQLite")
                cmd("guardar","Guardado solicitado para 2 perfiles")
                time.sleep(.5)
                check(sql("select count(*) from progress where played_ms>0")==[(2,)],"guardado solicitado en consola")
                config.write_text('{"mode":')
                cmd("recargar","se conserva la configuración anterior")
                cmd("prueba",r"\+2 HP teóricos")
                modified=json.loads(original)
                modified["drain"]["baseBps"]=300
                config.write_text(json.dumps(modified))
                cmd("recargar","configuración validada")
                cmd("prueba",r"\+3 HP teóricos")
                check(True, "rechazo de JSON truncado sin perder reglas y recarga válida de 200 a 300 pb")
            partial=cmd("diagnostico","errores 1")
            check("Sesiones 1 | entradas 2 | logout 1 | salidas 1" in partial, "una cuenta permanece al salir la otra")
            with connect("OriginsTres"):
                check("Sesiones 2 | entradas 3" in cmd("diagnostico","errores 1"),"nuevo ingreso sin duplicar eventos")
            if "--fast" not in sys.argv:
                limit=time.monotonic()+38
                while time.monotonic()<limit and sql("select played_ms from progress where account_id=?",(first,))[0][0]<30000:
                    time.sleep(2)
                    one.command("/origins")
                    one.until("ORIGINS 0.12.31-dev")
                check(sql("select played_ms from progress where account_id=?",(first,))[0][0]>=30000,
                      "guardado automático tras 30 s antes de la salida")
        after=cmd("diagnostico","errores 1")
        check("Sesiones 0 | entradas 3 | logout 3 | salidas 3" in after, "cero sesiones residuales")
        elapsed=sql("select played_ms from progress where account_id=?",(first,))[0][0]
        check(elapsed>0,"tiempo de la primera conexión guardado")
        # Tras la última salida TShock guarda también el mundo.
        time.sleep(6)
        with connect("OriginsUno") as same:
            same.command("/origins perfil")
            same.until("Visitas 2")
            check(sql("select count(*) from profile")==[(3,)],"la reconexión reutiliza la cuenta sin duplicar la ficha")
    # Datos de prueba sintéticos con el servidor detenido. La fase 3 aún no elige raza.
    with sqlite3.connect(db) as con:
        con.execute("update profile set race='humano',stage='despertado',xp=1234 where account_id=?",(first,))
        con.execute("update progress set level=20,free_points=6,determination=45 where account_id=?",(first,))
        con.execute("insert into attribute values(?, 'vitalidad', 15)",(first,))
        con.execute("insert into ability(account_id,code,ready_utc,rank) values(?, 'superacion', 2100000000, 3)",(first,))
    (plugins/dll.name).rename(plugins/"Origins-0.12.31-dev.dll")
    with run(lab,2,clients) as (cmd,connect):
        cmd("prueba",r"\+3 HP teóricos")
        check(True,"el reinicio conserva la configuración editada y reconoce la DLL con nombre de versión")
        with connect("OriginsUno") as same, connect("OriginsDos") as other:
            same.command("/perfil")
            same.until("Raza humano | Nivel 20 | XP 1234")
            same.until("despertado | Puntos libres 6 | Atributos 15 | Habilidades 1")
            same.until("Determinación 45")
            same.until("Visitas 3")
            other.command("/perfil")
            other.until("Raza Sin elegir | Nivel 1 | XP 0")
            other.until("Visitas 2")
            check(True, "tras reiniciar, cada cuenta recupera su propia ficha y sus visitas")
            check(sql("select played_ms from progress where account_id=?",(first,))[0][0]>=elapsed,"el tiempo acumulado sobrevive al reinicio")
    config.write_text('{"mode":')
    with run(lab,3,clients) as (cmd,connect):
        cmd("estado","suspendido")
        check(config.read_text()=='{"mode":',"el inicio con error no sobrescribe el fichero")
        with connect("OriginsCuatro"):
            config.write_text(json.dumps(dict(json.loads(original),mode="observe")))
            cmd("recargar","configuración validada")
            time.sleep(1.6)
            cmd("prueba",r"\+2 HP teóricos")
            check("Sesiones 1" in cmd("diagnostico","errores 1"),"recuperación en caliente con cuenta ya conectada")
    dbcon=sqlite3.connect(db)
    try:
        check(dbcon.execute("pragma integrity_check").fetchone()==("ok",) and
              dbcon.execute("pragma user_version").fetchone()==(9,), "integridad final de SQLite v9")
        check(dbcon.execute("select count(*),sum(visits) from progress").fetchone()==(4,7),"cuatro cuentas y siete visitas exactas")
        check(dbcon.execute("select xp,determination,level,rank,ready_utc,points from profile join progress using(account_id) join ability using(account_id) join attribute using(account_id) where account_id=?",(first,)).fetchone()==(1234,45,20,3,2100000000,15),"guardado de tiempo conserva progreso y enfriamiento")
        check(dbcon.execute("pragma foreign_key_check").fetchall()==[], "sin filas huérfanas")
        check(old.read_bytes()==b"copia aislada de pruebas","archivo de observación de la fase 2 intacto")
    finally:
        dbcon.close()

    # El complemento de laboratorio se compila y se instala solo en la instancia temporal.
    lab_project=Path(__file__).resolve().parents[1]/"CombatLab/CombatLab.csproj"
    subprocess.run(["dotnet","build",str(lab_project),"-c","Release","-m:1",
                    "-p:UseSharedCompilation=false","-p:RestorePackagesWithLockFile=false"],check=True)
    shutil.copy2(lab_project.parent/"bin/Release/net9.0/Origins.CombatLab.dll",plugins/"Origins.CombatLab.dll")
    # Real TShock, 10 cuentas nuevas, sin modificar directamente sus datos raciales.
    races=("humano","vampiro","demonio","angel","elfo","no_muerto","licantropo","draconido","enano","slime")
    with run(lab,4,clients) as (cmd,connect):
        with connect("OriginsCuatro") as anchor:
            anchor.command("/raza elegir slime")
            anchor.until("Raza no disponible")
            anchor.command("/raza confirmar")
            anchor.until("No hay elección válida")
            anchor.command("/raza elegir humano")
            anchor.until("Usa /raza confirmar")
            anchor.command("/raza cancelar")
            anchor.until("Elección cancelada")
            anchor.command("/raza confirmar")
            anchor.until("No hay elección válida")
            check(True,"exclusión de Slime sin permiso y cancelación de elección")
            cmd("!group addperm default origins.race.slime origins.skill","Group default has been modified successfully")
            anchor.command("/raza elegir humano")
            anchor.until("Usa /raza confirmar")
            anchor.command("/raza confirmar")
            anchor.until("Raza confirmada: humano")
            for idx,race in enumerate(races):
                name="OrigenRaza"+str(idx)
                with connect(name) as player:
                    player.command("/raza elegir "+race)
                    player.until("Usa /raza confirmar")
                    player.command("/raza confirmar")
                    player.until("Raza confirmada: "+race)
                    player.command("/perfil")
                    player.until("Raza "+race+" | Nivel 1 | XP 0")
                    player.command("/raza elegir humano")
                    player.until("Raza no disponible")
                    player.command("/recurso")
                    player.until("/habilidad usar")
                    player.command("/habilidades")
                    player.until("rango 0/3 | Bloqueada")
                    before_buff=player.buff_packets
                    player.command("/frenesi" if race=="vampiro" else "/habilidad usar")
                    player.until("Habilidad enviada")
                    check(player.buff_packets>before_buff,"paquete nativo de buff recibido: "+race)
                    player.command("/habilidad usar")
                    player.until("Enfriamiento")
                    aid=account(name)
                    check(sql("select race from profile where account_id=?",(aid,))==[(race,)] and
                          sql("select count(*) from ability where account_id=? and ready_utc>0",(aid,))==[(1,)],
                          "raza "+race+": selección irreversible, habilidad y cooldown en SQLite")
            with connect("OrigenRaza9") as slime:
                slime.command("/perfil")
                slime.until("Raza slime")
                slime.until("Absorciones registradas: 0")
                slime.command("/habilidad usar")
                slime.until("Enfriamiento")
                check(True,"Slime conserva identidad y enfriamiento al reconectar")
                first_lab=account("OriginsCuatro")
                last_lab=account("OrigenRaza9")
                before=sql("select xp from profile where account_id=?",(last_lab,))[0][0]
                cmd("!originslab OriginsCuatro OrigenRaza9 normal",r"caso normal HP .*finalizado")
                limit=time.monotonic()+5
                while time.monotonic()<limit and sql("select xp from profile where account_id=?",(last_lab,))!=[(before+5,)]:
                    time.sleep(.1)
                check(sql("select xp from profile where account_id=?",(last_lab,))==[(before+5,)] and
                      sql("select xp from profile where account_id=?",(first_lab,))==[(0,)] and
                      sql("select points from attribute where account_id=? and code='abs_1'",(last_lab,))==[(1,)],
                      "combate en el motor real: dos atacantes, XP y absorción solo para quien da el golpe final")
                cmd("!originslab OriginsCuatro OrigenRaza9 statue",r"caso statue HP .*finalizado")
                time.sleep(.5)
                check(sql("select xp from profile where account_id=?",(last_lab,))==[(before+5,)],
                      "enemigo de estatua excluido de la recompensa")
            # Volver a active tras probar observe explícito.
            active=json.loads(config.read_text())
            active["mode"]="active"
            config.write_text(json.dumps(active))
            cmd("recargar","configuración validada y aplicada en active")
            with connect("OrigenRaza1") as vamp:
                vamp.send(16,struct.pack("<Bhh",vamp.slot,20,100))
                time.sleep(.3)
                cmd("!originslab OriginsCuatro OrigenRaza1 hp","HP OrigenRaza1 20/100")
                started=time.monotonic()
                cmd("!originslab OriginsCuatro OrigenRaza1 health",None,immediate=True)
                packet=vamp.waitpacket(66)
                print(f"Drenaje desde orden hasta cliente local: {(time.monotonic()-started)*1000:.1f} ms",flush=True)
                slot,amount=struct.unpack("<Bh",packet[:3])
                check(slot==vamp.slot and 0<amount<=10,"curación nativa de vampiro limitada, recibida por cliente de protocolo")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,20+amount,100))
                time.sleep(.3)
                cmd("!originslab OriginsCuatro OrigenRaza1 hp",f"HP OrigenRaza1 {20+amount}/100")
                cmd("diagnostico",f"Curación enviada 1 .*sincronizadas 1 .*HP {amount} .*inciertas 0")
                check(True,"TShock acepta HP posterior y el puente confirma una sola solicitud")
                # La calidad genética puede agotar el presupuesto de curación en el primer golpe.
                # Este caso exige una segunda solicitud INDEPENDIENTE, fuera de la ventana móvil de 1000 ms.
                time.sleep(1.1)
                started=time.monotonic()
                cmd("!originslab OriginsCuatro OrigenRaza1 health",None,immediate=True)
                packet=vamp.waitpacket(66)
                print(f"Drenaje desde orden hasta cliente local: {(time.monotonic()-started)*1000:.1f} ms",flush=True)
                check(packet[0]==vamp.slot,"segundo envío independiente")
                # No responder: el puente debe caducar sin reintento.
                time.sleep(2.8)
                cmd("diagnostico",r"Curación enviada 2 .*sincronizadas 1 .*inciertas 1")
                cmd("!originslab OriginsCuatro OrigenRaza1 health",r"caso health HP .*finalizado")
                time.sleep(.3)
                cmd("diagnostico",r"Curación enviada 2 .*sincronizadas 1 .*inciertas 1")
                check(True,"sin nueva lectura no se reenvía la curación")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,19,100))
                time.sleep(.3)
                cmd("!originslab OriginsCuatro OrigenRaza1 hp","HP OrigenRaza1 19/100")
                cmd("!originslab OriginsCuatro OrigenRaza1 health",r"caso health HP .*finalizado")
                slot,amount=struct.unpack("<Bh",vamp.waitpacket(66)[:3])
                check(slot==vamp.slot and 0<amount<=10,"otro golpe vuelve a curar sin reconexión")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,19+amount,100))
                time.sleep(.3)
                cmd("diagnostico",r"Curación enviada 3 .*sincronizadas 2 .*inciertas 1")
            with connect("OrigenRaza1") as vamp:
                vamp.send(16,struct.pack("<Bhh",vamp.slot,100,100))
                time.sleep(.3)
                cmd("!originslab OriginsCuatro OrigenRaza1 hp","HP OrigenRaza1 100/100")
                cmd("!originslab OriginsCuatro OrigenRaza1 health",r"caso health HP .*finalizado")
                time.sleep(.3)
                cmd("diagnostico",r"Curación enviada 3 .*sincronizadas 2 .*inciertas 1")
                check(True,"vida completa: sin curación adicional tras reconexión")
            # Cada una de las otras nueve razas usa su pasiva real en el motor
            # y responde al paquete 66. Las condiciones ambientales se fijan
            # en el complemento de laboratorio, nunca en producción.
            checks=(("humano","health"),("demonio","health"),("angel","hp"),
                    ("elfo","hp-jungle"),("no_muerto","health-night"),
                    ("licantropo","health-night"),("draconido","health"),
                    ("enano","health"),("slime","health"))
            expected_sent=3
            expected_confirmed=2
            for race,scenario in checks:
                name="OrigenRaza"+str(races.index(race))
                with connect(name) as player:
                    player.send(16,struct.pack("<Bhh",player.slot,20,100))
                    time.sleep(.3)
                    env="hp-night" if scenario=="health-night" else ("hp-jungle" if scenario=="hp-jungle" else "hp")
                    cmd(f"!originslab OriginsCuatro {name} {env}",f"HP {name} 20/100")
                    if scenario.startswith("health"):
                        cmd(f"!originslab OriginsCuatro {name} {scenario}",rf"caso {scenario} HP .*finalizado")
                    packet=player.waitpacket(66,timeout=25)
                    slot,amount=struct.unpack("<Bh",packet[:3])
                    check(slot==player.slot and (10<amount<=80 if race=="humano" else 0<amount<=10),"pasiva nativa real: "+race)
                    player.send(16,struct.pack("<Bhh",player.slot,20+amount,100))
                    time.sleep(.3)
                    expected_sent+=1
                    expected_confirmed+=1
                    # El diagnóstico es una instantánea. Volver a consultarlo dentro
                    # del plazo de confirmación sin repetir el golpe ni el informe.
                    deadline=time.monotonic()+2
                    while True:
                        report=cmd("diagnostico",r"Curación enviada ")
                        if re.search(rf"Curación enviada {expected_sent} .*sincronizadas {expected_confirmed} ",report): break
                        if time.monotonic()>=deadline: raise AssertionError(race+" sin confirmación: "+report)
                        time.sleep(.08)
            with connect("OriginsAdapt") as slime:
                slime.command("/raza elegir slime")
                slime.until("Usa /raza confirmar")
                slime.command("/raza confirmar")
                slime.until("Raza confirmada: slime")
                for n in range(3):
                    cmd("!originslab OriginsCuatro OriginsAdapt health-zombie",r"caso health-zombie HP .*finalizado")
                aid=account("OriginsAdapt")
                limit=time.monotonic()+5
                while time.monotonic()<limit and sql("select points from attribute where account_id=? and code='abs_3'",(aid,))!=[(3,)]:
                    time.sleep(.1)
                check(sql("select points from attribute where account_id=? and code='abs_3'",(aid,))==[(3,)],"Slime registra tres bajas de zombi")
                before_buff=slime.buff_packets
                slime.command("/habilidad usar")
                slime.until("Habilidad enviada")
                check(slime.buff_packets>=before_buff+2,"Slime recibe regeneración y adaptación de zombi")
    # Semilla de laboratorio (servidor detenido): cuatro segundos antes del minuto.
    # La pérdida siguiente debe producirla el reloj del plugin real, no SQL.
    vampire_id=account("OrigenRaza1")
    with sqlite3.connect(db) as con:
        con.execute("update profile set blood=1 where account_id=?",(vampire_id,))
        con.execute("update progress set blood_clock_ms=56000 where account_id=?",(vampire_id,))
        con.execute("update ability set ready_utc=0 where account_id=?",(vampire_id,))
    with run(lab,5,clients) as (cmd,connect):
        with connect("OrigenRaza1") as vamp:
            vamp.command("/recurso")
            vamp.until("Sangre")
            limit=time.monotonic()+18
            while time.monotonic()<limit and sql("select blood from profile where account_id=?",(vampire_id,))!=[(0,)]:
                time.sleep(.2)
            check(sql("select blood from profile where account_id=?",(vampire_id,))==[(0,)],"fase 7: minuto vivo activo consume la última sangre en TShock")
            check(sql("select count(*) from mutation where kind='blood_decay' and account_id=?",(vampire_id,))[0][0]>=1,"consumo auditado mediante revisión SQLite")
            vamp.command("/frenesi")
            vamp.until("Recurso insuficiente")
            check(True,"Frenesí bloqueado a sangre cero")
            vamp.command("/perfil")
            vamp.until("drenaje suspendido")
            cmd("guardar","Guardado solicitado")
            with connect("OriginsCuatro") as anchor:
                vamp.send(16,struct.pack("<Bhh",vamp.slot,20,100))
                time.sleep(.3)
                cmd("!originslab OriginsCuatro OrigenRaza1 hp-night","HP OrigenRaza1 20/100")
                time.sleep(5.6)
                cmd("diagnostico",r"Curación enviada 0 ")
                check(True,"fase 7: sin regeneración nocturna con sangre cero")
                cmd("!originslab OriginsCuatro OrigenRaza1 health",r"caso health HP .*finalizado")
                limit=time.monotonic()+5
                while time.monotonic()<limit and sql("select blood from profile where account_id=?",(vampire_id,))!=[(1,)]:
                    time.sleep(.1)
                check(sql("select blood from profile where account_id=?",(vampire_id,))==[(1,)],"fase 7: baja válida recupera una sangre desde cero")
                cmd("diagnostico",r"Curación enviada 0 ")
                check(True,"el golpe sin sangre no drena aun cuando la baja recupera recurso")
                cmd("!originslab OriginsCuatro OrigenRaza1 hp-night","HP OrigenRaza1 20/100")
                packet=vamp.waitpacket(66)
                slot,amount=struct.unpack("<Bh",packet[:3])
                check(slot==vamp.slot and amount==1,"fase 7: regeneración nocturna vuelve con sangre y envía exactamente 1 HP")
                # Consultar el HP real del motor inmediatamente antes de responder.
                # El cliente de protocolo no ejecuta regeneración/daño vanilla.
                hp_log=cmd("!originslab OriginsCuatro OrigenRaza1 hp","HP OrigenRaza1 [0-9]+/100")
                actual=int(re.search(r"HP OrigenRaza1 ([0-9]+)/100",hp_log).group(1))
                check(0<actual<100,"HP real previo a la confirmación de regeneración")
                vamp.send(16,struct.pack("<Bhh",vamp.slot,actual+amount,100))
                time.sleep(.3)
                cmd("!originslab OriginsCuatro OrigenRaza1 hp",f"HP OrigenRaza1 {actual+amount}/100")
                cmd("diagnostico",r"Curación enviada 1 .*sincronizadas 1 .*HP 1 ")
    state=sql("select blood_clock_ms from progress where account_id=?",(vampire_id,))
    check(0<=state[0][0]<60000,"resto del minuto guardado tras desconectar")
    check(sql("select count(*) from progress join profile using(account_id) where race!='vampiro' and (blood_clock_ms!=0 or visit_blood_ms!=0)")==[(0,)],"fase 7: nueve razas sin consumo de sangre")
    check(sql("select count(*) from profile where race!='sin_elegir'")==[(13,)],"diez nuevas razas, cuentas auxiliares y perfil histórico")
    check(sql("pragma integrity_check")==[("ok",)] and sql("pragma foreign_key_check")==[],"integridad tras las fases 4 y 6")

    # Fase 8: progreso avanzado de laboratorio, preparado con servidor parado.
    # No se insertan filas de habilidad nuevas; comandos reales aprenden/mejoran.
    forms=("forma_heroica","forma_nocturna","forma_infernal","forma_celestial","forma_silvestre",
           "forma_lich","forma_bestial","forma_draconica","forma_titan","forma_colosal")
    passives=("resiliencia","sed_nocturna","sacrificio","luz_vital","savia","vigor_necrotico",
              "olfato","calor_interno","aguante","adaptacion")
    innates=("superacion","frenesi","furia","bendicion","afinidad","necrosis","instinto","llama","fortaleza","amorfo")
    with sqlite3.connect(db) as con:
        for idx,race in enumerate(races):
            aid=account("OrigenRaza"+str(idx))
            con.execute("update profile set xp=11000, blood=? where account_id=?",(100 if race=="vampiro" else 0,aid))
            con.execute("update progress set level=12,free_points=11,determination=?,blood_clock_ms=0 where account_id=?",(100 if race=="humano" else 0,aid))
            con.execute("update ability set ready_utc=0 where account_id=?",(aid,))
            if race not in ("humano","vampiro"):
                con.execute("update attribute set points=100 where account_id=? and code='recurso_racial'",(aid,))
    with run(lab,6,clients) as (cmd,connect):
        for idx,race in enumerate(races):
            name="OrigenRaza"+str(idx);aid=account(name);form=forms[idx]
            passive=passives[idx];innate=innates[idx]
            with connect(name) as player:
                player.command("/habilidad usar "+form)
                player.until("Habilidad bloqueada")
                player.command("/habilidad usar "+passive)
                player.until("Habilidad pasiva")
                player.command("/habilidad aprender "+forms[(idx+1)%len(forms)])
                player.until("Habilidad no disponible")
                player.command("/habilidad aprender "+form)
                player.until("Habilidad entrenada: "+form+" | rango 1")
                player.command("/habilidad aprender "+form)
                player.until("Habilidad ya aprendida")
                player.command("/habilidad mejorar "+form)
                player.until("Habilidad entrenada: "+form+" | rango 2")
                if race!="vampiro":
                    player.command("/habilidad mejorar "+innate)
                    player.until("Habilidad entrenada: "+innate+" | rango 2")
                    player.command("/habilidad mejorar "+passive)
                    player.until("Habilidad entrenada: "+passive+" | rango 2")
                else:
                    player.command("/habilidad mejorar "+innate)
                    player.until("Rango máximo")
                expected_points=9 if race=="vampiro" else 7
                check(sql("select free_points from progress where account_id=?",(aid,))==[(expected_points,)]
                      and sql("select rank from ability where account_id=? and code=?",(aid,form))==[(2,)],
                      "fase 8: aprendizaje, rango y gasto atómico de puntos: "+race)
                if idx==0:
                    observe=json.loads(config.read_text());observe["mode"]="observe";config.write_text(json.dumps(observe))
                    cmd("recargar","configuración validada y aplicada en observe")
                    player.command("/habilidad usar "+form)
                    player.until("Transformación requiere modo active")
                    observe["mode"]="active";config.write_text(json.dumps(observe))
                    cmd("recargar","configuración validada y aplicada en active")
                    check(sql("select ready_utc from ability where account_id=? and code=?",(aid,form))==[(0,)],"forma bloqueada en observe sin consumir")
                before_buff=player.buff_packets
                player.command("/habilidad usar "+form)
                player.until("Habilidad enviada")
                check(player.buff_packets>=before_buff+2,"forma racial: dos buffs nativos en TShock: "+race)
                player.command("/habilidad info "+form)
                player.until("rango 2/3 | Activa")
                player.command("/habilidad usar")
                player.until("Hay una habilidad activa o pendiente")
                player.command("/habilidad usar "+form)
                player.until("Enfriamiento")
                if race=="humano":
                    remaining=sql("select determination from progress where account_id=?",(aid,))
                elif race=="vampiro":
                    remaining=sql("select blood from profile where account_id=?",(aid,))
                else:
                    remaining=sql("select points from attribute where account_id=? and code='recurso_racial'",(aid,))
                check(remaining==[(60,)] and sql("select ready_utc from ability where account_id=? and code=?",(aid,innate))==[(0,)],
                      "una sola activación, sin gasto por intentos bloqueados: "+race)
                cooldown=sql("select ready_utc from ability where account_id=? and code=?",(aid,form))
                check(cooldown[0][0]>int(time.time()),"cooldown persistente de forma: "+race)
            with connect(name) as player:
                player.command("/habilidad info "+form)
                player.until("rango 2/3 | Enfriamiento")
                player.command("/habilidad usar "+form)
                player.until("Enfriamiento")
                check(sql("select ready_utc from ability where account_id=? and code=?",(aid,form))==cooldown,
                      "reconexión cancela forma sin restaurar recurso/cooldown: "+race)
    check(sql("pragma integrity_check")==[("ok",)] and sql("pragma foreign_key_check")==[],
          "fase 8: integridad SQLite con las 30 habilidades")

    # Fase 9: semilla de laboratorio cerca del siguiente nivel/objetivo.
    # Los contadores y XP siguientes solo se conceden desde bajas del motor.
    hunts=("humano_cazador","vampiro_nocturno","demonio_verdugo","angel_custodio","elfo_explorador",
           "nomuerto_espectro","lic_antiguo","dragon_escama","enano_forjador","slime_adaptativo")
    with sqlite3.connect(db) as con:
        for idx,race in enumerate(races):
            aid=account("OrigenRaza"+str(idx))
            con.execute("update profile set xp=19995 where account_id=?",(aid,))
            con.execute("update progress set level=20,free_points=0,evolution_branch=0,kills_total=24,elite_kills=5,boss_kills=1,miniboss_kills=0,mission_flags=0,blood_clock_ms=0 where account_id=?",(aid,))
        con.execute("update progress set lunar_nights=250,absorbed_hp=100000,blood_moons=30 where account_id=?",(vampire_id,))
        secret_id=account("OriginsAdapt")
        con.execute("update profile set xp=64000 where account_id=?",(secret_id,))
        con.execute("update progress set level=65,evolution_branch=0,kills_total=300,elite_kills=25,boss_kills=5,mission_flags=7 where account_id=?",(secret_id,))

    def wait_xp(aid,value):
        deadline=time.monotonic()+5
        while time.monotonic()<deadline and sql("select xp from profile where account_id=?",(aid,))!=[(value,)]:
            time.sleep(.1)
        return sql("select xp from profile where account_id=?",(aid,))==[(value,)]

    with run(lab,7,clients) as (cmd,connect):
        with connect("OriginsCuatro") as anchor:
            for idx,race in enumerate(races):
                name="OrigenRaza"+str(idx);aid=account(name);branch=hunts[idx]
                with connect(name) as player:
                    player.command("/evolucion elegir "+branch)
                    player.until("Evolución no disponible")
                    player.command("/misiones reclamar caceria")
                    player.until("Misión incompleta")
                    cmd(f"!originslab OriginsCuatro {name} normal",r"caso normal HP .*finalizado")
                    xp=19995+(6 if race=="humano" else 5)
                    check(wait_xp(aid,xp) and sql("select level,free_points,kills_total from progress where account_id=?",(aid,))==[(21,1,25)],
                          "fase 9: baja real cruza nivel 21 y concede un punto: "+race)
                    player.command("/misiones reclamar caceria")
                    player.until("Misión reclamada: caceria")
                    xp+=120 if race=="humano" else 100
                    player.command("/misiones reclamar caceria")
                    player.until("Misión ya reclamada")
                    check(wait_xp(aid,xp) and sql("select mission_flags from progress where account_id=?",(aid,))==[(1,)],
                          "misión racial persistente y sin doble premio: "+race)
                    if race=="vampiro":
                        player.command("/evolucion elegir "+branch)
                        player.until("Evolución no disponible")
                        check(sql("select evolution_branch,genetic_quality from progress where account_id=?",(aid,))[0][0]==0 and 0<=sql("select genetic_quality from progress where account_id=?",(aid,))[0][0]<=6,
                              "jerarquía vampírica independiente y genética válida persistida")
                        player.command("/xp")
                        player.until("Vampiro adulto")
                        player.command("/perfil")
                        player.until("Herencia Lunar | 250 noches")
                        player.until("protección racial progresiva")
                        player.command("/atributos lista")
                        player.until("Defensa racial +")
                        check(not ({5,114}&player.buff_ids),"Herencia Lunar conserva defensa y resistencia sin añadir buffs de umbral")
                        player.command("/especializacion confirmar sanguineo")
                        player.until("Especialización confirmada")
                        player.command("/especializacion confirmar noble")
                        player.until("Especialización permanente ya elegida")
                        player.command("/evolucion primordial confirmar")
                        player.until("Vampiro Primordial desbloqueado")
                        player.command("/atributos asignar fuerza 1")
                        player.until("Atributo asignado: fuerza")
                        check(sql("select code,points from attribute where account_id=? and code in ('or_stat_fuerza','or_vamp_spec','or_vamp_prim') order by code",(aid,))==[("or_stat_fuerza",1),("or_vamp_prim",1),("or_vamp_spec",3)],"cierre: vampiro especialización, Primordial y atributo persistidos")
                        continue
                    player.command("/evolucion elegir "+branch)
                    player.until("Usa /evolucion confirmar")
                    player.command("/evolucion cancelar")
                    player.until("Evolución cancelada")
                    player.command("/evolucion confirmar")
                    player.until("No hay evolución válida")
                    player.command("/evolucion elegir "+branch)
                    player.until("Usa /evolucion confirmar")
                    player.command("/evolucion confirmar")
                    player.until("Evolución confirmada: "+branch)
                    player.command("/evolucion elegir "+branch)
                    player.until("Evolución no disponible")
                    check(sql("select evolution_branch from progress where account_id=?",(aid,))==[(1,)],
                          "rama elegida una vez y persistida: "+race)
                    cmd(f"!originslab OriginsCuatro {name} normal",r"caso normal HP .*finalizado")
                    xp+=7 if race=="humano" else 6
                    check(wait_xp(aid,xp),"bono de caza afecta XP de baja real: "+race)
                    if race=="humano":
                        cmd(f"!originslab OriginsCuatro {name} xp-strong",r"caso xp-strong HP .*finalizado")
                        xp+=21
                        check(wait_xp(aid,xp),"EXP enemigo fuerte según HP máximo")
                        cmd(f"!originslab OriginsCuatro {name} xp-elite",r"caso xp-elite HP .*finalizado")
                        xp+=70
                        check(wait_xp(aid,xp) and sql("select elite_kills from progress where account_id=?",(aid,))==[(6,)],
                              "EXP élite real y contador de misión")
                        cmd(f"!originslab OriginsCuatro {name} xp-boss",r"caso xp-boss HP .*finalizado")
                        xp+=360
                        check(wait_xp(aid,xp) and sql("select boss_kills from progress where account_id=?",(aid,))==[(2,)],
                              "EXP de jefe pre-Hardmode real y contador de misión")
                with connect(name) as player:
                    player.command("/xp")
                    player.until("Evolución "+branch)
                    check(wait_xp(aid,xp),"XP y rama sobreviven reconexión: "+race)
                    player.command("/atributos asignar fuerza 1")
                    player.until("Atributo asignado: fuerza")
                    player.command("/atributos asignar fuerza 1")
                    player.until("Puntos libres insuficientes")
                    check(sql("select points from attribute where account_id=? and code='or_stat_fuerza'",(aid,))==[(1,)],"cierre: asignación única persistente "+race)
            with connect("OriginsAdapt") as secret:
                secret.command("/evolucion elegir slime_primigenio")
                secret.until("Usa /evolucion confirmar")
                secret.command("/evolucion confirmar")
                secret.until("Evolución confirmada: slime_primigenio")
                check(sql("select evolution_branch from progress where account_id=?",(secret_id,))==[(5,)],
                      "rama secreta Slime con hitos cumplidos")
            # Fase 12: ocupación completa del laboratorio real (cuatro clientes).
            # Alternar el atacante final sin atribuir XP/contadores a observadores ni primer atacante.
            with connect("OrigenRaza0") as human, connect("OrigenRaza1") as vampire, connect("OrigenRaza2") as demon:
                names=["OriginsCuatro","OrigenRaza0","OrigenRaza1","OrigenRaza2"]
                ids=[account(name) for name in names]
                check(len({anchor.slot,human.slot,vampire.slot,demon.slot})==4,"fase 12: cuatro clientes autenticados simultáneos")
                cmd("diagnostico",r"Sesiones 4 .*")
                def counters():
                    return {aid:sql("select xp,kills_total from profile join progress using(account_id) where account_id=?",(aid,))[0] for aid in ids}
                expected=counters()
                for i in (1,2,3,1,2,3):
                    first=names[(i+1)%4];last=names[i];old=expected[ids[i]]
                    cmd(f"!originslab {first} {last} xp-strong",r"caso xp-strong HP .*finalizado")
                    deadline=time.monotonic()+5
                    actual=counters()
                    while actual[ids[i]][1]==old[1] and time.monotonic()<deadline:
                        time.sleep(.1)
                        actual=counters()
                    check(actual[ids[i]][0]>old[0] and actual[ids[i]][1]==old[1]+1,
                          "fase 12: recompensa exclusiva del atacante final "+last)
                    check(all(actual[aid]==expected[aid] for aid in ids if aid!=ids[i]),
                          "fase 12: tres cuentas concurrentes sin crédito cruzado")
                    expected=actual
                result=cmd("diagnostico",r"Rendimiento Origins .*")
                check(re.search(r"Rendimiento Origins .*ticks [1-9][0-9]*",result)!=None,
                      "fase 12: telemetría de actualización y colas observable")
    # Real TShock authorization, not merely a mock of HasPermission.
    with run(lab,8,clients) as (cmd,connect):
        # TShock 6.2.1 includes owner and admin in its actual default hierarchy.
        # Do not duplicate or reparent its groups in the test fixture.
        cmd("!group addperm admin origins.admin",r"Group admin has been modified successfully")
        cmd("!user group OriginsCuatro owner",r"Account OriginsCuatro has been changed to group owner")
        cmd("!user group OrigenRaza0 admin",r"Account OrigenRaza0 has been changed to group admin")
        cmd("!user group OrigenRaza2 superadmin",r"Account OrigenRaza2 has been changed to group superadmin")
        cmd("!originsowner modo observe","OWNER modo guardado: observe")
        cmd("!origins owner modo active","OWNER modo guardado: active")
        check(json.loads(config.read_text())["mode"]=="active","consola cambia el modo sin jugadores conectados")
        cmd("!originsowner perfil OrigenRaza1","Cuenta conectada no encontrada")
        aid=account("OrigenRaza1");actor=account("OriginsCuatro")
        def owner_values():
            return sql("select xp,free_points,lunar_nights,blood_moons,absorbed_hp,kills_total from profile join progress using(account_id) where account_id=?",(aid,))[0]
        before=owner_values()
        with connect("OriginsCuatro") as owner, connect("OrigenRaza0") as admin, connect("OrigenRaza1") as target, connect("OrigenRaza2") as elevated:
            admin.command("/origins diagnostico")
            admin.until("ORIGINS | modo active")
            for denied in (admin,target,elevated):
                for operation in ("modo observe","perfil OrigenRaza1","xp OrigenRaza1 100","puntos OrigenRaza1 1","recurso OrigenRaza1 80","noches OrigenRaza1 10"):
                    denied.command("/originsowner "+operation)
                    denied.until("Solo grupo owner")
                denied.command("/origins owner perfil OrigenRaza1")
                denied.until("Solo grupo owner")
            check(owner_values()==before,"owner: administrador, superadmin y jugador no pueden mutar ni consultar el perfil")
            check(json.loads(config.read_text())["mode"]=="active","modo protegido de administradores")
            for mode in ("observe","active"):
                owner.command("/originsowner modo "+mode)
                owner.until("OWNER modo guardado: "+mode)
                cmd("estado","ORIGINS 0.12.31-dev .*"+mode)
                check(json.loads(config.read_text())["mode"]==mode,"modo persistente desde el juego: "+mode)
            owner.command("/origins owner perfil OrigenRaza1")
            owner.until("OWNER perfil | vampiro")
            owner.command("/originsowner xp OrigenRaza1 123")
            owner.until("OWNER confirmado: xp")
            owner.command("/originsowner puntos OrigenRaza1 7")
            owner.until("OWNER confirmado: puntos")
            owner.command("/originsowner recurso OrigenRaza1 80")
            owner.until("OWNER confirmado: recurso")
            owner.command("/originsowner noches OrigenRaza1 10")
            owner.until("OWNER confirmado: noches")
            owner.command("/originsowner noches OrigenRaza0 10")
            owner.until("Noches: solo vampiros")
            after=owner_values()
            check(after[0]==before[0]+123 and after[1]>=before[1]+7 and after[2]==before[2]+10 and after[3:]==before[3:],
                  "owner: cambios exactos sin falsificar bajas, sangre absorbida ni lunas de sangre")
            check(sql("select blood from profile where account_id=?",(aid,))==[(80,)],"owner: recurso persistido")
            check(sql("select kind from mutation where account_id=? and kind like 'owner_%' order by kind",(aid,))==
                  [(f"owner_noches_{actor}",),(f"owner_puntos_{actor}",),(f"owner_recurso_{actor}",),(f"owner_xp_{actor}",)],"owner: auditoría actor y objetivo en SQLite")
            cmd("!originsowner perfil OrigenRaza1","OWNER perfil .*vampiro")
            cmd("!originsowner recurso OrigenRaza1 101","Cantidad inválida")
            for action,amount in (("xp",1),("puntos",2),("recurso",77),("noches",3)):
                cmd(f"!originsowner {action} OrigenRaza1 {amount}","OWNER confirmado: "+action)
            final=owner_values()
            check(final[0]==after[0]+1 and final[1]>=after[1]+2 and final[2]==after[2]+3 and final[3:]==after[3:] and
                  sql("select blood from profile where account_id=?",(aid,))==[(77,)],"consola: cambios confirmados en el perfil correcto")
            check(sql("select kind from mutation where account_id=? and kind like 'owner_%_console' order by kind",(aid,))==
                  [("owner_noches_console",),("owner_puntos_console",),("owner_recurso_console",),("owner_xp_console",)],"consola: auditoría separada de cuentas owner")
        with connect("Vitalidad55") as vamp:
            name="Vitalidad55"
            cmd("!originslab "+name+" "+name+" hp","HP "+name)
            vamp.command("/raza elegir vampiro")
            vamp.until("Usa /raza confirmar")
            vamp.command("/raza confirmar")
            vamp.until("Raza confirmada: vampiro")
            aid=account(name)
            if sql("select genetic_quality from progress where account_id=?",(aid,))!=[(6,)]:
                cmd("!originsowner calidad "+name+" divina","OWNER confirmado: calidad")
            cmd("!originsowner puntos "+name+" 55","OWNER confirmado: puntos")
            vamp.command("/atributos asignar vitalidad 55")
            vamp.until("Atributo asignado: vitalidad")
            vamp.command("/atributos lista")
            vamp.until("frecuencia x3.20")
            check(sql("select points from attribute where account_id=? and code='or_stat_vitalidad'",(aid,))==[(55,)],"55 puntos persistidos")
            vamp.send(16,struct.pack("<Bhh",vamp.slot,20,100))
            time.sleep(.3)
            cmd("!originslab "+name+" "+name+" hp","HP "+name+" 20/100")
            start=time.monotonic()
            cmd("!originslab "+name+" "+name+" hp-night","HP "+name+" 20/100")
            previous=start
            for pulse in range(2):
                packet=vamp.waitpacket(66)
                now=time.monotonic()
                slot,amount=struct.unpack("<Bh",packet[:3])
                check(slot==vamp.slot and 5<=amount<=10,"Vitalidad: cura nativa acelerada y limitada")
                elapsed=now-previous
                print(f"VITALIDAD55 | pulso {pulse+1} | {elapsed:.3f} s | +{amount} HP",flush=True)
                check(1.20<=elapsed<2.70,"Vitalidad: pulso de aproximadamente 1.56 segundos")
                previous=now
                hp_log=cmd("!originslab "+name+" "+name+" hp-night","HP "+name+" [0-9]+/100")
                hp=int(re.search("HP "+name+r" (\d+)/100",hp_log).group(1))
                vamp.send(16,struct.pack("<Bhh",vamp.slot,min(100,hp+amount),100))
                time.sleep(.25)
            vamp.command("/recurso")
            vamp.until("cada 1.563s")
            check(True,"Vitalidad: intervalo preciso visible para el jugador")
    check(sql("pragma integrity_check")==[("ok",)] and sql("pragma foreign_key_check")==[] and sql("pragma user_version")==[(9,)],
          "fase 12: integridad v8 tras combate multijugador y evoluciones")

if __name__=="__main__":
    with tempfile.TemporaryDirectory(prefix="defense-") as tmp:
        smoke(Path(tmp),True)
    print("RESULTADO | Integración aprobada")

