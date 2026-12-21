using Origins.Application;
using Terraria.ID;
using Microsoft.Data.Sqlite;
using Origins.Core;
using Origins.Data;
using Origins.Domain;
using System.Text.Json;
using System.Text.Json.Nodes;

var total = 0;
var failed = 0;
var root = Path.Combine(Path.GetTempPath(), $"origins-tests-{Guid.NewGuid():N}");
Directory.CreateDirectory(root);

void Test(string title, Action action)
{
    total++;
    try
    {
        action();
        Console.WriteLine($"OK {total:00} | {title}");
    }
    catch (Exception e)
    {
        failed++;
        Console.Error.WriteLine($"FALLO {total:00} | {title} | {e}");
    }
}
static void Assert(bool test)
{
    if (!test) throw new Exception("Condición incumplida.");
}
static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception("Faltó " + typeof(T).Name);
}
string Fresh()
{
    var path = Path.Combine(root, Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(path);
    return path;
}
static object? Sql(string folder, string sql)
{
    using var db = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(folder, Database.FileName), Pooling = false, ForeignKeys = true
    }.ToString());
    db.Open();
    using var cmd = db.CreateCommand();
    cmd.CommandText = sql;
    return cmd.ExecuteScalar();
}
var json = Resource.Read("vampiro.json");
var rules = Rules.Parse(json);

