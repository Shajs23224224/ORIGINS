using Origins.Application;

namespace Origins.Core;

// Balance inicial explícito y acotado. Solo daño efectivo confirmado, nunca
// daño declarado por el cliente. La curación comparte un único cupo por vida.
internal static class RacialPassives
{
    // Innate demon trait, independent of fury, combat and genetic quality.
    // Native Obsidian Skin includes lavaImmune, fireWalk and normal On Fire immunity.
    public static bool BloodGod(Progress p)=>p.Race=="vampiro"&&p.Level>=100;
    public static int InfernalBuff(Progress p)=>p.Race=="demonio"?Terraria.ID.BuffID.ObsidianSkin:0;
    public const int InfernalDurationTicks=360;
    public const int InfernalRefreshTicks=240;
    // Bound the native collision query to a finite, legitimate world hitbox.
    public static bool ValidLiquidHitbox(float x,float y,int width,int height,int tilesX,int tilesY) =>
        float.IsFinite(x)&&float.IsFinite(y)&&width is >0 and <=512&&height is >0 and <=512&&
        x>=0&&y>=0&&x+width<=tilesX*16d&&y+height<=tilesY*16d;
    public static string Stage(Progress p,Rules rules)
    {
        if(p.Race=="vampiro") return rules.Stages.Last(s=>s.Xp<=p.Xp).Id;
        return p.Xp>=15000?"maestro":p.Xp>=5000?"despertado":p.Xp>=1000?"evolucionado":"inicial";
    }
    public static int Rate(Progress p,Rules rules,int hp,int max,bool day,bool active,LunarEvent lunar=LunarEvent.None) =>
        (int)Math.Round(RateExact(p,rules,hp,max,day,active,lunar));
    public static double RateExact(Progress p,Rules rules,int hp,int max,bool day,bool active,LunarEvent lunar=LunarEvent.None)
    {
        if(max<=0||hp<=0||hp>=max||RacialSkills.Resource(p)<=0) return 0;
        var critical=100L*hp<=25L*max;
        int bonus=AbilityCatalog.PassiveBonus(p);
        int rate=p.Race switch
        {
            "vampiro" => 100L*hp<=(long)max*rules.Drain.CriticalAtOrBelowPercent
                ?rules.Drain.CriticalBps:rules.Stages.Last(s=>s.Xp<=p.Xp).BaseBps??rules.Drain.BaseBps,
            "humano" when EvolutionEngine.Humanoid(p) => critical?8000:2L*hp<=max?5000:1000,
            "humano" when critical =>3500+500*bonus,
            "demonio" when active =>300+25*bonus,
            "licántropo" or "licantropo" when !day =>200+25*bonus,
            "draconido" when active =>200+25*bonus,
            "slime" =>Math.Min(400,100+25*bonus+20*p.Attributes.Keys.Count(k=>k.StartsWith("abs_",StringComparison.Ordinal))),
            _=>0
        };
        rate=(int)Math.Round(GeneticsEngine.Advantage(rate,(GeneticQuality)p.Evolution.GeneticQuality));
        if(p.Race=="vampiro")
        {
            if(BloodGod(p)) return 10000;
            if(active) rate+=rules.Frenzy.BonusBps;
            var lunarBonus=LunarHeritage.Calculate(p.Evolution.LunarNights,lunar);
            return Math.Clamp((rate+lunarBonus.DrainBps+AttributeEngine.DrainBps(p)+VampirePaths.Bonus(p,hp,max).DrainBps)*lunarBonus.DrainMultiplier,0,10000);
        }
        return Math.Clamp(rate+AttributeEngine.DrainBps(p),0,10000);
    }
    public static int HealingCap(Progress p,Rules rules) => p.Race=="vampiro"
        ? Math.Max(BloodGod(p)?1000:0,LunarHeritage.HealingCap(rules.Drain.CapRollingSecond,p.Evolution.LunarNights))
        : rules.Drain.CapRollingSecond;
    // Resiliencia puede recuperar una vida máxima por ventana móvil de un segundo.
    // El cupo normal sigue intacto para recuperación periódica, otros atributos y razas.
    public static int HitHealingCap(Progress p,Rules rules,int hp,int max) =>
        p.Race=="humano" && hp>0 && max>0 && 100L*hp<=(EvolutionEngine.Humanoid(p)?50L:25L)*max && RacialSkills.Resource(p)>0
            ? Math.Max(max,HealingCap(p,rules)) : HealingCap(p,rules);
    public static double KillHealExact(Progress p,bool boss,bool day,int hp,int max)
    {
        if(RacialSkills.Resource(p)<=0||hp<=0||hp>=max) return 0;
        int bonus=AbilityCatalog.PassiveBonus(p);
        int heal=p.Race switch
        {
            "demonio"=>(boss?5:2)+bonus,
            "draconido"=>(boss?5:2)+bonus,
            "enano" when 2L*hp<=max=>(boss?4:2)+bonus,
            "no_muerto" when !day=>(boss?4:1)+bonus,
            _=>0
        };
        return GeneticsEngine.Advantage(heal,(GeneticQuality)p.Evolution.GeneticQuality)*AttributeEngine.HealingFactor(p);
    }
    public static int KillHeal(Progress p,bool boss,bool day,int hp,int max) => (int)Math.Round(KillHealExact(p,boss,day,hp,max),MidpointRounding.AwayFromZero);
    private static int ScaleHeal(Progress p,int hp) => hp<=0?0:Math.Max(1,(int)Math.Round(GeneticsEngine.Advantage(hp,(GeneticQuality)p.Evolution.GeneticQuality),MidpointRounding.AwayFromZero));
    public static (double Hp,int Seconds) RecoveryExact(Progress p,Rules rules,bool day,bool forest,bool active,LunarEvent lunar=LunarEvent.None)
    {
        if(RacialSkills.Resource(p)<=0) return default;
        double factor=AttributeEngine.HealingFactor(p)*VampirePaths.Bonus(p,100,100).HealingMultiplier;
        double vital=AttributeEngine.VitalPulse(p);
        if(p.Race=="vampiro")
        {
            if(BloodGod(p)) return (Math.Max(10,10*factor+vital*factor),1);
            var bonusLunar=LunarHeritage.Calculate(p.Evolution.LunarNights,lunar);
            return !day||bonusLunar.IgnoreSun
                ?((GeneticsEngine.Advantage(rules.Night.Heal,(GeneticQuality)p.Evolution.GeneticQuality)+vital)*bonusLunar.Regeneration*factor,rules.Night.PeriodSeconds)
                :default;
        }
        int bonus=AbilityCatalog.PassiveBonus(p);
        (double Hp,int Seconds) terms=p.Race switch
        {
            "angel" when day=>(GeneticsEngine.Advantage((active?2:1)+bonus,(GeneticQuality)p.Evolution.GeneticQuality),5),
            "elfo" when forest=>(GeneticsEngine.Advantage((active?2:1)+bonus,(GeneticQuality)p.Evolution.GeneticQuality),6),
            "no_muerto" when !day=>(GeneticsEngine.Advantage((active?2:1)+bonus,(GeneticQuality)p.Evolution.GeneticQuality),6),
            "enano" when active=>(GeneticsEngine.Advantage(1+bonus,(GeneticQuality)p.Evolution.GeneticQuality),8),
            _=>default
        };
        if(terms.Seconds==0) return vital>0?(vital*factor,5):default;
        return ((terms.Hp+vital*terms.Seconds/5d)*factor,terms.Seconds);
    }
    // RecoveryExact conserva la cantidad y el período base por raza; la velocidad
    // se aplica al plazo real en milisegundos para no truncar intervalos fraccionarios.
    public static int RecoveryIntervalMs(Progress p,int baseSeconds) => baseSeconds<=0?0:
        Math.Max(1,(int)Math.Round(baseSeconds*1000d/AttributeEngine.RecoveryFrequency(p),MidpointRounding.AwayFromZero));
    public static (int Hp,int Seconds) Recovery(Progress p,Rules rules,bool day,bool forest,bool active,LunarEvent lunar=LunarEvent.None)
    {
        var t=RecoveryExact(p,rules,day,forest,active,lunar);
        return ((int)Math.Clamp(Math.Round(t.Hp,MidpointRounding.AwayFromZero),0,int.MaxValue),t.Seconds);
    }
    // Copia de una adaptación nativa de una especie registrada; no copia arbitraria
    // de AI, daño, tamaño o immunidades internas de Terraria.
    public static int Adaptation(Progress p)
    {
        if(p.Race!="slime") return 0;
        var candidate=new (int Npc,int Buff)[] { (1,Terraria.ID.BuffID.Regeneration),
            (3,Terraria.ID.BuffID.Endurance),(49,Terraria.ID.BuffID.Swiftness),
            (62,Terraria.ID.BuffID.ObsidianSkin) }
            .Where(x=>p.Attributes.GetValueOrDefault("abs_"+x.Npc,0)>=3)
            .OrderByDescending(x=>p.Attributes.GetValueOrDefault("abs_"+x.Npc,0)).ThenBy(x=>x.Npc)
            .FirstOrDefault();
        return candidate.Buff;
    }
}

 // Native Holy Protection (historical ID/name ShadowDodge), independent of
 // Vigor necrótico, resource, genetic quality, equipment and active abilities.
