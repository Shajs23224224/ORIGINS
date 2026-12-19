using System.Runtime.CompilerServices;
using Origins.Application;
using Origins.Data;

[assembly: InternalsVisibleTo("Origins.Tests")]

namespace Origins.Core;

// Lista en orden de registro. Deshacer en orden inverso incluso si falla una baja.
internal sealed class Subscriptions(Action<Exception> report) : IDisposable
{
    private readonly Stack<Action> _remove = [];
    private bool _closed;

    public void Bind(Action register, Action remove)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        register();
        _remove.Push(remove);
    }

    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        while (_remove.TryPop(out var action))
        {
            try { action(); }
            catch (Exception error) { report(error); }
        }
    }
}

// Reloj monotónico del servidor. Se omiten pulsos atrasados durante pausas.
internal sealed class Pulse(long intervalMs)
{
    private long _next;
    public bool Due(long now)
    {
        if (now < _next) return false;
        _next = now + intervalMs;
        return true;
    }
}

// La segunda conexión de una misma cuenta no desplaza a su primera sesión.
internal sealed class SessionBook
{
    private readonly Dictionary<int, Session> _sessions = [];
    private readonly Dictionary<long, int> _byAccount = [];
    private long _generation;
    private readonly object _gate = new();

    public int Count { get { lock (_gate) return _sessions.Count; } }

    public Session? Open(int slot, long account)
    {
        if (slot is < 0 or >= 255 || account <= 0) return null;
        lock (_gate)
        {
            if (_sessions.TryGetValue(slot, out var known) && known.AccountId == account)
                return known;
            Close(slot);
            if (_byAccount.ContainsKey(account)) return null;
            var current = new Session(account, ++_generation);
            _byAccount.Add(account, slot);
            _sessions.Add(slot, current);
            return current;
        }
    }

    public bool Current(int slot, Session expected)
    {
        lock (_gate) return _sessions.TryGetValue(slot, out var value) && value == expected;
    }

    public void Close(int slot)
    {
        lock (_gate)
            if (_sessions.Remove(slot, out var value)) _byAccount.Remove(value.AccountId);
    }

    public void Clear()
    {
        lock (_gate)
        {
            _sessions.Clear();
            _byAccount.Clear();
        }
    }
}

internal enum Signal { Login, Logout, Leave, Spawn, Death, Strike, NpcKilled, Pulse, Fault }

internal sealed class Runtime(string folder, Action<Exception>? onStorageError = null) : IDisposable
{
    private readonly object _changes = new();
    private readonly long[] _counters = new long[Enum.GetValues<Signal>().Length];
    private bool _disposed;
    private Rules? _config;
    public Rules? Config => Volatile.Read(ref _config);
    public PlayerProfiles? Profiles { get; private set; }
    public void Mark(Signal signal) => Interlocked.Increment(ref _counters[(int)signal]);
    public long Read(Signal signal) => Interlocked.Read(ref _counters[(int)signal]);

    public void SetMode(string mode)
    {
        lock (_changes)
        {
            ObjectDisposedException.ThrowIf(_disposed,this);
            if (_config==null || Profiles==null) throw new InvalidOperationException("ORIGINS suspendido.");
            var next=ConfigFile.SetMode(folder,mode);
            Profiles.SetBloodEnabled(next.Mode=="active");
            Volatile.Write(ref _config,next);
        }
    }

    public void Load(bool startup)
    {
        lock (_changes)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            Directory.CreateDirectory(folder);
            var next = ConfigFile.Open(folder, startup);
            if (_config == null)
            {
                Database.Prepare(folder);
                Profiles = new PlayerProfiles(new ProfileStore(folder), error =>
                {
                    Mark(Signal.Fault);
                    onStorageError?.Invoke(error);
                });
            }
            Profiles?.SetBloodEnabled(next.Mode == "active");
            Volatile.Write(ref _config, next);
        }
    }

    public void Dispose()
    {
        lock (_changes)
        {
            if (_disposed) return;
            _disposed = true;
            Volatile.Write(ref _config, null);
            Profiles?.Dispose();
        }
    }
}