Test("Owner: autorización exacta sin herencia, comodines ni grupo temporal para jugadores", () =>
{
    Assert(OwnerOperations.Allowed(true,true,true,"owner","owner"));
    foreach(var group in new[]{"admin","superadmin","default","OWNER","*","guest","child", ""})
    {
        Assert(!OwnerOperations.Allowed(true,true,true,group,group));
        Assert(!OwnerOperations.Allowed(true,true,true,"owner",group));
        Assert(!OwnerOperations.Allowed(true,true,true,group,"owner"));
    }
    Assert(!OwnerOperations.Allowed(false,true,true,"owner","owner"));
    Assert(!OwnerOperations.Allowed(true,false,true,"owner","owner"));
    Assert(!OwnerOperations.Allowed(true,true,false,"owner","owner"));
    Assert(!OwnerOperations.Allowed(true,true,true,"owner",null));
});
Test("Owner: mutaciones limitadas para diez razas, sin premios de combate ni hitos falsos", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    foreach(var race in Races.All.Values)
    {
        var state=Races.Choose(p,race.Id,true,rules,1000).Next;
        var target=p with { State=state };
        var xp=OwnerOperations.Prepare(target,rules,42,"xp",10000).Change!;
        var viaConsole=OwnerOperations.PrepareConsole(target,rules,"xp",10000).Change!;
        Assert(viaConsole.Kind=="owner_xp_console"&&viaConsole.Next==xp.Next);
        Assert(OwnerOperations.PrepareConsole(target,rules,"puntos",-1).Change==null);
        Assert(xp.Kind=="owner_xp_42"&&xp.Next.Xp==10000&&xp.Next.Level==11);
        Assert(xp.Next.FreePoints==state.FreePoints+10+(race.Id=="humano"?1:0));
        Assert(xp.Next.Evolution==state.Evolution);
        var points=OwnerOperations.Prepare(target,rules,42,"puntos",10).Change!;
        Assert(points.Next.FreePoints==state.FreePoints+10);
        var resource=OwnerOperations.Prepare(target,rules,42,"recurso",87).Change!;
        Assert(RacialSkills.Resource(resource.Next)==87);
        Assert(OwnerOperations.Prepare(target,rules,42,"recurso",101).Change==null);
        Assert(OwnerOperations.Prepare(target,rules,42,"xp",0).Change==null);
        Assert(OwnerOperations.Prepare(target,rules,42,"puntos",-1).Change==null);
        Assert(OwnerOperations.Prepare(target,rules,0,"xp",100).Change==null);
        var nights=OwnerOperations.Prepare(target,rules,42,"noches",100000).Change;
        if(race.Id=="vampiro")
            Assert(nights!=null&&nights.Next.Evolution.LunarNights==100000&&nights.Next.Evolution.BloodMoons==state.Evolution.BloodMoons&&nights.Next.Evolution.AbsorbedHp==state.Evolution.AbsorbedHp);
        else Assert(nights==null);
    }
});
Test("Perfil: conserva cifras históricas y no suma contadores internos como atributos", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    var state=p.State with { Attributes=p.State.Attributes.SetItem("vitalidad",15).SetItem("or_stat_fuerza",2).SetItem("or_vamp_spec",3)
        .SetItem("or_res_frac",999999).SetItem("abs_1",20).SetItem("recurso_racial",50) };
    Assert(AttributeEngine.DisplayTotal(state)==17&&AttributeEngine.Points(state,"vitalidad")==0);
});
Test("Cierre: cien atributos de las diez razas y 70 genéticas con gasto atómico", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    int[] rolls=[0,1000,7000,8500,9400,9800,9980];
    foreach(var race in Races.All.Values)
    foreach(var quality in Enum.GetValues<GeneticQuality>())
    {
        var state=Races.Choose(p,race.Id,true,rules,rolls[(int)quality]).Next with { FreePoints=10 };
        foreach(var id in AttributeEngine.All)
        {
            var next=AttributeEngine.Assign(p with { State=state },id,1,true).Change!;
            state=next.Next;
            Assert(AttributeEngine.Points(state,id)==1);
            double expected=id==AttributeEngine.Affinity(race.Id)?1+GeneticsEngine.Advantage(.2,quality):1;
            Assert(Math.Abs(AttributeEngine.Effective(state,id)-expected)<1e-9);
        }
        Assert(state.FreePoints==0&&AttributeEngine.All.Sum(id=>AttributeEngine.Points(state,id))==10);
        Assert(AttributeEngine.Assign(p with { State=state },"fuerza",1,true).Change==null);
        Assert(AttributeEngine.Assign(p with { State=state },"or_vamp_prim",1,true).Change==null);
        Assert(RacialEffects.Damage(state,1000,true,20,100,LunarEvent.None)>1000);
        Assert(RacialPassives.RateExact(state,rules,20,100,false,true)>0);
        Assert(RacialPassives.RecoveryExact(state,rules,false,true,true).Hp>0);
    }
});
Test("Fuerza 99 y Dominio infernal: multiplicadores, genética, límites y salida inmediata", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    foreach(var race in Races.All.Keys)
    foreach(int roll in new[]{0,1000,9999})
    {
        var state=Races.Choose(p,race,true,rules,roll).Next with { FreePoints=99 };
        state=AttributeEngine.Assign(p with { State=state },"fuerza",99,true).Change!.Next;
        double force=1+AttributeEngine.DamagePercent(state,false)/100d;
        int expected=(int)Math.Round(100*force);
        int hellExpected=(int)Math.Round(100*force*(race=="demonio"?1.25:1));
        Assert(RacialEffects.Damage(state,100,false,100,100,LunarEvent.None,false)==expected);
        Assert(RacialEffects.Damage(state,100,false,100,100,LunarEvent.None,true)==hellExpected);
        Assert(RacialEffects.Damage(state,100,false,100,100,LunarEvent.None,false)==expected);
        Assert(RacialEffects.Damage(state,0,false,100,100,LunarEvent.None,true)==0);
    }
    Assert(!RacialEffects.InUnderworld(15999,1000,1200));
    Assert(RacialEffects.InUnderworld(16000,1000,1200));
    Assert(RacialEffects.InUnderworld(19199,1000,1200));
    Assert(!RacialEffects.InUnderworld(19200,1000,1200));
    Assert(!RacialEffects.InUnderworld(double.NaN,1000,1200));
});
Test("No muerto: ventana innata 50% inclusivo, 30s, renovación a 15s, sin extender restauraciones", () =>
{
    Assert(NecroticWindow.Buff==59);
    Assert(NecroticWindow.Critical(50,100)&&NecroticWindow.Critical(187,375)&&NecroticWindow.Critical(200,400));
    Assert(!NecroticWindow.Critical(51,100)&&!NecroticWindow.Critical(188,375)&&!NecroticWindow.Critical(201,400));
    Assert(!NecroticWindow.Critical(0,100)&&!NecroticWindow.Critical(1,0));
    var empty=new NecroticWindow();
    Assert(empty.Advance(1000,true,51,100)==empty&&empty.Advance(1000,false,50,100)==empty);
    var initial=empty.Advance(1000,true,50,100);
    Assert(initial==new NecroticWindow(31000,16000)&&initial.Ticks(1000)==1800);
    Assert(initial.Advance(15999,true,1,100)==initial&&initial.Ticks(15999)==901);
    var renewed=initial.Advance(16000,true,50,100);
    Assert(renewed==new NecroticWindow(46000,31000));
    Assert(renewed.Advance(31000,true,51,100)==renewed&&renewed.Ticks(45999)==1);
    Assert(renewed.Advance(46000,true,51,100).Ticks(46000)==0);
    var paused=initial.Advance(2000,false,50,100);
    Assert(paused.Until==0&&paused.Ready==16000&&paused.Advance(3000,true,1,100)==paused);
    Assert(paused.Advance(16000,true,1,100).Ticks(16000)==1800);
});
Test("No muerto: prioridad sagrada, Shadow, Ninja y Cerebro; no acumula eventos", () =>
{
    var holy=NecroticFallback.Start(1000);
    Assert(holy.Flag==0&&!holy.Due(2000)&&holy.ObserveBuff(2000,true)==holy);
    Assert(holy.ObserveBuff(1399,false)==holy);
    var shadow=holy.ObserveBuff(1400,false);
    Assert(shadow.Stage==1&&shadow.Flag==2&&shadow.Due(1400));
    Assert(shadow.Failed(1400)==shadow); // no cambio antes del despacho
    var sent=shadow.Sent(1400);
    Assert(!sent.Due(2199)&&sent.Due(2200));
    var ninja=sent.Failed(1500);
    Assert(ninja.Stage==2&&ninja.Flag==1&&!ninja.Due(2199)&&ninja.Due(2200));
    var brain=ninja.Sent(2200).Failed(2300);
    Assert(brain.Stage==3&&brain.Flag==4&&brain.Due(3000));
    Assert(brain.Sent(3000).Failed(3100).Stage==3);
});
Test("No muerto: vigor, bajas nocturnas, resistencia y habilidades originales", () =>
{
    using var store=new ProfileStore(Db());var profile=Join(store,Player());
    var state=Races.Choose(profile,"no_muerto",true,rules,1000).Next;
    var innate=AbilityCatalog.All["necrosis"];var form=AbilityCatalog.All["forma_lich"];
    Assert(innate.Buff==BuffID.Endurance&&innate.Cost==25&&innate.Duration==20&&innate.Cooldown==110);
    Assert(form.Buff==BuffID.Ironskin&&form.ExtraBuff==BuffID.Regeneration&&form.LevelFor(1)==6);
    Assert(RacialPassives.RecoveryExact(state,rules,true,false,false).Hp==0);
    Assert(RacialPassives.RecoveryExact(state,rules,false,false,false).Hp>0&&RacialPassives.RecoveryExact(state,rules,false,false,false).Seconds==6);
    Assert(RacialPassives.KillHealExact(state,false,false,20,100)>0&&RacialPassives.KillHealExact(state,true,false,20,100)>RacialPassives.KillHealExact(state,false,false,20,100));
    Assert(RacialPassives.KillHealExact(state,true,true,20,100)==0);
    var empty=RacialSkills.SetResource(state,0);
    Assert(RacialPassives.RecoveryExact(empty,rules,false,false,false).Hp==0&&RacialPassives.KillHealExact(empty,true,false,20,100)==0);
    var points=state with { Attributes=state.Attributes.SetItem(AttributeEngine.Key("resistencia"),100) };
    Assert(AttributeEngine.Resistance(points)>25&&AttributeEngine.NativeResistance(points));
});
Test("Lava: solo hitboxes finitos dentro del mundo alcanzan la colisión nativa", () =>
{
    Assert(RacialPassives.ValidLiquidHitbox(160,320,20,42,4200,1200));
    Assert(!RacialPassives.ValidLiquidHitbox(float.NaN,320,20,42,4200,1200));
    Assert(!RacialPassives.ValidLiquidHitbox(160,float.PositiveInfinity,20,42,4200,1200));
    Assert(!RacialPassives.ValidLiquidHitbox(-1,320,20,42,4200,1200));
    Assert(!RacialPassives.ValidLiquidHitbox(160,19200,20,42,4200,1200));
    Assert(!RacialPassives.ValidLiquidHitbox(160,320,0,42,4200,1200));
});
Test("Demonio: inmunidad nativa a lava y bloques calientes desde nivel 1, sin furia", () =>
{
    using var store=new ProfileStore(Db());var profile=Join(store,Player());
    foreach(var race in Races.All.Keys)
        foreach(int roll in new[]{0,1000,9999})
        {
            var state=RacialSkills.SetResource(Races.Choose(profile,race,true,rules,roll).Next,0);
            Assert(RacialPassives.InfernalBuff(state)==(race=="demonio"?BuffID.ObsidianSkin:0));
        }
    Assert(RacialPassives.InfernalDurationTicks==360&&
        RacialPassives.InfernalRefreshTicks>=120&&RacialPassives.InfernalRefreshTicks<RacialPassives.InfernalDurationTicks);
});
Test("Supervivencia absoluta: cinco tramos, límites y escalado", () =>
{
    using var store=new ProfileStore(Db());
    var human=Races.Choose(Join(store,Player()),"humano",true,rules,1000).Next;
    var p=human with { Level=50,Xp=49000,Evolution=new(2,250,10,3,0,0) };
    Assert(AbsoluteSurvival.Roll(human,50,400,0)==null);
    Assert(AbsoluteSurvival.Roll(p with { Race="elfo" },50,400,0)==null);
    Assert(AbsoluteSurvival.Roll(p,50,0,0)==null);
    for(int charge=0;charge<=50;charge++)
    for(int roll=0;roll<100;roll++)
    {
        var result=AbsoluteSurvival.Roll(p,charge,400,roll);
        Assert(result.HasValue==(roll<charge/10*20));
        if(result.HasValue) Assert(result.Value==new Rescue(charge/10*20,3000,60000));
    }
    var high=p with { Attributes=p.Attributes.SetItem("or_stat_adaptabilidad",75)
        .SetItem("or_stat_inteligencia",100000).SetItem("or_stat_dominio",100000).SetItem("or_stat_vitalidad",100000) };
    Assert(AbsoluteSurvival.Roll(high,50,400,99)==new Rescue(200,9000,10000));
    var shield=new HumanoidAdaptation();
    Assert(AbsoluteSurvival.Gain(p)==2&&AbsoluteSurvival.Gain(high)==5);
    for(int i=0;i<10;i++) shield.Record(i,AbsoluteSurvival.Gain(high));
    Assert(shield.Current(10)==50);
});
Test("Adaptación gradual, caducidad, independencia y resistencia multiplicativa", () =>
{
    var shield=new HumanoidAdaptation();
    for(int i=0;i<30;i++) Assert(shield.Record(1000L*i)==Math.Min(50,i*2));
    Assert(shield.Current(39000)==50&&shield.Current(40999)==50&&shield.Current(41000)==48);
    Assert(shield.Current(89000)==0&&shield.Record(89000)==0&&shield.Current(89001)==2);
    Assert(new HumanoidAdaptation().Current(89001)==0);
    shield.Reset();
    Assert(shield.Current(89001)==0);
    using var store=new ProfileStore(Db());
    var p=Races.Choose(Join(store,Player()),"humano",true,rules,1000).Next;
    var b=RacialEffects.Protection(p,LunarEvent.None);
    double carry=0;
    Assert(DamageProtection.Compensation(100,0,1,b,ref carry,adaptation:80)==50);
    var fortified=b with { Resistance=20 };
    Assert(DamageProtection.Compensation(100,0,1,fortified,ref carry,false,50)==60);
    Assert(DamageProtection.Compensation(90,0,1,fortified,ref carry,true,50)==50);
    Assert(DamageProtection.Compensation(100,0,1,b with { Resistance=94 },ref carry,false,50)==95);
    Assert(DamageProtection.Compensation(1,0,1,b,ref carry,false,50)==0);
});
Test("Resistencia porcentual: 7/40/50/100 puntos, fracciones y afinidad, sin defensa plana", () =>
{
    using var store=new ProfileStore(Db());var profile=Join(store,Player());
    var p=Races.Choose(profile,"vampiro",true,rules,9999).Next;
    double carry=0;
    Assert(DamageProtection.Compensation(20,4,.5,RacialEffects.Protection(p,LunarEvent.None),ref carry)==0);
    p=p with { Attributes=p.Attributes.SetItem(AttributeEngine.Key("resistencia"),7) };
    var bonus=RacialEffects.Protection(p,LunarEvent.None);
    Assert(bonus.DefenseFlat==0&&Math.Abs(bonus.Resistance-1.75)<1e-9&&!AttributeEngine.NativeResistance(p));
    Assert(DamageProtection.Compensation(60,4,.5,bonus,ref carry)==1);
    carry=0; int sum=0;
    for(int i=0;i<10;i++) sum+=DamageProtection.Compensation(20,0,.5,bonus,ref carry);
    Assert(sum==3&&Math.Abs(carry-.5)<1e-9);
    p=p with { Attributes=p.Attributes.SetItem(AttributeEngine.Key("resistencia"),40) };
    bonus=RacialEffects.Protection(p,LunarEvent.None);
    carry=0; Assert(AttributeEngine.NativeResistance(p)&&bonus.Resistance==10&&DamageProtection.Compensation(90,0,1,bonus,ref carry,true)==0);
    Assert(DamageProtection.Compensation(100,0,1,bonus,ref carry)==10);
    p=p with { Attributes=p.Attributes.SetItem(AttributeEngine.Key("resistencia"),50) };
    bonus=RacialEffects.Protection(p,LunarEvent.None);
    carry=0; Assert(bonus.Resistance==12.5&&DamageProtection.Compensation(90,0,.5,bonus,ref carry,true)==2&&Math.Abs(carry-.5)<1e-9);
    p=p with { Attributes=p.Attributes.SetItem(AttributeEngine.Key("resistencia"),100) };
    bonus=RacialEffects.Protection(p,LunarEvent.None);
    carry=0; Assert(bonus.Resistance==25&&bonus.DefenseFlat==0&&DamageProtection.Compensation(100,0,.5,bonus,ref carry)==25);
    carry=0; Assert(DamageProtection.Compensation(90,0,.5,bonus,ref carry,true)==15);
    carry=0; Assert(DamageProtection.Compensation(90,0,1,bonus,ref carry,true)==15); // no factor of difficulty on %
    Assert(DamageProtection.Compensation(1,0,1,bonus,ref carry,true)==0);
    var undead=p with { Race="no_muerto" };
    Assert(Math.Abs(AttributeEngine.Resistance(undead)-31.25)<1e-9);
    var aged=p with { Evolution=p.Evolution with { LunarNights=100 } };
    Assert(RacialEffects.Protection(aged,LunarEvent.None).DefenseFlat==25);
});
Test("Protección: exige pérdida real no letal, serial nuevo, sin sanar por encima de la pérdida", () =>
{
    Assert(DamageProtection.Matches(100,150,80,100,60,60,100,20));
    Assert(!DamageProtection.Matches(100,150,80,100,80,60,100,20));
    Assert(!DamageProtection.Matches(100,150,80,100,60,80,100,20));
    Assert(!DamageProtection.Matches(100,150,80,100,60,59,100,20));
    Assert(!DamageProtection.Matches(100,2101,80,100,60,60,100,20));
    Assert(!DamageProtection.Matches(100,150,80,100,0,0,100,80));
    var h=new HealthSync();
    Assert(h.Fixed(1,10,70,100,10,1) is {Amount:10});
    Assert(h.Observe(80,100,2)==Outcome.Confirmed);
    Assert(h.Available(3,10)==0);
    Assert(h.Protect(2,20,50,60,100,3) is {Amount:19});
    Assert(h.Protect(3,20,19,60,100,3)==null);
    Assert(h.Observe(79,100,4)==Outcome.Confirmed);
    Assert(h.Protect(3,20,19,60,100,4)==null);
    Assert(h.Protect(4,25,24,79,100,5)==null);
    Assert(h.Protect(5,10,1,0,100,6)==null);
});
Test("Vitalidad: regeneración más frecuente, cantidad intacta, condiciones y afinidad", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    var vampire=Races.Choose(p,"vampiro",true,rules,9999).Next;
    Assert(vampire.Evolution.GeneticQuality==(int)GeneticQuality.Divine);
    int previous=int.MaxValue;
    for(int n=0;n<=100;n++)
    {
        var state=vampire with { Attributes=vampire.Attributes.SetItem(AttributeEngine.Key("vitalidad"),n) };
        var terms=RacialPassives.RecoveryExact(state,rules,false,false,false);
        int interval=RacialPassives.RecoveryIntervalMs(state,terms.Seconds);
        Assert(Math.Abs(terms.Hp-(1.25+.05*n)*(1+.005*n))<1e-9);
        Assert(interval<previous);
        previous=interval;
        Assert(RacialPassives.RecoveryExact(state,rules,true,false,false).Hp==0);
        Assert(RacialPassives.RecoveryExact(RacialSkills.SetResource(state,0),rules,false,false,false).Hp==0);
        Assert(RacialPassives.RateExact(state,rules,20,100,false,false)==RacialPassives.RateExact(vampire,rules,20,100,false,false));
        if(n==0) Assert(interval==5000);
        if(n==55) Assert(interval==1563);
        if(n==100) Assert(interval==1000);
    }
    var angel=Races.Choose(p,"angel",true,rules,9999).Next;
    angel=angel with { Attributes=angel.Attributes.SetItem(AttributeEngine.Key("vitalidad"),100) };
    Assert(AttributeEngine.Effective(angel,"vitalidad")==125);
    Assert(RacialPassives.RecoveryIntervalMs(angel,5)==833);
});
Test("Vitalidad: pulsos en milisegundos, cambio en vivo, confirmación y reinicio", () =>
{
    var h=new HealthSync();
    Assert(!h.PulseMs(0,5000,true));
    Assert(!h.PulseMs(1500,1563,true)&&h.PulseMs(1563,1563,true));
    Assert(h.Fixed(1,5,40,100,10,1563) is {Amount:5});
    Assert(!h.PulseMs(3126,1563,true));
    Assert(h.Observe(45,100,3130)==Outcome.Confirmed);
    Assert(h.PulseMs(3131,1563,true)&&!h.PulseMs(3132,1563,true));
    Assert(!h.PulseMs(4000,0,false)&&!h.PulseMs(9000,1563,true));
    Assert(!h.PulseMs(10562,1563,true)&&h.PulseMs(10563,1563,true));
    double fraction=0;int sum=0;
    for(int i=0;i<10;i++) sum+=GeneticsEngine.Accumulate(ref fraction,5.1);
    Assert(sum==51);
});
Test("Cierre: puntos persistentes, duplicados, límite, fracciones y afinidad", () =>
{
    var folder=Db();using var store=new ProfileStore(folder);var v=Player();var p=Join(store,v);
    var chosen=Races.Choose(p,"vampiro",true,rules,1000);
    p=store.Apply(v,chosen with { Next=chosen.Next with { FreePoints=100000 } },201).Current;
    var assignment=AttributeEngine.Assign(p,"resistencia",100000,true).Change!;
    var saved=store.Apply(v,assignment,202);
    Assert(saved.Result==Commit.Saved&&saved.Current.State.FreePoints==0&&AttributeEngine.Points(saved.Current.State,"resistencia")==100000);
    Assert(store.Apply(v,assignment,203).Result==Commit.Duplicate);
    Assert(AttributeEngine.Assign(saved.Current with { State=saved.Current.State with { FreePoints=1 } },"resistencia",1,true).Change==null);
    var b=RacialEffects.Protection(saved.Current.State,LunarEvent.None);
    Assert(b.DefenseFlat==0&&b.Resistance==95&&AttributeEngine.NativeResistance(saved.Current.State));
    var state=saved.Current.State with { Attributes=saved.Current.State.Attributes.SetItem(AttributeEngine.Key("suerte"),1) };
    int sum=0;
    for(int i=0;i<100;i++) { state=AttributeEngine.RewardFraction(state,"suerte","or_xp_frac",5,out int extra);sum+=extra; }
    Assert(sum==2&&state.Attributes.GetValueOrDefault("or_xp_frac")==500000);
});
Test("Cierre: las tres especializaciones y Primordial son independientes de jerarquía y genética", () =>
{
    using var store=new ProfileStore(Db());var v=Player();var p=Join(store,v);
    var chosen=Races.Choose(p,"vampiro",true,rules,1000);
    p=store.Apply(v,chosen,201).Current;
    foreach(var path in new[]{VampirePath.Berserker,VampirePath.Noble,VampirePath.Sanguine})
    {
        var changed=VampirePaths.Choose(p,path,true).Change!.Next;
        Assert(VampirePaths.Current(changed)==path&&changed.Evolution==p.State.Evolution);
        Assert(VampirePaths.Choose(p with { State=changed },path,true).Change==null);
        var bonus=VampirePaths.Bonus(changed,20,100);
        if(path==VampirePath.Berserker) Assert(Math.Abs(bonus.DamageMultiplier-1.2)<1e-9);
        if(path==VampirePath.Noble) Assert(bonus.Defense==8&&bonus.Resistance==10&&bonus.HealingMultiplier==1.1);
        if(path==VampirePath.Sanguine) Assert(bonus.DrainBps==200&&bonus.HealingMultiplier==1.2);
    }
    Assert(VampirePaths.Unlock(p,true).Change==null);
    var spec=VampirePaths.Choose(p,VampirePath.Noble,true).Change!;
    p=store.Apply(v,spec,202).Current;
    p=store.Apply(v,new Change(Guid.NewGuid(),"test_milestones",p.Revision,p.State with { Evolution=p.State.Evolution with { AbsorbedHp=100000,BloodMoons=30 } }),203).Current;
    var unlocked=store.Apply(v,VampirePaths.Unlock(p,true).Change!,204).Current;
    Assert(VampirePaths.Primordial(unlocked.State)&&VampirePaths.Current(unlocked.State)==VampirePath.Noble);
    Assert(unlocked.State.Evolution==p.State.Evolution&&VampirePaths.Unlock(unlocked,true).Change==null);
    Assert(RacialEffects.Damage(unlocked.State,100,false,100,100,LunarEvent.None)==121);
    Assert(RacialPassives.RateExact(unlocked.State,rules,60,100,false,false)==300);
    Assert(RacialEffects.Protection(unlocked.State,LunarEvent.None).Resistance==20);
    var other=unlocked.State with { Race="humano" };
    Assert(!VampirePaths.Primordial(other)&&VampirePaths.Current(other)==VampirePath.None);
});
Test("Herencia lunar: antigüedad al anochecer y lunas de sangre independientes", () =>
{
    using var store=new ProfileStore(Db());var visit=Player();var original=Join(store,visit);
    var p=store.Apply(visit,Races.Choose(original,"vampiro",true,rules,9999),201).Current;
    var id=Guid.NewGuid();
    var dusk=EvolutionEngine.CreditLunarProgress(p,1,0,id)!;
    var result=store.Apply(visit,dusk,202);
    Assert(result.Result==Commit.Saved&&result.Current.State.Evolution.LunarNights==1&&result.Current.State.Evolution.BloodMoons==0);
    Assert(store.Apply(visit,dusk,203).Result==Commit.Duplicate);
    var dawn=EvolutionEngine.CreditLunarProgress(result.Current,0,1,Guid.NewGuid())!;
    var after=store.Apply(visit,dawn,204).Current;
    Assert(after.State.Evolution.LunarNights==1&&after.State.Evolution.BloodMoons==1);
    Assert(EvolutionEngine.CreditLunarProgress(after,0,0,Guid.NewGuid())==null);
    Assert(EvolutionEngine.CreditLunarProgress(after,1,0,Guid.Empty)==null);
    Assert(EvolutionEngine.CreditLunarProgress(after with {State=after.State with {Race="humano"}},1,0,Guid.NewGuid())==null);
});
Test("Fase 12: cohorte lunar excluye muerte, reconexión y llegada tardía", () =>
{
    var cohort=new NightAttendance();
    var a=new Session(1,1); var b=new Session(2,2); var c=new Session(3,3);
    cohort.Add(0,a,10); cohort.Add(1,b,20); cohort.Add(2,c,30);
    var active=new Dictionary<int,(Session Token,long Epoch)>
        { [0]=(a,10), [1]=(b,21), [2]=(new Session(3,4),30), [3]=(new Session(4,5),40) };
    cohort.Prune(active,static (sessions,slot,token,epoch)=>sessions.TryGetValue(slot,out var value)&&value==(token,epoch));
    Assert(cohort.Count==1&&cohort.Completed().Single()==a);
    cohort.Clear(); Assert(cohort.Count==0);
});
Test("Fase 12: métricas de actualización y umbral de 60 Hz", () =>
{
    var metrics=new UpdateMetrics();
    Assert(metrics.Snapshot()==(0L,0d,0d,0L));
    long hz=System.Diagnostics.Stopwatch.Frequency;
    metrics.Record(0); metrics.Record(hz/10);
    var stats=metrics.Snapshot();
    Assert(stats.Samples==2&&stats.OverBudget==1&&Math.Abs(stats.MeanMs-50)<.01&&Math.Abs(stats.PeakMs-100)<.01);
});
Test("Fase 12: 64 sesiones concurrentes, 256 recompensas aisladas", () =>
{
    var folder=Db();
    using var engine=new PlayerProfiles(new ProfileStore(folder),_=>{});
    var accounts=Enumerable.Range(0,64).Select(i=>Player(1000+i).Owner).ToArray();
    var tokens=new Session[64];
    var races=Races.All.Keys.OrderBy(x=>x).ToArray();
    Parallel.For(0,64,i=>tokens[i]=engine.Track(i,accounts[i],true)!.Value);
    DrainQueue(engine);
    Parallel.For(0,64,i=>
    {
        var current=engine.Inspect(i,accounts[i])!.Value.Saved!;
        var result=engine.ApplyAsync(i,tokens[i],Races.Choose(current,races[i%races.Length],true,rules,1000)).GetAwaiter().GetResult();
        Assert(result.Result==Commit.Saved);
    });
    Parallel.For(0,64,i=>
    {
        for(int hit=0;hit<4;hit++) Assert(engine.QueueChange(i,tokens[i],current=>RacialSkills.Reward(current,rules,1,false)));
    });
    DrainQueue(engine);
    for(int i=0;i<64;i++)
    {
        var state=engine.Inspect(i,accounts[i])!.Value.Saved!.State;
        Assert(state.Race==races[i%races.Length]&&state.Evolution.Kills==4&&state.Xp>0);
    }
    Assert(engine.Failures==0&&engine.Count==64);
    engine.Close(0);
    var next=engine.Track(0,accounts[0],true)!.Value;
    Assert(next!=tokens[0]&&!engine.QueueChange(0,tokens[0],current=>RacialSkills.Reward(current,rules,1,false)));
    DrainQueue(engine);
    Assert(engine.Inspect(0,accounts[0])!.Value.Saved!.State.Evolution.Kills==4);
});
Test("Genética: siete calidades originales y aislamiento de penalizaciones", () =>
{
    int[] expected=[9000,10000,10500,11000,11500,12000,12500];
    foreach(var quality in Enum.GetValues<GeneticQuality>())
    {
        Assert(GeneticsEngine.BasisPoints(quality)==expected[(int)quality]);
        Assert(GeneticsEngine.Advantage(-10,quality)==-10);
        Assert(GeneticsEngine.Advantage(0,quality)==0);
    }
    Assert(GeneticsEngine.Attribute(100,10,20,-5,20,GeneticQuality.Divine)==150);
    Assert(GeneticsEngine.Attribute(100,10,20,-5,20,GeneticQuality.Common)==145);
});
Test("Genética: matriz de 70 combinaciones raciales y precisión", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    int[] rolls=[0,1000,7000,8500,9400,9800,9980];
    int count=0;
    foreach(var race in Races.All.Values)
    foreach(var quality in Enum.GetValues<GeneticQuality>())
    {
        var state=Races.Choose(p,race.Id,true,rules,rolls[(int)quality]).Next;
        Assert(state.Evolution.GeneticQuality==(int)quality);
        Assert(GeneticsEngine.Trait(race.Id)!="Sin rasgo");
        foreach(var ability in AbilityCatalog.ForRace(race.Id).Where(a=>a.Kind!=AbilityKind.Pasiva))
        {
            var neutral=state with { Evolution=state.Evolution with { GeneticQuality=1 } };
            var baseline=AbilityCatalog.Terms(neutral,ability,rules);
            var actual=AbilityCatalog.Terms(state,ability,rules);
            Assert(actual.Cost==baseline.Cost&&actual.Cooldown==baseline.Cooldown);
            Assert(actual.Duration==(int)Math.Round(GeneticsEngine.Advantage(baseline.Duration,quality),MidpointRounding.AwayFromZero));
        }
        double fraction=0;int total=0;
        for(int i=0;i<100;i++) total+=GeneticsEngine.Accumulate(ref fraction,GeneticsEngine.Advantage(1,quality));
        Assert(total==GeneticsEngine.BasisPoints(quality)/100);
        count++;
    }
    Assert(count==77);
});
Test("Calendario lunar conserva noches tras reinicio", () =>
{
    string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    try
    {
        var path=Path.Combine(folder,"calendar.txt");
        var calendar=new LunarCalendar(path);
        calendar.Load();
        for(int i=0;i<6;i++) Assert(calendar.Advance(false,false,false)==LunarEvent.None);
        var reopened=new LunarCalendar(path);
        reopened.Load();
        Assert(reopened.Nights==6);
        Assert(reopened.Advance(false,false,false)==LunarEvent.BloodMoon);
        Assert(reopened.Nights==7);
    }
    finally { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
});
Test("Defensa lunar y resistencia: límites y daño efectivo", () =>
{
    var normal=LunarHeritage.Calculate(0,LunarEvent.None);
    var crimson=LunarHeritage.Calculate(0,LunarEvent.CrimsonConvergence);
    Assert(LunarHeritage.Defense(100,normal)==100);
    Assert(LunarHeritage.Defense(100,crimson)==125);
    Assert(LunarHeritage.Resist(100,crimson)==80);
    Assert(LunarHeritage.Resist(1,crimson)==1);
    Assert(LunarHeritage.Resist(0,crimson)==0);
    Assert(LunarHeritage.Resist(100,crimson with { Resistance=100 })==5);
    Assert(LunarHeritage.Defense(100,LunarHeritage.Calculate(100,LunarEvent.None))==125);
});
Test("Herencia lunar: antigüedad, resonancia y calendario", () =>
{
    Assert(LunarHeritage.EffectiveAge(0)==0);
    Assert(LunarHeritage.EffectiveAge(100)==100);
    Assert(LunarHeritage.EffectiveAge(1000)==1000);
    Assert(Math.Abs(LunarHeritage.EffectiveAge(100000)-100000)<1e-7);
    Assert(Math.Abs(LunarHeritage.EffectiveAge(100001)-100000.99)<1e-7);
    Assert(Math.Abs(LunarHeritage.EffectiveAge(200000)-199000)<1e-7);
    Assert(Math.Abs(LunarHeritage.EffectiveAge(200001)-199000.98)<1e-7);
    Assert(LunarHeritage.EffectiveAge(10000000)==5050000);
    Assert(LunarHeritage.EffectiveAge(long.MaxValue)==5050000);
    Assert(LunarHeritage.Calculate(0,LunarEvent.BloodMoon).DrainMultiplier==2);
    Assert(LunarHeritage.Calculate(0,LunarEvent.CrimsonConvergence).Regeneration==5);
    Assert(LunarHeritage.Scheduled(7,false,false,false)==LunarEvent.BloodMoon);
    Assert(LunarHeritage.Scheduled(30,true,true,true)==LunarEvent.PumpkinMoon);
    Assert(LunarHeritage.Scheduled(100,true,true,true)==LunarEvent.CrimsonConvergence);
});
Test("Herencia Lunar: cinco incrementos, fracciones y topes", () =>
{
    var b=LunarHeritage.Calculate(1,LunarEvent.None);
    Assert(b.Damage==.5&&b.DrainBps==5&&b.Regeneration==1.01&&b.DefenseFlat==.25&&b.Resistance==.04);
    b=LunarHeritage.Calculate(1800,LunarEvent.None);
    Assert(b.Damage==900&&b.DrainBps==9000&&b.Regeneration==19&&b.DefenseFlat==450&&b.Resistance==72);
    b=LunarHeritage.Calculate(100001,LunarEvent.None);
    Assert(Math.Abs(b.DrainBps-500004.95)<1e-7);
    Assert(LunarHeritage.Calculate(2375,LunarEvent.None).Resistance==95);
    Assert(LunarHeritage.Calculate(long.MaxValue,LunarEvent.None).Resistance==95);
    Assert(LunarHeritage.Damage(5000,LunarHeritage.Calculate(long.MaxValue,LunarEvent.None))==10000);
    Assert(LunarHeritage.HealingCap(10,0)==10&&LunarHeritage.HealingCap(10,1800)==190);
    Assert(LunarHeritage.HealingCap(10,long.MaxValue)==1000);
    Assert(LunarHeritage.NativeProtection(0,LunarHeritage.Calculate(31,LunarEvent.None))==(false,false));
    Assert(LunarHeritage.NativeProtection(0,LunarHeritage.Calculate(32,LunarEvent.None))==(true,false));
    Assert(LunarHeritage.NativeProtection(0,LunarHeritage.Calculate(250,LunarEvent.None))==(true,true));
});
Test("Herencia Lunar: cupo compartido y absorción sub-pb", () =>
{
    var h=new HealthSync();
    Assert(h.Hit(1,100,49.5,20,100,10,100)==null);
    Assert(h.Hit(2,100,50.5,20,100,10,100) is { Amount:1 });
    Assert(h.Observe(21,100,101)==Outcome.Confirmed);
    int cap=LunarHeritage.HealingCap(10,100);
    Assert(cap==20);
    Assert(h.Fixed(3,100,21,100,cap,102) is { Amount:19 });
    Assert(h.Observe(40,100,103)==Outcome.Confirmed);
    Assert(h.Fixed(4,5,40,100,cap,104)==null);
    Assert(h.Fixed(5,100,99,100,cap,1102) is { Amount:1 });
});
Test("Herencia Lunar: aislamiento de las nueve razas y eventos", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    foreach(var race in Races.All.Values)
    {
        var state=Races.Choose(p,race.Id,true,rules,1000).Next;
        var aged=state with { Evolution=state.Evolution with { LunarNights=100 } };
        if(race.Id=="vampiro")
        {
            Assert(RacialPassives.RateExact(aged,rules,60,100,false,false)==700);
            Assert(RacialPassives.RecoveryExact(aged,rules,false,false,false).Hp==2);
            Assert(RacialPassives.HealingCap(aged,rules)==20);
        }
        else
        {
            Assert(RacialPassives.RateExact(aged,rules,20,100,false,true)==RacialPassives.RateExact(state,rules,20,100,false,true));
            Assert(RacialPassives.RecoveryExact(aged,rules,false,true,true)==RacialPassives.RecoveryExact(state,rules,false,true,true));
            Assert(RacialPassives.HealingCap(aged,rules)==rules.Drain.CapRollingSecond);
        }
    }
    var blood=LunarHeritage.Calculate(100,LunarEvent.BloodMoon);
    Assert(blood.Damage==75&&blood.Regeneration==6&&blood.DrainMultiplier==2&&blood.SuspendBlood);
});
Test("Cinco ataques de 10 al 2 % entregan un punto", () =>
{
    var prev = new DrainResult(0, 0);
    for (int i = 1; i <= 5; i++)
    {
        prev = Drain.Calculate(10, 200, prev.Carry, 100, 10);
        Assert(prev == new DrainResult(i / 5, i * 2000 % 10000));
    }
});
Test("100 al 2 % da 2 HP", () => Assert(Simulation.Preview(rules,100,500,250,400,50,false,0) == new DrainResult(2,0)));
Test("Límite crítico inclusivo", () =>
{
    Assert(Simulation.Preview(rules,100,500,101,400,50,false,0).RequestedHp == 2);
    Assert(Simulation.Preview(rules,100,500,100,400,50,false,0).RequestedHp == 5);
});
Test("Sobreimpacto limitado a los 8 HP restantes del enemigo", () =>
    Assert(Simulation.Preview(rules,500,8,250,400,50,false,0) == new DrainResult(0,1600)));
