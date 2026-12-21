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

    public const int PerArmy=20, Global=80, Reserve=100;
    public static int Count(int extra,int available)=>Math.Clamp(Math.Min(extra,available),0,PerArmy);
}
