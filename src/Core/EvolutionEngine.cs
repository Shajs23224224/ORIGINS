using Origins.Application;
using Terraria.ID;

namespace Origins.Core;

internal enum EnemyClass { None, Common, Strong, Elite, Miniboss, PreHardmodeBoss, HardmodeBoss, MoonLord, OtherBoss }
internal readonly record struct KillReward(EnemyClass Class,int Xp)
{
    public bool FullBoss => Class is EnemyClass.PreHardmodeBoss or EnemyClass.HardmodeBoss or EnemyClass.MoonLord;
    public bool BossResource => FullBoss || Class==EnemyClass.OtherBoss;
}

// Evidence is captured by the adapter on the game thread. No NPC is passed to SQLite.
internal static class ExperienceEngine
{
    public const int MaxLevel=10_000;
    public const int XpPerLevel=1000;
    public static long Threshold(int level)=>1000L*(Math.Clamp(level,1,MaxLevel)-1);
    public static int Level(long xp)=>(int)Math.Min(MaxLevel,1+Math.Max(0,xp)/XpPerLevel);
    public static long Remaining(Progress p)=>p.Level>=MaxLevel?0:Math.Max(0,Threshold(p.Level+1)-p.Xp);
    public static KillReward Classify(int type,int maxHp,bool boss,bool complete=true)
    {
        if(type<=0||maxHp<5||!complete) return default;
        // Worm segments are not independent boss victories.
        if(type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail)
            return default;
        if(type is NPCID.MourningWood or NPCID.Pumpking or NPCID.Everscream or NPCID.SantaNK1 or NPCID.IceQueen or NPCID.MartianSaucerCore or NPCID.DD2Betsy)
            return new(EnemyClass.Miniboss,150);
        if(boss)
        {
            return type switch
            {
                NPCID.MoonLordCore=>new(EnemyClass.MoonLord,2500),
                NPCID.KingSlime or NPCID.EyeofCthulhu or NPCID.BrainofCthulhu or NPCID.QueenBee or
                    NPCID.SkeletronHead or NPCID.Deerclops or NPCID.WallofFlesh=>new(EnemyClass.PreHardmodeBoss,300),
                NPCID.QueenSlimeBoss or NPCID.Retinazer or NPCID.Spazmatism or NPCID.TheDestroyer or
                    NPCID.SkeletronPrime or NPCID.Plantera or NPCID.Golem or NPCID.DukeFishron or
                    NPCID.HallowBoss or NPCID.CultistBoss=>new(EnemyClass.HardmodeBoss,750),
                _=>new(EnemyClass.OtherBoss,100) // legacy fallback; not a verified milestone
            };
        }
        return maxHp>=1000?new(EnemyClass.Elite,50):maxHp>=250?new(EnemyClass.Strong,15):new(EnemyClass.Common,5);
    }

    public static Progress AddXp(Progress p,Rules rules,int raw,EnemyClass kind,bool mission=false)
    {
        if(raw<=0) return p;
        int percent=(EvolutionEngine.Humanoid(p)?50:0)+(p.Race=="humano"?20:0)+EvolutionEngine.Bonus(p,kind,mission);
        long value=raw+(long)raw*percent/100;
        if(!mission&&kind!=EnemyClass.None)
        { p=AttributeEngine.RewardFraction(p,"suerte","or_xp_frac",raw,out int extra); value+=extra; }
        long xp=p.Xp>long.MaxValue-value?long.MaxValue:p.Xp+value;
        int level=Math.Max(p.Level,Level(xp)); // never reduce legacy profiles
        int humanBonus=p.Race=="humano"?Math.Max(0,level/10-p.Level/10):0;
        if(EvolutionEngine.Humanoid(p)) humanBonus+=level-p.Level;
        var next=p with { Xp=xp,Level=level,FreePoints=(int)Math.Min(1000000,(long)p.FreePoints+level-p.Level+humanBonus) };
        return next with { Stage=RacialPassives.Stage(next,rules) };
    }
    public static EvolutionProgress Credit(EvolutionProgress e,KillReward reward)
    {
        if(reward.Class==EnemyClass.None||reward.Xp<=0) return e;
        return e with { Kills=Math.Min(1000000,e.Kills+1),
            Elites=Math.Min(1000000,e.Elites+(reward.Class==EnemyClass.Elite?1:0)),
            Bosses=Math.Min(1000000,e.Bosses+(reward.FullBoss?1:0)),
            Minibosses=Math.Min(1000000,e.Minibosses+(reward.Class==EnemyClass.Miniboss?1:0)) };
    }
}