Test("A 399/400 HP solo se solicita un punto y se limpia el resto", () =>
    Assert(Simulation.Preview(rules,500,600,399,400,50,false,0,9000) == new DrainResult(1,0)));
Test("Frenesí con 4 puntos del cupo ya consumidos", () =>
    Assert(Simulation.Preview(rules,160,300,80,400,35,true,4) == new DrainResult(6,0)));
Test("Sin sangre, muerto, a vida completa o sin cupo", () =>
{
    foreach (var pair in new[] { (25,0,1),(0,10,0),(400,10,0),(120,10,10) })
        Assert(Simulation.Preview(rules,100,500,pair.Item1,400,pair.Item2,false,pair.Item3,100) == default);
});
Test("Rechaza entradas negativas y tasas imposibles", () =>
{
    Throws<ArgumentOutOfRangeException>(()=>Drain.Calculate(-1,200,0,1,1));
    Throws<ArgumentOutOfRangeException>(()=>Drain.Calculate(1,10001,0,1,1));
    Throws<ArgumentOutOfRangeException>(()=>Drain.Calculate(1,0,10000,1,1));
});
Test("Aritmética de 64 bits", () => Assert(Drain.Calculate(int.MaxValue,10000,9999,int.MaxValue,int.MaxValue)
    == new DrainResult(int.MaxValue,0)));
