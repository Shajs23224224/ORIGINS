using Origins.Application;
using Terraria.ID;

namespace Origins.Core;

// All HP values are effective server-side values, never written to packet 16.
// The original native cap is kept independent of the racial reserve.
internal static class Alien
{
    public const string Race="alien", PrimordialId="entidad_cosmica_primordial";
    public const string Debt="or_alien_debt", DebtHigh="or_alien_debt_hi", RescueKey="alien_primordial_rescue", GenePrefix="or_alien_adn_";
    public static bool Is(Progress p)=>p.Race==Race;
    // Primordial is a secret ascension ABOVE a specialization, not an irreversible
    // choice that forces players to abandon their first branch.
    public static bool Primordial(Progress p)=>Is(p)&&p.Level>=100&&p.Xp>=ExperienceEngine.Threshold(100)&&
        p.Evolution.Branch is >=1 and <=3&&p.Evolution is {Kills:>=500,Elites:>=50,Bosses:>=10,Missions:7}&&GeneCount(p)>=5;
    public static double LevelFactor(Progress p)=>1+.1*Math.Clamp(p.Level,1,ExperienceEngine.MaxLevel);
    public static double VitalFactor(Progress p)=>1+.01*AttributeEngine.Effective(p,"vitalidad");
    public static int EnergyCap(Progress p)=>Is(p)?100+(int)Math.Min(100000,AttributeEngine.Effective(p,"espiritu")):100;
    public static int MaxHp(Progress p,int nativeMax)
    {
        if(nativeMax<=0)return 0;
        if(!Is(p))return nativeMax;
        double branch=p.Evolution.Branch==1?1.15:1;
        double genes=1+.025*GenePower(p,"jefe");
        return (int)Math.Clamp(Math.Floor(nativeMax*LevelFactor(p)*VitalFactor(p)*branch*genes+1e-7),nativeMax,int.MaxValue);
    }
    public const string HeartBase="or_alien_heart_base", HeartMode="or_alien_heart_mode";
    // Life Force can add 20% to the native window. A signed Int16 is the wire limit.
    public const int SafeHeartWindow=27305;
    public static bool ManagedHearts(Progress p)=>Is(p)&&p.Attributes.GetValueOrDefault(HeartBase) is >=100 and <=500;
    public static int OriginalBase(Progress p,int nativeMax)=>ManagedHearts(p)?p.Attributes[HeartBase]:nativeMax;
    public static int RacialMax(Progress p,int nativeMax)=>MaxHp(p,OriginalBase(p,nativeMax));
    public static int ReserveMax(Progress p,int nativeMax)=>Math.Max(0,RacialMax(p,nativeMax)-Math.Max(0,nativeMax));
    public static int DesiredWindow(Progress p,int nativeMax,int serverCap)
    {
        if(!ManagedHearts(p))return nativeMax;
        int natural=OriginalBase(p,nativeMax);
        if(p.Attributes.GetValueOrDefault(HeartMode)==2)return natural;
        return Math.Clamp(RacialMax(p,nativeMax),natural,Math.Max(natural,Math.Min(SafeHeartWindow,serverCap)));
    }
    public static Change? HeartChoice(Profile p,int mode,int natural=500)
    {
        if(!Is(p.State)||mode is <0 or >2)return null;
        if(mode==0&&(ManagedHearts(p.State)||p.State.Attributes.GetValueOrDefault(HeartMode)==2))return null;
        natural=OriginalBase(p.State,natural);
        if(natural is <100 or >500)return null;
        var attrs=p.State.Attributes.SetItem(HeartBase,natural).SetItem(HeartMode,mode);
        if(attrs.Count>128||attrs==p.State.Attributes)return null;
        return new(Guid.NewGuid(),"alien_hearts",p.Revision,p.State with {Attributes=attrs});
    }
    // Transfer rather than create HP; the racial maximum stays independent of the native window.
    public static (int Native,int Spent) ResizeWindow(long effective,int nativeCap,int reserveMax)
    {
        effective=Math.Clamp(effective,1,(long)nativeCap+reserveMax);
        int hp=(int)Math.Min(nativeCap,effective);
        int reserve=(int)Math.Clamp(effective-hp,0,reserveMax);
        return (hp,reserveMax-reserve);
    }
    public static string LifeBar(long current,long max)
    {
        int n=max<=0?0:(int)Math.Clamp(current*20/max,0,20);
        if(current>0&&n==0)n=1;
        return "["+new string('|',n)+new string('-',20-n)+"]";
    }
    // SQLite attributes are limited to 1,000,000 per row; split the
    // reserve debt into base-1,000,000 digits without a schema migration.
    public static int RestoreDebt(Progress p)=>(int)Math.Clamp(
        Math.Max(0,p.Attributes.GetValueOrDefault(Debt))+
        1000000L*Math.Max(0,p.Attributes.GetValueOrDefault(DebtHigh)),0,int.MaxValue);
    public static double Regen(Progress p,bool transformed=false,bool critical=false)
    {
        if(!Is(p))return 0;
        // 2 HP/s biological baseline, separate from the vanilla natural-heal tick.
        double baseline=2+.2*AbilityCatalog.PassiveBonus(p)+.2*GenePower(p,"zombi");
        double branch=p.Evolution.Branch==1?1.25:1;
        // Native regeneration bonuses also act on actual hearts; this factor
        // represents the additional biological boost for Primordial only.
        return baseline*LevelFactor(p)*VitalFactor(p)*AttributeEngine.RecoveryFrequency(p)*branch*(Primordial(p)?2:1)*
            (transformed?2:1)*(critical&&Primordial(p)?1.5:1);
    }
    // Batch the faster biological pulses into the existing network cadence.
    // Retain only sub-HP precision, even when a pulse exceeds Int32.
    public static int Accrue(double rate,long elapsed,ref double fraction)
    {
        double value=rate*Math.Clamp(elapsed,0,1000)/1000d+fraction;
        if(!double.IsFinite(value)||value<0){fraction=0;return 0;}
        double whole=Math.Floor(value);
        fraction=value-whole;
        return (int)Math.Min(int.MaxValue,whole);
    }
    public static int Unsent(int prior,int earned,int missing,int pending,double rate)
        =>(int)Math.Min(Math.Max(0,missing-pending),Math.Min((long)prior+earned,Math.Ceiling(rate)));
    public static bool Critical(int nativeHp,int reserve,int nativeMax,int reserveMax)=>
        nativeHp>0&&nativeMax>0&&2L*(nativeHp+(long)reserve)<=nativeMax+(long)reserveMax;
    public static int Damage(Progress p,double intelligence,int rank,bool martian=false)
        =>(int)Math.Clamp(Math.Round((20+5*Math.Max(1,rank)+.2*Math.Max(0,intelligence))*(p.Evolution.Branch==2?1.25:1)*
            (martian?1.25:1)*(1+.03*GenePower(p,"marciano"))),1,5000);
    public static double Resistance(Progress p)=>Is(p)?5+GenePower(p,"slime")+GenePower(p,"esqueleto")+(p.Evolution.Branch==3?5:0):0;
    public static double SpellFactor(Progress p)=>Is(p)?1.15*(1+.015*GenePower(p,"marciano")):1;
    public static readonly string[] Genes=["slime","zombi","esqueleto","avispon","murcielago","demonio","tiburon","marciano","jefe"];
    public static int GeneCount(Progress p)=>Genes.Count(g=>GenePower(p,g)>0);
    public static int GenePower(Progress p,string gene)=>Math.Clamp(p.Attributes.GetValueOrDefault(GenePrefix+gene),0,6);
    public static string Grade(int tier)=>tier switch {1=>"Común",2=>"Rara",3=>"Épica",4=>"Legendaria",5=>"Divina",6=>"Primordial",_=>"Sin asimilar"};
    public static int Rarity(int roll)=>roll switch {<0 or >=10000=>0,<6000=>1,<8500=>2,<9500=>3,<9900=>4,<9990=>5,_=>6};
    public static string? Category(int type,bool boss)
    {
        if(boss)return "jefe";
        if(type<=0)return null;
        // Generated from the NPCID table of Terraria 1.4.5.8; constants are
        // resolved at compilation so no game static state is touched by SQLite.
        return type switch
        {
            NPCID.Zombie or NPCID.BaldZombie or NPCID.ZombieEskimo or NPCID.PincushionZombie or NPCID.SlimedZombie or NPCID.SwampZombie or NPCID.TwiggyZombie or NPCID.FemaleZombie or NPCID.ZombieRaincoat or NPCID.ZombieMushroom or NPCID.ZombieMushroomHat or NPCID.ZombieDoctor or NPCID.ZombieSuperman or NPCID.ZombiePixie or NPCID.ZombieXmas or NPCID.ZombieSweater or NPCID.ZombieElf or NPCID.ZombieElfBeard or NPCID.ZombieElfGirl or NPCID.ArmedZombie or NPCID.ArmedZombieEskimo or NPCID.ArmedZombiePincussion or NPCID.ArmedZombieSlimed or NPCID.ArmedZombieSwamp or NPCID.ArmedZombieTwiggy or NPCID.ArmedZombieCenx or NPCID.BloodZombie or NPCID.ZombieMerman or NPCID.TorchZombie or NPCID.ArmedTorchZombie or NPCID.MaggotZombie or NPCID.MossZombie => "zombi",
            NPCID.Skeleton or NPCID.SkeletronHead or NPCID.SkeletronHand or NPCID.ArmoredSkeleton or NPCID.SkeletonArcher or NPCID.SkeletronPrime or NPCID.HeadacheSkeleton or NPCID.MisassembledSkeleton or NPCID.PantlessSkeleton or NPCID.SkeletonSniper or NPCID.TacticalSkeleton or NPCID.SkeletonCommando or NPCID.SkeletonTopHat or NPCID.SkeletonAstonaut or NPCID.SkeletonAlien or NPCID.BoneThrowingSkeleton or NPCID.BoneThrowingSkeleton2 or NPCID.BoneThrowingSkeleton3 or NPCID.BoneThrowingSkeleton4 or NPCID.SkeletonMerchant or NPCID.GreekSkeleton or NPCID.DD2SkeletonT1 or NPCID.DD2SkeletonT3 or NPCID.SporeSkeleton or NPCID.LibrarianSkeleton => "esqueleto",
            NPCID.BlueSlime or NPCID.MotherSlime or NPCID.KingSlime or NPCID.LavaSlime or NPCID.DungeonSlime or NPCID.CorruptSlime or NPCID.Slimer or NPCID.IlluminantSlime or NPCID.IceSlime or NPCID.Crimslime or NPCID.SpikedIceSlime or NPCID.SpikedJungleSlime or NPCID.UmbrellaSlime or NPCID.RainbowSlime or NPCID.SlimeMasked or NPCID.SlimeRibbonWhite or NPCID.SlimeRibbonYellow or NPCID.SlimeRibbonGreen or NPCID.SlimeRibbonRed or NPCID.SlimeSpiked or NPCID.SandSlime or NPCID.QueenSlimeBoss or NPCID.QueenSlimeMinionBlue or NPCID.QueenSlimeMinionPink or NPCID.QueenSlimeMinionPurple or NPCID.GoldenSlime or NPCID.TownSlimeBlue or NPCID.ShimmerSlime or NPCID.TownSlimeGreen or NPCID.TownSlimeOld or NPCID.TownSlimePurple or NPCID.TownSlimeRainbow or NPCID.TownSlimeRed or NPCID.TownSlimeYellow or NPCID.TownSlimeCopper or NPCID.BoundTownSlimeOld or NPCID.BoundTownSlimePurple or NPCID.BoundTownSlimeYellow => "slime",
            NPCID.Hornet or NPCID.MossHornet or NPCID.Bee or NPCID.BeeSmall or NPCID.HornetFatty or NPCID.HornetHoney or NPCID.HornetLeafy or NPCID.HornetSpikey or NPCID.HornetStingy or NPCID.VortexHornetQueen or NPCID.VortexHornet => "avispon",
            NPCID.CaveBat or NPCID.JungleBat or NPCID.Hellbat or NPCID.GiantBat or NPCID.IlluminantBat or NPCID.IceBat or NPCID.Lavabat or NPCID.VampireBat or NPCID.SporeBat => "murcielago",
            NPCID.Demon or NPCID.VoodooDemon or NPCID.RedDevil => "demonio",
            NPCID.Shark or NPCID.Sharkron or NPCID.Sharkron2 or NPCID.SandShark or NPCID.SandsharkCorrupt or NPCID.SandsharkCrimson or NPCID.SandsharkHallow or NPCID.GoblinShark => "tiburon",
            NPCID.BrainScrambler or NPCID.RayGunner or NPCID.MartianOfficer or NPCID.GrayGrunt or NPCID.MartianEngineer or NPCID.MartianTurret or NPCID.MartianDrone or NPCID.GigaZapper or NPCID.ScutlixRider or NPCID.Scutlix or NPCID.MartianSaucer or NPCID.MartianSaucerTurret or NPCID.MartianSaucerCannon or NPCID.MartianSaucerCore or NPCID.MartianProbe or NPCID.MartianWalker => "marciano",
            _=>null
        };
    }
    public static Progress Assimilate(Progress p,int type,bool boss,int roll,int grade)
    {
        if(!Is(p)||roll<0||roll>=10000||grade<0||grade>=10000)return p;
        var gene=Category(type,boss);
        if(gene==null)return p;
        double chance=Math.Min(9500,(boss?3500:1000)+AttributeEngine.Effective(p,"suerte")*5);
        if(roll>=chance)return p;
        int tier=Rarity(grade),old=GenePower(p,gene);
        if(tier<=old||(!p.Attributes.ContainsKey(GenePrefix+gene)&&p.Attributes.Count>=128))return p;
        var next=p with {Attributes=p.Attributes.SetItem(GenePrefix+gene,tier)};
        return RacialSkills.SetResource(next,RacialSkills.Resource(next)+5);
    }
    public static Change? Checkpoint(Profile p,int spent,int energyDelta=0,long rescueReady=0)
    {
        if(!Is(p.State))return null;
        var next=p.State;
        spent=Math.Max(0,spent);
        if(spent!=RestoreDebt(next))
        {
            var attrs=next.Attributes.SetItem(Debt,spent%1000000).SetItem(DebtHigh,spent/1000000);
            if(attrs.Count<=128)next=next with {Attributes=attrs};
        }
        if(rescueReady>next.Abilities.GetValueOrDefault(RescueKey).ReadyUtc)
            next=next with {Abilities=next.Abilities.SetItem(RescueKey,new Skill(1,rescueReady))};
        if(energyDelta>0) next=RacialSkills.SetResource(next,RacialSkills.Resource(next)+energyDelta);
        return next==p.State?null:new(Guid.NewGuid(),"alien_checkpoint",p.Revision,next);
    }
    // All are real native buffs on the pinned server. NebulaUpLife3 is the
    // aggregate maximum stack, so I and II must NOT coexist with III.
    public static readonly int[] EmergencyBuffs=[BuffID.NebulaUpLife3,BuffID.Regeneration,BuffID.Honey,
        BuffID.Campfire,BuffID.HeartLamp,BuffID.RapidHealing,BuffID.Endurance,BuffID.WellFed3,
        BuffID.DryadsWard,BuffID.Lifeforce,BuffID.Ironskin,BuffID.Warmth,BuffID.CatBast,
        BuffID.HeartyMeal,BuffID.SoulDrain,BuffID.Werewolf];
}

