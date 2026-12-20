using Origins.Application;
namespace Origins.Core;

// Native luck is saturated at 1 by Terraria's RollLuck. Additional luck is
// represented by independent uniform opportunities, not extra loot spawns.
internal static class LuckEngine
{
    public static double Bonus(Progress p)=>AttributeEngine.Effective(p,"suerte")*.05;
    public static double DropBonus(Progress p)=>AttributeEngine.Effective(p,"suerte")*.01;
    public static (float Native,double Extra) Terms(Progress p,float vanilla)
    {
        double bonus=Bonus(p);
        if(bonus<=0||!float.IsFinite(vanilla)) return (vanilla,0);
        double total=vanilla+bonus;
        double overflow=Math.Max(0,total-1)-Math.Max(0,vanilla-1);
        return ((float)Math.Clamp(total,-1,1),Math.Max(0,overflow)+DropBonus(p));
    }
    // Native client-compatible fishing perks; no synthetic catches or item grants.
    // Points beyond these vanilla unlocks continue scaling server RollLuck and XP.
    public static (bool Lucky,bool Fishing,bool Sonar,bool Crate) NativeBonuses(Progress p,bool holdingRod)
    {
        double effective=AttributeEngine.Effective(p,"suerte");
        return (effective>=2,holdingRod&&effective>=5,holdingRod&&effective>=10,holdingRod&&effective>=20);
    }
    public static int FishingLuckTicks(double points,bool rod)=>!rod||points<40?180:points<100?18600:36600;
    public static double ChestChance(double points)=>points<=0?0:.8*points/(points+60);
    public static double RareChance(double points)=>points<=0?0:.6*points/(points+100);
    public const int NativeLeaseTicks=180;
    public const int NativeRefreshTicks=120;
    public static bool ShouldRefreshNative(int remaining,bool alreadyPresent,bool hasSpace)
        => (alreadyPresent||hasSpace)&&remaining<=NativeRefreshTicks;

    // Minimum preserves the native low-result luck convention and never
    // creates another item or calls the original drop rule twice.
    public static int Improve(int original,int range,double extra,Func<int,int> next,Func<double> unit)
    {
        if(range<=1||original<=0||original>=range||!double.IsFinite(extra)||extra<=0) return original;
        // For large investments sample the exact minimum of N uniform rolls
        // in O(log range), avoiding thousands of RNG calls per loot check.
        if(extra>8)
        {
            int n=(int)Math.Floor(extra);
            if(unit()<extra-n) n++;
            double u=unit();
            int lo=0,hi=original;
            while(lo<hi)
            {
                int mid=lo+(hi-lo)/2;
                double cdf=1-Math.Pow(1-(mid+1d)/range,n);
                if(u<cdf) hi=mid; else lo=mid+1;
            }
            return lo;
        }
        int whole=(int)Math.Floor(Math.Min(extra,8));
        double fractional=Math.Min(extra,8)-whole;
        int result=original;
        for(int i=0;i<whole&&result>0;i++) result=Math.Min(result,next(range));
        if(result>0&&fractional>0&&unit()<fractional)
            result=Math.Min(result,next(range));
        return result;
    }
}

