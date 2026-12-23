using Origins.Core;

namespace Origins.Domain;

// One instance per life. Only the validated loss consumer records hits.
internal sealed class HumanoidAdaptation
{
    private long lastHit;
    private int percent;
    public int Current(long now)
    {
        lock(this)
        {
            long idle=Math.Max(0,now-lastHit);
            return (int)Math.Max(0,percent-2*(Math.Max(0,idle-10000)/2000));
        }
    }
    public int Record(long now,int gain=2)
    {
        lock(this)
        {
            int before=Current(now);
            percent=Math.Min(50,before+Math.Clamp(gain,2,5));
            lastHit=now;
            return before;
        }
    }
    public void Reset() { lock(this) percent=0; }
}

// Compensation is based exclusively on a nonlethal loss that was actually
// reported after a validated PvE or PvP hit; it never restores the whole hit.
internal static class DamageProtection
{
    internal const int WindowMs=2000;
    public static bool Matches(long at,long now,int before,int max,int engineHp,int reportedHp,int reportedMax,int rawLimit)
        => now>=at && now-at<=WindowMs && before>0 && before<=max &&
           reportedMax==max && engineHp>0 && engineHp<before &&
           reportedHp>0 && reportedHp<before && before-reportedHp<=rawLimit;

    public static int Compensation(int loss,int nativeDefense,double defenseFactor,LunarBonus bonus,ref double carry,bool nativeEndurance=false,int adaptation=0)
    {
        if(loss<=1) { carry=0; return 0; }
        double defense=Math.Max(0,bonus.DefenseFlat)+Math.Max(0,nativeDefense)*Math.Max(0,bonus.DefensePercent)/100;
        // The native Endurance buff already supplies 10 percentage points.
        // For a hit reduced from 100 to 90, a target of 25% requires only
        // another 15 HP (16.667% of 90), not 25% of 90.
        double native=nativeEndurance ? .10 : 0;
        double target=Math.Clamp(bonus.Resistance,0,95)/100d;
        if(adaptation>0)
            target=Math.Min(.95,target+(1-target)*Math.Min(50,adaptation)/100d);
        double resistance=Math.Clamp((target-native)/(1-native),0,.95);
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