// A reserve transfer never creates HP. A lethal native hit consumes overflow
// plus exactly the HP used to revive. Duplicate KillMe is managed by the adapter.
internal sealed class AlienReserve
{
    public int Spent {get;private set;}
    public AlienReserve(int spent=0)=>Spent=Math.Max(0,spent);
    public int Available(int reserveMax)=>Math.Max(0,reserveMax-Spent);
    public int Transfer(int reserveMax,int desired)
    {
        int n=Math.Min(Available(reserveMax),Math.Max(0,desired));
        Spent+=n;return n;
    }
    public static int Decode(int raw,int before,bool lethal)
    {
        // Recover the low 16 bits. A lethal report below pre-hit HP may
        // have crossed 65535. Zero alone cannot establish a hit.
        if(raw < short.MinValue || raw>ushort.MaxValue)return 0;
        int n=raw<0?raw+65536:raw;
        return lethal && n<before && before>0 ? n+65536:n;
    }
    public bool Shadow(int maximum,int before,int cap,int net)
    {
        if(before!=cap||cap<=0||maximum<=0||Spent!=0||net<0||net>maximum)return false;
        Spent=net;
        return true;
    }
    public int Rescue(int reserveMax,int nativeHp,int nativeMax,int damage)
    {
        if(nativeHp<=0||nativeMax<=0||damage<=0)return 0;
        int overflow=Math.Max(0,damage-nativeHp);
        int remain=Available(reserveMax);
        if(remain<=overflow) {Spent=reserveMax;return 0;}
        Spent+=overflow;
        return Transfer(reserveMax,nativeMax);
    }
    public int Recover(int amount)
    {
        int n=Math.Min(Spent,Math.Max(0,amount));Spent-=n;return n;
    }
    public void Reset()=>Spent=0;
    
}
