using Terraria.ID;

namespace Origins.Core;

internal static class SoulAppearance
{
    // Only ordinary friendly projectiles. Vanilla clients determine the sprite
    // from the type, and do not accept a custom texture or minionSlots value.
    public static int ForMinion(int type)=>type switch
    {
        ProjectileID.BabySlime=>ProjectileID.Bubble,
        ProjectileID.FlyingImp or ProjectileID.PalworldMinionFoxsparks or ProjectileID.PalworldMinionTrustyFoxsparks=>ProjectileID.ImpFireball,
        ProjectileID.Hornet=>ProjectileID.HornetStinger,
        ProjectileID.Pygmy or ProjectileID.Pygmy2 or ProjectileID.Pygmy3 or ProjectileID.Pygmy4=>ProjectileID.PygmySpear,
        ProjectileID.FlinxMinion=>ProjectileID.FrostBoltStaff,
        ProjectileID.VenomSpider or ProjectileID.JumperSpider or ProjectileID.DangerousSpider=>ProjectileID.PoisonDartBlowgun,
        ProjectileID.OneEyedPirate or ProjectileID.SoulscourgePirate or ProjectileID.PirateCaptain=>ProjectileID.Bullet,
        ProjectileID.EmpressBlade=>ProjectileID.MagicDagger,
        ProjectileID.StardustCellMinion or ProjectileID.StardustDragon1 or ProjectileID.StardustDragon2 or ProjectileID.StardustDragon3 or ProjectileID.StardustDragon4=>ProjectileID.PulseBolt,
        ProjectileID.Spazmamini or ProjectileID.Retanimini or ProjectileID.UFOMinion or ProjectileID.DeadlySphere=>ProjectileID.MiniRetinaLaser,
        ProjectileID.Tempest=>ProjectileID.FlaironBubble,
        ProjectileID.BabyBird=>ProjectileID.CrystalShard,
        _=>ProjectileID.BookOfSkullsSkull
    };

    // Two complete armies can coexist when the world projectile pool permits.
    public const int PerArmy=375, Global=750, Reserve=100;
    public static int Count(int extra,int available)=>Math.Clamp(Math.Min(extra,available),0,PerArmy);
    public static int Budget(int extra,int own,int total,int free)=>
        Count(extra,Math.Min(own+Global-total,own+free-Reserve));

    // Concentric elliptical rings with room for hundreds of distinct effects.
    public static (float Radius,float Angle) Orbit(int index,int count,float radius)
    {
        int remaining=count, ring=0;
        while(remaining>0)
        {
            int capacity=Math.Max(6,(int)(Math.Tau*radius*.65/22));
            int inRing=Math.Min(capacity,remaining);
            if(index<inRing)
                return (radius,(float)(Math.Tau*(index+.5*(ring%2))/inRing));
            index-=inRing;
            remaining-=inRing;
            radius+=28;
            ring++;
        }
        return (radius,0);
    }
}