Test("10 000 combinaciones deterministas comparadas con decimal", () =>
{
    var random = new Random(621);
    for (var i = 0; i < 10000; i++)
    {
        int hit=random.Next(2000), rate=random.Next(10001), carry=random.Next(10000);
        int gap=random.Next(1000), budget=random.Next(1000);
        var raw = (hit * (decimal)rate + carry) / 10000m;
        var limit = Math.Min(gap, budget);
        var expected = new DrainResult((int)Math.Min(raw, limit),
            raw >= limit ? 0 : (int)((raw - decimal.Truncate(raw))*10000));
        Assert(Drain.Calculate(hit,rate,carry,gap,budget) == expected);
    }
});
Test("Modo activo inicial, observe anterior conservado, cambio duradero sin alterar balance", () =>
{
    var folder=Fresh();
    Assert(ConfigFile.Open(folder,true).Mode=="active");
    var path=Path.Combine(folder,ConfigFile.FileName);
    var node=JsonNode.Parse(json)!;
    node["mode"]="observe";
    node["drain"]!["baseBps"]=300;
    File.WriteAllText(path,node.ToJsonString());
    Assert(ConfigFile.Open(folder,true).Mode=="observe");
    Assert(ConfigFile.SetMode(folder,"active").Drain.BaseBps==300);
    Assert(ConfigFile.Open(folder,true).Mode=="active");
    Throws<InvalidDataException>(()=>ConfigFile.SetMode(folder,"invalid"));
    File.WriteAllText(path,"{");
    Throws<InvalidDataException>(()=>ConfigFile.SetMode(folder,"active"));
    Assert(File.ReadAllText(path)=="{");
});
Test("Configuración incrustada", () => Assert(rules.Mode=="active" && rules.Stages.Length==2 && rules.Drain.Pvp));
void Reject(string name, Action<JsonNode> edit)
{
    Test(name, () =>
    {
        var node = JsonNode.Parse(json)!;
        edit(node);
        try { _ = Rules.Parse(node.ToJsonString()); }
        catch (Exception e) when (e is InvalidDataException or JsonException) { return; }
        throw new Exception("Se admitió una regla inválida.");
    });
}
Reject("Modo activo no admitido", n=>n["mode"]="live");
Reject("Parámetro desconocido", n=>n["typo"]=5);
Reject("Falta la tasa base", n=>n["drain"]!.AsObject().Remove("baseBps"));
Reject("Etapa nula", n=>n["stages"]![1]=null);
Reject("Umbrales de XP repetidos", n=>n["stages"]![1]!["xp"]=0);
Reject("ID de etapa repetido", n=>n["stages"]![1]!["id"]="inicial");
Reject("Tasa fuera del límite", n=>n["frenzy"]!["bonusBps"]=int.MaxValue);
Test("Configuración antigua PvP false compatible", () => { var n=JsonNode.Parse(json)!; n["drain"]!["pvp"]=false; Assert(!Rules.Parse(n.ToJsonString()).Drain.Pvp); });
Reject("Coste mayor que la reserva", n=>n["frenzy"]!["cost"]=101);
Reject("Intervalo de regeneración nulo", n=>n["night"]!["periodSeconds"]=0);
Reject("Sección nula", n=>n["drain"]=null);
Test("Claves JSON duplicadas", () => Throws<InvalidDataException>(() => Rules.Parse("{\"mode\":\"observe\","+json.TrimStart()[1..])));
Test("Archivo truncado de un byte", () =>
{
    var folder=Fresh();
    File.WriteAllText(Path.Combine(folder,ConfigFile.FileName), "{");
    Throws<InvalidDataException>(()=>ConfigFile.Open(folder,true));
});
Test("Configuración superior a 64 KiB", () =>
{
    var folder=Fresh();
    File.WriteAllText(Path.Combine(folder,ConfigFile.FileName), new string(' ',65537));
    Throws<InvalidDataException>(()=>ConfigFile.Open(folder,true));
});
Test("Arranque, recarga válida, rechazo y conservación en memoria", () =>
{
    var folder=Fresh();
    using var runtime = new Runtime(folder);
    runtime.Load(true);
    var path=Path.Combine(folder,ConfigFile.FileName);
    var node=JsonNode.Parse(json)!;
    node["drain"]!["baseBps"]=300;
    File.WriteAllText(path,node.ToJsonString());
    runtime.Load(false);
    var accepted=runtime.Config;
    Assert(accepted!.Drain.BaseBps==300);
    File.WriteAllText(path,"{x");
    Throws<JsonException>(()=>runtime.Load(false));
    Assert(ReferenceEquals(accepted,runtime.Config) && File.ReadAllText(path)=="{x");
    File.Delete(path);
    Throws<FileNotFoundException>(()=>runtime.Load(false));
    Assert(ReferenceEquals(accepted,runtime.Config) && !File.Exists(path));
});
Test("Un arranque con archivo roto suspende y permite recuperar", () =>
{
    var folder=Fresh();
    using var runtime=new Runtime(folder);
    var path=Path.Combine(folder,ConfigFile.FileName);
    File.WriteAllText(path,"{x");
    Throws<JsonException>(()=>runtime.Load(true));
    Assert(runtime.Config==null && !File.Exists(Path.Combine(folder,Database.FileName)));
    File.WriteAllText(path,json);
    runtime.Load(false);
    Assert(runtime.Config!=null);
    runtime.Dispose();
    Assert(runtime.Config==null);
    Throws<ObjectDisposedException>(()=>runtime.Load(false));
});
Test("No duplica sesiones ni recicla identidades", () =>
{
    var book = new SessionBook();
    var first=book.Open(2,11)!.Value;
    Assert(book.Open(2,11)==first && book.Open(3,11)==null && book.Count==1);
    book.Close(2);
    book.Close(2);
    var second=book.Open(2,11)!.Value;
    Assert(second!=first && !book.Current(2,first) && book.Current(2,second));
    Assert(book.Open(-1,2)==null && book.Open(255,1)==null && book.Open(3,0)==null);
    book.Clear();
    Assert(book.Count==0);
});
Test("Reemplazo de cuenta en la misma ranura", () =>
{
    var book = new SessionBook();
    var old=book.Open(0,1)!.Value;
    _=book.Open(0,2);
    Assert(!book.Current(0,old) && book.Open(1,1)!=null && book.Count==2);
});
Test("Pulsos con pausa y sin ráfaga de recuperación", () =>
{
    var p=new Pulse(1000);
    Assert(p.Due(0) && !p.Due(999) && p.Due(1000) && p.Due(7256) && !p.Due(7256) && !p.Due(8255) && p.Due(8256));
});
Test("Baja inversa, idempotente y tolerante a fallo de un evento", () =>
{
    var log="";
    using var hooks=new Subscriptions(e=>log+="!");
    hooks.Bind(()=>log+="a",()=>log+="A");
    hooks.Bind(()=>log+="b",()=>throw new InvalidOperationException());
    hooks.Bind(()=>log+="c",()=>log+="C");
    Throws<InvalidOperationException>(()=>hooks.Bind(()=>throw new InvalidOperationException(),()=>log+="D"));
    hooks.Dispose(); hooks.Dispose();
    Assert(log=="abcC!A");
});
Test("SQLite arranque repetible y sin filas de jugadores", () =>
{
    var folder=Fresh();
    Database.Prepare(folder);
    Database.Prepare(folder);
    Assert(Equals(Sql(folder,"pragma user_version"),(long)Database.Version));
    Assert(Equals(Sql(folder,"select count(*) from profile"),0L));
    Assert(Equals(Sql(folder,"pragma integrity_check"),"ok"));
});
Test("Migración 1 a 5 conserva perfil, habilidad y mutación", () =>
{
    var folder=Fresh();
    Sql(folder,Resource.Read("001.sql"));
    Sql(folder,"insert into profile values (42,'vampiro','inicial',29,72,59999,2); insert into ability values(42,'test',50); insert into mutation values('init',42,'a',1,2)");
    Database.Prepare(folder);
    Database.Prepare(folder);
    Assert(Equals(Sql(folder,"select count(*) from profile join ability using(account_id) join mutation using(account_id) where xp=29 and blood=72 and online_ms=59999 and ready_utc=50 and operation_id='init'"),1L));
});
Test("Migración inválida revierte y preserva versión y dato original", () =>
{
    var folder=Fresh();
    Sql(folder,Resource.Read("001.sql"));
    Sql(folder,"insert into profile(account_id,race,stage,xp) values(42,'vampiro','inicial','error')");
    Throws<SqliteException>(()=>Database.Prepare(folder));
    Assert(Equals(Sql(folder,"pragma user_version"),1L));
    Assert(Equals(Sql(folder,"select xp from profile where account_id=42"),"error"));
    Assert(Equals(Sql(folder,"pragma application_id"),0L));
});
Test("Base ajena sin versión se conserva", () =>
{
    var folder=Fresh();
    Sql(folder,"create table externa(a integer);insert into externa values(8);");
    Throws<InvalidDataException>(()=>Database.Prepare(folder));
    Assert(Equals(Sql(folder,"select a from externa"),8L));
});
Test("Base futura y esquema alterado rechazados", () =>
{
    var folder=Fresh();
    Database.Prepare(folder);
    Sql(folder,"pragma user_version=15;");
    Throws<InvalidDataException>(()=>Database.Prepare(folder));
    Sql(folder,"pragma user_version=5;alter table profile add column z integer");
    Throws<InvalidDataException>(()=>Database.Prepare(folder));
});
Test("Integridad referencial, unicidad y límites de sangre en v5", () =>
{
    var folder=Fresh();
    Database.Prepare(folder);
    Sql(folder,"insert into profile(account_id,race,stage) values(1,'vampiro','inicial'); insert into mutation values('x',1,'test',1,0,NULL)");
    foreach(var invalid in new[] {"insert into ability(account_id,code,ready_utc) values(2,'a',0)", "insert into mutation values('x',1,'test',1,1,NULL)",
             "insert into mutation values('y',1,'test',1,0,NULL)", "update profile set blood=-1","update profile set blood=101"})
        Throws<SqliteException>(()=>Sql(folder,invalid));
    Assert(Equals(Sql(folder,"select blood from profile"),50L));
});
static Visit Player(long id = 12, string registered = "2026-12-18T18:10:00")
    => new(new Account(id, registered), Guid.NewGuid());
static Profile Join(ProfileStore store, Visit visit) => store.Checkpoint(visit,new ClockSample(0,0,200),true);
static Change BuildChange(Profile profile)
{
    var state = profile.State with { Race="vampiro",Stage="joven",Xp=1789,Level=21,
        Blood=68,FreePoints=5, Determination=25,
        Attributes=profile.State.Attributes.Add("fuerza",3).Add("vitalidad",12),
        Abilities=profile.State.Abilities.Add("frenesi",new Skill(2,2090000010)) };
    return new Change(Guid.NewGuid(),"prueba",profile.Revision,state);
}
string Db()
{
    string folder=Fresh();
    Database.Prepare(folder);
    return folder;
}
Test("Esquema 2 a 5 preserva sangre, acumulado, habilidad y revisión", () =>
{
    var folder=Fresh();
    Sql(folder,Resource.Read("002.sql"));
    Sql(folder,"insert into profile values(12,'vampiro','inicial',100,49,27123,2); insert into ability values(12,'frenesi',500);");
    Database.Prepare(folder);
    using var store=new ProfileStore(folder);
    var snap=Join(store,Player());
    Assert(snap.Alive==27123 && snap.Revision==2 && snap.State.Blood==49 && snap.State.Abilities["frenesi"]==new Skill(1,500));
});
Test("Ficha inicial neutral, sin XP, puntos, sangre, atributos ni habilidades", () =>
{
    using var store=new ProfileStore(Db());
    var s=Join(store,Player());
    Assert(s.Visits==1 && s.Revision==0 && s.State is { Race:"sin_elegir",Level:1,Xp:0,Blood:0,FreePoints:0,Determination:0 });
    Assert(s.State.Attributes.IsEmpty && s.State.Abilities.IsEmpty);
});
Test("Repetición y atraso de una escritura no duplican reloj ni visitas", () =>
{
    var owner=Player();
    using var store=new ProfileStore(Db());
    var a=new ClockSample(10000,9800,220);
    store.Checkpoint(owner,a,true);
    store.Checkpoint(owner,a,true);
    var s=store.Checkpoint(owner,new ClockSample(9000,8900,219),false);
    Assert(s.Visits==1 && s.Connected==10000 && s.Alive==9800 && s.SeenUtc==220);
});
Test("Reconexión inmediata conserva fracciones sin contabilizar tiempo fuera de línea", () =>
{
    var folder=Db();
    using var store=new ProfileStore(folder);
    var v=Player();
    store.Checkpoint(v,new ClockSample(80000,59999,200),true);
    var s=store.Checkpoint(Player(),new ClockSample(21,11,400000),true);
    Assert(s.Visits==2 && s.Alive==60010 && s.Connected==80021 && Equals(Sql(folder,"select online_ms from profile"),10L));
    Throws<InvalidDataException>(()=>store.Checkpoint(v,new ClockSample(90000,65000,400002),false));
});
Test("Un ID reutilizado con registro diferente no recibe el perfil anterior", () =>
{
    using var store=new ProfileStore(Db());
    var owner=Player();
    Join(store,owner);
    Throws<InvalidDataException>(()=>Join(store,Player(12,"otra-fecha")));
    Assert(Join(store,owner).Visits==1);
});
Test("Se rechazan tiempos negativos y tiempo vivo imposible", () =>
{
    using var store=new ProfileStore(Db());
    var owner=Player();
    Throws<InvalidDataException>(()=>store.Checkpoint(owner,new ClockSample(-1,0,50),true));
    store.Checkpoint(owner,new ClockSample(100,50,200),true);
    Throws<InvalidDataException>(()=>store.Checkpoint(owner,new ClockSample(120,80,210),false));
});
Test("Recuperación de ficha completa tras cerrar y reabrir SQLite", () =>
{
    var folder=Db();
    using (var store=new ProfileStore(folder))
    {
        var v=Player();
        var op=BuildChange(Join(store,v));
        Assert(store.Apply(v,op,201).Result==Commit.Saved);
        store.Checkpoint(v,new ClockSample(10000,9500,210),false);
    }
    Database.Prepare(folder);
    using var next=new ProfileStore(folder);
    var p=Join(next,Player());
    Assert(p.Revision==1 && p.Visits==2 && p.Connected==10000 && p.Alive==9500 && p.State is
        { Race:"vampiro",Stage:"joven",Xp:1789,Level:21,Blood:68,Determination:25,FreePoints:5 });
    Assert(p.State.Attributes["vitalidad"]==12 && p.State.Attributes["fuerza"]==3);
    Assert(p.State.Abilities["frenesi"]==new Skill(2,2090000010));
});
Test("Reintento idéntico aplica una sola vez y una colisión de clave devuelve conflicto", () =>
{
    var folder=Db();
    using var store=new ProfileStore(folder);
    var v=Player();
    var op=BuildChange(Join(store,v));
    store.Apply(v,op,201);
    Assert(store.Apply(v,op,205).Result==Commit.Duplicate);
    var other=op with { Next=op.Next with { Xp=50000 } };
    Assert(store.Apply(v,other,206).Result==Commit.Conflict);
    Assert(Equals(Sql(folder,"select count(*) from mutation"),1L) && Equals(Sql(folder,"select xp from profile"),1789L));
});
Test("Una revisión antigua no pisa progreso más reciente", () =>
{
    using var store=new ProfileStore(Db());
    var v=Player();
    var op=BuildChange(Join(store,v));
    store.Apply(v,op,201);
    var result=store.Apply(v,op with { OperationId=Guid.NewGuid(), Next=op.Next with { Blood=2 } },202);
    Assert(result is { Result: Commit.Conflict, Current.Revision: 1, Current.State.Blood: 68 });
});
Test("Una habilidad inválida revierte toda la operación y su revisión", () =>
{
    var folder=Db();
    using var store=new ProfileStore(folder);
    var v=Player();
    var op=BuildChange(Join(store,v));
    var broken=op.Next with { Abilities=op.Next.Abilities.Add("invalida",new Skill(3,-1)) };
    Throws<SqliteException>(()=>store.Apply(v,op with { Next=broken },201));
    var snap=Join(store,v);
    Assert(snap.Revision==0 && snap.State.FreePoints==0 && snap.State.Xp==0 && snap.State.Abilities.IsEmpty &&
        snap.State.Attributes.IsEmpty && Equals(Sql(folder,"select count(*) from mutation"),0L));
});
static void DrainQueue(PlayerProfiles engine) => engine.FlushAsync().WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult();
Test("Guardado automático a los 30 s y distinción entre tiempo vivo y conectado", () =>
{
    long tick=0;
    var folder=Db();
    var account=Player().Owner;
    using var engine=new PlayerProfiles(new ProfileStore(folder),_=>{},()=>tick);
    engine.Track(0,account,true);
    DrainQueue(engine);
    tick=12000;
    engine.Life(0,account.Id,false);
    tick=23000;
    engine.Life(0,account.Id,true);
    tick=29999;
    engine.Track(0,account,true);
    DrainQueue(engine);
    Assert(engine.Saves==1);
    tick=30000;
    engine.Track(0,account,true);
    DrainQueue(engine);
    Assert(engine.Saves==2 && engine.Failures==0 && engine.Inspect(0,account)?.Saved is { Connected:30000, Alive:19000 });
    tick=30557;
    engine.Close(0);
    engine.Close(0);
    DrainQueue(engine);
    Assert(Equals(Sql(folder,"select played_ms from progress"),30557L) && Equals(Sql(folder,"select alive_ms from progress"),19557L));
});
Test("Dos conexiones de la misma cuenta no duplican crédito ni leen por otra ranura", () =>
{
    var folder=Db();
    var account=Player().Owner;
    using var engine=new PlayerProfiles(new ProfileStore(folder),_=>{});
    var session=engine.Track(0,account,true);
    Assert(session!=null && engine.Track(0,account,true)==session && engine.Track(1,account,true)==null);
    DrainQueue(engine);
    Assert(engine.Loaded==1 && engine.Inspect(1,account)==null && engine.Inspect(0,Player(42).Owner)==null);
    Assert(Equals(Sql(folder,"select visits from progress"),1L));
});
Test("Una generación antigua no puede aplicar cambios tras reconectar", () =>
{
    var account=Player().Owner;
    using var engine=new PlayerProfiles(new ProfileStore(Db()),_=>{});
    var token=engine.Track(3,account,true)!.Value;
    DrainQueue(engine);
    var op=BuildChange(engine.Inspect(3,account)!.Value.Saved!);
    engine.Close(3);
    engine.Track(3,account,true);
    DrainQueue(engine);
    Throws<InvalidOperationException>(()=>engine.ApplyAsync(3,token,op));
    Assert(engine.Inspect(3,account)?.Saved?.State.Xp==0);
});
Test("La cola confirma progreso completo y no se mezcla entre dos cuentas", () =>
{
    var folder=Db();
    var first=Player(17).Owner; var second=Player(34).Owner;
    using var engine=new PlayerProfiles(new ProfileStore(folder),_=>{});
    var token=engine.Track(4,first,true)!.Value;
    engine.Track(5,second,true);
    DrainQueue(engine);
    var op=BuildChange(engine.Inspect(4,first)!.Value.Saved!);
    var ok=engine.ApplyAsync(4,token,op).GetAwaiter().GetResult();
    Assert(ok.Result==Commit.Saved && engine.Inspect(4,first)?.Saved?.State.Level==21);
    Assert(engine.Inspect(5,second)?.Saved?.State.Level==1);
    engine.SaveAll();
    engine.Close(4);
    engine.Track(4,first,true);
    DrainQueue(engine);
    Assert(engine.Inspect(4,first)?.Saved is { Visits:2, State.Blood:68, State.Xp:1789 });
});
Test("Reutilización rápida de ranura y vaciado al cerrar sin pérdidas", () =>
{
    var folder=Db();
    long now=0;
    using (var engine=new PlayerProfiles(new ProfileStore(folder),_=>{},()=>now))
    {
        for(int i=0;i<100;i++)
        {
            engine.Track(2,Player(10+i%2).Owner,true);
            now+=150;
        }
    }
    Assert(Equals(Sql(folder,"select count(*) from progress where visits=50 and played_ms=7500"),2L));
});
Test("Persistencia al descargar el plugin con perfiles conectados", () =>
{
    long now=0;
    var folder=Db();
    using (var engine=new PlayerProfiles(new ProfileStore(folder),_=>{},()=>now))
    {
        for (int i=0;i<32;i++) engine.Track(i,Player(i+100).Owner,true);
        now=7123;
        engine.SaveAll();
        now=19000;
    }
    Assert(Equals(Sql(folder,"select count(*) from progress where played_ms=19000 and visits=1"),32L));
});
Test("Bloqueo transitorio de SQLite aísla el perfil y permite reintentar", () =>
{
    var folder=Db();
    long now=0;
    var account=Player().Owner;
    using var engine=new PlayerProfiles(new ProfileStore(folder),_=>{},()=>now);
    using var locker=new SqliteConnection($"Data Source={Path.Combine(folder, Database.FileName)};Pooling=False");
    locker.Open();
    using(var locked=locker.BeginTransaction())
    {
        engine.Track(1,account,true);
        DrainQueue(engine);
        Assert(engine.Failures==1 && engine.Inspect(1,account)?.Error==true);
        locked.Rollback();
    }
    now=1210;
    engine.SaveAll();
    DrainQueue(engine);
    Assert(engine.Inspect(1,account) is { Error:false, Saved.Visits:1, Saved.Connected:1210 });
});
Test("El reloj parcial no concede ni consume sangre en observación", () =>
{
    var folder=Db();
    using var store=new ProfileStore(folder);
    var v=Player();
    store.Apply(v,BuildChange(Join(store,v)),202);
    var s=store.Checkpoint(v,new ClockSample(187000,121200,310),false);
    Assert(s.State.Blood==68 && Equals(Sql(folder,"select online_ms from profile"),1200L));
});

