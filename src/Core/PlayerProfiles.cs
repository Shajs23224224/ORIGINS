using System.Collections.Concurrent;
using Origins.Application;

namespace Origins.Core;

internal readonly record struct ProfileView(Session Session, Profile? Saved, long Connected, long Alive, bool Error, long BloodElapsed = 0)
{
    public bool BloodDue => BloodElapsed >= 60000;
    public int SecondsToDecay => (int)((60000 - BloodElapsed % 60000 + 999) / 1000);
}

// El hilo de juego solo captura valores. El escritor es el único propietario de IStore.
internal sealed class PlayerProfiles : IDisposable
{
    internal const long SavePeriod = 30000;
    private sealed class Ticket(Session session, Account account, long now, bool alive, bool bloodEnabled)
    {
        public readonly Session Token = session;
        public readonly Visit Visit = new(account, Guid.NewGuid());
        public Profile? Snapshot;
        public bool Failed, Queued, Dirty, Changing, Attached=true;
        public bool Alive = alive, BloodEnabled = bloodEnabled;
        public long Last = now, Due = now + SavePeriod, Total, Living, BloodLiving;
        public long BloodElapsed => Snapshot is { State.Race: "vampiro" } p
            ? p.BloodClockMs + Math.Max(0,BloodLiving-p.BloodInVisit) : 0;

        public void Advance(long current)
        {
            if (current <= Last) return;
            var elapsed = current - Last;
            Total += elapsed;
            if (Alive)
            {
                Living += elapsed;
                if(BloodEnabled && !Failed && Snapshot?.State.Race=="vampiro") BloodLiving += elapsed;
            }
            Last = current;
        }
    }

    private readonly object _gate = new();
    private readonly SessionBook _book = new();
    private readonly Dictionary<int,Ticket> _slots = [];
    private readonly BlockingCollection<Action> _work = new();
    private readonly Thread _thread;
    private readonly IStore _store;
    private readonly Func<long> _now;
    private readonly Action<Exception> _report;
    private bool _closed, _bloodEnabled;
    private long _saves, _failures;
    public long Saves => Interlocked.Read(ref _saves);
    public long Failures => Interlocked.Read(ref _failures);
    public int Count => _book.Count;
    public int Loaded { get { lock(_gate) return _slots.Values.Count(t=>t.Snapshot!=null && !t.Failed); } }
    public int Waiting { get { lock(_gate) return _closed ? 0 : _work.Count; } }

    public PlayerProfiles(IStore store, Action<Exception> report, Func<long>? now = null)
    {
        _store = store;
        _now = now ?? (() => Environment.TickCount64);
        _report = report;
        _thread = new Thread(WriteLoop) { IsBackground=true, Name="Origins.SQLite" };
        _thread.Start();
    }

    private static long Utc() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public Session? Track(int slot, Account account, bool alive)
    {
        lock (_gate)
        {
            if (_closed || slot is < 0 or >=255 || account.Id <= 0) return null;
            long now = _now();
            if (_slots.TryGetValue(slot, out var existing))
            {
                if (existing.Visit.Owner == account)
                {
                    existing.Advance(now);
                    existing.Alive = alive;
                    if (now >= existing.Due || (!existing.Failed && !existing.Queued && existing.BloodElapsed >= 60000)) Schedule(existing);
                    return existing.Token;
                }
                Detach(slot, now);
            }
            // Reservar espacio para escrituras finales sin bloquear la actualización de Terraria.
            if (_work.Count >= 512) return null;
            var token = _book.Open(slot, account.Id);
            if (token == null) return null;
            var entry = new Ticket(token.Value, account, now, alive, _bloodEnabled);
            _slots.Add(slot,entry);
            Schedule(entry);
            return entry.Token;
        }
    }

    public void SetBloodEnabled(bool enabled)
    {
        lock (_gate)
        {
            var now = _now();
            foreach(var e in _slots.Values)
            {
                e.Advance(now);
                e.BloodEnabled = enabled;
                if(e.BloodElapsed>=60000 && !e.Queued && !e.Failed) Schedule(e);
            }
            _bloodEnabled = enabled;
        }
    }

    public void Life(int slot, long accountId, bool alive)
    {
        lock (_gate)
        {
            if (!_slots.TryGetValue(slot, out var e) || e.Token.AccountId != accountId) return;
            e.Advance(_now());
            e.Alive = alive;
        }
    }

    public ProfileView? Inspect(int slot, Account account)
    {
        lock (_gate)
        {
            if (!_slots.TryGetValue(slot, out var e) || e.Visit.Owner != account) return null;
            e.Advance(_now());
            if(e.BloodElapsed>=60000 && !e.Queued && !e.Failed) Schedule(e);
            var p = e.Snapshot;
            return new ProfileView(e.Token, p, (p == null ? 0 : p.Connected-p.InVisit)+e.Total,
                (p == null ? 0 : p.Alive-p.AliveInVisit)+e.Living, e.Failed, e.BloodElapsed);
        }
    }

    public void Close(int slot)
    {
        lock (_gate) Detach(slot,_now());
    }