internal enum EvolutionFocus { Hunt, Conquest, Scholar, Chronicle, Secret }
internal sealed record EvolutionBranch(string Race,int Index,string Id,string Name,EvolutionFocus Focus,
    int Level,int Kills,int Elites,int Bosses,int MissionFlags=0)
{
    public bool Secret=>Focus==EvolutionFocus.Secret;
}
internal sealed record EvolutionMission(string Id,string Name,int Bit,int Required,int Xp)
{
    public int Count(EvolutionProgress e)=>Bit switch { 1=>e.Kills,2=>e.Elites,4=>e.Bosses,_=>0 };
}

internal static class EvolutionEngine
{
    public static readonly (int Level,string Name)[] Ranks=
    [(1,"Despertar"),(5,"Novato"),(10,"Desarrollado"),(20,"Superior"),(35,"Noble"),(50,"Ancestral"),
     (65,"Supremo"),(80,"Legendario"),(90,"Semidiós"),(100,"Divino")];
    public static readonly EvolutionMission[] Missions=
    [new("caceria","Cacería racial",1,25,100),new("elite","Desafío de élites",2,10,500),new("conquista","Conquista de jefes",4,3,1000)];
    private static readonly (int Level,string Name)[] VampireHierarchy=
    [(1,"Vampiro recién nacido"),(10,"Vampiro joven"),(20,"Vampiro adulto"),
     (35,"Vampiro superior"),(50,"Vampiro noble"),(65,"Vampiro ancestral"),
     (80,"Nosferatu"),(90,"Emperador Vampiro"),(100,"Dios de la Sangre")];
    public static string? RacialHierarchy(Progress p)=>p.Race=="vampiro"
        ?VampireHierarchy.Last(x=>x.Level<=Math.Clamp(p.Level,1,100)).Name:null;
    public static readonly IReadOnlyList<string> VampireSpecializations=
        Array.AsReadOnly(new[]{"Berserker","Noble","Sanguíneo"});
    // Persistent evidence used by the independent Primordial unlock.
    public static Change? CreditVampireDrain(Profile p,int confirmedHp)
    {
        if(p.State.Race!="vampiro"||confirmedHp<=0) return null;
        var e=p.State.Evolution;
        long total=e.AbsorbedHp>long.MaxValue-confirmedHp?long.MaxValue:e.AbsorbedHp+confirmedHp;
        if(total==e.AbsorbedHp) return null;
        return new(Guid.NewGuid(),"vampire_drain",p.Revision,p.State with
            { Evolution=e with { AbsorbedHp=total } });
    }

    public static Change? CreditLunarNights(Profile p,long nights,int blood)
        => nights<=0||blood>nights?null:CreditLunarProgress(p,nights,blood,Guid.NewGuid());

    public static Change? CreditLunarProgress(Profile p,long nights,int blood,Guid mutation)
    {
        if(p.State.Race!="vampiro"||nights<0||blood<0||(nights==0&&blood==0)||mutation==Guid.Empty) return null;
        var e=p.State.Evolution;
        return new(mutation,nights==0?"vampire_blood_moon":"lunar_nights",p.Revision,p.State with { Evolution=e with
        {
            LunarNights=e.LunarNights>long.MaxValue-nights?long.MaxValue:e.LunarNights+nights,
            BloodMoons=(int)Math.Min(int.MaxValue,(long)e.BloodMoons+blood)
        } });
    }

