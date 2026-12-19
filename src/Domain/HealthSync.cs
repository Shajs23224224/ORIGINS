using Origins.Application;

namespace Origins.Domain;

// Un único envío pendiente por vida. La confirmación es evidencia de sincronización,
// no una garantía causal ni una firma del cliente. Nunca reintentar un envío incierto.
internal sealed class HealthSync
{
    internal const int TimeoutMs=2500;
    private readonly Queue<(long At,int Hp)> _budget=[];
    private double _carry;
    private int _used;
    private int _burst;
    private long _firstHit;
    public int WaitingHp => _burst;
    public long LastDelayMs { get; private set; }
    public bool Capped(long now,int cap) => _used>=cap&&_budget.TryPeek(out var oldest)&&now-oldest.At<1000;
    // Agrupar únicamente daño ya validado. Un solo lote por vida, sin volver a la cola global.
    public void AddDrain(int damage,double bps,int hp,int max,int cap,long at,long now)
    {
        if(now-at>500 || Blocked || hp<=0 || hp>=max || bps<=0) return;
        if(_burst>0 && now-_firstHit>500) _burst=0;
        int missing=max-hp-(Pending?.Amount??0);
        int room=Math.Min(missing,Available(now,cap))-_burst;
        if(room<=0) return;
        var result=Drain.CalculateExact(damage,bps,_carry,room,room);
        _carry=result.Carry;
        if(result.RequestedHp==0) return;
        if(_burst==0) _firstHit=at;
        _burst+=result.RequestedHp;
    }
    public Request? FlushHits(long id,int hp,int max,int cap,long now)
    {
        if(_burst==0) return null;
        if(Blocked || hp<=0 || hp>=max || now-_firstHit>500) { _burst=0; return null; }
        if(Pending!=null) return null;
        int amount=_burst;
        _burst=0;
        var request=Fixed(id,amount,hp,max,cap,now);
        if(request!=null) LastDelayMs=Math.Max(0,now-_firstHit);
        return request;
    }
    private long _lastSequence;
    private long? _pulseStarted;
    internal readonly record struct Request(long Id,int Before,int Max,int Amount,long At);
    public Request? Pending { get; private set; }
    public bool Blocked { get; private set; }
    public int Carry => (int)Math.Floor(_carry);
    public long ActiveUntil { get; private set; }
    public void Activate(long now,int seconds) => ActiveUntil=checked(now+1000L*seconds);
    public bool Active(long now) => now<ActiveUntil;
    public void Pause() { _pulseStarted=null; _carry=0; _burst=0; }
    public bool Pulse(long now,int seconds,bool eligible) => PulseMs(now,1000L*seconds,eligible);
    public bool PulseMs(long now,long intervalMs,bool eligible)
    {
        if(!eligible||intervalMs<=0) { _pulseStarted=null; return false; }
        if(_pulseStarted is not long started) { _pulseStarted=now; return false; }
        if(Blocked||Pending!=null) return false;
        // El cambio de atributo o condición recalcula el plazo usando el tiempo
        // transcurrido. No se conceden pulsos antiguos ni múltiples al recuperarse.
        if(now-started<intervalMs) return false;
        _pulseStarted=now; return true;
    }
    public int Available(long now,int cap)
    {
        while(_budget.TryPeek(out var entry)&&now-entry.At>=1000)
        { _budget.Dequeue(); _used-=entry.Hp; }
        return Math.Max(0,cap-_used);
    }
    public Request? Hit(long sequence,int damage,double rate,int hp,int max,int cap,long now)
    {
        if(sequence<=_lastSequence) return null;
        _lastSequence=sequence;
        if(Blocked||Pending!=null||hp<=0||max<=0||hp>=max||rate<=0)
        { _carry=0; return null; }
        var result=Drain.CalculateExact(damage,rate,_carry,max-hp,Available(now,cap));
        _carry=result.Carry;
        return Reserve(sequence,result.RequestedHp,hp,max,cap,now);
    }
    public Request? Fixed(long id,int amount,int hp,int max,int cap,long now)
    {
        if(id<=_lastSequence) return null;
        _lastSequence=id;
        return Reserve(id,amount,hp,max,cap,now);
    }
    // Compensation spends no healing budget: it returns only part of a
    // previously confirmed loss, while sharing the single outgoing HP request.
    public Request? Protect(long id,int loss,int amount,int hp,int max,long now)
    {
        if(id<=_lastSequence) return null;
        _lastSequence=id;
        if(Blocked||Pending!=null||hp<=0||hp>=max||loss<2||loss>max-hp||amount<=0) return null;
        int n=Math.Min(loss-1,amount);
        return Pending=new Request(id,hp,max,n,now);
    }
    // The ward refunds exactly ONE verified nonlethal loss. No health budget
    // or partial resistance floor applies; never exceed server pre-hit HP.
    public Request? Dodge(long id,int loss,int hp,int max,long now)
    {
        if(id<=_lastSequence) return null;
        _lastSequence=id;
        if(Blocked||Pending!=null||hp<=0||hp>=max||max>short.MaxValue||loss<=0||loss>max-hp) return null;
        return Pending=new Request(id,hp,max,loss,now);
    }
    private Request? Reserve(long id,int amount,int hp,int max,int cap,long now)
    {
        if(Blocked||Pending!=null||hp<=0||max<=0||hp>=max||amount<=0) return null;
        int n=Math.Min(amount,Math.Min(max-hp,Available(now,cap)));
        if(n<=0) return null;
        _budget.Enqueue((now,n)); _used+=n;
        return Pending=new Request(id,hp,max,n,now);
    }
    public Outcome Observe(int hp,int max,long now)
    {
        if(Pending is not { } p) return Outcome.Rejected;
        if(now<p.At) return Outcome.Submitted;
        if(now-p.At>=TimeoutMs||max!=p.Max||hp<=0)
        { Fail(); return Outcome.Unknown; }
        if(hp==p.Before+p.Amount) { Pending=null; return Outcome.Confirmed; }
        if(hp==p.Before && now-p.At<250) return Outcome.Submitted; // informe previo en tránsito
        Fail(); return Outcome.Unknown; // daño o curación ajena: no atribuir
    }
    // Solo con un informe nuevo validado por el servidor. No reenvía ni acredita HP.
    public bool Resync(int hp,int max)
    {
        if(!Blocked || Pending!=null || hp<=0 || hp>max || max>short.MaxValue) return false;
        Blocked=false;
        return true;
    }
    public bool Expire(long now)
    {
        if(Pending is not { } p||now-p.At<TimeoutMs) return false;
        Fail(); return true;
    }
    public void Fail() { Pending=null; Blocked=true; _carry=0; _burst=0; }
}
