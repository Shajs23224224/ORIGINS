namespace Origins.Domain;
public readonly record struct DrainResult(int RequestedHp, int Carry);
public static class Drain
{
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