Test("Catálogo: nueve públicas y Slime con permiso", () =>
{
    Assert(Races.All.Count==11 && Races.All.Values.Count(x=>!x.Secret)==10);
    Assert(!Races.Allowed("slime",false) && Races.Allowed("slime",true));
    Assert(Races.Normalize(" No muerto ")=="no_muerto" && Races.Normalize("DRACÓNIDO")=="draconido");
});
foreach(var race in Races.All.Values)
{
    Test($"Fases 4 y 6: elección y habilidad persistentes de {race.Id}", () =>
    {
        var folder=Db(); var visit=Player();
        using var store=new ProfileStore(folder);
        var original=Join(store,visit);
        var token=new Session(original.AccountId,1);
        var choices=new RaceChoices();
        Assert(choices.Select(token,original,race.Id,true,100));
        Assert(choices.Confirm(token,original,true,101)==race.Id);
        Assert(choices.Confirm(token,original,true,102)==null);
        var selected=store.Apply(visit,Races.Choose(original,race.Id,true,rules,1000),200).Current;
        Assert(selected.State.Race==race.Id && RacialSkills.Resource(selected.State)==50);
        Throws<InvalidOperationException>(()=>Races.Choose(selected,race.Id,true,rules,1000));
        var skill=RacialSkills.Activate(selected,rules,210,true);
        Assert(skill.Change!=null);
        var spent=store.Apply(visit,skill.Change!,210).Current;
        Assert(RacialSkills.Resource(spent.State)==50-RacialSkills.Terms(race,rules).Cost);
        Assert(spent.State.Abilities[race.Skill].ReadyUtc==210+RacialSkills.Terms(race,rules).Cooldown);
        Assert(RacialSkills.Activate(spent,rules,211,true).Change==null);
        Assert(RacialSkills.Activate(spent,rules,9999,false).Change==null);
        var saved=store.Checkpoint(visit,new ClockSample(1000,1000,220),false);
        Assert(saved.State.Abilities[race.Skill]==spent.State.Abilities[race.Skill]);
        var reward=store.Apply(visit,RacialSkills.Reward(saved,rules,1,false)!,221).Current;
        Assert(reward.State.Xp==(race.Id=="humano"?6:5) && RacialSkills.Resource(reward.State)>RacialSkills.Resource(spent.State));
        if(race.Id=="slime") Assert(reward.State.Attributes["abs_1"]==1);
    });
}
Test("Nigromante: capacidad, Legión, Cosecha y reparto sin duplicados", () =>
{
    foreach(var (level,cap) in new[]{(1,20),(24,20),(25,35),(50,60),(100,100),(250,150),(500,200),(999,200),(1000,250),(10000,250)})
    {
        Assert(Necromancer.Capacity(level,false)==cap);
        Assert(Necromancer.Capacity(level,true)==cap*3/2);
    }
    for(int n=0;n<=375;n++) Assert(Enumerable.Range(0,4).Sum(i=>Necromancer.Wave(n,i))==n);
    Assert(Necromancer.Damage(100,375,0)==850 && Necromancer.Damage(100,20,25)==160);
    Assert(Necromancer.Damage(5000,375,0)==10000);
});
Test("Nigromante: apariencias nativas por especie y presupuesto visual", () =>
{
    Assert(SoulAppearance.ForMinion(266)==410);
    Assert(SoulAppearance.ForMinion(375)==376);
    Assert(SoulAppearance.ForMinion(946)==93);
    Assert(SoulAppearance.ForMinion(-1)==837);
    Assert(SoulAppearance.Count(374,750)==374);
    Assert(SoulAppearance.Count(375,750)==375);
    Assert(SoulAppearance.Count(400,750)==375);
    Assert(SoulAppearance.Budget(374,0,0,999)==374);
    Assert(SoulAppearance.Budget(374,0,374,625)==374);
    Assert(SoulAppearance.Budget(374,374,748,50)==324);
    Assert(SoulAppearance.Budget(374,0,750,249)==0);
    Assert(SoulAppearance.Budget(374,0,0,100)==0);
    Assert(SoulAppearance.Count(19,80)==19);
    Assert(SoulAppearance.Count(20,3)==3);
    Assert(SoulAppearance.Count(0,80)==0);
    var orbits=Enumerable.Range(0,375).Select(i=>SoulAppearance.Orbit(i,375,56)).ToArray();
    Assert(orbits.Distinct().Count()==375&&orbits.Max(o=>o.Radius)<=420&&orbits.Min(o=>o.Radius)==56);
});
Test("Nigromante: centinelas, cuerpos ligados, daño alternativo y apariencias", () =>
{
    Assert(SummonSources.Role(308,false,true,0,false)==SummonRole.Primary);
    Assert(SummonSources.Role(963,true,false,0,false)==SummonRole.Companion);
    Assert(SummonSources.Role(970,true,false,1,false)==SummonRole.Primary);
    Assert(SummonSources.Role(623,true,false,0,false)==SummonRole.None);
    Assert(SummonSources.Role(376,false,false,0,false)==SummonRole.None);
    Assert(SummonSources.Role(266,true,false,1,true)==SummonRole.None);
    Assert(SummonSources.Family(391)==390&&SummonSources.Family(394)==393&&SummonSources.Family(192)==191);
    Assert(SummonSources.Family(963)==970 && SummonSources.Family(835)==831 && SummonSources.Family(627)==625);
    Assert(SummonSources.Power(0,10)==10 && SummonSources.Power(30,50)==50 && SummonSources.Power(1000,10)==10 && SummonSources.Power(400,400)==400);
    Assert(SummonSources.StackDamage(970,6,1,false)==6);
    Assert(SummonSources.StackDamage(970,7,1,false)==7);
    Assert(SummonSources.StackDamage(970,6,3,false)==12);
    Assert(SummonSources.StackDamage(970,7,3,false)==14);
    Assert(SummonSources.StackDamage(970,6,3,true)==21);
    Assert(SummonSources.StackDamage(970,7,3,true)==25);
    Assert(SummonSources.Knockback(1.8f)==1.8f&&SummonSources.Knockback(float.NaN)==0);
    Assert(SoulAppearance.Specific(963)==297 && SoulAppearance.Specific(308)==359 && SoulAppearance.Specific(1119)>0);
});
Test("Selección: caducidad exacta, revocación de permiso y aislamiento", () =>
{
    using var store=new ProfileStore(Db()); var p=Join(store,Player());
    var a=new Session(p.AccountId,1); var b=new Session(p.AccountId,2);
    var choices=new RaceChoices();
    Assert(!choices.Select(a,p,"slime",false,0));
    Assert(choices.Select(a,p,"slime",true,0));
    Assert(choices.Confirm(b,p,true,10)==null && choices.Confirm(a,p,false,20)==null);
    Assert(choices.Select(a,p,"humano",false,100));
    Assert(choices.Confirm(a,p,false,60100)==null);
    Assert(choices.Select(a,p,"humano",false,70000));
    choices.Cancel(a);
    Assert(choices.Confirm(a,p,false,70001)==null);
});
Test("Combate: daño efectivo, dos atacantes, baja única y repetición", () =>
{
    var ledger=new CombatLedger();
    var a=new HitEvidence(1,1,50,ledger.NextSequence(),20,8,true,true,true);
    Assert(ledger.Accept(a,1,false,false)?.Damage==12);
    Assert(ledger.Accept(a,1,false,false)==null);
    var b=a with { Account=2,Generation=3,Sequence=ledger.NextSequence(),Before=8,After=0 };
    var kill=ledger.Accept(b,1,true,false);
    Assert(kill is { Kill:true, Damage:8, Actor.AccountId:2 });
    Assert(ledger.Accept(b with { Sequence=ledger.NextSequence() },1,true,false)==null);
    Assert(ledger.Accept(b with { Spawn=51,Sequence=ledger.NextSequence(),Eligible=false },1,true,false)==null);
    Assert(ledger.Accept(b with { Spawn=51,Sequence=ledger.NextSequence(),After=8 },1,false,false)==null);
});
Test("Cola racial: 20 bajas consecutivas sin revisión obsoleta", () =>
{
    var account=Player().Owner;
    using var engine=new PlayerProfiles(new ProfileStore(Db()),_=>{});
    var token=engine.Track(7,account,true)!.Value;
    DrainQueue(engine);
    var p=engine.Inspect(7,account)!.Value.Saved!;
    Assert(engine.ApplyAsync(7,token,Races.Choose(p,"slime",true,rules,1000)).GetAwaiter().GetResult().Result==Commit.Saved);
    for(int i=0;i<20;i++) Assert(engine.QueueChange(7,token,current=>RacialSkills.Reward(current,rules,1,false)));
    DrainQueue(engine);
    var result=engine.Inspect(7,account)!.Value.Saved!.State;
    Assert(result.Xp==100 && RacialSkills.Resource(result)==100 && result.Attributes["abs_1"]==20);
    engine.Close(7);
    Assert(!engine.QueueChange(7,token,current=>RacialSkills.Reward(current,rules,1,false)));
});
Test("Observación sigue disponible por elección explícita", () =>
{
    var node=JsonNode.Parse(json)!; node["mode"]="observe";
    Assert(Rules.Parse(node.ToJsonString()).Mode=="observe" && rules.Mode=="active");
});
Test("Curación: cinco impactos fraccionarios, confirmación exacta y sin duplicar", () =>
{
    var h=new HealthSync();
    for(int i=1;i<5;i++) Assert(h.Hit(i,10,200,20,100,10,100)==null);
    var r=h.Hit(5,10,200,20,100,10,100);
    Assert(r is { Amount:1,Before:20,Max:100 });
    Assert(h.Hit(6,500,200,20,100,10,101)==null);
    Assert(h.Observe(20,100,102)==Outcome.Submitted);
    Assert(h.Observe(21,100,103)==Outcome.Confirmed);
    Assert(h.Observe(21,100,104)==Outcome.Rejected);
    Assert(h.Hit(6,500,200,21,100,10,105)==null);
});
Test("Curación: presupuesto móvil compartido por impacto y pulso", () =>
{
    var h=new HealthSync();
    Assert(h.Hit(1,1000,1000,30,100,10,100) is { Amount:10 });
    Assert(h.Observe(40,100,101)==Outcome.Confirmed);
    Assert(h.Fixed(2,9,40,100,10,1099)==null);
    Assert(h.Fixed(3,25,97,100,10,1100) is { Amount:3 });
    Assert(h.Observe(100,100,1101)==Outcome.Confirmed);
    Assert(h.Fixed(4,5,100,100,10,1102)==null);
    Assert(h.Fixed(5,5,0,100,10,1102)==null);
});
Test("Curación incierta: daño simultáneo, timeout, cambio máximo, bloqueo", () =>
{
    var h=new HealthSync();
    Assert(h.Fixed(1,2,20,100,10,1)!=null);
    Assert(h.Observe(19,100,2)==Outcome.Unknown && h.Blocked);
    Assert(h.Fixed(2,2,19,100,10,4000)==null);
    h=new HealthSync();
    Assert(h.Fixed(1,2,20,100,10,100)!=null);
    Assert(!h.Expire(2599) && h.Expire(2600) && h.Blocked);
    h=new HealthSync();
    Assert(h.Fixed(1,2,20,100,10,0)!=null);
    Assert(h.Observe(22,120,5)==Outcome.Unknown && h.Blocked);
});
Test("Vida nueva informada tras daño o silencio permite nuevas curas sin repetir", () =>
{
    var h=new HealthSync();
    Assert(!h.Pulse(1,5,true));
    Assert(h.Hit(1,100,200,40,100,10,4999) is { Amount:2 });
    Assert(!h.Pulse(5001,5,true));
    Assert(h.Observe(39,100,5010)==Outcome.Unknown);
    Assert(!h.Resync(0,100)&&!h.Resync(101,100)&&h.Resync(39,100));
    Assert(h.Hit(1,100,200,39,100,10,5011)==null);
    Assert(h.Pulse(5011,5,true)&&!h.Pulse(5012,5,true));
    Assert(h.Fixed(2,1,39,100,10,5012) is { Amount:1 });
    Assert(!h.Resync(40,100)&&h.Expire(7512)&&h.Resync(40,100));
    Assert(h.Hit(3,100,200,40,100,10,7513) is { Amount:2 });
    Assert(h.Observe(42,100,7514)==Outcome.Confirmed);
});
Test("Vampiro: agrupar ráfaga inmediata, sin multiplicar ni exceder el cupo", () =>
{
    var h=new HealthSync();
    for(int i=0;i<15;i++) h.AddDrain(10,200,50,100,10,100,101);
    Assert(h.FlushHits(1,50,100,10,101) is {Amount:3} && h.LastDelayMs==1);
    h.AddDrain(150,200,50,100,10,120,121);
    h.AddDrain(400,200,50,100,10,130,131);
    Assert(h.FlushHits(2,50,100,10,131)==null && h.WaitingHp==7);
    Assert(h.Observe(53,100,145)==Outcome.Confirmed);
    Assert(h.FlushHits(3,53,100,10,145) is {Amount:7} && h.LastDelayMs==25);
    Assert(h.Observe(60,100,150)==Outcome.Confirmed && h.Capped(150,10));
    Assert(!h.Capped(1101,10) && h.FlushHits(4,60,100,10,1101)==null);
});
Test("Vampiro: sin curas atrasadas ni por encima de vida máxima", () =>
{
    var h=new HealthSync();
    h.AddDrain(100,200,40,100,10,1,1);
    Assert(h.FlushHits(1,40,100,10,502)==null);
    h.AddDrain(500,200,99,100,10,505,505);
    Assert(h.FlushHits(2,99,100,10,505) is {Amount:1});
    Assert(h.Observe(99,100,755)==Outcome.Unknown && h.Resync(99,100));
    h.AddDrain(100,200,99,100,10,760,760);
    h.Pause();
    Assert(h.FlushHits(3,99,100,10,761)==null);
});
Test("Pulsos omiten retraso, se reinician y Frenesí expira", () =>
{
    var h=new HealthSync();
    Assert(!h.Pulse(0,5,true)&&!h.Pulse(4999,5,true)&&h.Pulse(5000,5,true));
    Assert(h.Pulse(20000,5,true)&&!h.Pulse(20001,5,true));
    Assert(!h.Pulse(20002,5,false)&&!h.Pulse(20003,5,true));
    h.Activate(100,15); Assert(h.Active(15099)&&!h.Active(15100));
});
Test("Pasivas diferenciadas, etapa y adaptación de Slime acotada", () =>
{
    using var store=new ProfileStore(Db()); var profile=Join(store,Player());
    foreach(var race in Races.All.Values)
    {
        var p=Races.Choose(profile,race.Id,true,rules,1000).Next;
        Assert(RacialPassives.Stage(p,rules)=="inicial");
        Assert(RacialPassives.Stage(p with { Xp=1000 },rules)!="inicial");
        bool useful=(race.Id=="nigromante"&&Necromancer.Damage(100,20,0)==140)||RacialPassives.Rate(p,rules,20,100,false,true)>0||
            RacialPassives.KillHeal(p,true,false,20,100)>0||
            RacialPassives.Recovery(p,rules,true,true,true).Hp>0||
            RacialPassives.Recovery(p,rules,false,true,true).Hp>0;
        Assert(useful);
        if(race.Id=="vampiro")
        {
            Assert(RacialPassives.Rate(p,rules,20,100,false,true)==1000);
            Assert(RacialPassives.Rate(p with { Blood=0 },rules,20,100,false,true)==0);
        }
        if(race.Id=="slime")
        {
            Assert(RacialPassives.Adaptation(p)==0);
            Assert(RacialPassives.Adaptation(p with { Attributes=p.Attributes.SetItem("abs_3",3) })>0);
            Assert(RacialPassives.Adaptation(p with { Attributes=p.Attributes.SetItem("abs_999999",100) })==0);
        }
    }
});

