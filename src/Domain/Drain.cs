namespace Origins.Domain;
public readonly record struct DrainResult(int RequestedHp, int Carry);
public static class Drain
{
    // Fractional basis points after lunar decay remain precise between hits.
    internal static (int RequestedHp,double Carry) CalculateExact(int damage,double bps,double carry,int missing,int available)
    {
        if(damage<0||!double.IsFinite(bps)||bps<0||bps>10000||!double.IsFinite(carry)||carry<0||carry>=10000||missing<0||available<0)
            throw new System.ArgumentOutOfRangeException();
        int limit=Math.Min(missing,available);
        if(limit==0) return (0,0);
        double units=damage*bps+carry;
        int whole=(int)Math.Min(limit,Math.Floor((units+1e-8)/10000));
        return whole>=limit?(limit,0):(whole,Math.Max(0,units-whole*10000d));
    }
    // Solo para daño efectivo ya validado. 10000 unidades equivalen a 1 HP.
    public static DrainResult Calculate(int damage, int bps, int carry, int missing, int available)
    {
        if (damage < 0 || bps is < 0 or > 10000 || carry is < 0 or >= 10000 || missing < 0 || available < 0)
            throw new System.ArgumentOutOfRangeException();
        if (missing == 0 || available == 0) return new(0, 0);
        long units = (long)damage * bps + carry;
        int limit = System.Math.Min(missing, available);
        return units / 10000 >= limit ? new(limit, 0) : new((int)(units / 10000), (int)(units % 10000));
    }
}
