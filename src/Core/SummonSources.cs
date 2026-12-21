using Terraria.ID;

namespace Origins.Core;

internal enum SummonRole { None, Primary, Companion }

internal static class SummonSources
{
    // The armor guardian is not a staff summon. Shots and pets do not count.
    public static SummonRole Role(int type,bool minion,bool sentry,float slots,bool hostile)
    {
        if(type<=0||hostile||type==ProjectileID.StardustGuardian)
            return SummonRole.None;
        if(sentry||minion&&slots>0) return SummonRole.Primary;
        if(minion&&type is ProjectileID.StardustDragon1 or ProjectileID.StardustDragon4 or
            ProjectileID.StormTigerTier1 or ProjectileID.StormTigerTier2 or ProjectileID.StormTigerTier3 or
            ProjectileID.AbigailMinion) return SummonRole.Companion;
        return SummonRole.None;
    }

    // Multiple native projectiles represent these same summons. Their visible
    // bodies are eligible even if the associated slot counters are absent.
    public static int Family(int type)=>type switch
    {
        ProjectileID.StardustDragon1 or ProjectileID.StardustDragon2 or ProjectileID.StardustDragon3 or ProjectileID.StardustDragon4=>ProjectileID.StardustDragon1,
        ProjectileID.StormTigerGem or ProjectileID.StormTigerTier1 or ProjectileID.StormTigerTier2 or ProjectileID.StormTigerTier3=>ProjectileID.StormTigerGem,
        ProjectileID.AbigailCounter or ProjectileID.AbigailMinion=>ProjectileID.AbigailCounter,
        ProjectileID.Pygmy or ProjectileID.Pygmy2 or ProjectileID.Pygmy3 or ProjectileID.Pygmy4=>ProjectileID.Pygmy,
        ProjectileID.VenomSpider or ProjectileID.JumperSpider or ProjectileID.DangerousSpider=>ProjectileID.VenomSpider,
        ProjectileID.OneEyedPirate or ProjectileID.SoulscourgePirate or ProjectileID.PirateCaptain=>ProjectileID.OneEyedPirate,
        ProjectileID.Retanimini or ProjectileID.Spazmamini=>ProjectileID.Retanimini,
        _=>type
    };

    public static int Power(int original,int current)=>Math.Clamp(original>0?original:current,0,250);
}