    public static Change? CreditVampireBloodMoon(Profile p)
    {
        if(p.State.Race!="vampiro"||p.State.Evolution.BloodMoons==int.MaxValue) return null;
        return new(Guid.NewGuid(),"vampire_blood_moon",p.Revision,p.State with
            { Evolution=p.State.Evolution with { BloodMoons=p.State.Evolution.BloodMoons+1 } });
    }

    public static bool VampirePrimordialMilestones(long absorbedHp,int bloodMoons)
        => absorbedHp>=100000 && bloodMoons>=30;

    public static string Rank(int level)=>Ranks.LastOrDefault(x=>x.Level<=Math.Clamp(level,1,100)).Name??"Despertar";

    private static readonly (string Race,string Hunt,string Conquest,string Secret)[] Names=
    [
        ("humano","humano_cazador","humano_campeon","humano_trascendente"),
        ("vampiro","vampiro_nocturno","vampiro_arcaico","vampiro_dios_sangre"),
        ("demonio","demonio_verdugo","demonio_infernal","demonio_abismo"),
        ("angel","angel_custodio","angel_serafin","angel_celestial"),
        ("elfo","elfo_explorador","elfo_guardian","elfo_primordial"),
        ("no_muerto","nomuerto_espectro","nomuerto_lich","nomuerto_inmortal"),
        ("licantropo","lic_antiguo","lic_alfa","lic_luna_eterna"),
        ("draconido","dragon_escama","dragon_ancestro","dragon_primordial"),
        ("nigromante","necro_cazador","necro_conquistador","necro_abismal"),
        ("enano","enano_forjador","enano_bastion","enano_titan"),
        ("slime","slime_adaptativo","slime_colosal","slime_primigenio")
    ];
    public static readonly IReadOnlyDictionary<string,EvolutionBranch> All=Build();
    private static IReadOnlyDictionary<string,EvolutionBranch> Build()
    {
        var map=new Dictionary<string,EvolutionBranch>(StringComparer.Ordinal);
        foreach(var n in Names)
        {
            var options=new List<EvolutionBranch>
            {
                new(n.Race,1,n.Hunt,n.Hunt.Replace('_',' '),EvolutionFocus.Hunt,20,25,5,0),
                new(n.Race,2,n.Conquest,n.Conquest.Replace('_',' '),EvolutionFocus.Conquest,20,25,0,1),
                new(n.Race,5,n.Secret,n.Secret.Replace('_',' '),EvolutionFocus.Secret,65,300,25,5,7)
            };
            if(n.Race=="humano")
            {
                options.Add(new(n.Race,3,"humano_sabio","humano sabio",EvolutionFocus.Scholar,20,25,0,0));
                options.Add(new(n.Race,4,"humano_cronista","humano cronista",EvolutionFocus.Chronicle,20,25,0,0,1));
            }
            foreach(var b in options) map.Add(b.Id,b);
        }
        return map;
    }
    private static readonly IReadOnlyDictionary<(string,int),EvolutionBranch> ByIndex=All.Values.ToDictionary(x=>(x.Race,x.Index));
    public static IEnumerable<EvolutionBranch> ForRace(string race)=>All.Values.Where(x=>x.Race==race);
    public static EvolutionBranch? Current(Progress p)=>ByIndex.GetValueOrDefault((p.Race,p.Evolution.Branch));
    // Ascensión derivada de contadores persistentes. Conserva la rama y sus bonificaciones.
    public static bool Humanoid(Progress p)=>p.Race=="humano" && p.Level>=50 &&
        p.Xp>=ExperienceEngine.Threshold(50) && p.Evolution is { Branch: >=1 and <=5, Kills: >=250, Elites: >=10, Bosses: >=3 };
    public static string Name(Progress p)=>Humanoid(p)?"Humanoid · "+Current(p)?.Id:Current(p)?.Id??"lineal";
    public static int Bonus(Progress p,EnemyClass kind,bool mission)
    {
        if(p.Race=="vampiro") return 0; // unapproved legacy branch bonuses suspended
        return Current(p)?.Focus switch
        {
            EvolutionFocus.Hunt when !mission&&kind is EnemyClass.Common or EnemyClass.Strong or EnemyClass.Elite=>20,
            EvolutionFocus.Conquest when !mission&&kind is EnemyClass.Miniboss or EnemyClass.PreHardmodeBoss or EnemyClass.HardmodeBoss or EnemyClass.MoonLord=>20,
            EvolutionFocus.Scholar when !mission=>10,
            EvolutionFocus.Chronicle when mission=>25,
            EvolutionFocus.Secret=>mission?25:15,
            _=>0
        };
    }
    public static bool Eligible(Progress p,EvolutionBranch b)
    {
        var e=p.Evolution;
        return p.Race!="vampiro"&&p.Race==b.Race&&e.Branch==0&&p.Level>=b.Level&&p.Xp>=ExperienceEngine.Threshold(b.Level)
            &&e.Kills>=b.Kills&&e.Elites>=b.Elites&&e.Bosses>=b.Bosses&&(e.Missions&b.MissionFlags)==b.MissionFlags;
    }
    public static (Change? Change,string Reason) Choose(Profile p,EvolutionBranch b,bool alive)
    {
        if(!alive||p.State.Race!=b.Race) return (null,"Evolución no disponible.");
        if(p.State.Evolution.Branch!=0) return (null,"Evolución ya elegida; no se puede cambiar.");
        if(!Eligible(p.State,b)) return (null,"No cumples los requisitos de evolución.");
        return (new(Guid.NewGuid(),"evolution_select",p.Revision,p.State with
            { Evolution=p.State.Evolution with { Branch=b.Index } }),"");
    }
    public static (Change? Change,string Reason) Claim(Profile p,EvolutionMission mission,Rules rules,bool alive)
    {
        if(!alive||!Races.Known(p.State.Race)) return (null,"Misión no disponible.");
        if((p.State.Evolution.Missions&mission.Bit)!=0) return (null,"Misión ya reclamada.");
        if(mission.Count(p.State.Evolution)<mission.Required) return (null,"Misión incompleta.");
        var next=p.State with { Evolution=p.State.Evolution with { Missions=p.State.Evolution.Missions|mission.Bit } };
        next=ExperienceEngine.AddXp(next,rules,mission.Xp,EnemyClass.None,true);
        return (new(Guid.NewGuid(),"mission_claim",p.Revision,next),"");
    }
}

internal sealed class EvolutionChoices
{
    private readonly object gate=new();
    private readonly Dictionary<Session,(string Id,long Expires)> pending=[];
    public bool Select(Session token,Profile p,EvolutionBranch branch,long now)
    {
        lock(gate)
        {
            foreach(var item in pending.Where(x=>x.Value.Expires<=now).ToArray()) pending.Remove(item.Key);
            if(token.AccountId!=p.AccountId||!EvolutionEngine.Eligible(p.State,branch)) return false;
            pending[token]=(branch.Id,checked(now+60000));return true;
        }
    }
    public EvolutionBranch? Confirm(Session token,Profile p,long now)
    {
        lock(gate)
            return pending.Remove(token,out var selected)&&selected.Expires>now&&token.AccountId==p.AccountId&&
                EvolutionEngine.All.TryGetValue(selected.Id,out var b)&&EvolutionEngine.Eligible(p.State,b)?b:null;
    }
    public void Cancel(Session token) { lock(gate) pending.Remove(token); }
    public void Clear() { lock(gate) pending.Clear(); }
}