internal readonly record struct NecroticWindow(long Until,long Ready)
{
    public const int ThresholdPercent=50;
    public const int DurationMs=30000;
    public const int CooldownMs=15000;
    public const int Buff=Terraria.ID.BuffID.ShadowDodge;
    public static bool Critical(int hp,int max)=>hp>0&&max>0&&hp<=max&&100L*hp<=ThresholdPercent*(long)max;
    public NecroticWindow Advance(long now,bool eligible,int hp,int max,Progress? progress=null)
    {
        if(!eligible) return new(0,Ready);
        if(Critical(hp,max)&&now>=Ready)
        {
            long duration=progress is null?DurationMs:(long)Math.Round(DurationMs*AttributeEngine.DurationFactor(progress));
            long recharge=progress is null?CooldownMs:(long)Math.Round(CooldownMs*AttributeEngine.CooldownFactor(progress));
            return new(now+duration,now+recharge);
        }
        return this with { Until=Until>now?Until:0 };
    }
    public int Ticks(long now)=>Until<=now?0:(int)Math.Min(short.MaxValue,((Until-now)*60+999)/1000);
}

// One fallback at a time, preemptively sent while the existing ward is live.
// No client packet can prove that the owner applied native immunity.
internal readonly record struct NecroticFallback(int Stage,long NextAt,bool Attempted)
{
    public const int BuffGraceMs=400;
    public const int PulseMs=800;
    public static NecroticFallback Start(long now)=>new(0,now+BuffGraceMs,false);
    public int Flag=>Stage switch {1=>2,2=>1,3=>4,_=>0};
    public string Name=>Stage switch {1=>"Shadow Dodge",2=>"Ninja Dodge",3=>"Cerebro de la Confusión",_=>"Protección sagrada"};
    public NecroticFallback ObserveBuff(long now,bool present)=>
        Stage==0&&!present&&now>=NextAt?new(1,now,false):this;
    public bool Due(long now)=>Stage>0&&now>=NextAt;
    public NecroticFallback Sent(long now)=>this with { NextAt=now+PulseMs,Attempted=true };
    public NecroticFallback Failed(long now)=>
        Stage<3&&(Stage==0||Attempted)?new(Stage+1,Stage==0?now:Math.Max(now,NextAt),false):this;
}

