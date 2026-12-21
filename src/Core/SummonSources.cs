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

    // Each soul inherits the current effective attack; the racial bonus is
    // layered on later. Counter stacks are only REAL native counters.
    public static int StackDamage(int family,int damage,int counters,bool hardmode,float scale=1f)
    {
        int additional=Math.Max(0,counters-1);
        float multiplier=family switch
        {
            ProjectileID.AbigailCounter=>1f+additional*(hardmode?1.3f:0.55f),
            ProjectileID.StormTigerGem=>1f+additional*0.4f,
            ProjectileID.StardustDragon1=>1f+Math.Clamp((scale-1f)*100f,0f,50f)*0.23f,
            _=>1f
        };
        return (int)Math.Clamp(damage*multiplier,0f,5000f);
    }
    public static float Knockback(float value)=>float.IsFinite(value)?Math.Clamp(value,0f,30f):0f;
    public static int Power(int original,int current)=>Math.Clamp(current>0?current:original,0,5000);
}
