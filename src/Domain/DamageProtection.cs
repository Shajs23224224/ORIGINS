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

    public static int Compensation(int loss,int nativeDefense,double defenseFactor,LunarBonus bonus,ref double carry)
    {
        if(loss<=1) { carry=0; return 0; }
        double defense=Math.Max(0,bonus.DefenseFlat)+Math.Max(0,nativeDefense)*Math.Max(0,bonus.DefensePercent)/100;
        double resistance=Math.Clamp(bonus.Resistance,0,95)/100;
        double fixedReduction=Math.Min(loss-1,defense*Math.Clamp(defenseFactor,0,1));
        double prevented=fixedReduction+(loss-fixedReduction)*resistance;
        // Fractional HP carry lets small increments matter on repeated hits.
        // Never bank the portion clipped by the minimum one HP of damage.
        double total=Math.Min(loss-1,prevented+Math.Clamp(carry,0,1));
        int amount=(int)Math.Floor(total+1e-9);
        carry=Math.Max(0,total-amount);
        return amount;
    }
}
