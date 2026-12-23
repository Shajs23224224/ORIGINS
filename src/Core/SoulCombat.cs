using Terraria.ID;

namespace Origins.Core;

internal enum SoulAttackKind { Contact, Ranged, Area }

// Server-side approximation of the native family. Distances are in pixels;
// detection and reach are separate so a melee soul cannot hit from spawn.
internal readonly record struct SoulCombat(float Detection,float Reach,float Speed,int IntervalMs,
    bool ThroughWalls,SoulAttackKind Kind,float Area=0)
{
    public bool CanTarget(float squaredDistance,bool clearLine)=>
        squaredDistance>=0&&squaredDistance<=Detection*Detection&&(ThroughWalls||clearLine);
    public int TravelMs(float distance)=>Speed<=0?0:
        (int)Math.Ceiling(Math.Max(0,distance-Reach)/Speed*1000);
    public SoulCombat WithStacks(int family,int nativeCount)
    {
        if(family!=ProjectileID.AbigailCounter) return this;
        int additional=Math.Clamp(nativeCount-1,0,9);
        return this with { IntervalMs=Math.Max(500,IntervalMs-65*additional),Speed=Speed*(1+.08f*additional) };
    }
    public int Wave(int count,ref int credit)
    {
        credit+=Math.Clamp(count,0,375)*250;
        int hits=credit/IntervalMs;
        credit%=IntervalMs;
        return hits;
    }

    // Conservative default for future staff additions: never bypass terrain.
    // Explicit profiles cover every family in the 1.4.5.8 appearance catalog.
    public static SoulCombat For(int type,bool sentry=false)=>SummonSources.Family(type) switch
    {
        ProjectileID.BabySlime=>new(480,36,270,750,false,SoulAttackKind.Contact),
        ProjectileID.FlinxMinion=>new(520,40,320,650,false,SoulAttackKind.Contact),
        ProjectileID.VampireFrog=>new(500,68,320,750,false,SoulAttackKind.Contact),
        ProjectileID.BabyBird=>new(800,38,460,650,true,SoulAttackKind.Contact),
        ProjectileID.AbigailCounter=>new(700,78,320,1000,false,SoulAttackKind.Area,78),
        ProjectileID.FlyingImp=>new(700,650,520,1000,false,SoulAttackKind.Ranged),
        ProjectileID.Hornet=>new(600,550,480,900,false,SoulAttackKind.Ranged),
        ProjectileID.Pygmy=>new(600,550,320,900,false,SoulAttackKind.Ranged),
        ProjectileID.VenomSpider=>new(500,40,340,500,false,SoulAttackKind.Contact),
        ProjectileID.OneEyedPirate=>new(550,42,360,650,false,SoulAttackKind.Contact),
        ProjectileID.EmpressBlade=>new(1000,48,900,667,true,SoulAttackKind.Contact),
        ProjectileID.StardustDragon1=>new(700,72,850,500,true,SoulAttackKind.Contact),
        ProjectileID.StardustCellMinion=>new(800,700,620,600,false,SoulAttackKind.Ranged),
        ProjectileID.Retanimini=>new(750,680,580,750,false,SoulAttackKind.Ranged),
        ProjectileID.UFOMinion=>new(800,720,760,600,false,SoulAttackKind.Ranged),
        ProjectileID.DeadlySphere=>new(700,54,520,650,false,SoulAttackKind.Contact),
        ProjectileID.Tempest=>new(750,680,530,850,false,SoulAttackKind.Ranged),
        ProjectileID.Raven=>new(700,44,600,600,false,SoulAttackKind.Contact),
        ProjectileID.BatOfLight=>new(1000,48,800,1100,false,SoulAttackKind.Contact),
        ProjectileID.StormTigerGem=>new(800,64,640,700,true,SoulAttackKind.Contact),
        ProjectileID.Smolstar=>new(800,58,500,850,true,SoulAttackKind.Contact),
        ProjectileID.DeadCellsMushroomBoiMinion=>new(550,60,330,850,false,SoulAttackKind.Area,65),
        ProjectileID.PalworldMinionFoxsparks or ProjectileID.PalworldMinionTrustyFoxsparks=>new(600,500,360,800,false,SoulAttackKind.Ranged),
        ProjectileID.PalworldMinionCattiva or ProjectileID.PalworldMinionTrustyCattiva=>new(800,50,350,700,false,SoulAttackKind.Contact),
        ProjectileID.ClayPotMinion or ProjectileID.ForbiddenMinion=>new(650,600,420,1000,false,SoulAttackKind.Ranged),
        ProjectileID.FrostHydra=>new(800,800,0,1000,false,SoulAttackKind.Ranged),
        ProjectileID.SpiderHiver=>new(600,600,0,1000,false,SoulAttackKind.Ranged),
        ProjectileID.MoonlordTurret=>new(900,900,0,750,false,SoulAttackKind.Ranged),
        ProjectileID.RainbowCrystal=>new(700,700,0,1000,false,SoulAttackKind.Area,100),
        ProjectileID.DD2FlameBurstTowerT1 or ProjectileID.DD2FlameBurstTowerT2 or ProjectileID.DD2FlameBurstTowerT3=>new(700,700,0,1000,false,SoulAttackKind.Ranged),
        ProjectileID.DD2BallistraTowerT1 or ProjectileID.DD2BallistraTowerT2 or ProjectileID.DD2BallistraTowerT3=>new(800,800,0,1250,false,SoulAttackKind.Ranged),
        ProjectileID.DD2LightningAuraT1 or ProjectileID.DD2LightningAuraT2 or ProjectileID.DD2LightningAuraT3=>new(120,120,0,500,true,SoulAttackKind.Area,90),
        ProjectileID.DD2ExplosiveTrapT1 or ProjectileID.DD2ExplosiveTrapT2 or ProjectileID.DD2ExplosiveTrapT3=>new(100,100,0,1000,false,SoulAttackKind.Area,85),
        ProjectileID.HoundiusShootius=>new(700,700,0,1100,false,SoulAttackKind.Ranged),
        ProjectileID.DeadCellsBarnacle=>new(650,650,0,900,false,SoulAttackKind.Ranged),
        _=>sentry?new(480,480,0,1000,false,SoulAttackKind.Ranged):new(400,40,260,1000,false,SoulAttackKind.Contact)
    };
}
