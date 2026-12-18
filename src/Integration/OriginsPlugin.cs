using Origins.Core;
using Origins.Application;
using Origins.Data;
using Origins.Domain;
using Terraria;
using TerrariaApi.Server;
using TShockAPI;
using TShockAPI.Hooks;
using Host = TShockAPI.TShock;

namespace Origins.Integration;

[ApiVersion(2, 1)]
public sealed class OriginsPlugin : TerrariaPlugin
{
    public override string Name => "Origins";
    public override string Author => "ORIGINS";
    public override Version Version => typeof(OriginsPlugin).Assembly.GetName().Version!;
    public override string Description => "Perfiles individuales y persistencia de ORIGINS";
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,(string Race,long Expires)> _choices = new();
    private const string Permission = "origins.admin";
    private readonly Pulse _pulse = new(1000);
    private readonly object _life = new();
    private volatile Runtime? _core;
    private Subscriptions? _subscriptions;
    private volatile bool _worldReady;
    private volatile bool _ssc;
    private volatile bool _day;

    public OriginsPlugin(Main game) : base(game) => Order = 5;

    public override void Initialize()
    {
        lock (_life)
        {
            if (_subscriptions != null) return;
            var hooks = new Subscriptions(e => Error("baja de evento", e));
            try
            {
                if (Commands.ChatCommands.Any(c => c.Names.Contains("origins", StringComparer.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("El comando origins ya está registrado.");
                var core = new Runtime(Path.Combine(Host.SavePath, "Origins"), e=>Error("guardado de perfil", e));
                _core = core;
                var cmd = new Command(HandleCommand, "origins")
                { HelpText = "Estado de ORIGINS. Administración con origins.admin." };
                hooks.Bind(() => Commands.ChatCommands.Add(cmd), () => Commands.ChatCommands.Remove(cmd));
                if (!Commands.ChatCommands.Any(c => c.Names.Contains("perfil", StringComparer.OrdinalIgnoreCase)))
                {
                    var alias = new Command(ShowProfile, "perfil") { HelpText = "Consulta tu perfil de ORIGINS." };
                    hooks.Bind(() => Commands.ChatCommands.Add(alias), () => Commands.ChatCommands.Remove(alias));
                }
                else Info("El alias perfil está ocupado. Usa /origins perfil.");
                foreach (var name in new[] { "raza", "razas" })
                {
                    if (Commands.ChatCommands.Any(c=>c.Names.Contains(name,StringComparer.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Comando ocupado: " + name);
                    var raceCommand = new Command(name == "raza" ? RaceCommand : RaceList, name);
                    hooks.Bind(()=>Commands.ChatCommands.Add(raceCommand),()=>Commands.ChatCommands.Remove(raceCommand));
                }
                hooks.Bind(() => ServerApi.Hooks.GamePostInitialize.Register(this, WorldReady),
                           () => ServerApi.Hooks.GamePostInitialize.Deregister(this, WorldReady));
                hooks.Bind(() => ServerApi.Hooks.GameUpdate.Register(this, Update),
                           () => ServerApi.Hooks.GameUpdate.Deregister(this, Update));
                hooks.Bind(() => ServerApi.Hooks.ServerLeave.Register(this, Leave),
                           () => ServerApi.Hooks.ServerLeave.Deregister(this, Leave));
                hooks.Bind(() => ServerApi.Hooks.NpcKilled.Register(this, Killed),
                           () => ServerApi.Hooks.NpcKilled.Deregister(this, Killed));
                hooks.Bind(() => PlayerHooks.PlayerPostLogin += Login, () => PlayerHooks.PlayerPostLogin -= Login);
                hooks.Bind(() => PlayerHooks.PlayerLogout += Logout, () => PlayerHooks.PlayerLogout -= Logout);
                hooks.Bind(() => GetDataHandlers.NPCStrike.Register(Strike, HandlerPriority.Lowest),
                           () => GetDataHandlers.NPCStrike.UnRegister(Strike));
                hooks.Bind(() => GetDataHandlers.KillMe.Register(Death, HandlerPriority.Lowest),
                           () => GetDataHandlers.KillMe.UnRegister(Death));
                hooks.Bind(() => GetDataHandlers.PlayerSpawn.Register(Spawn, HandlerPriority.Lowest),
                           () => GetDataHandlers.PlayerSpawn.UnRegister(Spawn));
                _subscriptions = hooks;
                try
                {
                    core.Load(true);
                    Info("Perfiles activos | SQLite v3 | 9 eventos | efectos raciales en observe.");
                }
                catch (Exception e)
                {
                    core.Mark(Signal.Fault);
                    Error("inicio suspendido. Revisa los archivos y usa origins recargar", e);
                }
            }
            catch (Exception e)
            {
                hooks.Dispose();
                _core?.Dispose();
                _core = null;
                _subscriptions = null;
                Error("núcleo detenido durante el registro", e);
            }
        }
    }

    private static void Info(string message) => Console.WriteLine("[Origins] " + message);

    private static void Error(string context, Exception error)
    {
        string note = error is InvalidDataException or InvalidOperationException
            ? error.Message : error.GetType().Name;
        if (error is System.Text.Json.JsonException json)
            note = $"JSON incorrecto, línea {(json.LineNumber ?? 0) + 1}.";
        if (error is Microsoft.Data.Sqlite.SqliteException sql)
            note = $"SQLite código {sql.SqliteErrorCode}/{sql.SqliteExtendedErrorCode}.";
        Info($"ERROR en {context} | {note}");
    }

    private void WorldReady(EventArgs args)
    {
        _day = Main.dayTime;
        _ssc = Main.ServerSideCharacter;
        _worldReady = true;
        Info($"Mundo preparado | SSC {(_ssc ? "activo" : "inactivo")}.");
    }

    private void Update(EventArgs args)
    {
        var core = _core;
        if (core?.Config == null || !_worldReady || !_pulse.Due(Environment.TickCount64)) return;
        _day = Main.dayTime;
        _ssc = Main.ServerSideCharacter;
        // Reincorpora cuentas presentes tras recuperar un arranque suspendido.
        // También cubre la salida de la primera de dos conexiones de la misma cuenta.
        foreach (var player in Host.Players)
        {
            if (player is { IsLoggedIn: true, RealPlayer: true, Active: true } && player.Account != null)
                core.Profiles?.Track(player.Index, Identity(player), Living(player));
        }
        core.Mark(Signal.Pulse);
    }

    private void Login(PlayerPostLoginEventArgs e)
    {
        var core = _core;
        if (core?.Config == null) return;
        var player = e.Player;
        if (player?.Account == null || !player.IsLoggedIn || !player.RealPlayer) return;
        core.Profiles?.Track(player.Index, Identity(player), Living(player));
        core.Mark(Signal.Login);
    }

    private void Logout(PlayerLogoutEventArgs e) => ExitSlot(e.Player.Index, Signal.Logout);
    private void Leave(LeaveEventArgs e) => ExitSlot(e.Who, Signal.Leave);

    private void ExitSlot(int slot, Signal reason)
    {
        var core = _core;
        if (core == null) return;
        core.Profiles?.Close(slot);
        if (core.Config != null) core.Mark(reason);
    }

    private void Count(Signal signal)
    {
        var core = _core;
        if (core?.Config != null) core.Mark(signal);
    }

    // Son señales recibidas. No se asigna daño, curación ni XP a partir de estos eventos.
    private void Strike(object? sender, GetDataHandlers.NPCStrikeEventArgs args) => Count(Signal.Strike);
    private void Death(object? sender, GetDataHandlers.KillMeEventArgs args)
    {
        Count(Signal.Death);
        if (args.Player.Account is { } account && args.PlayerId == args.Player.Index)
            _core?.Profiles?.Life(args.Player.Index, account.ID, false);
    }
    private void Spawn(object? sender, GetDataHandlers.SpawnEventArgs args)
    {
        Count(Signal.Spawn);
        if (args.Player.Account is { } account && args.PlayerId == args.Player.Index && args.RespawnTimer == 0)
            _core?.Profiles?.Life(args.Player.Index, account.ID, true);
    }
    private void Killed(NpcKilledEventArgs args) => Count(Signal.NpcKilled);

    private static Account Identity(TSPlayer p) => new(p.Account.ID, p.Account.Registered ?? "");
    private static bool Living(TSPlayer p) => p.Active && !p.Dead && !p.TPlayer.dead;

    private static string Duration(long ms) => $"{ms/3600000}h {ms/60000%60:00}m {ms/1000%60:00}s";

    private void RaceList(CommandArgs args)
    {
        foreach (var race in Races.Public) args.Player.SendInfoMessage($"{race.Key}: {race.Value}");
        if (args.Player.HasPermission("origins.race.slime")) args.Player.SendInfoMessage("slime: Biomasa");
    }

    private void RaceCommand(CommandArgs args)
    {
        var p = args.Player;
        var profiles = _core?.Profiles;
        if (!p.RealPlayer || !p.IsLoggedIn || p.Account == null || profiles == null) { p.SendErrorMessage("Inicia sesión."); return; }
        var view = profiles.Inspect(p.Index,Identity(p));
        if (view is not { Error:false, Saved: { } profile }) { p.SendErrorMessage("Perfil no disponible."); return; }
        var token = view.Value.Session;
        var now = Environment.TickCount64;
        foreach (var item in _choices) if(item.Value.Expires <= now) _choices.TryRemove(item.Key,out _);
        var action = args.Parameters.FirstOrDefault()?.ToLowerInvariant();
        if(action == "cancelar") { _choices.TryRemove(token,out _); p.SendInfoMessage("Elección cancelada."); return; }
        if(action == "elegir" && args.Parameters.Count == 2)
        {
            var code = args.Parameters[1].ToLowerInvariant();
            if(profile.State.Race != "sin_elegir" || !Races.Known(code) || (code=="slime" && !p.HasPermission("origins.race.slime"))) { p.SendErrorMessage("Raza no disponible."); return; }
            _choices[token]=(code,now+60000); p.SendInfoMessage("Usa /raza confirmar en 60 segundos: " + code); return;
        }
        if(action == "confirmar" && args.Parameters.Count == 1)
        {
            if(!_choices.TryRemove(token,out var choice) || choice.Expires<=now || profile.State.Race!="sin_elegir" || (choice.Race=="slime" && !p.HasPermission("origins.race.slime"))) { p.SendErrorMessage("No hay elección válida."); return; }
            try { var task = profiles.ApplyAsync(p.Index,token,Races.Choose(profile,choice.Race));
                _ = task.ContinueWith(t=> { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                p.SendInfoMessage("Guardado solicitado. Comprueba /perfil."); }
            catch(InvalidOperationException) { p.SendErrorMessage("Perfil ocupado. Intenta elegir de nuevo."); }
            return;
        }
        ShowProfile(args);
    }

    private void ShowProfile(CommandArgs args)
    {
        var p = args.Player;
        if (!p.RealPlayer || !p.IsLoggedIn || p.Account == null)
        {
            p.SendInfoMessage("Inicia sesión en el juego para consultar tu perfil.");
            return;
        }
        var core = _core;
        if (core?.Config == null || core.Profiles == null)
        {
            p.SendErrorMessage("ORIGINS suspendido. Avisa al administrador.");
            return;
        }
        var current = core.Profiles.Inspect(p.Index,Identity(p));
        if (current is null)
        {
            p.SendInfoMessage("Perfil no vinculado. Revisa si tu cuenta ya está en uso y vuelve a intentarlo.");
            return;
        }
        var view = current.Value;
        if (view.Error)
        {
            p.SendErrorMessage("Perfil pendiente de verificación. No se harán cambios de progreso.");
            return;
        }
        if (view.Saved is not { } profile)
        {
            p.SendInfoMessage("Perfil en carga. Vuelve a consultar /origins perfil en un momento.");
            return;
        }
        var state = profile.State;
        var race = state.Race == "sin_elegir" ? "Sin elegir" : state.Race;
        p.SendInfoMessage($"ORIGINS | Raza {race} | Nivel {state.Level} | XP {state.Xp}");
        p.SendInfoMessage($"Etapa {state.Stage} | Puntos libres {state.FreePoints} | Atributos {state.Attributes.Values.Sum(x=>(long)x)} | Habilidades {state.Abilities.Count}");
        if (state.Race != "sin_elegir")
            p.SendInfoMessage($"Sangre {state.Blood} | Determinación {state.Determination}");
        p.SendInfoMessage($"Visitas {profile.Visits} | Conectado {Duration(view.Connected)} | Con vida {Duration(view.Alive)}");
    }

    private void HandleCommand(CommandArgs args)
    {
        var core = _core;
        if (core == null) return;
        var p = args.Player;
        string action = args.Parameters.Count switch
        {
            0 => "estado",
            1 => args.Parameters[0].ToLowerInvariant(),
            _ => "?"
        };
        var config = core.Config;
        if (action == "estado")
        {
            p.SendInfoMessage($"ORIGINS 0.5.0-dev | {(config != null ? "observe" : "suspendido")} | fases 4–5 dev | /origins perfil");
            return;
        }
        if (action == "perfil")
        {
            ShowProfile(args);
            return;
        }
        if (!p.HasPermission(Permission))
        {
            p.SendErrorMessage("Permiso requerido para administrar ORIGINS.");
            return;
        }
        try
        {
            switch (action)
            {
                case "diagnostico":
                    p.SendInfoMessage($"ORIGINS | modo {config?.Mode ?? "suspendido"} | SQLite {(config == null ? "pendiente" : "v" + Database.Version)} | SSC {(_ssc ? "activo" : "inactivo")} | mundo {(!_worldReady ? "cargando" : _day ? "día" : "noche")}");
                    p.SendInfoMessage($"Sesiones {core.Profiles?.Count ?? 0} | entradas {core.Read(Signal.Login)} | logout {core.Read(Signal.Logout)} | salidas {core.Read(Signal.Leave)} | pulsos {core.Read(Signal.Pulse)}");
                    p.SendInfoMessage($"Señales | apariciones {core.Read(Signal.Spawn)} | muertes {core.Read(Signal.Death)} | golpes {core.Read(Signal.Strike)} | bajas NPC {core.Read(Signal.NpcKilled)} | errores {core.Read(Signal.Fault)}");
                    if (core.Profiles is { } profiles)
                        p.SendInfoMessage($"Perfiles cargados {profiles.Loaded} | guardados {profiles.Saves} | cola {profiles.Waiting} | fallos de datos {profiles.Failures}");
                    break;
                case "guardar":
                    if (core.Profiles == null || config == null) p.SendErrorMessage("Núcleo suspendido.");
                    else p.SendInfoMessage($"Guardado solicitado para {core.Profiles.SaveAll()} perfiles. Verifica con origins diagnostico.");
                    break;
                case "recargar":
                    core.Load(false);
                    p.SendSuccessMessage("ORIGINS | configuración validada y aplicada en observe.");
                    break;
                case "prueba" when config != null:
                    var sample = Simulation.Preview(config, 100, 500, 250, 400, 50, false, 0);
                    p.SendInfoMessage($"Simulación | 250/400 HP | daño 100 | base {config.Drain.BaseBps} pb | +{sample.RequestedHp} HP teóricos | sin modificar al jugador.");
                    break;
                case "prueba":
                    p.SendErrorMessage("Núcleo suspendido. Revisa la configuración.");
                    break;
                default:
                    p.SendInfoMessage("Uso de /origins con estado, perfil, diagnostico, guardar, prueba o recargar.");
                    break;
            }
        }
        catch (Exception e)
        {
            core.Mark(Signal.Fault);
            Error("comando de administración", e);
            p.SendErrorMessage(core.Config != null ? "ORIGINS | se conserva la configuración anterior." :
                "ORIGINS | núcleo suspendido. Revisa la consola.");
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (_life)
            {
                var core = _core;
                _core = null;
                _subscriptions?.Dispose();
                _subscriptions = null;
                core?.Dispose();
                _worldReady = false;
                if (core != null) Info("Cierre completado. Eventos y comando retirados.");
            }
        }
        base.Dispose(disposing);
    }
}
