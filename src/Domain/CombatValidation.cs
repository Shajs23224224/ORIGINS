using Origins.Application;

namespace Origins.Domain;

// Solo evidencia del método StrikeNPC del motor, nunca el importe declarado en un paquete por sí solo.
public readonly record struct HitEvidence(long Account,long Generation,long Spawn,long Sequence,int Before,int After,bool Attributed,bool Hostile,bool Eligible);
public static class CombatValidation
{
    public static int EffectiveDamage(HitEvidence e)
    {
        if(e.Account<=0 || e.Generation<=0 || e.Spawn<=0 || e.Sequence<=0 || !e.Attributed || !e.Hostile || !e.Eligible || e.Before<=0 || e.After<0 || e.After>=e.Before) return 0;
        return e.Before-e.After;
    }
}

internal readonly record struct CombatHit(Session Actor,long Sequence,long Spawn,int Type,int Damage,bool Kill,bool Boss);
internal sealed class CombatLedger
{
    private readonly object _gate=new();
    private readonly Dictionary<long,long> _sequence=[];
    private readonly HashSet<long> _dead=[];
    private readonly Queue<long> _deadOrder=[];
    private long _lastSequence,_lastAccepted;
    public long NextSequence() { lock(_gate) return checked(++_lastSequence); }
    public CombatHit? Accept(HitEvidence e,int type,bool killed,bool boss)
    {
        lock(_gate)
        {
            int damage=CombatValidation.EffectiveDamage(e);
            if(damage<=0 || type<=0 || _dead.Contains(e.Spawn) || e.Sequence>_lastSequence || e.Sequence<=_lastAccepted) return null;
            // Sequence monotonic per spawn; late and repeated evidence is rejected.
            if(_sequence.TryGetValue(e.Spawn,out var seen) && e.Sequence<=seen) return null;
            if(_sequence.Count>=4096 && !_sequence.ContainsKey(e.Spawn)) return null;
            _sequence[e.Spawn]=e.Sequence; _lastAccepted=e.Sequence;
            bool kill=killed && e.After==0;
            if(kill)
            {
                _dead.Add(e.Spawn); _deadOrder.Enqueue(e.Spawn);
                _sequence.Remove(e.Spawn);
                if(_deadOrder.Count>4096) _dead.Remove(_deadOrder.Dequeue());
            }
            return new(new Session(e.Account,e.Generation),e.Sequence,e.Spawn,type,damage,kill,boss);
        }
    }
    public void Retire(long spawn) { lock(_gate) _sequence.Remove(spawn); }
}

// Los Gemelos son una victoria conjunta, no dos recompensas de jefe. Solo
// se confirma el segundo si se observó la pareja y se validó la primera baja.
internal sealed class TwinLedger
{
    private readonly object gate=new();
    private long left,right;
    private bool leftDead,rightDead;
    public void Observe(long a,long b)
    {
        lock(gate)
        {
            if(a<=0||b<=0||a==b) { left=right=0;leftDead=rightDead=false;return; }
            if(a==left&&b==right) return;
            left=a;right=b;leftDead=rightDead=false;
        }
    }
    public bool Kill(long spawn)
    {
        lock(gate)
        {
            if(spawn<=0) return false;
            if(spawn==left&&!leftDead) leftDead=true;
            else if(spawn==right&&!rightDead) rightDead=true;
            else return false;
            return leftDead&&rightDead;
        }
    }
}
