namespace Origins.Core;

internal enum LunarEvent { None, BloodMoon, PumpkinMoon, FrostMoon, Eclipse, Halloween, CrimsonConvergence }
internal readonly record struct LunarBonus(double Damage,double DrainMultiplier,double DrainBps,double Regeneration,double DefensePercent,double DefenseFlat,double Resistance,bool SuspendBlood,bool IgnoreSun);
internal static class LunarHeritage
{
    // Each completed block of 100,000 nights subtracts one percentage point from future increments.
    public static double EffectiveAge(long nights)
    {
        long n=Math.Max(0,nights);
        long blocks=n/100000;
        long completed=Math.Min(100,blocks);
        double factor=Math.Max(0,1-completed/100d);
        return 100000d*completed*(201-completed)/200d+(n%100000)*factor;
    }
    public static LunarBonus Calculate(long nights,LunarEvent active)
    {
        double n=EffectiveAge(nights);
        var e=active switch
        {
            LunarEvent.BloodMoon => new LunarBonus(25,2,0,3,0,0,0,true,false),
            LunarEvent.PumpkinMoon => new LunarBonus(40,1.5,0,2,15,0,0,false,false),
            LunarEvent.FrostMoon => new LunarBonus(0,1.5,0,2,0,0,15,false,false),
            LunarEvent.Eclipse => new LunarBonus(20,1.5,0,1,0,0,0,false,true),
            LunarEvent.Halloween => new LunarBonus(10,1,200,1.5,0,0,0,false,false),
            LunarEvent.CrimsonConvergence => new LunarBonus(50,3,0,5,25,0,20,true,false),
            _ => new LunarBonus(0,1,0,1,0,0,0,false,false)
        };
        return e with { Damage=e.Damage+n*.5, DrainBps=e.DrainBps+n*5,
            Regeneration=e.Regeneration*(1+n*.01), DefenseFlat=n*.25,
            Resistance=Math.Min(95,e.Resistance+n*.04) };
    }
    public static int Defense(int baseline,LunarBonus bonus) =>
        (int)Math.Clamp(Math.Floor(Math.Max(0,baseline)*(1+bonus.DefensePercent/100)+bonus.DefenseFlat),0,int.MaxValue);
    public static int Resist(int damage,LunarBonus bonus) =>
        damage<=0?0:Math.Max(1,(int)Math.Round(damage*(1-Math.Clamp(bonus.Resistance,0,95)/100)));
    // Preserve the server's existing damage input ceiling and 100% leech ceiling.
    public static int Damage(int baseline,LunarBonus bonus) =>
        baseline<=0?0:(int)Math.Clamp(Math.Round(baseline*(1+bonus.Damage/100)),1,10000);
    // The rolling budget is shared by all healing sources; never more than 1000 HP/s.
    public static int HealingCap(int baseline,long nights) =>
        (int)Math.Clamp(Math.Floor(baseline*(1+EffectiveAge(nights)*.01)+1e-9),0,1000);
    // Vanilla clients only accept discrete native buffs, not arbitrary defense/endurance.
    // Do not grant more than the calculated bonus or overwrite longer vanilla potions.
    public static (bool Ironskin,bool Endurance) NativeProtection(int baseline,LunarBonus bonus) =>
        (Defense(baseline,bonus)-Math.Max(0,baseline)>=8, bonus.Resistance>=10);
    // Priority avoids incompatible simultaneous invasions.
    public static LunarEvent Scheduled(long night,bool hardmode,bool pumpkinUnlocked,bool frostUnlocked)
    {
        if(night<=0) return LunarEvent.None;
        if(night%100==0) return LunarEvent.CrimsonConvergence;
        if(hardmode&&night%60==0) return LunarEvent.Eclipse;
        if(hardmode&&frostUnlocked&&night%45==0) return LunarEvent.FrostMoon;
        if(hardmode&&pumpkinUnlocked&&night%30==0) return LunarEvent.PumpkinMoon;
        if(night%15==0) return LunarEvent.Halloween;
        return night%7==0?LunarEvent.BloodMoon:LunarEvent.None;
    }
}