Test("Migración 3 a 5 sin cobrar tiempo histórico de observación", () =>
{
    var folder=Fresh();
    Sql(folder,Resource.Read("002.sql"));
    Sql(folder,Resource.Read("003.sql"));
    Sql(folder,"insert into profile values(12,'vampiro','joven',1000,50,59999,7); insert into progress(account_id,played_ms,alive_ms) values(12,999999,999999)");
    Database.Prepare(folder);
    using var store=new ProfileStore(folder);
    var s=Join(store,Player());
    Assert(s.State.Blood==50 && s.Revision==7 && s.BloodClockMs==0 && s.BloodInVisit==0 && s.Alive==999999);
});
Test("Sangre: límite de minuto, acumulado y repetición idempotente", () =>
{
    var folder=Db(); var v=Player(); using var store=new ProfileStore(folder);
    var p=store.Apply(v,Races.Choose(Join(store,v),"vampiro",true,rules,1000),200).Current;
    var partial=store.Checkpoint(v,new(59999,59999,260,59999),false);
    Assert(partial.State.Blood==50 && partial.Revision==p.Revision && partial.BloodClockMs==59999);
    var due=store.Checkpoint(v,new(60000,60000,261,60000),false);
    Assert(due.State.Blood==49 && due.Revision==p.Revision+1 && due.BloodClockMs==0);
    var duplicate=store.Checkpoint(v,new(60000,60000,261,60000),false);
    Assert(duplicate.Revision==due.Revision && duplicate.State.Blood==49 && duplicate.BloodClockMs==0);
    var more=store.Checkpoint(v,new(181234,181234,380,181234),false);
    Assert(more.State.Blood==47 && more.BloodClockMs==1234 && more.Revision==due.Revision+1);
    Assert(Equals(Sql(folder,"select count(*) from mutation where kind='blood_decay'"),2L));
    var stale=RacialSkills.Activate(p,rules,400,true).Change!;
    Assert(store.Apply(v,stale,400).Result==Commit.Conflict);
});
Test("Sangre: resto persistente tras reconexión; no cobra tiempo desconectado", () =>
{
    var folder=Db(); using var store=new ProfileStore(folder); var v=Player();
    store.Apply(v,Races.Choose(Join(store,v),"vampiro",true,rules,1000),200);
    store.Checkpoint(v,new(45000,45000,260,45000),false);
    var second=Player(); var joined=store.Checkpoint(second,new(0,0,999999),true);
    Assert(joined.State.Blood==50 && joined.BloodClockMs==45000 && joined.BloodInVisit==0);
    var next=store.Checkpoint(second,new(16000,15000,1000015,15000),false);
    Assert(next.State.Blood==49 && next.BloodClockMs==0 && next.Visits==2);
});
Test("Sangre: atómica, nunca negativa, sin revisión nueva a cero", () =>
{
    using var store=new ProfileStore(Db()); var v=Player();
    var chosen=store.Apply(v,Races.Choose(Join(store,v),"vampiro",true,rules,1000),200).Current;
    var low=store.Apply(v,new(Guid.NewGuid(),"test",chosen.Revision,chosen.State with { Blood=1 }),201).Current;
    var exhausted=store.Checkpoint(v,new(180000,180000,380,180000),false);
    Assert(exhausted.State.Blood==0 && exhausted.Revision==low.Revision+1);
    var still=store.Checkpoint(v,new(240500,240500,441,240500),false);
    Assert(still.State.Blood==0 && still.Revision==exhausted.Revision && still.BloodClockMs==500);
    Assert(RacialSkills.Activate(still,rules,500,true).Change==null);
    Assert(RacialPassives.Rate(still.State,rules,20,100,false,true)==0 && RacialPassives.Recovery(still.State,rules,false,false,true).Hp==0);
    var recovered=store.Apply(v,RacialSkills.Reward(still,rules,1,false)!,500).Current;
    Assert(recovered.State.Blood==1 && recovered.State.Xp==5);
});
Test("Sangre: rechaza muestra inválida y raza no vampírica sin alterar reloj", () =>
{
    using var store=new ProfileStore(Db()); var v=Player();
    var p=store.Apply(v,Races.Choose(Join(store,v),"humano",true,rules,1000),200).Current;
    Throws<InvalidDataException>(()=>store.Checkpoint(v,new(1000,1000,201,1001),false));
    Throws<InvalidDataException>(()=>store.Checkpoint(v,new(1000,1000,201,1000),false));
    var saved=store.Checkpoint(v,new(60000,60000,260),false);
    Assert(saved.Revision==p.Revision && saved.State.Determination==50 && saved.BloodClockMs==0);
});
Test("Reloj vivo activo excluye observación, muerte y tiempo anterior a elegir", () =>
{
    long now=0; var account=Player().Owner; var folder=Db();
    using var engine=new PlayerProfiles(new ProfileStore(folder),_=>{},()=>now);
    var token=engine.Track(0,account,true)!.Value; DrainQueue(engine);
    engine.SetBloodEnabled(true);
    now=60000;
    var original=engine.Inspect(0,account)!.Value.Saved!;
    engine.ApplyAsync(0,token,Races.Choose(original,"vampiro",true,rules,1000)).GetAwaiter().GetResult();
    now=90000; engine.Life(0,account.Id,false);
    now=180000; engine.Life(0,account.Id,true);
    now=190000; engine.SetBloodEnabled(false);
    now=270000; engine.SetBloodEnabled(true);
    now=289999; engine.SaveAll(); DrainQueue(engine);
    Assert(engine.Inspect(0,account)?.Saved is { State.Blood:50, BloodClockMs:59999 });
    now=290000; engine.Track(0,account,true); DrainQueue(engine);
    Assert(engine.Inspect(0,account)?.Saved is { State.Blood:49, BloodClockMs:0 });
});
Test("Reloj en producción conserva los recursos de las otras nueve razas", () =>
{
    long now=0; using var engine=new PlayerProfiles(new ProfileStore(Db()),_=>{},()=>now);
    engine.SetBloodEnabled(true);
    var races=Races.All.Values.Where(r=>r.Id!="vampiro").ToArray();
    for(int i=0;i<races.Length;i++)
    {
        var account=Player(i+1).Owner;
        var token=engine.Track(i,account,true)!.Value; DrainQueue(engine);
        var p=engine.Inspect(i,account)!.Value.Saved!;
        engine.ApplyAsync(i,token,Races.Choose(p,races[i].Id,true,rules,1000)).GetAwaiter().GetResult();
    }
    now=180000; engine.SaveAll(); DrainQueue(engine);
    for(int i=0;i<races.Length;i++)
    {
        var p=engine.Inspect(i,Player(i+1).Owner)!.Value.Saved!;
        Assert(RacialSkills.Resource(p.State)==50 && p.BloodClockMs==0 && p.BloodInVisit==0);
    }
});
Test("Frenesí, etapas y drenaje: balance exacto y restablecimiento de pulso", () =>
{
    using var store=new ProfileStore(Db()); var v=Player();
    var p=store.Apply(v,Races.Choose(Join(store,v),"vampiro",true,rules,1000),200).Current;
    Assert(RacialPassives.Rate(p.State,rules,60,100,true,false)==200);
    Assert(RacialPassives.Rate(p.State with { Xp=1000 },rules,60,100,true,false)==250);
    Assert(RacialPassives.Rate(p.State,rules,25,100,false,true)==1000);
    var spent=store.Apply(v,RacialSkills.Activate(p,rules,210,true).Change!,210).Current;
    Assert(spent.State.Blood==20 && spent.State.Abilities["frenesi"].ReadyUtc==390);
    Assert(RacialPassives.Recovery(spent.State,rules,false,false,false)==(1,5));
    var h=new HealthSync(); Assert(!h.Pulse(100,5,true)); h.Pause();
    Assert(!h.Pulse(9999,5,true) && h.Pulse(14999,5,true));
});

