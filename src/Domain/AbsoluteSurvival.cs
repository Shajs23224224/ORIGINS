using Origins.Application;
using Origins.Core;
namespace Origins.Domain;

internal readonly record struct Rescue(int Hp,int ImmunityMs,int CooldownMs);
internal static class AbsoluteSurvival
{
    public static int Gain(Progress p)=>2+Math.Min(3,AttributeEngine.Points(p,"adaptabilidad")/25);
    public static Rescue? Roll(Progress p,int adaptation,int max,int roll)
    {
        if(!EvolutionEngine.Humanoid(p)||max is <=0 or >short.MaxValue||roll is <0 or >=100) return null;
        int tier=Math.Clamp(adaptation,0,50)/10;
        if(roll>=tier*20) return null;
        double fraction=tier*.05*Math.Min(2,AttributeEngine.HealingFactor(p));
        return new(Math.Clamp((int)Math.Round(fraction*max,MidpointRounding.AwayFromZero),1,max),
            (int)Math.Round(3000*Math.Min(3,AttributeEngine.DurationFactor(p))),
            Math.Max(10000,(int)Math.Round(60000*AttributeEngine.CooldownFactor(p))));
    }
}