    private void Detach(int slot, long now)
    {
        if (!_slots.Remove(slot, out var e)) return;
        _book.Close(slot);
        e.Advance(now);
        e.Attached=false;
        Schedule(e);
    }

    public int SaveAll()
    {
        lock (_gate)
        {
            if (_closed) return 0;
            var now = _now();
            foreach (var ticket in _slots.Values)
            {
                ticket.Advance(now);
                Schedule(ticket);
            }
            return _slots.Count;
        }
    }

    private void Schedule(Ticket e)
    {
        e.Due = e.Last + SavePeriod;
        if (e.Queued) { e.Dirty = true; return; }
        e.Queued = true;
        _work.Add(() => Save(e));
    }

    private void Save(Ticket e)
    {
        for (;;)
        {
            ClockSample sample;
            bool opening;
            lock (_gate)
            {
                e.Dirty = false;
                sample = new ClockSample(e.Total,e.Living,Utc(),e.BloodLiving);
                opening = e.Snapshot == null;
            }
            try
            {
                var snap = _store.Checkpoint(e.Visit,sample,opening);
                lock (_gate)
                {
                    // El resultado solo modifica el objeto de esta visita, incluso tras reutilizar la ranura.
                    if(e.Attached) e.Advance(_now());
                    e.Snapshot = snap;
                    e.Failed = false;
                }
                Interlocked.Increment(ref _saves);
            }
            catch (Exception ex)
            {
                lock (_gate) { if(e.Attached) e.Advance(_now()); e.Failed = true; }
                Fault(ex);
            }
            lock (_gate)
            {
                if (e.Dirty) continue;
                e.Queued = false;
                return;
            }
        }
    }

    // Un cambio por sesión. Su respuesta pertenece a Token, nunca al siguiente ocupante de la ranura.
    public Task<Receipt> ApplyAsync(int slot, Session token, Change change)
    {
        lock (_gate)
        {
            if (_closed || !_slots.TryGetValue(slot,out var e) || e.Token!=token ||
                e.Snapshot == null || e.Failed || e.Changing || _work.Count >= 512)
                throw new InvalidOperationException("Sesión caducada, en espera o con almacenamiento pendiente.");
            var done = new TaskCompletionSource<Receipt>(TaskCreationOptions.RunContinuationsAsynchronously);
            e.Changing = true;
            _work.Add(() =>
            {
                try
                {
                    var result = _store.Apply(e.Visit,change,Utc());
                    lock (_gate)
                    {
                        if(e.Attached) e.Advance(_now());
                        e.Snapshot = result.Current;
                        e.Changing = false;
                    }
                    done.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    lock (_gate)
                    {
                        if(e.Attached) e.Advance(_now());
                        e.Failed = true;
                        e.Changing = false;
                    }
                    Fault(ex);
                    done.TrySetException(ex);
                }
            });
            return done.Task;
        }
    }

    // Las bajas consecutivas se calculan con la revisión vigente en el escritor, no con
    // una copia que puede haber quedado obsoleta mientras se guardaba otra baja.
    public bool QueueChange(int slot, Session token, Func<Profile,Change?> create,Action<Commit?>? completed=null)
    {
        lock (_gate)
        {
            if (_closed || !_slots.TryGetValue(slot,out var e) || e.Token!=token ||
                e.Snapshot==null || e.Failed || _work.Count>=512) return false;
            _work.Add(() =>
            {
                Commit? outcome=null;
                try
                {
                    Profile? current;
                    lock (_gate) current=e.Failed?null:e.Snapshot;
                    if(current==null) return;
                    var change=create(current);
                    if(change==null) return;
                    var result=_store.Apply(e.Visit,change,Utc());
                    lock(_gate) { if(e.Attached) e.Advance(_now()); e.Snapshot=result.Current; }
                    outcome=result.Result;
                    if(outcome is not (Commit.Saved or Commit.Duplicate))
                        Fault(new InvalidOperationException("Recompensa sin confirmar: "+result.Result));
                }
                catch(Exception ex)
                {
                    lock(_gate) { if(e.Attached) e.Advance(_now()); e.Failed=true; }
                    Fault(ex);
                }
                finally { completed?.Invoke(outcome); }
            });
            return true;
        }
    }

    internal Task FlushAsync()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closed,this);
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _work.Add(()=>done.TrySetResult());
            return done.Task;
        }
    }

    private void Fault(Exception ex)
    {
        Interlocked.Increment(ref _failures);
        try { _report(ex); }
        catch (Exception logError) { Console.Error.WriteLine("[Origins] Error de registro " + logError.GetType().Name); }
    }

    private void WriteLoop()
    {
        try
        {
            foreach (var action in _work.GetConsumingEnumerable())
                try { action(); } catch (Exception ex) { Fault(ex); }
        }
        finally { _store.Dispose(); }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed) return;
            _closed = true;
            var now = _now();
            foreach (var slot in _slots.Keys.ToArray()) Detach(slot,now);
            _work.CompleteAdding();
        }
        _thread.Join();
        _work.Dispose();
    }
}
