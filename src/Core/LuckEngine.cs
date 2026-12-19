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
    // Minimum preserves the native low-result luck convention and never
    // creates another item or calls the original drop rule twice.
    public static int Improve(int original,int range,double extra,Func<int,int> next,Func<double> unit)
    {
        if(range<=1||original<=0||original>=range||!double.IsFinite(extra)||extra<=0) return original;
        // 100 allocated points, up to 125 effective with Divine Slime.
        int whole=(int)Math.Floor(Math.Min(extra,8));
        double fractional=Math.Min(extra,8)-whole;
        int result=original;
        for(int i=0;i<whole&&result>0;i++) result=Math.Min(result,next(range));
        if(result>0&&fractional>0&&unit()<fractional)
            result=Math.Min(result,next(range));
        return result;
    }
}
