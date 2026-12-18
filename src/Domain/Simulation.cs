using Origins.Core;
namespace Origins.Domain;

internal static class Simulation
{
    // Proyección aritmética. No se invoca desde el evento de golpe de TShock.
    public static DrainResult Preview(Rules rules, int hit, int targetBefore, int hp, int maxHp,
        int blood, bool frenzy, int spent, int carry = 0)
    {
        if (hit < 0 || targetBefore < 0 || maxHp <= 0 || hp < 0 || hp > maxHp ||
            spent < 0 || blood < 0 || blood > rules.Blood.Capacity)
            throw new ArgumentOutOfRangeException();
        if (hp == 0 || blood == 0 || targetBefore == 0) return default;
        var rate = 100L * hp <= (long)maxHp * rules.Drain.CriticalAtOrBelowPercent
            ? rules.Drain.CriticalBps : rules.Drain.BaseBps;
        if (frenzy) rate += rules.Frenzy.BonusBps;
        return Drain.Calculate(Math.Min(hit, targetBefore), rate, carry, maxHp - hp,
            Math.Max(0, rules.Drain.CapRollingSecond - spent));
    }
}