Test("Catálogo de fase 8: tres habilidades por raza, IDs únicos y límites", () =>
{
    Assert(AbilityCatalog.All.Count==33 && AbilityCatalog.All.Keys.Distinct().Count()==33);
    foreach(var r in Races.All.Values)
    {
        var items=AbilityCatalog.ForRace(r.Id).ToArray();
        Assert(items.Length==3 && items.Select(x=>x.Kind).Distinct().Count()==3);
        Assert(items.Single(x=>x.Kind==AbilityKind.Activa).Id==r.Skill);
        Assert(items.All(x=>x.Id.Length<=32 && x.MaxRank is >=1 and <=3));
        var form=items.Single(x=>x.Kind==AbilityKind.Transformacion);
        Assert(form.Buff>0&&form.ExtraBuff>0&&form.Buff!=form.ExtraBuff&&form.Cost==40&&form.LevelFor(1)==6);
    }
});
foreach(var race in Races.All.Values)
{
    Test($"Fase 8: aprendizaje, rangos, requisitos y cooldown de {race.Id}", () =>
    {
        var folder=Db();var visit=Player();
        using var store=new ProfileStore(folder);
        var original=Join(store,visit);
        var chosen=store.Apply(visit,Races.Choose(original,race.Id,true,rules,1000),200).Current;
        var items=AbilityCatalog.ForRace(race.Id).ToArray();
        var innate=items.Single(x=>x.Kind==AbilityKind.Activa);
        var passive=items.Single(x=>x.Kind==AbilityKind.Pasiva);
        var form=items.Single(x=>x.Kind==AbilityKind.Transformacion);
        var activeRules=rules with { Mode="active" };
        Assert(AbilityCatalog.Rank(chosen.State,innate)==1 && AbilityCatalog.Rank(chosen.State,passive)==1);
        Assert(AbilityCatalog.Rank(chosen.State,form)==0);
        Assert(AbilityCatalog.State(chosen.State,form,activeRules,200,true)==AbilityState.Bloqueada);
        Assert(AbilityCatalog.Activate(chosen,passive,activeRules,200,true).Change==null);
        Assert(AbilityCatalog.Train(chosen,form,true,true).Change==null);
        var high=chosen.State with { Level=12,FreePoints=11,Xp=11000 };
        high=RacialSkills.SetResource(high,100);
        var p=store.Apply(visit,new(Guid.NewGuid(),"test_fixture",chosen.Revision,high),201).Current;
        Assert(AbilityCatalog.Train(p,form,false,true).Change==null);
        Assert(AbilityCatalog.Train(p with { State=p.State with { FreePoints=0 } },form,true,true).Change==null);
        var learn=AbilityCatalog.Train(p,form,true,true).Change!;
        var learned=store.Apply(visit,learn,202).Current;
        Assert(learned.State.FreePoints==10 && AbilityCatalog.Rank(learned.State,form)==1);
        Assert(store.Apply(visit,learn,202).Result==Commit.Duplicate);
        Assert(AbilityCatalog.Train(learned,form,true,true).Change==null);
        var upgraded=store.Apply(visit,AbilityCatalog.Train(learned,form,true,false).Change!,203).Current;
        Assert(upgraded.State.FreePoints==9 && AbilityCatalog.Terms(upgraded.State,form,activeRules)==(40,20,180));
        Assert(AbilityCatalog.Activate(upgraded,form,rules with { Mode="observe" },204,true).Change==null);
        Assert(AbilityCatalog.Activate(upgraded,form,activeRules,204,false).Change==null);
        var used=store.Apply(visit,AbilityCatalog.Activate(upgraded,form,activeRules,204,true).Change!,204).Current;
        Assert(RacialSkills.Resource(used.State)==60 && used.State.Abilities[form.Id]==new Skill(2,384));
        Assert(AbilityCatalog.State(used.State,form,activeRules,205,true,active:form.Id)==AbilityState.Activa);
        Assert(AbilityCatalog.State(used.State,form,activeRules,383,true)==AbilityState.Enfriamiento);
        Assert(AbilityCatalog.State(used.State,form,activeRules,384,true)==AbilityState.Disponible);
        Assert(AbilityCatalog.Activate(used,form,activeRules,383,true).Change==null);
        if(race.Id!="vampiro")
        {
            var higher=store.Apply(visit,AbilityCatalog.Train(used,innate,true,false).Change!,205).Current;
            Assert(AbilityCatalog.Terms(higher.State,innate,activeRules).Duration==race.Duration+2);
            var second=store.Apply(visit,AbilityCatalog.Train(higher,passive,true,false).Change!,206).Current;
            Assert(AbilityCatalog.PassiveBonus(second.State)==1 && second.State.FreePoints==7);
        }
        else
        {
            Assert(AbilityCatalog.Train(used,innate,true,false).Change==null && AbilityCatalog.Train(used,passive,true,false).Change==null);
            Assert(AbilityCatalog.Terms(used.State,innate,activeRules)==(30,15,180));
        }
        var reconnect=store.Checkpoint(Player(),new(0,0,300),true);
        Assert(reconnect.State.Abilities[form.Id]==new Skill(2,384)&&RacialSkills.Resource(reconnect.State)==60);
    });
}
Test("Fase 8: aislamiento entre razas, puntos y estados", () =>
{
    using var store=new ProfileStore(Db());var v=Player();
    var p=store.Apply(v,Races.Choose(Join(store,v),"humano",true,rules,1000),200).Current;
    var wrong=AbilityCatalog.All["forma_nocturna"];
    Assert(AbilityCatalog.Activate(p,wrong,rules,201,true).Change==null);
    Assert(AbilityCatalog.Train(p,wrong,true,true).Change==null);
    var high=p with { State=p.State with { Level=12, FreePoints=2 } };
    var s=AbilityCatalog.All["resiliencia"];
    var rank2=AbilityCatalog.Train(high,s,true,false).Change!.Next;
    Assert(rank2.FreePoints==1 && RacialPassives.Rate(rank2,rules,20,100,true,false)==4000);
    var rank3=AbilityCatalog.Train(high with { State=rank2 },s,true,false).Change!.Next;
    Assert(rank3.FreePoints==0 && RacialPassives.Rate(rank3,rules,20,100,true,false)==4500);
    Assert(AbilityCatalog.Train(high with { State=rank3 },s,true,false).Change==null);
    Assert(RacialPassives.Rate(rank3,rules,26,100,true,false)==0);
});
Test("Suerte: progresión sin saturación, afinidad genética y conservación de suerte nativa", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    var human=Races.Choose(p,"humano",true,rules,1000).Next;
    var key=AttributeEngine.Key("suerte");
    var zero=LuckEngine.Terms(human,.4f);
    Assert(zero==(.4f,0));
    var twenty=human with { Attributes=human.Attributes.SetItem(key,20) };
    Assert(LuckEngine.Terms(twenty,0)==(1f,.2));
    var full=human with { Attributes=human.Attributes.SetItem(key,100) };
    Assert(LuckEngine.Bonus(full)==5&&LuckEngine.Terms(full,0)==(1f,5d));
    Assert(LuckEngine.Terms(full,1.5f)==(1f,6d));
    var slime=Races.Choose(p,"slime",true,rules,9999).Next;
    slime=slime with { Attributes=slime.Attributes.SetItem(key,100) };
    Assert(LuckEngine.Bonus(slime)==6.25&&LuckEngine.Terms(slime,0)==(1f,6.5));
    int calls=0;
    int Next(int range) { calls++;return range-1; }
    Assert(LuckEngine.Improve(12,100,5,Next,()=>0)==12&&calls==5);
    Assert(LuckEngine.Improve(0,100,5,Next,()=>0)==0&&calls==5);
    Assert(LuckEngine.Improve(12,100,.2,Next,()=>.3)==12&&calls==5);
    Assert(LuckEngine.Improve(12,100,.2,_=>2,()=>.1)==2);
    Assert(LuckEngine.Improve(99,100,5,_=>0,()=>0)==0);
});
Test("Cofres: reapertura, sesión, cambio directo, jugadores y estilos", () =>
{
    var v=new ChestVisits();
    Assert(v.Opened(0,1,0));
    for(int i=0;i<600;i++) Assert(!v.Opened(0,1,0));
    Assert(v.Opened(1,2,0)&&!v.Opened(0,1,-1)&&v.Opened(0,1,0));
    Assert(v.Opened(0,1,3)&&v.Opened(0,3,3)&&!v.Opened(0,3,-2));
    Assert(ChestVisits.Select(21,10,false,false).Name=="Selva");
    Assert(ChestVisits.Select(467,10,false,false).Name=="Desierto");
    Assert(ChestVisits.Select(21,20,true,true).Rare.Contains(ItemID.VampireKnives));
    Assert(!ChestVisits.Select(21,20,false,true).Rare.Contains(ItemID.VampireKnives));
});
Test("Pesca: bonos nativos por umbral, afinidad genética, caña y renovación segura", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    var human=Races.Choose(p,"humano",true,rules,1000).Next;
    var key=AttributeEngine.Key("suerte");
    Progress With(int n)=>human with { Attributes=human.Attributes.SetItem(key,n) };
    Assert(LuckEngine.NativeBonuses(With(0),true)==(false,false,false,false));
    Assert(LuckEngine.NativeBonuses(With(1),true)==(false,false,false,false));
    Assert(LuckEngine.NativeBonuses(With(2),true)==(true,false,false,false));
    Assert(LuckEngine.NativeBonuses(With(4),true)==(true,false,false,false));
    Assert(LuckEngine.NativeBonuses(With(5),true)==(true,true,false,false));
    Assert(LuckEngine.NativeBonuses(With(9),true)==(true,true,false,false));
    Assert(LuckEngine.NativeBonuses(With(10),true)==(true,true,true,false));
    Assert(LuckEngine.NativeBonuses(With(19),true)==(true,true,true,false));
    Assert(LuckEngine.NativeBonuses(With(20),true)==(true,true,true,true));
    Assert(LuckEngine.NativeBonuses(With(100000),true)==(true,true,true,true));
    Assert(LuckEngine.NativeBonuses(With(100000),false)==(true,false,false,false));
    var slime=Races.Choose(p,"slime",true,rules,9999).Next;
    slime=slime with { Attributes=slime.Attributes.SetItem(key,4) };
    Assert(LuckEngine.NativeBonuses(slime,true)==(true,true,false,false));
    Assert(LuckEngine.ChestChance(0)==0&&LuckEngine.ChestChance(60)==.4);
    Assert(LuckEngine.RareChance(100)==.3&&LuckEngine.RareChance(125000)<.6);
    Assert(LuckEngine.FishingLuckTicks(40,true)==18600&&LuckEngine.FishingLuckTicks(100,true)==36600);
    Assert(LuckEngine.FishingLuckTicks(100,false)==180);
    Assert(!LuckEngine.ShouldRefreshNative(0,false,false));
    Assert(LuckEngine.ShouldRefreshNative(0,false,true));
    Assert(LuckEngine.ShouldRefreshNative(120,true,false));
    Assert(!LuckEngine.ShouldRefreshNative(180,true,true));
    Assert(!LuckEngine.ShouldRefreshNative(36000,true,true));
});
Test("Ascensión humana conserva la rama y respeta umbrales", () =>
{
    using var store=new ProfileStore(Db());
    var h=Races.Choose(Join(store,Player()),"humano",true,rules,1000).Next;
    var a=h with { Level=50,Xp=49000,FreePoints=0,Evolution=new(2,250,10,3,0,0) };
    Assert(EvolutionEngine.Humanoid(a)&&EvolutionEngine.Name(a).Contains("humano_campeon"));
    foreach(var x in new[]{a with { Race="elfo" },a with { Level=49 },a with { Xp=48999 },
        a with { Evolution=a.Evolution with { Branch=0 } },a with { Evolution=a.Evolution with { Bosses=2 } },
        a with { Evolution=a.Evolution with { Kills=249 } },a with { Evolution=a.Evolution with { Elites=9 } }})
        Assert(!EvolutionEngine.Humanoid(x)&&!EvolutionEngine.Name(x).Contains("Humanoid"));
    var reward=ExperienceEngine.AddXp(a,rules,1000,EnemyClass.PreHardmodeBoss);
    Assert(reward.Xp==50900&&reward.FreePoints==2&&reward.Evolution.Branch==2);
    Assert(AttributeEngine.DamagePercent(a,false)==35);
    Assert(RacialEffects.Damage(a,100,false,400,400,LunarEvent.None)==135);
    for(int branch=1;branch<=5;branch++) Assert(EvolutionEngine.Humanoid(a with { Evolution=a.Evolution with { Branch=branch } }));
    Assert(AttributeEngine.DamagePercent(a with { Attributes=a.Attributes.SetItem(AttributeEngine.Key("adaptabilidad"),100) },false)==75);
    foreach(var (hp,bps) in new[]{(201,1000),(200,5000),(100,8000)})
        Assert(RacialPassives.RateExact(a,rules,hp,400,true,false)==Math.Round(GeneticsEngine.Advantage(bps,(GeneticQuality)a.Evolution.GeneticQuality)));
    Assert(RacialPassives.HitHealingCap(a,rules,200,400)==400);
    Assert(RacialPassives.RateExact(RacialSkills.SetResource(a,0),rules,100,400,true,false)==0);
    var undead=a with { Race="no_muerto",Attributes=a.Attributes.SetItem(AttributeEngine.Key("dominio"),100).SetItem(AttributeEngine.Key("inteligencia"),10) };
    Assert(new NecroticWindow().Advance(0,true,50,100,undead)==new NecroticWindow(33000,11250));
});
Test("Resiliencia: 35/40/45%, siete genéticas, umbral inclusivo y cupo exclusivo", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    var human=Races.Choose(p,"humano",true,rules,1000).Next;
    for(int rank=1;rank<=3;rank++)
    foreach(var quality in Enum.GetValues<GeneticQuality>())
    {
        var state=human with { Abilities=human.Abilities.SetItem("resiliencia",new Skill(rank,0)),
            Evolution=human.Evolution with { GeneticQuality=(int)quality } };
        var expected=Math.Round(GeneticsEngine.Advantage(3500+500*(rank-1),quality));
        foreach(bool day in new[]{true,false})
        foreach(bool active in new[]{true,false})
            Assert(RacialPassives.RateExact(state,rules,125,500,day,active)==expected);
        Assert(RacialPassives.RateExact(state,rules,126,500,false,true)==0);
        Assert(RacialPassives.RateExact(state,rules,0,500,false,true)==0);
        Assert(RacialPassives.RateExact(state,rules,500,500,false,true)==0);
        var empty=RacialSkills.SetResource(state,0);
        Assert(RacialPassives.RateExact(empty,rules,125,500,false,true)==0);
        Assert(RacialPassives.HitHealingCap(empty,rules,125,500)==rules.Drain.CapRollingSecond);
        Assert(RacialPassives.HitHealingCap(state,rules,125,500)==500);
        Assert(RacialPassives.HitHealingCap(state,rules,126,500)==rules.Drain.CapRollingSecond);
        Assert(RacialPassives.HealingCap(state,rules)==rules.Drain.CapRollingSecond);
        var sync=new HealthSync();
        int heal=(int)Math.Floor(200*expected/10000d);
        Assert(sync.Hit(1,200,expected,125,500,RacialPassives.HitHealingCap(state,rules,125,500),100)?.Amount==heal);
        Assert(sync.Observe(125+heal,500,101)==Outcome.Confirmed);
        Assert(sync.Available(102,500)==500-heal);
        Assert(sync.Available(1100,500)==500);
    }
    foreach(var race in Races.All.Values.Where(r=>r.Id!="humano"))
    {
        var state=Races.Choose(p,race.Id,true,rules,1000).Next;
        Assert(RacialPassives.HitHealingCap(state,rules,20,500)==RacialPassives.HealingCap(state,rules));
    }
});
Test("Fase 8: máximo un efecto, reserva exclusiva, expiración y cancelación por vida", () =>
{
    var life=new AbilityLife();
    Assert(life.TryBegin("forma",100)&&!life.TryBegin("otra",101));
    Assert(life.Inspect(101).Pending=="forma");
    Assert(!life.Complete("otra",102,18)&&life.Complete("forma",102,18));
    Assert(life.Inspect(18101).Active=="forma"&&!life.TryBegin("otra",18101));
    Assert(life.Inspect(18102).Active==null&&life.TryBegin("otra",18102));
    life.Abandon("otra");Assert(life.TryBegin("forma",18103));
    life.Cancel();
    Assert(life.Inspect(18104)==(null,null,0L)&&!life.Complete("forma",18104,18)&&!life.TryBegin("otra",18104));
    var otherLife=new AbilityLife();
    Assert(otherLife.TryBegin("otra",18104));
});
Test("Fase 8: subida de rango no reinicia cooldown", () =>
{
    using var store=new ProfileStore(Db());var v=Player();
    var p=store.Apply(v,Races.Choose(Join(store,v),"humano",true,rules,1000),200).Current;
    var skill=AbilityCatalog.All["superacion"];
    var next=AbilityCatalog.Activate(p,skill,rules,201,true).Change!.Next;
    var change=AbilityCatalog.Train(p with { State=next with { Level=6,FreePoints=1 } },skill,true,false).Change!;
    Assert(change.Next.Abilities[skill.Id]==new Skill(2,291));
});
Test("Fase 8: cada pasiva mejorable aumenta su efecto real conservando las condiciones", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    foreach(var race in Races.All.Values)
    {
        var innate=Races.Choose(p,race.Id,true,rules,1000).Next;
        var passive=AbilityCatalog.ForRace(race.Id).Single(x=>x.Kind==AbilityKind.Pasiva);
        var advanced=innate with { Abilities=innate.Abilities.SetItem(passive.Id,new Skill(3,0)) };
        int leech=RacialPassives.Rate(innate,rules,20,100,false,true);
        int improved=RacialPassives.Rate(advanced,rules,20,100,false,true);
        int kill=RacialPassives.KillHeal(innate,true,false,20,100);
        int improvedKill=RacialPassives.KillHeal(advanced,true,false,20,100);
        var recovery=RacialPassives.Recovery(innate,rules,race.Id=="angel",true,true);
        var improvedRecovery=RacialPassives.Recovery(advanced,rules,race.Id=="angel",true,true);
        if(race.Id=="vampiro") Assert(leech==improved&&kill==improvedKill&&recovery==improvedRecovery);
        else if(race.Id=="nigromante") Assert(Necromancer.HarvestSeconds(AbilityCatalog.PassiveBonus(advanced))>Necromancer.HarvestSeconds(AbilityCatalog.PassiveBonus(innate)));
        else Assert(improved>leech||improvedKill>kill||improvedRecovery.Hp>recovery.Hp);
        var empty=RacialSkills.SetResource(advanced,0);
        Assert(RacialPassives.Rate(empty,rules,20,100,false,true)==0 &&
            RacialPassives.KillHeal(empty,true,false,20,100)==0 &&
            RacialPassives.Recovery(empty,rules,false,true,true).Hp==0);
    }
});
Test("Migración 4 a versión actual conserva datos y no inventa progreso histórico", () =>
{
    var folder=Fresh();
    foreach(var file in new[]{"002.sql","003.sql","004.sql"}) Sql(folder,Resource.Read(file));
    Sql(folder,"insert into profile values(12,'vampiro','joven',1000,57,59999,7); insert into progress(account_id,level,free_points,blood_clock_ms) values(12,2,1,1234); insert into ability(account_id,code,ready_utc,rank) values(12,'frenesi',500,1)");
    Database.Prepare(folder); Database.Prepare(folder);
    using var store=new ProfileStore(folder);
    var p=Join(store,Player());
    Assert(p.State.Xp==1000&&p.State.Blood==57&&p.State.Level==2&&p.State.FreePoints==1&&p.BloodClockMs==1234&&p.Revision==7);
    Assert(p.State.Evolution==new EvolutionProgress(GeneticQuality:1)&&p.State.Abilities["frenesi"]==new Skill(1,500));
    Assert(Equals(Sql(folder,"pragma user_version"),(long)Database.Version));
    Throws<SqliteException>(()=>Sql(folder,"update progress set elite_kills=1"));
    Throws<SqliteException>(()=>Sql(folder,"update progress set mission_flags=8"));
    Throws<SqliteException>(()=>Sql(folder,"update progress set evolution_branch=6"));
});
Test("Migración 7 a 8 conserva antigüedad, sangre y genética neutral", () =>
{
    var folder=Fresh();
    foreach(var file in new[]{"002.sql","003.sql","004.sql","005.sql","006.sql","007.sql"}) Sql(folder,Resource.Read(file));
    Sql(folder,"insert into profile values(12,'vampiro','joven',1000,57,59999,7); insert into progress(account_id,level,free_points,blood_clock_ms,absorbed_hp,blood_moons,lunar_nights) values(12,2,1,1234,99999,29,100)");
    Database.Prepare(folder); Database.Prepare(folder);
    Assert(Equals(Sql(folder,"select count(*) from profile join progress using(account_id) where xp=1000 and blood=57 and absorbed_hp=99999 and blood_moons=29 and lunar_nights=100 and genetic_quality=1"),1L));
    Throws<SqliteException>(()=>Sql(folder,"update progress set genetic_quality=7"));
});
Test("XP: clasificación por vida máxima, jefes completos y valores originales propuestos", () =>
{
    Assert(ExperienceEngine.Classify(NPCID.BlueSlime,249,false)==new KillReward(EnemyClass.Common,5));
    Assert(ExperienceEngine.Classify(NPCID.Zombie,250,false)==new KillReward(EnemyClass.Strong,15));
    Assert(ExperienceEngine.Classify(NPCID.Zombie,999,false).Xp==15);
    Assert(ExperienceEngine.Classify(NPCID.Zombie,1000,false)==new KillReward(EnemyClass.Elite,50));
    Assert(ExperienceEngine.Classify(NPCID.Pumpking,10000,false)==new KillReward(EnemyClass.Miniboss,150));
    Assert(ExperienceEngine.Classify(NPCID.KingSlime,2000,true)==new KillReward(EnemyClass.PreHardmodeBoss,300));
    Assert(ExperienceEngine.Classify(NPCID.Plantera,30000,true)==new KillReward(EnemyClass.HardmodeBoss,750));
    Assert(ExperienceEngine.Classify(NPCID.MoonLordCore,50000,true)==new KillReward(EnemyClass.MoonLord,2500));
    Assert(ExperienceEngine.Classify(NPCID.Retinazer,20000,true,false).Class==EnemyClass.None);
    Assert(ExperienceEngine.Classify(NPCID.EaterofWorldsHead,1000,true).Class==EnemyClass.None);
    Assert(ExperienceEngine.Classify(1,5,true)==new KillReward(EnemyClass.OtherBoss,100));
    Assert(ExperienceEngine.Classify(1,4,false).Class==EnemyClass.None);
});
Test("Los Gemelos solo culminan una vez y no al desaparecer el otro", () =>
{
    var t=new TwinLedger(); Assert(!t.Kill(11));
    t.Observe(11,12);Assert(!t.Kill(11)&&!t.Kill(11));Assert(t.Kill(12)&&!t.Kill(12));
    t.Observe(21,22);Assert(!t.Kill(21));t.Observe(0,0);Assert(!t.Kill(22));
    t.Observe(31,32);Assert(!t.Kill(32));t.Observe(31,32);Assert(t.Kill(31));
});
Test("Experiencia: 10000 niveles, ascensos múltiples, sin devaluar perfiles, saturación", () =>
{
    using var store=new ProfileStore(Db());var p=Join(store,Player());
    var state=Races.Choose(p,"vampiro",true,rules,1000).Next;
    var next=ExperienceEngine.AddXp(state with { Xp=995 },rules,2500,EnemyClass.MoonLord);
    Assert(next.Xp==3495&&next.Level==4&&next.FreePoints==3&&next.Stage=="joven");
    var old=ExperienceEngine.AddXp(state with { Xp=1234,Level=20,FreePoints=6 },rules,5,EnemyClass.Common);
    Assert(old.Level==20&&old.FreePoints==6);
    var cap=ExperienceEngine.AddXp(state with { Xp=9998500,Level=9999,FreePoints=5 },rules,2500,EnemyClass.MoonLord);
    Assert(cap.Level==10000&&cap.FreePoints==6&&ExperienceEngine.Remaining(cap)==0);
    var saturated=ExperienceEngine.AddXp(cap with { Xp=long.MaxValue-1 },rules,2500,EnemyClass.MoonLord);
    Assert(saturated.Xp==long.MaxValue&&saturated.FreePoints==6&&saturated.Level==10000);
    Assert(ExperienceEngine.Level(99000)==100&&ExperienceEngine.Threshold(65)==64000);
    Assert(EvolutionEngine.Ranks.Length==10&&EvolutionEngine.Rank(1)=="Despertar"&&EvolutionEngine.Rank(5)=="Novato"&&EvolutionEngine.Rank(100)=="Divino");
});
foreach(var race in Races.All.Values)
{
    Test($"Fase 9: rango, rama permanente, misión y EXP real de {race.Id}", () =>
    {
        var folder=Db();var v=Player();using var store=new ProfileStore(folder);
        var chosen=store.Apply(v,Races.Choose(Join(store,v),race.Id,true,rules,1000),200).Current;
        var branches=EvolutionEngine.ForRace(race.Id).ToArray();
        Assert(branches.Length==(race.Id=="humano"?5:3)&&branches.Count(x=>x.Secret)==1);
        var hunt=branches.Single(x=>x.Focus==EvolutionFocus.Hunt);
        var other=branches.Single(x=>x.Focus==EvolutionFocus.Conquest);
        var secret=branches.Single(x=>x.Secret);
        var mission=EvolutionEngine.Missions[0];
        Assert(!EvolutionEngine.Eligible(chosen.State,hunt)&&!EvolutionEngine.Eligible(chosen.State,secret));
        Assert(EvolutionEngine.Claim(chosen,mission,rules,true).Change==null);
        var high=chosen.State with { Xp=19995,Level=20,FreePoints=0,Evolution=new(0,24,5,1,0,0) };
        var p=store.Apply(v,new(Guid.NewGuid(),"test_fixture",chosen.Revision,high),201).Current;
        Assert(!EvolutionEngine.Eligible(p.State,hunt));
        var reward=RacialSkills.Reward(p,rules,NPCID.BlueSlime,false,100)!;
        var after=store.Apply(v,reward,202).Current;
        int baseXp=race.Id=="humano"?6:5;
        Assert(after.State.Xp==19995+baseXp&&after.State.Level==21&&after.State.FreePoints==1&&after.State.Evolution.Kills==25);
        Assert(store.Apply(v,reward,202).Result==Commit.Duplicate);
        Assert(EvolutionEngine.Claim(after,mission,rules,false).Change==null);
        var claim=EvolutionEngine.Claim(after,mission,rules,true).Change!;
        var claimed=store.Apply(v,claim,203).Current;
        Assert(claimed.State.Xp==after.State.Xp+(race.Id=="humano"?120:100)&&claimed.State.Evolution.Missions==1);
        Assert(EvolutionEngine.Claim(claimed,mission,rules,true).Change==null);
        Assert(store.Apply(v,claim,203).Result==Commit.Duplicate);
        if(race.Id=="vampiro")
        {
            Assert(!EvolutionEngine.Eligible(claimed.State,hunt)&&!EvolutionEngine.Eligible(claimed.State,other));
            Assert(EvolutionEngine.Choose(claimed,hunt,true).Change==null);
            var expected=new[]{(1,"Vampiro recién nacido"),(10,"Vampiro joven"),(20,"Vampiro adulto"),(35,"Vampiro superior"),(50,"Vampiro noble"),(65,"Vampiro ancestral"),(80,"Nosferatu"),(90,"Emperador Vampiro"),(100,"Dios de la Sangre")};
            foreach(var (level,name) in expected)
                Assert(EvolutionEngine.RacialHierarchy(claimed.State with { Level=level })==name);
            Assert(EvolutionEngine.VampireSpecializations.SequenceEqual(new[]{"Berserker","Noble","Sanguíneo"}));
            Assert(!EvolutionEngine.VampirePrimordialMilestones(99999,30));
            Assert(!EvolutionEngine.VampirePrimordialMilestones(100000,29));
            Assert(EvolutionEngine.VampirePrimordialMilestones(100000,30));
            Assert(!EvolutionEngine.Eligible(claimed.State with { Level=100,Xp=99000,Evolution=new(0,300,25,5,0,7) },secret));
            return;
        }
        Assert(EvolutionEngine.Eligible(claimed.State,hunt)&&EvolutionEngine.Eligible(claimed.State,other));
        var choices=new EvolutionChoices();var token=new Session(claimed.AccountId,1);
        Assert(choices.Select(token,claimed,hunt,100)&&choices.Confirm(token,claimed,60100)==null);
        Assert(choices.Select(token,claimed,hunt,200)&&choices.Confirm(token,claimed,201)==hunt);
        var evolved=store.Apply(v,EvolutionEngine.Choose(claimed,hunt,true).Change!,204).Current;
        Assert(evolved.State.Evolution.Branch==1&&EvolutionEngine.Choose(evolved,other,true).Change==null);
        var gained=RacialSkills.Reward(evolved,rules,NPCID.BlueSlime,false,100)!.Next;
        Assert(gained.Xp-evolved.State.Xp==(race.Id=="humano"?7:6));
        Assert(EvolutionEngine.Name(store.Checkpoint(Player(),new(0,0,300),true).State)==hunt.Id);
        var powerful=claimed.State with { Level=65,Xp=64000,Evolution=new(0,300,25,5,0,7) };
        Assert(EvolutionEngine.Eligible(powerful,secret));
        Assert(!EvolutionEngine.Eligible(powerful with { Evolution=powerful.Evolution with { Missions=3 } },secret));
        Assert(!EvolutionEngine.Eligible(powerful with { Xp=63999 },secret));
        Assert(EvolutionEngine.Choose(claimed with { State=powerful },secret,true).Change!.Next.Evolution.Branch==5);
    });
}
Test("Misiones y XP de jefe: solo la baja clasificada completa cuenta para requisitos", () =>
{
    using var store=new ProfileStore(Db()); var v=Player();
    var p=store.Apply(v,Races.Choose(Join(store,v),"vampiro",true,rules,1000),200).Current;
    var pre=RacialSkills.Reward(p,rules,NPCID.KingSlime,true,2000)!.Next;
    Assert(pre.Xp==300&&pre.Blood==60&&pre.Evolution.Bosses==1);
    Assert(RacialSkills.Reward(p,rules,NPCID.Retinazer,true,20000,false)==null);
    var fallback=RacialSkills.Reward(p,rules,1,true,1000)!.Next;
    Assert(fallback.Xp==100&&fallback.Evolution.Bosses==0);
    var mini=RacialSkills.Reward(p,rules,NPCID.Pumpking,false,10000)!.Next;
    Assert(mini.Xp==150&&mini.Evolution.Minibosses==1&&mini.Evolution.Bosses==0);
    var high=p with { State=p.State with { Evolution=new(0,30,10,3,1,0) } };
    var claim=EvolutionEngine.Claim(high,EvolutionEngine.Missions[1],rules,true).Change!.Next;
    Assert(claim.Xp==500&&claim.Evolution.Missions==2);
    var claim2=EvolutionEngine.Claim(high with { State=claim },EvolutionEngine.Missions[2],rules,true).Change!.Next;
    Assert(claim2.Xp==1500&&claim2.Evolution.Missions==6&&claim2.Level==2);
});
Test("Vampiro: absorción confirmada persistente e idempotencia", () =>
{
    var folder=Db(); var v=Player(); using var store=new ProfileStore(folder);
    var p=store.Apply(v,Races.Choose(Join(store,v),"vampiro",true,rules,1000),200).Current;
    Assert(EvolutionEngine.CreditVampireDrain(p,0)==null);
    Assert(EvolutionEngine.CreditVampireDrain(p,-1)==null);
    var change=EvolutionEngine.CreditVampireDrain(p,7)!;
    Assert(store.Apply(v,change,201).Current.State.Evolution.AbsorbedHp==7);
    Assert(store.Apply(v,change,201).Result==Commit.Duplicate);
    Assert(store.Checkpoint(v,new(0,0,202),true).State.Evolution.AbsorbedHp==7);
    Assert(EvolutionEngine.CreditVampireDrain(p with { State=p.State with { Race="humano" } },7)==null);
});
Test("Soberanía Carmesí: nivel 100, sangre, día, noche y otras razas", () =>
{
    using var store=new ProfileStore(Db()); var p=Join(store,Player());
    var state=Races.Choose(p,"vampiro",true,rules,1000).Next with { Blood=100,Level=99 };
    Assert(!RacialPassives.BloodGod(state)&&RacialPassives.Rate(state,rules,50,100,true,false)<10000);
    var god=state with { Level=100 };
    Assert(RacialPassives.BloodGod(god)&&RacialPassives.BloodGod(god with { Level=10000 }));
    Assert(RacialPassives.Rate(god,rules,50,100,true,false)==10000);
    Assert(RacialPassives.Rate(god with { Blood=0 },rules,50,100,false,false)==0);
    Assert(RacialPassives.RecoveryExact(god,rules,true,false,false)==(10d,1));
    Assert(RacialPassives.HealingCap(god,rules)==1000);
    Assert(RacialEffects.Damage(god,100,false,50,100,LunarEvent.None)==200);
    Assert(RacialEffects.Protection(god,LunarEvent.None).Resistance==50);
    Assert(!RacialPassives.BloodGod(god with { Race="humano" }));
});
Test("Nivel 10000 y 100000 por cada atributo se guardan con todos los puntos", () =>
{
    var folder=Db(); using var store=new ProfileStore(folder); var visit=Player(); var p=Join(store,visit);
    var first=Races.Choose(p,"slime",true,rules,9999);
    p=store.Apply(visit,first with { Next=first.Next with { Level=10000,Xp=9999000,FreePoints=1000000 } },200).Current;
    foreach(var id in AttributeEngine.All)
        p=store.Apply(visit,AttributeEngine.Assign(p,id,100000,true).Change!,201).Current;
    Assert(p.State.Level==10000&&p.State.FreePoints==0&&AttributeEngine.DisplayTotal(p.State)==1000000);
    Assert(AttributeEngine.Assign(p with { State=p.State with { FreePoints=1 } },"suerte",1,true).Change==null);
    Assert(LuckEngine.Terms(p.State,0).Extra>7000);
    Assert(LuckEngine.Improve(99,100,7500,_=>throw new Exception(),()=>.5)==0);
    Assert(AttributeEngine.CooldownFactor(p.State)==0);
    Assert(ExperienceEngine.Threshold(10000)==9999000);
});
Directory.Delete(root,true);
Console.WriteLine($"Resultado | {total-failed}/{total} correctas | {failed} fallos");
return failed == 0 ? 0 : 1;

