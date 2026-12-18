namespace Origins.Domain;
// Entrada exclusiva de un adaptador autoritativo; nunca construir desde NPCStrike por sí solo.
public readonly record struct HitEvidence(long Account,long Generation,long Spawn,long Sequence,int Before,int After,bool Attributed,bool Hostile,bool Eligible);
public static class CombatValidation
{
    public static int EffectiveDamage(HitEvidence e)
    {
        if(e.Account<=0 || e.Generation<=0 || e.Spawn<=0 || e.Sequence<=0 || !e.Attributed || !e.Hostile || !e.Eligible || e.Before<=0 || e.After<0 || e.After>=e.Before) return 0;
        return e.Before-e.After;
    }
}
