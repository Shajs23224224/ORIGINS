using Origins.Core;

namespace Origins.Domain;

// Compensation is based exclusively on a nonlethal loss that was actually
// reported after a validated PvE hit; it never restores the whole hit.
internal static class DamageProtection
{
    internal const int WindowMs=2000;
    public static bool Matches(long at,long now,int before,int max,int engineHp,int reportedHp,int reportedMax,int rawLimit)
        => now>=at && now-at<=WindowMs && before>0 && before<=max &&
           reportedMax==max && engineHp>0 && engineHp<before &&
           reportedHp>0 && reportedHp<before && before-reportedHp<=rawLimit;

    public static int Compensation(int loss,int nativeDefense,double defenseFactor,LunarBonus bonus,ref double carry,bool nativeEndurance=false)
    {
        if(loss<=1) { carry=0; return 0; }
        double defense=Math.Max(0,bonus.DefenseFlat)+Math.Max(0,nativeDefense)*Math.Max(0,bonus.DefensePercent)/100;
        // The native Endurance buff already supplies 10 percentage points.
        // For a hit reduced from 100 to 90, a target of 25% requires only
        // another 15 HP (16.667% of 90), not 25% of 90.
        double native=nativeEndurance ? .10 : 0;
        double resistance=Math.Clamp((Math.Clamp(bonus.Resistance,0,95)/100-native)/(1-native),0,.95);
        double fixedReduction=Math.Min(loss-1,defense*Math.Clamp(defenseFactor,0,1)*(1-native));
        double prevented=fixedReduction+(loss-fixedReduction)*resistance;
        // Fractional HP carry lets small increments matter on repeated hits.
        // Never bank the portion clipped by the minimum one HP of damage.
        double total=Math.Min(loss-1,prevented+Math.Clamp(carry,0,1));
        int amount=(int)Math.Floor(total+1e-9);
        carry=Math.Max(0,total-amount);
        return amount;
    }
}
