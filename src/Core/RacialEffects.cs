using Origins.Application;
namespace Origins.Core;
internal static class RacialEffects
{
    // The underworld is evaluated from server position for each hit.
    public static bool InUnderworld(double centerY,int layer,int worldHeight) =>
        double.IsFinite(centerY)&&layer>=0&&worldHeight>layer&&centerY>=layer*16d&&centerY<worldHeight*16d;
    public const double InfernalDamageMultiplier=1.25;
    public static double InfernalMultiplier(Progress p,bool underworld)=>
        p.Race=="demonio"&&underworld?InfernalDamageMultiplier:1d;
    public static int Damage(Progress p,int damage,bool critical,int hp,int max,LunarEvent lunar,bool underworld=false)
    {
        if(damage<=0) return 0;
        double age=p.Race=="vampiro"?LunarHeritage.Calculate(p.Evolution.LunarNights,lunar).Damage:0;
        double total=damage*(1+age/100)*(1+AttributeEngine.DamagePercent(p,critical)/100)*VampirePaths.Bonus(p,hp,max).DamageMultiplier*InfernalMultiplier(p,underworld)*(RacialPassives.BloodGod(p)?2:1);
        return (int)Math.Clamp(Math.Round(total),1,10000);
    }
    public static LunarBonus Protection(Progress p,LunarEvent lunar)
    {
        var b=p.Race=="vampiro"?LunarHeritage.Calculate(p.Evolution.LunarNights,lunar):LunarHeritage.Calculate(0,LunarEvent.None);
        var path=VampirePaths.Bonus(p,100,100);
        return b with { DefenseFlat=b.DefenseFlat+path.Defense,
            Resistance=Math.Min(95,b.Resistance+AttributeEngine.Resistance(p)+path.Resistance+Alien.Resistance(p)+(RacialPassives.BloodGod(p)?50:0)) };
    }
}

