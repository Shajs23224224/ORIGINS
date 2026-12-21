using OTAPI;
using Origins.Core;
using Origins.Application;
using Origins.Data;
using Origins.Domain;
using Terraria;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;
using TShockAPI.Hooks;
using Host = TShockAPI.TShock;

namespace Origins.Integration;

[ApiVersion(2, 1)]
public sealed partial class OriginsPlugin : TerrariaPlugin
{
    public override string Name => "Origins";
    public override string Author => "ORIGINS";
    public override Version Version => typeof(OriginsPlugin).Assembly.GetName().Version!;
    public override string Description => "Perfiles individuales y persistencia de ORIGINS";
    private readonly RaceChoices _choices = new();
    private readonly EvolutionChoices _evolutions = new();
    private readonly Dictionary<long,long> _pendingDrain=new();
    private readonly NightAttendance _nightParticipants=new();
    private sealed class LunarCredit(Guid id,long nights,int blood)
    {
        public readonly Guid Id=id;
        public readonly long Nights=nights;
        public readonly int Blood=blood;
        public Change? Prepared;
    }
    private readonly Dictionary<long,Queue<LunarCredit>> _pendingNights=new();
    private readonly HashSet<long> _nightWrites=new();
    private bool? _lunarDay;
    private bool _bloodNight;
    private LunarCalendar? _calendar;
    private bool _crimson,_seasonalHalloween,_scheduledEclipse,_previousHalloween;
    private LunarEvent CurrentLunarEvent() =>
        _crimson ? LunarEvent.CrimsonConvergence :
        _seasonalHalloween ? LunarEvent.Halloween :
        Main.bloodMoon ? LunarEvent.BloodMoon :
        Main.pumpkinMoon ? LunarEvent.PumpkinMoon :
        Main.snowMoon ? LunarEvent.FrostMoon :
        Main.eclipse ? LunarEvent.Eclipse :
        Main.halloween ? LunarEvent.Halloween : LunarEvent.None;

    private void LunarUpdate(Runtime core)
    {
        bool day=Main.dayTime;
        if(core.Config?.Mode!="active") { _lunarDay=null; _nightParticipants.Clear(); return; }
        if(_lunarDay==true&&!day)
        {
            _nightParticipants.Clear();
            foreach(var pair in _tokens)
            {
                // Antigüedad cuenta el inicio de una noche para cuentas vampiras
                // conectadas; la prueba de supervivencia se reserva a lunas de sangre.
                if(LunarConnected(core,pair.Key,pair.Value))
                    EnqueueLunarCredit(pair.Value.AccountId,1,0);
                if(_lifeEpoch.TryGetValue(pair.Value,out long epoch)&&LunarEligible(core,pair.Key,pair.Value,epoch))
                    _nightParticipants.Add(pair.Key,pair.Value,epoch);
            }
            if(_calendar!=null)
            {
                try
                {
                    var scheduled=_calendar.Advance(Main.hardMode,NPC.downedPlantBoss,NPC.downedPlantBoss);
                    if(!Main.bloodMoon&&!Main.pumpkinMoon&&!Main.snowMoon)
                    {
                        switch(scheduled)
                        {
                            case LunarEvent.BloodMoon: Main.bloodMoon=true; break;
                            case LunarEvent.PumpkinMoon: Main.startPumpkinMoon(); break;
                            case LunarEvent.FrostMoon: Main.startSnowMoon(); break;
                            case LunarEvent.Halloween: _previousHalloween=Main.halloween; _seasonalHalloween=true; Main.halloween=true; break;
                            case LunarEvent.Eclipse: _scheduledEclipse=true; break;
                            case LunarEvent.CrimsonConvergence: _crimson=true; Main.bloodMoon=true; break;
                        }
                        NetMessage.SendData(MessageID.WorldData);
                    }
                }
                catch(Exception e) { Error("calendario lunar",e); _calendar=null; }
            }
            _bloodNight=Main.bloodMoon;
        }
        else if(_lunarDay==false)
        {
            _nightParticipants.Prune((Plugin:this,Core:core),
                static (ctx,slot,token,epoch)=>ctx.Plugin.LunarEligible(ctx.Core,slot,token,epoch));
            if(!day) _bloodNight|=Main.bloodMoon;
            else
            {
                if(_bloodNight)
                    foreach(var token in _nightParticipants.Completed())
                        EnqueueLunarCredit(token.AccountId,0,1);
                _nightParticipants.Clear();
                _crimson=false; if(_seasonalHalloween) Main.halloween=_previousHalloween; _seasonalHalloween=false;
                if(_scheduledEclipse) { Main.eclipse=true; _scheduledEclipse=false; NetMessage.SendData(MessageID.WorldData); }
            }
        }
        _lunarDay=day;
        if(_pendingNights.Count==0) return;
        foreach(var pair in _tokens)
        {
            var account=pair.Value.AccountId;
            if(_nightWrites.Contains(account)||!_pendingNights.TryGetValue(account,out var pending)||!pending.TryPeek(out var credit)) continue;
            if(core.Profiles?.QueueChange(pair.Key,pair.Value,
                current=>credit.Prepared??=EvolutionEngine.CreditLunarProgress(current,credit.Nights,credit.Blood,credit.Id),
                outcome=>_completed.Enqueue(()=>
                {
                    _nightWrites.Remove(account);
                    if(outcome==Commit.Conflict) credit.Prepared=null;
                    if(outcome is not (Commit.Saved or Commit.Duplicate)||!_pendingNights.TryGetValue(account,out var outstanding)||
                        !outstanding.TryPeek(out var first)||first.Id!=credit.Id) return;
                    outstanding.Dequeue();
                    if(outstanding.Count==0) _pendingNights.Remove(account);
                }))==true) _nightWrites.Add(account);
        }
    }
    private void EnqueueLunarCredit(long account,long nights,int blood)
    {
        if(!_pendingNights.TryGetValue(account,out var queue)) _pendingNights[account]=queue=new();
        queue.Enqueue(new(Guid.NewGuid(),nights,blood));
    }
    private bool LunarConnected(Runtime core,int slot,Session token) =>
        _tokens.TryGetValue(slot,out var current)&&current==token&&
        Host.Players[slot] is { IsLoggedIn:true, RealPlayer:true, Active:true, Account:not null } p&&
        core.Profiles?.Inspect(slot,Identity(p)) is {Error:false,Saved:{ } profile} view&&
        view.Session==token&&profile.State.Race=="vampiro";

    private bool LunarEligible(Runtime core,int slot,Session token,long epoch) =>
        _tokens.TryGetValue(slot,out var current)&&current==token&&
        _lifeEpoch.TryGetValue(token,out long life)&&life==epoch&&
        Host.Players[slot] is { IsLoggedIn:true,Active:true, Account:not null } p&&
        CanProgress(p)&&core.Profiles?.Inspect(slot,Identity(p)) is
        { Error:false,Saved:{ } profile } view&&view.Session==token&&profile.State.Race=="vampiro";

    private readonly TwinLedger _twins=new();
    private readonly CombatLedger _combat = new();
    private readonly object _combatGate = new();
    private readonly Dictionary<int,(int Generation,int Type,long Spawn)> _spawns = [];
    private long _spawnId;
    // OTAPI 3.3.14 añade un parámetro entero al método original. Resolver su
    // nombre y miembro exactos una vez; si una distribución difiere, no interceptar.
    private static readonly Func<HookEvents.Terraria.NPC.StrikeNPCEventArgs,int>? StrikeExtra=BindStrikeExtra();
    private static Func<HookEvents.Terraria.NPC.StrikeNPCEventArgs,int>? BindStrikeExtra()
    {
        var type=typeof(HookEvents.Terraria.NPC.StrikeNPCEventArgs);
        var invoke=typeof(HookEvents.Terraria.NPC.StrikeNPCEventArgs.OriginalMethodDelegate).GetMethod("Invoke");
        var parameters=invoke?.GetParameters();
        if(parameters==null || parameters.Length!=7 || parameters[5].ParameterType!=typeof(int)) return null;
        var name=parameters[5].Name;
        if(name==null) return null;
        var field=type.GetField(name);
        if(field?.FieldType==typeof(int)) return e=>(int)field.GetValue(e)!;
        var property=type.GetProperty(name);
        if(property?.PropertyType==typeof(int)) return e=>(int)property.GetValue(e)!;
        return null;
    }
    // The packet event is after Bouncer; it is only an attribution hint for the
    // same accepted native hit, never an independent damage or reward source.
    [ThreadStatic] private static StrikePacket? _strikePacket;
    private readonly record struct StrikePacket(int Slot,int Account,int Npc,int Generation,int Damage,bool Critical,float Knockback,long At);
    [ThreadStatic] private static StrikeScope? _strike;
    private readonly record struct DamageReport(int Slot,long Epoch,int Npc,int Generation,
        int Raw,int Scaled,int Applied,bool Critical,bool Infernal,float X,float Y);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,DamageReport> _damageReports=new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,DamageReport> _damageText=new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int,(int Generation,int Type)> _damageSync=new();
    private long _damageBoosted,_damageSynced,_damageTexts;
    private static bool Underworld(Player player)=>RacialEffects.InUnderworld(player.Center.Y,Main.UnderworldLayer,Main.maxTilesY);
    private static bool CanDamage(TSPlayer p)=>p is { IsLoggedIn:true,RealPlayer:true,Active:true,Account:not null } &&
        Living(p)&&Main.ServerSideCharacter&&!p.IgnoreSSCPackets&&!p.IsBeingDisabled()&&p.HasPermission("origins.skill");
    private sealed class StrikeScope(NPC npc) { public readonly NPC Npc=npc; public bool Killed; }
    private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _completed=new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int,Session> _tokens=new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,long> _lifeEpoch=new();
    private long _epoch;
    private sealed class HealthLife(long epoch)
    {
        public readonly Army Army=new();
        public bool PendingVampireDrain, PendingProtection;
        public double ProtectionFraction;
        public readonly HumanoidAdaptation Adaptation=new();
        public long NativeEnduranceUntil;
        public long GuardUntil,NextPrecaution;
        public long ProtectedHp;
        public long Hits,DrainHp,RecoveryHp,Uncertain;
        public double RecoveryFraction, KillFraction;
        public readonly long Epoch=epoch;
        public readonly HealthSync Sync=new();
        public readonly AbilityLife Abilities=new();
        public long SeenReport;
    }
    private readonly record struct HurtEvidence(long Epoch,int Before,int Max,int RawLimit,long Serial,long At,bool NativeEndurance,Session? Attacker=null,long AttackerEpoch=0,int AttackerSlot=-1);
    private readonly record struct ProtectionLoss(int Slot,long Epoch,int Hp,int Max,int Loss,long Serial,long At,bool NativeEndurance,Session? Attacker=null,long AttackerEpoch=0,int AttackerSlot=-1);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,HurtEvidence> _hurtEvidence=new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,ProtectionLoss> _protectionLosses=new();
    private long _protectedHp;
    private readonly record struct HpReport(long Epoch,int Hp,int Max,long At,long Serial);
    private readonly record struct HealHit(int Slot,Session Token,long Epoch,int Damage,bool Kill,bool Boss,long At,bool Summon=false);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,HealthLife> _health=new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,HpReport> _hpReports=new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<HealHit> _healHits=new();
    private int _healQueued;
    private long _healthSequence,_reportSequence,_healSent,_healConfirmed,_healUnknown,_healRejected,_hpConfirmed;

    private long _validHits,_validKills,_buffs,_rewardRejected;
    private const string Permission = "origins.admin";
    private readonly Pulse _pulse = new(1000);
    private readonly Pulse _infernalPulse = new(500);
    private readonly Pulse _necroticPulse = new(200);
    // Account-scoped cooldown survives reconnect/death; the active window
    // belongs to exactly one living session and is not inherited.
    private readonly record struct NecroticState(Session Token,long Epoch,NecroticWindow Window,NecroticFallback Fallback);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<long,NecroticState> _necrotic=new();
    private long _necroticActivations,_necroticShadow,_necroticNinja,_necroticBrain,_necroticNativeFrames,_necroticFallbackHits;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,(long Epoch,int Stage)> _necroticHits=new();
    // Resolve the exact pinned native methods rather than copying Terraria code.
    private static readonly System.Reflection.MethodInfo?[] NecroticNativeMethods =
    [
        null, FindNativeDodge("ShadowDodge"), FindNativeDodge("NinjaDodge"), FindNativeDodge("BrainOfConfusionDodge")
    ];
    private static System.Reflection.MethodInfo? FindNativeDodge(string name)=>
        typeof(Player).GetMethod(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|
            System.Reflection.BindingFlags.NonPublic,null,Type.EmptyTypes,null);
    // Eligible demons are cached during the existing 500 ms profile refresh.
    // Check the actual liquid collision every game update, not a client biome flag.
    private readonly record struct LavaContact(int Slot,long Epoch,bool Touching,long Entries);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,LavaContact> _lavaContacts=new();
    private long _lavaEntries,_lavaReinforcements;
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
                if (!Commands.ChatCommands.Any(c => c.Names.Contains("originsowner", StringComparer.OrdinalIgnoreCase)))
                {
                    var owner = new Command(OwnerCommand, "originsowner") { HelpText = "Operaciones para owner y consola del servidor." };
                    hooks.Bind(() => Commands.ChatCommands.Add(owner), () => Commands.ChatCommands.Remove(owner));
                }
                else Info("Alias originsowner ocupado; usa /origins owner.");
                if (!Commands.ChatCommands.Any(c => c.Names.Contains("perfil", StringComparer.OrdinalIgnoreCase)))
                {
                    var alias = new Command(ShowProfile, "perfil") { HelpText = "Consulta tu perfil de ORIGINS." };
                    hooks.Bind(() => Commands.ChatCommands.Add(alias), () => Commands.ChatCommands.Remove(alias));
                }
                else Info("El alias perfil está ocupado. Usa /origins perfil.");
                foreach (var name in new[] { "raza", "razas", "habilidad", "habilidades", "recurso", "frenesi", "evolucion", "evoluciones", "misiones", "xp", "genetica", "atributos", "especializacion" })
                {
                    if (Commands.ChatCommands.Any(c=>c.Names.Contains(name,StringComparer.OrdinalIgnoreCase)))
                        { if(name is "recurso" or "frenesi" or "habilidades" or "evolucion" or "evoluciones" or "misiones" or "xp" or "genetica" or "atributos" or "especializacion") { Info("Alias ocupado: "+name); continue; }
                        throw new InvalidOperationException("Comando ocupado: " + name); }
                    var raceCommand = new Command(name switch { "raza"=>RaceCommand, "razas"=>RaceList, "recurso"=>ResourceCommand, "frenesi"=>FrenzyCommand, "habilidades"=>AbilityListCommand, "evolucion" or "evoluciones"=>EvolutionCommand, "misiones"=>MissionCommand, "xp"=>XpCommand, "genetica"=>GeneticsCommand, "atributos"=>AttributeCommand, "especializacion"=>VampireCommand, _=>SkillCommand }, name);
                    hooks.Bind(()=>Commands.ChatCommands.Add(raceCommand),()=>Commands.ChatCommands.Remove(raceCommand));
                }
                hooks.Bind(() => ServerApi.Hooks.GamePostInitialize.Register(this, WorldReady),
                           () => ServerApi.Hooks.GamePostInitialize.Deregister(this, WorldReady));
                hooks.Bind(() => ServerApi.Hooks.GameUpdate.Register(this, Update),
                           () => ServerApi.Hooks.GameUpdate.Deregister(this, Update));
                hooks.Bind(() => ServerApi.Hooks.ServerLeave.Register(this, Leave),
                           () => ServerApi.Hooks.ServerLeave.Deregister(this, Leave));
                hooks.Bind(() => On.Terraria.Player.RollLuck += RacialRollLuck,
                           () => On.Terraria.Player.RollLuck -= RacialRollLuck);
                hooks.Bind(() => HookEvents.Terraria.Projectile.FinalizeProjectile += ObserveMinion,
                           () => HookEvents.Terraria.Projectile.FinalizeProjectile -= ObserveMinion);
                hooks.Bind(() => HookEvents.Terraria.Projectile.Update += FreezePicture,
                           () => HookEvents.Terraria.Projectile.Update -= FreezePicture);
                hooks.Bind(() => HookEvents.Terraria.NPC.StrikeNPC += EngineStrike,
                           () => HookEvents.Terraria.NPC.StrikeNPC -= EngineStrike);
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
                hooks.Bind(() => GetDataHandlers.PlayerHP.Register(ReportedHp, HandlerPriority.Lowest),
                           () => GetDataHandlers.PlayerHP.UnRegister(ReportedHp));
                hooks.Bind(() => GetDataHandlers.PlayerDamage.Register(ReportedHurt, HandlerPriority.Lowest),
                           () => GetDataHandlers.PlayerDamage.UnRegister(ReportedHurt));
                _subscriptions = hooks;
                try
                {
                    core.Load(true);
                    Info($"Modo {core.Config?.Mode} | Configuración: {Path.GetFullPath(Path.Combine(Host.SavePath,"Origins",ConfigFile.FileName))}");
                    Info("Adaptador StrikeNPC: "+(StrikeExtra!=null?"firma enlazada":"firma desconocida; recompensas desactivadas"));
                    Info($"Perfiles activos | SQLite v{Database.Version} | combate observado | habilidades explícitas con permiso.");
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

    // Wrap server-owned native luck rolls only. Never create items or edit the
    // world RNG directly; restore vanilla luck even if the original throws.
    private int RacialRollLuck(On.Terraria.Player.orig_RollLuck orig,Player actor,int range)
    {
        var core=_core;
        int slot=actor.whoAmI;
        if(range<=1||core?.Config?.Mode!="active"||!_worldReady||
           slot<0||slot>=Host.Players.Length||Host.Players[slot] is not
               { RealPlayer:true,IsLoggedIn:true,Active:true,Account:not null } p||
           !ReferenceEquals(actor,p.TPlayer)||!SkillAllowed(p)||p.IgnoreSSCPackets||p.IsBeingDisabled()||
           core.Profiles?.Inspect(slot,Identity(p)) is not { Error:false,Saved:{ } profile } view||
           _tokens.GetValueOrDefault(slot)!=view.Session||!Races.Known(profile.State.Race)||
           LuckEngine.Bonus(profile.State)<=0||!float.IsFinite(actor.luck))
            return orig(actor,range);
        float previous=actor.luck;
        var terms=LuckEngine.Terms(profile.State,previous);
        int result;
        try { actor.luck=terms.Native; result=orig(actor,range); }
        finally { actor.luck=previous; }
        return LuckEngine.Improve(result,range,terms.Extra,Random.Shared.Next,Random.Shared.NextDouble);
    }

    // Fishing is performed by an unmodified client. Send existing vanilla
    // buff packets rather than inventing catches or trusting item-spawn packets.
    // The lease expires shortly after a player changes gear, logs out or enters observe.
    private bool NativeLuckEligible(Runtime core,TSPlayer p,out Profile? profile)
    {
        profile=null;
        if(core.Config?.Mode!="active"||!_worldReady||p is not
            { RealPlayer:true,IsLoggedIn:true,Active:true,Account:not null }||
            !SkillAllowed(p)||p.IgnoreSSCPackets||p.IsBeingDisabled()||
            core.Profiles?.Inspect(p.Index,Identity(p)) is not { Error:false,Saved:{ } saved } view||
            _tokens.GetValueOrDefault(p.Index)!=view.Session||!Races.Known(saved.State.Race)) return false;
        profile=saved;
        return true;
    }
    private readonly ChestVisits _visits=new();
    private void CheckExploration(Runtime core)
    {
        foreach(var pair in _tokens)
        {
            int slot=pair.Key;
            if(Host.Players[slot] is not { } p) continue;
            int id=p.TPlayer.chest;
            if(!_visits.Opened(slot,pair.Value.Generation,id)||id>=Main.chest.Length||
               Main.chest[id] is not { } c||core.Config?.Mode!="active"||
               Math.Abs(p.TPlayer.Center.X/16-c.x)>10||Math.Abs(p.TPlayer.Center.Y/16-c.y)>10||
               !NativeLuckEligible(core,p,out var saved)||saved==null) continue;
            try
            {
                var tile=Main.tile[c.x,c.y];
                if(tile==null||!tile.active()||tile.type is not (21 or 467 or 88)||Terraria.Chest.IsLocked(c.x,c.y)) continue;
                double points=AttributeEngine.Effective(saved.State,"suerte");
                if(Random.Shared.NextDouble()>=LuckEngine.ChestChance(points)) continue;
                var pool=ChestVisits.Select(tile.type,tile.frameX/36,NPC.downedPlantBoss,Main.hardMode);
                bool rare=Random.Shared.NextDouble()<LuckEngine.RareChance(points);
                var options=rare?pool.Rare:pool.Common;
                int item=options[Random.Shared.Next(options.Length)];
                p.GiveItem(item,1);
                p.SendSuccessMessage($"Suerte | {pool.Name} | Tesoro adicional {(rare?"raro":"común")}.");
            }
            catch(Exception e) { Error("tesoro de exploración",e); }
        }
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,(int Duration,long At)> _luckySent=new();
    private void NativeLuckUpdate(Runtime core)
    {
        if(core.Config?.Mode!="active") return;
        foreach(var pair in _tokens)
        {
            if(Host.Players[pair.Key] is not { } p||!NativeLuckEligible(core,p,out var saved)||saved==null) continue;
            var perks=LuckEngine.NativeBonuses(saved.State,p.TPlayer.HeldItem.fishingPole>0);
            if(perks.Lucky)
            {
                int duration=LuckEngine.FishingLuckTicks(AttributeEngine.Effective(saved.State,"suerte"),p.TPlayer.HeldItem.fishingPole>0);
                long now=Environment.TickCount64;
                var last=_luckySent.GetValueOrDefault(pair.Value);
                if(duration>last.Duration||now-last.At>=5000||last.Duration<=180)
                {
                    RefreshLuckyBuff(p,BuffID.Lucky,duration);
                    if(duration>180) _luckySent[pair.Value]=(duration,now);
                }
            }
            if(perks.Fishing) RefreshLuckyBuff(p,BuffID.Fishing);
            if(perks.Sonar) RefreshLuckyBuff(p,BuffID.Sonar);
            if(perks.Crate) RefreshLuckyBuff(p,BuffID.Crate);
        }
    }
    private static void RefreshLuckyBuff(TSPlayer p,int buff,int ticks=180)
    {
        var native=p.TPlayer;
        int remaining=0;bool present=false,space=false;
        for(int i=0;i<native.buffType.Length;i++)
        {
            if(native.buffType[i]==buff) { present=true;remaining=Math.Max(remaining,native.buffTime[i]); }
            if(native.buffType[i]==0) space=true;
        }
        if(ticks>180 ? (present||space)&&remaining<ticks-300 : LuckEngine.ShouldRefreshNative(remaining,present,space))
            p.SetBuff(buff,ticks);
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
        try
        {
            _calendar=new LunarCalendar(Path.Combine(Host.SavePath,"Origins","lunar-"+Main.worldID+".txt"));
            _calendar.Load();
        }
        catch(Exception e) { Error("carga calendario lunar",e); _calendar=null; }
        _worldReady = true;
        Info($"Mundo preparado | SSC {(_ssc ? "activo" : "inactivo")}.");
    }

    private readonly UpdateMetrics _updates=new();
    private void Update(EventArgs args)
    {
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        try { UpdateCore(); }
        finally { _updates.Record(System.Diagnostics.Stopwatch.GetTimestamp()-start); }
    }
    private void UpdateCore()
    {
        var core = _core;
        if (core?.Config == null || !_worldReady) return;
        for(int i=0;i<128&&_completed.TryDequeue(out var finish);i++)
            try { finish(); } catch(Exception e) { core.Mark(Signal.Fault); Error("resultado racial",e); }
        FlushDamageFeedback(core);
        LunarUpdate(core);
        core.Profiles?.SetBloodEnabled(core.Config.Mode=="active" && !LunarHeritage.Calculate(0,CurrentLunarEvent()).SuspendBlood);
        FlushDrain(core);
        HealthUpdate(core);
        long tick=Environment.TickCount64;
        if(_armyPulse.Due(tick)) Armies(core,tick);
        if(_rescuePulse.Due(tick)) UpdateSurvival(core,tick);
        CheckExploration(core);
        if(_infernalPulse.Due(tick)) InfernalProtectionUpdate(core);
        UpdateLavaContacts(core);
        if(_necroticPulse.Due(tick)) UpdateNecroticProtection(core,tick);
        if (!_pulse.Due(tick)) return;
        LunarProtectionUpdate(core);
        NativeLuckUpdate(core);
        _day = Main.dayTime;
        _ssc = Main.ServerSideCharacter;
        // Reincorpora cuentas presentes tras recuperar un arranque suspendido.
        // También cubre la salida de la primera de dos conexiones de la misma cuenta.
        foreach (var player in Host.Players)
        {
            if (player is { IsLoggedIn: true, RealPlayer: true, Active: true } && player.Account != null)
                Track(core,player);
        }
        core.Mark(Signal.Pulse);
    }

    private void Login(PlayerPostLoginEventArgs e)
    {
        var core = _core;
        if (core?.Config == null) return;
        var player = e.Player;
        if (player?.Account == null || !player.IsLoggedIn || !player.RealPlayer) return;
        Track(core,player);
        core.Mark(Signal.Login);
    }

    private void Track(Runtime core,TSPlayer player)
    {
        var token=core.Profiles?.Track(player.Index,Identity(player),Living(player));
        if(token is { } t)
        {
            if(_tokens.TryGetValue(player.Index,out var old) && old!=t)
            { _choices.Cancel(old); _evolutions.Cancel(old); _lifeEpoch.TryRemove(old,out _); ClearHealth(old); }
            _tokens[player.Index]=t;
            _lifeEpoch.TryAdd(t,Interlocked.Increment(ref _epoch));
        }
    }
    private void InvalidateLife(int slot)
    {
        if(_tokens.TryGetValue(slot,out var token))
        { _choices.Cancel(token); _evolutions.Cancel(token); _lifeEpoch[token]=Interlocked.Increment(ref _epoch); ClearHealth(token); }
    }

    private void Logout(PlayerLogoutEventArgs e) => ExitSlot(e.Player.Index, Signal.Logout);
    private void Leave(LeaveEventArgs e) => ExitSlot(e.Who, Signal.Leave);

    private void ExitSlot(int slot, Signal reason)
    {
        var core = _core;
        if (core == null) return;
        if(_tokens.TryRemove(slot,out var token)) { _choices.Cancel(token); _evolutions.Cancel(token); _lifeEpoch.TryRemove(token,out _); ClearHealth(token); }
        core.Profiles?.Close(slot);
        if (core.Config != null) core.Mark(reason);
    }

    private void Count(Signal signal)
    {
        var core = _core;
        if (core?.Config != null) core.Mark(signal);
    }

    // The TShock event is not proof of damage. Save only the immediate hint;
    // the native hook must match this hit, target generation and connection.
    private void Strike(object? sender, GetDataHandlers.NPCStrikeEventArgs args)
    {
        Count(Signal.Strike);
        _strikePacket=null;
        if(args.Handled||args.Player is not { IsLoggedIn:true,RealPlayer:true,Active:true,Account:not null } p||
            args.ID>=Main.npc.Length||args.Damage<=0||args.Damage>5000||
            !float.IsFinite(args.Knockback)) return;
        var npc=Main.npc[args.ID];
        if(npc==null||!npc.active) return;
        _strikePacket=new(p.Index,p.Account.ID,args.ID,npc.generation,args.Damage,args.Critical!=0,args.Knockback,Environment.TickCount64);
    }
    private static Player? StrikeActor(NPC npc,HookEvents.Terraria.NPC.StrikeNPCEventArgs args)
    {
        var hint=_strikePacket;
        _strikePacket=null; // consume once even when the strike is rejected
        if(args.entity is Player actor) return actor;
        if(args.entity!=null||!args.fromNet||hint is not { } h||
            Environment.TickCount64-h.At is <0 or >250||h.Npc!=npc.whoAmI||h.Generation!=npc.generation||
            h.Damage!=args.Damage||h.Critical!=args.crit||h.Knockback!=args.knockBack||
            h.Slot<0||h.Slot>=Host.Players.Length||
            Host.Players[h.Slot] is not { IsLoggedIn:true,RealPlayer:true,Active:true,Account:not null } player||
            player.Account.ID!=h.Account) return null;
        return player.TPlayer;
    }
    private void FlushDamageFeedback(Runtime core)
    {
        // Defer to the game update: the vanilla packet caller may first forward
        // its unscaled input. Send authoritative NPC life, never strike again.
        foreach(var pair in _damageSync)
        {
            if(!_damageSync.TryRemove(pair.Key,out var wanted)) continue;
            if(pair.Key<0||pair.Key>=Main.npc.Length||Main.npc[pair.Key] is not { } npc||
                npc.generation!=wanted.Generation||npc.type!=wanted.Type) continue;
            try { NetMessage.SendData((int)PacketTypes.NpcUpdate,-1,-1,null,pair.Key); Interlocked.Increment(ref _damageSynced); }
            catch(Exception e) { core.Mark(Signal.Fault); Error("sincronización de daño",e); }
        }
        // At most one visual report per connection per tick. Label the actual
        // HP loss so the native prediction cannot be confused with extra damage.
        foreach(var pair in _damageText)
        {
            if(!_damageText.TryRemove(pair.Key,out var report)||
                !_tokens.TryGetValue(report.Slot,out var token)||token!=pair.Key||
                _lifeEpoch.GetValueOrDefault(token,-1)!=report.Epoch||
                Host.Players[report.Slot] is not { IsLoggedIn:true,Active:true,Account:not null } p||
                p.Account.ID!=token.AccountId) continue;
            try
            {
                var color=new Microsoft.Xna.Framework.Color(255,175,75);
                NetMessage.SendData(MessageID.CombatTextString,report.Slot,-1,
                    Terraria.Localization.NetworkText.FromLiteral($"ORIGINS: {report.Applied}"),
                    unchecked((int)color.PackedValue),report.X,report.Y);
                Interlocked.Increment(ref _damageTexts);
            }
            catch(Exception e) { core.Mark(Signal.Fault); Error("texto de daño",e); }
        }
    }
    private void Death(object? sender, GetDataHandlers.KillMeEventArgs args)
    {
        if(args.Handled||RescueDeath(args)) return;
        Count(Signal.Death);
        if (args.Player.Account is { } account && args.PlayerId == args.Player.Index)
        { InvalidateLife(args.Player.Index); _core?.Profiles?.Life(args.Player.Index, account.ID, false); }
    }
    private void Spawn(object? sender, GetDataHandlers.SpawnEventArgs args)
    {
        Count(Signal.Spawn);
        if (args.Player.Account is { } account && args.PlayerId == args.Player.Index && args.RespawnTimer == 0)
            _core?.Profiles?.Life(args.Player.Index, account.ID, true);
    }
    private void Killed(NpcKilledEventArgs args)
    {
        Count(Signal.NpcKilled);
        if(_strike is { } scope && ReferenceEquals(scope.Npc,args.npc)) scope.Killed=true;
    }

    private long SpawnKey(NPC npc)
    {
        lock(_combatGate)
        {
            if(_spawns.TryGetValue(npc.whoAmI,out var prev))
            {
                if(prev.Generation==npc.generation && prev.Type==npc.type) return prev.Spawn;
                _combat.Retire(prev.Spawn);
            }
            long id=checked(++_spawnId);
            _spawns[npc.whoAmI]=(npc.generation,npc.type,id);
            return id;
        }
    }

    // OTAPI invoca este evento antes del método de Terraria. Ejecutar el original exactamente
    // una vez, conservando su retorno y midiendo HP efectivo. No tocar golpes ajenos o cancelados.
    private void EngineStrike(NPC npc,HookEvents.Terraria.NPC.StrikeNPCEventArgs args)
    {
        if(_strike!=null) return;
        var actor=StrikeActor(npc,args);
        var core=_core;
        if(StrikeExtra==null || !args.ContinueExecution || core?.Config is not { } rules || !_worldReady ||
           actor==null || actor.whoAmI<0 || actor.whoAmI>=Host.Players.Length ||
           Host.Players[actor.whoAmI] is not { IsLoggedIn:true, RealPlayer:true, Active:true } player ||
           player.Account==null || !ReferenceEquals(actor,player.TPlayer) || !Living(player) ||
           !Main.ServerSideCharacter || !npc.active || npc.life<=0 || npc.friendly || npc.townNPC ||
           npc.dontTakeDamage || npc.SpawnedFromStatue || npc.realLife>=0 || npc.lifeMax<5 ||
           args.Damage<=0 || args.Damage>5000 || _strike!=null) return;
        double dx=actor.position.X-npc.position.X,dy=actor.position.Y-npc.position.Y;
        if(dx*dx+dy*dy>1600d*1600d || !double.IsFinite(dx+dy)) return;
        var view=core.Profiles?.Inspect(player.Index,Identity(player));
        if(view is not { Error:false,Saved:{ } saved } || !Races.Known(saved.State.Race)) return;
        long spawn=SpawnKey(npc); int before=npc.life,type=npc.type,maxHp=npc.lifeMax,generation=npc.generation; bool boss=npc.boss;
        float impactX=npc.Center.X,impactY=npc.position.Y;
        bool underworld=Underworld(actor), infernal=false;
        bool twin=type is NPCID.Retinazer or NPCID.Spazmatism;
        if(twin)
        {
            var left=Main.npc.Where(n=>n.active&&n.life>0&&n.type==NPCID.Retinazer).Take(2).ToArray();
            var right=Main.npc.Where(n=>n.active&&n.life>0&&n.type==NPCID.Spazmatism).Take(2).ToArray();
            if(left.Length==1&&right.Length==1) _twins.Observe(SpawnKey(left[0]),SpawnKey(right[0]));
            else if(left.Length>1||right.Length>1) _twins.Observe(0,0);
        }
        int extra=StrikeExtra(args);
        var scope=new StrikeScope(npc);
        args.ContinueExecution=false; _strike=scope;
        int lunarDamage=args.Damage;
        bool summon=false;
        HealthLife? necro=null;
        if(rules.Mode=="active"&&CanDamage(player))
        {
            infernal=RacialEffects.InfernalMultiplier(saved.State,underworld)>1;
            lunarDamage=RacialEffects.Damage(saved.State,args.Damage,args.crit,actor.statLife,actor.statLifeMax,CurrentLunarEvent(),underworld);
            if(saved.State.Race=="nigromante" &&
               (necro=HealthFor(view.Value.Session,_lifeEpoch.GetValueOrDefault(view.Value.Session,-1)))!=null)
            {
                long now=Environment.TickCount64;
                int count;
                if(ReferenceEquals(npc,_soulTarget)) { summon=true; count=_soulNativeCount; }
                else
                {
                    var m=Minions(player.Index,view.Value.Session,npc);
                    summon=m.Contact&&m.Count>0;
                    count=m.Count;
                }
                if(summon) lunarDamage=Necromancer.Damage(lunarDamage,Math.Max(count,ArmyLimit(saved.State,necro,now)),necro.Army.Bonus(now));
            }
        }
        try { args.HookReturnValue=args.OriginalMethod(lunarDamage,args.knockBack,args.hitDirection,args.crit,args.fromNet,extra,args.entity); }
        finally { _strike=null; }
        // Transformaciones/reciclado deben descartarse. Las bajas se confirman por el hook NpcKilled.
        if(npc.type!=type || npc.generation!=generation || (!scope.Killed && !npc.active)) return;
        var evidence=new HitEvidence(saved.AccountId,view.Value.Session.Generation,spawn,_combat.NextSequence(),
            before,Math.Max(0,npc.life),true,true,true);
        var hit=_combat.Accept(evidence,type,scope.Killed,boss);
        if(hit is not { } applied) return;
        Interlocked.Increment(ref _validHits);
        if(_lifeEpoch.TryGetValue(view.Value.Session,out var epoch)&&_tokens.GetValueOrDefault(player.Index)==view.Value.Session)
        {
            var report=new DamageReport(player.Index,epoch,npc.whoAmI,generation,args.Damage,lunarDamage,applied.Damage,
                args.crit,infernal,impactX,impactY);
            _damageReports[view.Value.Session]=report;
            if(lunarDamage!=args.Damage)
            {
                _damageSync[npc.whoAmI]=(generation,type);
                _damageText[view.Value.Session]=report;
                Interlocked.Increment(ref _damageBoosted);
            }
        }
        bool complete=!twin||(applied.Kill&&_twins.Kill(spawn));
        bool rewardKill=applied.Kill&&ExperienceEngine.Classify(type,maxHp,boss,complete).Class!=EnemyClass.None;
        if(rewardKill && necro!=null) necro.Army.Credit(Environment.TickCount64,boss,AbilityCatalog.PassiveBonus(saved.State));
        if(rules.Mode=="active" && player.HasPermission("origins.skill") &&
            !view.Value.BloodDue && (saved.State.Race!="vampiro" || saved.State.Blood>0))
        {
            if(Interlocked.Increment(ref _healQueued)<=512)
                _healHits.Enqueue(new(player.Index,view.Value.Session,_lifeEpoch.GetValueOrDefault(view.Value.Session,-1),applied.Damage,rewardKill,boss,Environment.TickCount64,summon));
            else { Interlocked.Decrement(ref _healQueued); Interlocked.Increment(ref _healRejected); }
        }
        if(!applied.Kill) return;
        Interlocked.Increment(ref _validKills);
        if(!rewardKill) return;
        if(core.Profiles?.QueueChange(player.Index,view.Value.Session,current=>RacialSkills.Reward(current,rules,type,boss,maxHp,complete))!=true)
            Interlocked.Increment(ref _rewardRejected);
    }

    // This is an innate environmental trait, not a healing skill. Do not
    // require fury, missing HP, combat activation, PvE or skill permission.
    private static bool CanInfernal(TSPlayer p) =>
        p is { RealPlayer:true,IsLoggedIn:true,Active:true,Account:not null } &&
        Living(p)&&Main.ServerSideCharacter&&!p.IgnoreSSCPackets&&!p.IsBeingDisabled();

    private void InfernalProtectionUpdate(Runtime core)
    {
        if(core.Config?.Mode!="active") return;
        foreach(var pair in _tokens)
        {
            if(Host.Players[pair.Key] is not { } player||!CanInfernal(player)||
                player.Account?.ID!=pair.Value.AccountId||
                core.Profiles?.Inspect(pair.Key,Identity(player)) is not { Error:false,Saved:{ } profile } view||
                view.Session!=pair.Value||profile.State.Race!="demonio")
            { _lavaContacts.TryRemove(pair.Value,out _); continue; }
            ApplyInfernalProtection(player,profile.State);
        }
    }

    private void ApplyInfernalProtection(TSPlayer player,Progress state)
    {
        if(_core?.Config?.Mode!="active"||!CanInfernal(player)) return;
        int buff=RacialPassives.InfernalBuff(state);
        if(buff==0) return;
        if(_tokens.TryGetValue(player.Index,out var token)&&_lifeEpoch.TryGetValue(token,out long epoch))
            _lavaContacts.TryAdd(token,new(player.Index,epoch,false,0));
        SendInfernalBuff(player,buff,false);
    }
    private static void SendInfernalBuff(TSPlayer player,int buff,bool entry)
    {
        var native=player.TPlayer;
        int remaining=0;
        for(int i=0;i<native.buffType.Length;i++)
            if(native.buffType[i]==buff) remaining=Math.Max(remaining,native.buffTime[i]);
        if(!entry&&remaining>RacialPassives.InfernalRefreshTicks) return;
        // Prevent the first contact hit via the normal preemptive buff. On entry,
        // immediately resend the real effect without shortening a longer potion.
        player.SetBuff(buff,Math.Max(remaining,RacialPassives.InfernalDurationTicks));
    }
    private static bool TouchesLava(Player native)
    {
        var pos=native.position;
        if(!RacialPassives.ValidLiquidHitbox(pos.X,pos.Y,native.width,native.height,Main.maxTilesX,Main.maxTilesY)) return false;
        return Collision.LavaCollision(pos,native.width,native.height);
    }
    private void UpdateLavaContacts(Runtime core)
    {
        if(core.Config?.Mode!="active")
        {
            if(!_lavaContacts.IsEmpty) _lavaContacts.Clear();
            return;
        }
        foreach(var pair in _lavaContacts)
        {
            var previous=pair.Value; var token=pair.Key;
            if(!_tokens.TryGetValue(previous.Slot,out var current)||current!=token||
                !_lifeEpoch.TryGetValue(token,out long epoch)||epoch!=previous.Epoch||
                Host.Players[previous.Slot] is not { } player||!CanInfernal(player)||
                player.Account?.ID!=token.AccountId)
            { _lavaContacts.TryRemove(token,out _); continue; }
            bool touching=TouchesLava(player.TPlayer);
            // Native flag is refreshed only while the server's collision detects
            // lava; never clear vanilla gear/other buff immunity on leaving.
            if(touching) player.TPlayer.lavaImmune=true;
            if(touching==previous.Touching) continue;
            var next=previous with { Touching=touching, Entries=previous.Entries+(touching?1:0) };
            if(!_lavaContacts.TryUpdate(token,next,previous)||!touching) continue;
            Interlocked.Increment(ref _lavaEntries);
            SendInfernalBuff(player,BuffID.ObsidianSkin,true);
            Interlocked.Increment(ref _lavaReinforcements);
        }
    }

    // Native protection is attempted BEFORE future hits. The ward never
    // writes HP, sends heal packets, blocks death, or changes equipment.
    private static bool CanNecrotic(TSPlayer p)=>CanInfernal(p)&&
        p.TPlayer.statLife>0&&p.TPlayer.statLife<=p.TPlayer.statLifeMax&&p.TPlayer.statLifeMax<=short.MaxValue;

    private bool TryNativeNecrotic(TSPlayer p,NecroticFallback fallback)
    {
        bool frames=false;
        var method=NecroticNativeMethods[fallback.Stage];
        if(method!=null)
        {
            try
            {
                method.Invoke(p.TPlayer,null);
                frames=p.TPlayer.immuneTime>0||p.TPlayer.hurtCooldowns.Any(t=>t>0);
                if(frames) Interlocked.Increment(ref _necroticNativeFrames);
            }
            catch(Exception e) { Error("esquive nativo "+fallback.Name,e); }
        }
        // The actual client still decides local damage. Send the native
        // event before possible contact, not after HP loss. Its receipt does
        // NOT prove that the unmodified Android client granted immunity.
        NetMessage.SendData(62,p.Index,-1,null,p.Index,(float)fallback.Flag);
        switch(fallback.Stage)
        {
            case 1: Interlocked.Increment(ref _necroticShadow); break;
            case 2: Interlocked.Increment(ref _necroticNinja); break;
            case 3: Interlocked.Increment(ref _necroticBrain); break;
        }
        return frames;
    }

    private void UpdateNecroticProtection(Runtime core,long now)
    {
        var eligible=new HashSet<long>();
        if(core.Config?.Mode=="active")
        foreach(var pair in _tokens)
        {
            var token=pair.Value;
            if(Host.Players[pair.Key] is not { } p||!CanNecrotic(p)||p.Account?.ID!=token.AccountId||
                !_lifeEpoch.TryGetValue(token,out long epoch)||
                core.Profiles?.Inspect(pair.Key,Identity(p)) is not { Error:false,Saved:{ } profile } view||
                view.Session!=token||profile.State.Race!="no_muerto") continue;
            eligible.Add(token.AccountId);
            _necrotic.TryGetValue(token.AccountId,out var prior);
            bool same=prior.Token==token&&prior.Epoch==epoch;
            var window=same?prior.Window:new NecroticWindow(0,prior.Window.Ready);
            var next=window.Advance(now,true,p.TPlayer.statLife,p.TPlayer.statLifeMax,profile.State);
            bool activation=next.Ready!=window.Ready;
            var fallback=same&&window.Until>now?prior.Fallback:NecroticFallback.Start(now);
            if(next.Until<=now)
            {
                _necrotic[token.AccountId]=new(token,epoch,next,default);
                _necroticHits.TryRemove(token,out _);
                continue;
            }
            if(activation)
            {
                // Try holy protection only when no secondary method is in use.
                // Renewing the window must not stack different dodge methods.
                if(fallback.Stage==0) p.SetBuff(NecroticWindow.Buff,next.Ticks(now));
                Interlocked.Increment(ref _necroticActivations);
                p.SendSuccessMessage("Protección necrótica | ventana de esquive durante 30s.");
            }
            if(_necroticHits.TryRemove(token,out var hit)&&hit.Epoch==epoch&&hit.Stage==fallback.Stage)
            {
                fallback=fallback.Failed(now);
                Interlocked.Increment(ref _necroticFallbackHits);
            }
            fallback=fallback.ObserveBuff(now,p.TPlayer.buffType.Contains(NecroticWindow.Buff));
            if(fallback.Due(now))
            {
                bool frames=TryNativeNecrotic(p,fallback);
                fallback=fallback.Sent(now);
                if(!frames) fallback=fallback.Failed(now);
            }
            _necrotic[token.AccountId]=new(token,epoch,next,fallback);
        }
        foreach(var entry in _necrotic)
        {
            if(eligible.Contains(entry.Key)) continue;
            _necroticHits.TryRemove(entry.Value.Token,out _);
            if(entry.Value.Window.Ready<=now) _necrotic.TryRemove(entry.Key,out _);
            else _necrotic[entry.Key]=entry.Value with { Window=entry.Value.Window.Advance(now,false,0,0),Fallback=default };
        }
    }

    private void NecroticDamageSignal(TSPlayer player,Session token,long epoch,long now)
    {
        if(!CanNecrotic(player)||!_necrotic.TryGetValue(token.AccountId,out var state)||
            state.Token!=token||state.Epoch!=epoch||state.Window.Until<=now) return;
        // A validated incoming damage message suggests that this method did
        // not protect the client. Try the next method on a later game update;
        // never undo the current hit or claim a confirmed client dodge.
        _necroticHits[token]=(epoch,state.Fallback.Stage);
    }

    private void ShowNecrotic(TSPlayer player,Session token)
    {
        long now=Environment.TickCount64;
        string state="lista",method="ninguno";
        long ready=0,until=0;
        if(_necrotic.TryGetValue(token.AccountId,out var entry))
        {
            ready=Math.Max(0,entry.Window.Ready-now);
            if(entry.Token==token&&entry.Epoch==_lifeEpoch.GetValueOrDefault(token,-1))
            {
                until=Math.Max(0,entry.Window.Until-now);
                if(until>0) method=entry.Fallback.Name;
            }
        }
        if(_core?.Config?.Mode!="active"||!CanNecrotic(player)) state="pausada";
        else if(until>0) state="activa";
        else if(ready>0) state="enfriamiento";
        player.SendInfoMessage($"Protección necrótica | {state} | restante {(until+999)/1000}s | recarga {(ready+999)/1000}s");
        player.SendInfoMessage($"Método de esquive: {method} | prueba de inmunidad local pendiente del cliente.");
        player.SendInfoMessage($"Pasiva innata: esquive racial al {NecroticWindow.ThresholdPercent}% de vida o menos | 30s + Inteligencia | recarga 15s - Dominio | sin esencia.");
    }

    // The resistance attribute unlocks the single native Endurance buff at
    // 10%. The fractional residual is compensated after proven PvE damage.
    // Do not grant Ironskin or modify equipment, and let existing buffs expire normally.
    private void LunarProtectionUpdate(Runtime core)
    {
        if(core.Config?.Mode!="active") return;
        foreach(var pair in _tokens)
        {
            if(Host.Players[pair.Key] is not { } p||!CanHeal(p)||
                core.Profiles?.Inspect(pair.Key,Identity(p)) is not { Error:false,Saved:{ } profile } view||
                view.Session!=pair.Value||!Races.Known(profile.State.Race)) continue;
            if(RacialPassives.BloodGod(profile.State)) RefreshNativeProtection(p,BuffID.Wrath);
            if(AttributeEngine.Speed(profile.State)>=25) RefreshNativeProtection(p,BuffID.Swiftness);
            if((AttributeEngine.NativeResistance(profile.State)||RacialPassives.BloodGod(profile.State))&&
                _lifeEpoch.TryGetValue(pair.Value,out long epoch)&&HealthFor(pair.Value,epoch) is { } life&&
                (HasNativeEndurance(p.TPlayer)||p.TPlayer.buffType.Contains(0)))
            {
                RefreshNativeProtection(p,BuffID.Endurance);
                // SetBuff sends a vanilla buff packet. Until the next buff list
                // arrives, conservatively assume the short lease was applied.
                System.Threading.Volatile.Write(ref life.NativeEnduranceUntil,Environment.TickCount64+2000);
            }
        }
    }
    private static bool HasNativeEndurance(Player player)=>player.buffType.Contains(BuffID.Endurance);
    private static void RefreshNativeProtection(TSPlayer p,int buff)
    {
        var player=p.TPlayer;
        for(int i=0;i<player.buffType.Length;i++)
            if(player.buffType[i]==buff&&player.buffTime[i]>120) return;
        p.SetBuff(buff,120);
    }

    private void ClearHealth(Session token)
    {
        foreach(var key in _primarySummons.Keys)
            if(key.Token==token) _primarySummons.TryRemove(key,out _);
        _luckySent.TryRemove(token,out _);
        if(_health.TryRemove(token,out var old))
        {
            old.Abilities.Cancel();
            if(old.Sync.Pending!=null) Interlocked.Increment(ref _healUnknown);
        }
        _hpReports.TryRemove(token,out _);
        _hurtEvidence.TryRemove(token,out _);
        _protectionLosses.TryRemove(token,out _);
        _damageReports.TryRemove(token,out _);
        _damageText.TryRemove(token,out _);
        _lavaContacts.TryRemove(token,out _);
        _necroticHits.TryRemove(token,out _);
    }

    // TShock validates packet 117 first. Require a recently reported pre-hit HP,
    // an identifiable nearby hostile entity, and then a post-hit HP loss.
    private void ReportedHurt(object? sender,GetDataHandlers.PlayerDamageEventArgs args)
    {
        var senderPlayer=args.Player;
        if(senderPlayer==null||args.ID>=Host.Players.Length||
            Host.Players[args.ID] is not { } p||!_tokens.TryGetValue(p.Index,out var token)) return;
        Session? attackerToken=null; long attackerEpoch=0; int attackerSlot=-1;
        if(args.PVP)
        {
            int source=args.PlayerDeathReason?._sourcePlayerIndex??-1;
            if(source<0||source>=Host.Players.Length||source==p.Index||
                Host.Players[source] is not { } attacker||!CanDamage(attacker)||!CanDamage(p)||
                !attacker.TPlayer.hostile||!p.TPlayer.hostile||
                (attacker.TPlayer.team!=0&&attacker.TPlayer.team==p.TPlayer.team)||
                (senderPlayer.Index!=source&&senderPlayer.Index!=p.Index)||
                !_tokens.TryGetValue(source,out var at)||!_lifeEpoch.TryGetValue(at,out attackerEpoch)||
                attacker.Account?.ID!=at.AccountId||
                Microsoft.Xna.Framework.Vector2.DistanceSquared(attacker.TPlayer.Center,p.TPlayer.Center)>1600d*1600d) return;
            attackerToken=at; attackerSlot=source;
        }
        else if(senderPlayer.Index!=p.Index) return;
        // A distinct damage message invalidates any unsent earlier compensation.
        _hurtEvidence.TryRemove(token,out _);
        _protectionLosses.TryRemove(token,out _);
        if(args.Handled||args.Damage<=0||args.Damage>5000||
            _core?.Config?.Mode!="active"||!_worldReady||
            p.Account?.ID!=token.AccountId||!_lifeEpoch.TryGetValue(token,out long epoch)||
            (!args.PVP&&!HostileDamageSource(p.TPlayer,args.PlayerDeathReason,args.Damage))) return;
        long now=Environment.TickCount64;
        NecroticDamageSignal(p,token,epoch,now);
        // Ordinary resistance remains unchanged; the necrotic ward does not
        // request any healing, even when a client reports a failed dodge.
        if(!CanHeal(p)||!_hpReports.TryGetValue(token,out var pre)||pre.Epoch!=epoch||
            now-pre.At>1000||pre.Hp!=p.TPlayer.statLife||pre.Max!=p.TPlayer.statLifeMax) return;
        bool endurance=HasNativeEndurance(p.TPlayer)||
            (_health.TryGetValue(token,out var life)&&life.Epoch==epoch&&
                now<System.Threading.Volatile.Read(ref life.NativeEnduranceUntil));
        _hurtEvidence[token]=new(epoch,pre.Hp,pre.Max,args.Damage*(args.Critical?2:1),pre.Serial,now,endurance,attackerToken,attackerEpoch,attackerSlot);
    }

    private static bool HostileDamageSource(Player player,Terraria.DataStructures.PlayerDeathReason? reason,int damage)
    {
        if(reason==null||reason._sourceCustomReason!=null||reason._sourceOtherIndex!=-1||
            reason._sourcePlayerIndex is >=0 and <255) return false;
        // NPC indices are server-known; use expanded collision proximity to allow lag/knockback.
        int index=reason._sourceNPCIndex;
        if(index>=0&&index<Main.maxNPCs)
        {
            var npc=Main.npc[index];
            if(npc is { active:true }&&!npc.friendly&&!npc.townNPC&&npc.damage>0&&damage<=2L*npc.damage&&
                Microsoft.Xna.Framework.Vector2.DistanceSquared(player.Center,npc.Center)<=
                Math.Pow(Math.Max(npc.width,npc.height)*.5+128,2)) return true;
        }
        // Projectile local indices depend on the client. Require a matching
        // nearby hostile server projectile instead of trusting that index.
        if(reason.SourceProjectileType is int type && type>0)
            foreach(var projectile in Main.projectile)
                if(projectile is { active:true }&&projectile.hostile&&!projectile.friendly&&projectile.type==type&&
                    projectile.damage>0&&damage<=2L*projectile.damage&&
                    Microsoft.Xna.Framework.Vector2.DistanceSquared(player.Center,projectile.Center)<=
                    Math.Pow(Math.Max(projectile.width,projectile.height)*.5+192,2)) return true;
        return false;
    }

    // El evento es anterior al procesamiento de TShock: no cuenta como confirmación
    // hasta que el valor coincida con el estado que el servidor finalmente aceptó.
    private void ReportedHp(object? sender, GetDataHandlers.PlayerHPEventArgs args)
    {
        var p=args.Player;
        if(args.Handled||p==null||!p.IsLoggedIn||p.Account==null||args.PlayerId!=p.Index||
            p.IgnoreSSCPackets||args.Current<=0||args.Max<=0||args.Current>args.Max||
            !_tokens.TryGetValue(p.Index,out var token)||token.AccountId!=p.Account.ID||
            !_lifeEpoch.TryGetValue(token,out long epoch)) return;
        var report=new HpReport(epoch,args.Current,args.Max,Environment.TickCount64,Interlocked.Increment(ref _reportSequence));
        _hpReports[token]=report;
        if(_hurtEvidence.TryRemove(token,out var hit)&&hit.Epoch==epoch&&report.Serial>hit.Serial&&
            _core?.Config?.Mode=="active"&&
            DamageProtection.Matches(hit.At,report.At,hit.Before,hit.Max,p.TPlayer.statLife,report.Hp,report.Max,hit.RawLimit))
        {
            int loss=hit.Before-report.Hp;
            _protectionLosses[token]=new(p.Index,epoch,report.Hp,report.Max,loss,report.Serial,report.At,hit.NativeEndurance,hit.Attacker,hit.AttackerEpoch,hit.AttackerSlot);
        }
    }

    private static bool CanHeal(TSPlayer p) => p is { IsLoggedIn:true,RealPlayer:true,Active:true } &&
        p.Account!=null&&Living(p)&&Main.ServerSideCharacter&&
        !p.IgnoreSSCPackets&&!p.IsBeingDisabled()&&p.HasPermission("origins.skill")&&
        (DateTime.UtcNow-p.LastThreat).TotalSeconds>=5 &&
        p.TPlayer.statLife>0&&p.TPlayer.statLife<=p.TPlayer.statLifeMax&&p.TPlayer.statLifeMax<=short.MaxValue;

    private HealthLife? HealthFor(Session token,long epoch)
    {
        if(epoch<0||_lifeEpoch.GetValueOrDefault(token,-1)!=epoch) return null;
        var life=_health.GetOrAdd(token,_=>new(epoch));
        return life.Epoch==epoch?life:null;
    }

    private void SendHeal(TSPlayer p,HealthLife life,HealthSync.Request? request,bool vampireDrain=false,bool protection=false)
    {
        if(request is not { } r) return;
        life.PendingVampireDrain=vampireDrain;
        life.PendingProtection=protection;
        var sync=life.Sync;
        if(!CanHeal(p)||p.TPlayer.statLife!=r.Before||p.TPlayer.statLifeMax!=r.Max)
        { sync.Fail(); Interlocked.Increment(ref _healRejected); return; }
        try
        {
            // Terraria aplica PlayerHealOther al cliente; no escribir statLife a la
            // fuerza, ni enviar un segundo paquete que pueda duplicar el efecto.
            life.SeenReport=Interlocked.Read(ref _reportSequence);
            p.Heal(r.Amount);
            Interlocked.Increment(ref _healSent);
        }
        catch(Exception e)
        { sync.Fail(); Interlocked.Increment(ref _healUnknown); Error("envío HP",e); }
    }

    // Retain confirmed credit when the profile writer refuses admission.
    private void FlushDrain(Runtime core)
    {
        if(_pendingDrain.Count==0) return;
        foreach(var pair in _tokens)
        {
            if(!_pendingDrain.TryGetValue(pair.Value.AccountId,out long total)||total<=0) continue;
            int amount=(int)Math.Min(total,int.MaxValue);
            if(core.Profiles?.QueueChange(pair.Key,pair.Value,current=>EvolutionEngine.CreditVampireDrain(current,amount))!=true) continue;
            if(total==amount) _pendingDrain.Remove(pair.Value.AccountId);
            else _pendingDrain[pair.Value.AccountId]=total-amount;
        }
    }

    private void HealthUpdate(Runtime core)
    {
        var rules=core.Config;
        if(rules?.Mode!="active")
        {
            while(_healHits.TryDequeue(out _)) Interlocked.Decrement(ref _healQueued);
            _hurtEvidence.Clear(); _protectionLosses.Clear();
            // Conservar la cuarentena de solicitudes pendientes; cambiar de modo
            // no debe permitir otro envío incierto dentro de la misma vida.
            foreach(var entry in _health.Values)
            {
                entry.Sync.Pause(); entry.ProtectionFraction=0; entry.Adaptation.Reset();
                if(entry.Sync.Pending!=null) { entry.Sync.Fail(); Interlocked.Increment(ref _healUnknown); }
            }
            return;
        }
        long now=Environment.TickCount64;
        bool day=Main.dayTime;
        var lunar=CurrentLunarEvent();
        // Primero confirmar o caducar envíos anteriores; nunca confirmar solo por
        // haber enviado un paquete. Tras un resultado ambiguo se requiere una lectura válida.
        foreach(var pair in _tokens)
        {
            if(Host.Players[pair.Key] is not { } p||p.Account==null||p.Account.ID!=pair.Value.AccountId) continue;
            var token=pair.Value;
            if(!_lifeEpoch.TryGetValue(token,out long epoch)||
                !_health.TryGetValue(token,out var life)||life.Epoch!=epoch||(life.Sync.Pending==null&&!life.Sync.Blocked)) continue;
            var sync=life.Sync;
            if(sync.Blocked)
            {
                if(CanHeal(p)&&_hpReports.TryGetValue(token,out var fresh)&&fresh.Epoch==epoch&&
                    fresh.Serial>life.SeenReport&&fresh.Hp==p.TPlayer.statLife&&fresh.Max==p.TPlayer.statLifeMax&&
                    sync.Resync(fresh.Hp,fresh.Max)) life.SeenReport=fresh.Serial;
                continue;
            }
            if(!CanHeal(p))
            {
                sync.Pause();
                sync.Fail(); Interlocked.Increment(ref _healUnknown);
                continue;
            }
            if(sync.Pending is { } pending&&_hpReports.TryGetValue(token,out var report)&&
                report.Epoch==epoch&&report.Serial>life.SeenReport&&report.At>=pending.At&&
                p.TPlayer.statLife==report.Hp&&p.TPlayer.statLifeMax==report.Max)
            {
                life.SeenReport=report.Serial;
                var result=sync.Observe(report.Hp,report.Max,report.At);
                if(result==Outcome.Confirmed)
                {
                    Interlocked.Increment(ref _healConfirmed);
                    Interlocked.Add(ref _hpConfirmed,pending.Amount);
                    if(life.PendingProtection)
                    { life.ProtectedHp+=pending.Amount; Interlocked.Add(ref _protectedHp,pending.Amount); }
                    else if(life.PendingVampireDrain) life.DrainHp+=pending.Amount;
                    else life.RecoveryHp+=pending.Amount;
                    life.PendingProtection=false;
                    if(life.PendingVampireDrain)
                    {
                        life.PendingVampireDrain=false;
                        long old=_pendingDrain.GetValueOrDefault(token.AccountId);
                        _pendingDrain[token.AccountId]=old>long.MaxValue-pending.Amount?long.MaxValue:old+pending.Amount;
                    }
                }
                else if(result==Outcome.Unknown)
                {
                    life.Uncertain++;
                    Interlocked.Increment(ref _healUnknown);
                    sync.Resync(report.Hp,report.Max);
                }
            }
            if(sync.Expire(now)) { life.Uncertain++; Interlocked.Increment(ref _healUnknown); }
        }
        // Damage compensation is independent of regeneration and blood,
        // but uses the same single confirmation channel. Never resurrect.
        foreach(var pair in _protectionLosses)
        {
            var token=pair.Key; var loss=pair.Value;
            if(!_protectionLosses.TryRemove(pair)) continue;
            if(now-loss.At>DamageProtection.WindowMs||!_tokens.TryGetValue(loss.Slot,out var current)||current!=token||
                Host.Players[loss.Slot] is not { } p||!CanHeal(p)||p.Account?.ID!=token.AccountId||
                p.TPlayer.statLife!=loss.Hp||p.TPlayer.statLifeMax!=loss.Max||
                !_hpReports.TryGetValue(token,out var report)||report.Serial!=loss.Serial||
                core.Profiles?.Inspect(loss.Slot,Identity(p)) is not { Error:false,Saved:{ } profile } view||
                view.Session!=token||!Races.Known(profile.State.Race)||HealthFor(token,loss.Epoch) is not { } life) continue;
            if(loss.Attacker is { } attacker&&_tokens.GetValueOrDefault(loss.AttackerSlot)==attacker&&
                _lifeEpoch.GetValueOrDefault(attacker,-1)==loss.AttackerEpoch&&
                Host.Players[loss.AttackerSlot] is { } source&&CanDamage(source)&&source.TPlayer.hostile&&p.TPlayer.hostile&&
                (source.TPlayer.team==0||source.TPlayer.team!=p.TPlayer.team))
            {
                if(Interlocked.Increment(ref _healQueued)<=512)
                    _healHits.Enqueue(new(loss.AttackerSlot,attacker,loss.AttackerEpoch,loss.Loss,false,false,now));
                else Interlocked.Decrement(ref _healQueued);
            }
            int adaptation=EvolutionEngine.Humanoid(profile.State)?life.Adaptation.Record(loss.At,AbsoluteSurvival.Gain(profile.State)):0;
            if(life.Sync.Pending!=null||life.Sync.Blocked) continue;
            var bonus=RacialEffects.Protection(profile.State,lunar);
            int amount=DamageProtection.Compensation(loss.Loss,p.TPlayer.statDefense,
                Main.masterMode ? 1 : Main.expertMode ? .75 : .5,bonus,ref life.ProtectionFraction,
                nativeEndurance:loss.NativeEndurance&&(AttributeEngine.NativeResistance(profile.State)||RacialPassives.BloodGod(profile.State)),adaptation:adaptation);
            SendHeal(p,life,life.Sync.Protect(Interlocked.Increment(ref _healthSequence),
                loss.Loss,amount,loss.Hp,loss.Max,now),protection:true);
        }
        // Procesar impactos del motor antes de regeneración periódica. Máximo 128
        // por actualización para no bloquear el hilo del juego.
        int batch=Math.Min(128,_healHits.Count);
        for(int i=0;i<batch&&_healHits.TryDequeue(out var hit);i++)
        {
            Interlocked.Decrement(ref _healQueued);
            if(Host.Players[hit.Slot] is not { } p||!CanHeal(p)||
               core.Profiles?.Inspect(hit.Slot,Identity(p)) is not { Error:false,Saved:{ } profile } view||
               view.Session!=hit.Token||HealthFor(hit.Token,hit.Epoch) is not { } life) continue;
            var sync=life.Sync;
            if(view.BloodDue) { sync.Pause(); continue; }
            int hp=p.TPlayer.statLife,max=p.TPlayer.statLifeMax;
            double rate=RacialPassives.RateExact(profile.State,rules,hp,max,day,sync.Active(now),lunar);
            if(profile.State.Race=="vampiro")
            {
                life.Hits++;
                if(profile.State.Blood>0)
                    sync.AddDrain(hit.Damage,rate,hp,max,RacialPassives.HealingCap(profile.State,rules),hit.At,now);
                continue;
            }
            if(hit.Summon && profile.State.Race=="nigromante") rate=Math.Min(10000,rate+300);
            double fixedExact=hit.Kill?RacialPassives.KillHealExact(profile.State,hit.Boss,day,hp,max):0;
            var request=sync.Hit(Interlocked.Increment(ref _healthSequence),hit.Damage,rate,hp,max,hit.Summon?max:RacialPassives.HitHealingCap(profile.State,rules,hp,max),now);
            if(request==null&&fixedExact>0)
            {
                int fixedHp=GeneticsEngine.Accumulate(ref life.KillFraction,Math.Min(fixedExact,max));
                if(fixedHp>0) request=sync.Fixed(Interlocked.Increment(ref _healthSequence),fixedHp,hp,max,RacialPassives.HealingCap(profile.State,rules),now);
            }
            SendHeal(p,life,request);
        }
        foreach(var pair in _tokens)
        {
            if(Host.Players[pair.Key] is not { } p||!CanHeal(p)||
                core.Profiles?.Inspect(pair.Key,Identity(p)) is not { Error:false,Saved:{ } profile } view||
                view.Session!=pair.Value||HealthFor(pair.Value,_lifeEpoch.GetValueOrDefault(pair.Value,-1)) is not { } life)
            {
                if(_health.TryGetValue(pair.Value,out var paused)) paused.Sync.Pause();
                continue;
            }
            var sync=life.Sync;
            if(view.BloodDue) { sync.Pause(); continue; }
            int cap=RacialPassives.HealingCap(profile.State,rules);
            if(profile.State.Race=="vampiro")
            {
                if(profile.State.Blood<=0) { sync.Pause(); continue; }
                if(sync.WaitingHp>0)
                    SendHeal(p,life,sync.FlushHits(Interlocked.Increment(ref _healthSequence),
                        p.TPlayer.statLife,p.TPlayer.statLifeMax,cap,now),true);
            }
            // Jungle es una zona nativa; no se inventa un bioma del cliente.
            var terms=RacialPassives.RecoveryExact(profile.State,rules,day,p.TPlayer.ZoneJungle,sync.Active(now),lunar);
            if(terms.Hp<=0 && RacialSkills.Resource(profile.State)<=0) sync.Pause();
            if((terms.Hp<=0 || !sync.Capped(now,cap)) && sync.PulseMs(now,RacialPassives.RecoveryIntervalMs(profile.State,terms.Seconds),terms.Hp>0))
            {
                double pulse=RacialPassives.BloodGod(profile.State)?Math.Max(terms.Hp,p.TPlayer.statLifeMax*.1):terms.Hp;
                int amount=GeneticsEngine.Accumulate(ref life.RecoveryFraction,Math.Min(pulse,p.TPlayer.statLifeMax));
                if(amount>0) SendHeal(p,life,sync.Fixed(Interlocked.Increment(ref _healthSequence),amount,
                    p.TPlayer.statLife,p.TPlayer.statLifeMax,RacialPassives.HealingCap(profile.State,rules),now));
            }
        }
    }

    // Nunca ejecutar operaciones de Terraria desde el escritor SQLite.
    private void Submit(TSPlayer player,Session token,Change change,Action<TSPlayer,Receipt>? confirmed,Action? settled=null,long? expectedEpoch=null)
    {
        var profiles=_core?.Profiles;
        if(profiles==null || player.Account==null) { settled?.Invoke(); return; }
        int slot=player.Index;
        long epoch=expectedEpoch??_lifeEpoch.GetValueOrDefault(token,0);
        if(_lifeEpoch.GetValueOrDefault(token,-1)!=epoch) { settled?.Invoke(); return; }
        try
        {
            var task=profiles.ApplyAsync(slot,token,change);
            _=task.ContinueWith(t=>
            {
                if(t.IsFaulted) { _=t.Exception; settled?.Invoke(); return; }
                if(t.IsCanceled || confirmed==null) { settled?.Invoke(); return; }
                var receipt=t.Result;
                _completed.Enqueue(()=>
                {
                    try
                    {
                        if(Host.Players[slot] is not { IsLoggedIn:true, Active:true } current ||
                            !ReferenceEquals(current,player) || current.Account==null ||
                            profiles.Inspect(slot,Identity(current))?.Session!=token ||
                            _lifeEpoch.GetValueOrDefault(token,-1)!=epoch) return;
                        if(receipt.Result==Commit.Saved) confirmed(current,receipt);
                        else current.SendErrorMessage("El cambio no se confirmó. Consulta /perfil.");
                    }
                    finally { settled?.Invoke(); }
                });
            },TaskScheduler.Default);
        }
        catch(InvalidOperationException) { settled?.Invoke(); if(confirmed!=null) player.SendErrorMessage("Perfil ocupado. Intenta nuevamente."); }
    }

    private static Account Identity(TSPlayer p) => new(p.Account.ID, p.Account.Registered ?? "");
    private static bool Living(TSPlayer p) => p.Active && !p.Dead && !p.TPlayer.dead;

    private static string Duration(long ms) => $"{ms/3600000}h {ms/60000%60:00}m {ms/1000%60:00}s";

    private void RaceList(CommandArgs args)
    {
        foreach (var race in Races.All.Values)
            if(!race.Secret || args.Player.HasPermission("origins.race.slime"))
                args.Player.SendInfoMessage($"{race.Id}: {race.Resource} | {race.Description}");
    }

    private void RaceCommand(CommandArgs args)
    {
        var p=args.Player;
        var core=_core;
        var action=args.Parameters.FirstOrDefault()?.ToLowerInvariant();
        if(action==null || (action=="elegir" && args.Parameters.Count==1)) { RaceList(args); return; }
        bool secret=p.HasPermission("origins.race.slime");
        if(action=="info" && args.Parameters.Count==2 && Races.Allowed(Races.Normalize(args.Parameters[1]),secret))
        {
            var spec=Races.All[Races.Normalize(args.Parameters[1])];
            p.SendInfoMessage($"{spec.Name}: {spec.Description} | {spec.Resource} | {spec.SkillName}"); return;
        }
        if(!p.RealPlayer || !p.IsLoggedIn || p.Account==null || core?.Config is not { } rules || core.Profiles==null)
        { p.SendErrorMessage("Inicia sesión."); return; }
        var view=core.Profiles.Inspect(p.Index,Identity(p));
        if(view is not { Error:false,Saved:{ } profile }) { p.SendErrorMessage("Perfil no disponible."); return; }
        var token=view.Value.Session; var now=Environment.TickCount64;
        if(action=="cancelar" && args.Parameters.Count==1)
        { _choices.Cancel(token); p.SendInfoMessage("Elección cancelada."); return; }
        if(action=="elegir" && args.Parameters.Count==2)
        {
            string code=Races.Normalize(args.Parameters[1]);
            if(!Living(p)||!_choices.Select(token,profile,code,secret,now))
            { p.SendErrorMessage("Raza no disponible."); return; }
            p.SendInfoMessage("Usa /raza confirmar en 60 segundos: "+code); return;
        }
        if(action=="confirmar" && args.Parameters.Count==1)
        {
            var code=_choices.Confirm(token,profile,secret,now);
            if(code==null || !Living(p)) { p.SendErrorMessage("No hay elección válida."); return; }
            Submit(p,token,Races.Choose(profile,code,secret,rules),(current,receipt)=>
            {
                ApplyInfernalProtection(current,receipt.Current.State);
                current.SendSuccessMessage("Raza confirmada: "+receipt.Current.State.Race);
            });
            return;
        }
        if(args.Parameters.Count==0) ShowProfile(args);
        else p.SendInfoMessage("Uso: /razas, /raza info <raza>, /raza elegir <raza>, /raza confirmar, /raza cancelar");
    }

    private void ResourceCommand(CommandArgs args) => SkillStatus(args,"recurso",false);
    private void FrenzyCommand(CommandArgs args) => SkillStatus(args,"frenesi",true);
    private void AbilityListCommand(CommandArgs args) => SkillStatus(args,"lista",false);
    private void SkillCommand(CommandArgs args) => SkillStatus(args,"habilidad",false);

    private static bool SkillAllowed(TSPlayer p) => Living(p) && p.HasPermission("origins.skill") &&
        Main.ServerSideCharacter;

    private void SkillStatus(CommandArgs args,string command,bool vampireOnly)
    {
        var p=args.Player; var core=_core;
        if(!p.RealPlayer || !p.IsLoggedIn || p.Account==null || core?.Config is not { } rules || core.Profiles==null)
        { p.SendErrorMessage("Inicia sesión."); return; }
        var view=core.Profiles.Inspect(p.Index,Identity(p));
        if(view is not { Error:false,Saved:{ } profile } || !Races.All.TryGetValue(profile.State.Race,out var race))
        { p.SendErrorMessage("Elige una raza primero."); return; }
        if(vampireOnly && race.Id!="vampiro")
        { p.SendErrorMessage("Frenesí es exclusivo del vampiro."); return; }
        var token=view.Value.Session;
        var life=HealthFor(token,_lifeEpoch.GetValueOrDefault(token,-1));
        if(life==null) { p.SendErrorMessage("Sesión no disponible."); return; }
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds(), monotonic=Environment.TickCount64;
        var status=life.Abilities.Inspect(monotonic);
        string action=command=="frenesi"?"usar":command=="lista"?"lista":
            command=="recurso"?"recurso":args.Parameters.FirstOrDefault()?.ToLowerInvariant()??"recurso";
        if(command!="habilidad" && args.Parameters.Count!=0)
        { p.SendErrorMessage("Usa /habilidad lista, info, usar, aprender o mejorar."); return; }
        if(action=="recurso" && args.Parameters.Count==0)
        {
            if(EvolutionEngine.Humanoid(profile.State))
                p.SendInfoMessage($"Adaptación al daño | {life.Adaptation.Current(monotonic)}% / 50% | +{AbsoluteSurvival.Gain(profile.State)} por golpe | rescate {Math.Min(100,life.Adaptation.Current(monotonic)/10*20)}% | recarga {Math.Max(0,_survivalReady.GetValueOrDefault(token.AccountId)-monotonic+999)/1000}s");
            if(race.Id=="nigromante") ShowArmy(p,profile.State,life,monotonic);
            var innate=AbilityCatalog.All[race.Skill];
            var terms=AbilityCatalog.Terms(profile.State,innate,rules);
            long ready=profile.State.Abilities.GetValueOrDefault(race.Skill,new Skill(1,0)).ReadyUtc;
            p.SendInfoMessage($"{race.SkillName} | {race.Resource} {RacialSkills.Resource(profile.State)}/100 | coste {terms.Cost} | espera {Math.Max(0,ready-now)}s | /habilidad usar");
            if(race.Id=="vampiro")
            {
                BloodStatus(p,view.Value,rules);
                string drainStatus=rules.Mode!="active"?"modo observe":
                    !Main.ServerSideCharacter?"SSC inactivo":!p.HasPermission("origins.skill")?"falta origins.skill":
                    !Living(p)?"sin vida":profile.State.Blood<=0?"sin sangre":
                    view.Value.BloodDue?"guardado pendiente":p.IgnoreSSCPackets?"sincronizando SSC":p.IsBeingDisabled()?"personaje deshabilitado":
                    (DateTime.UtcNow-p.LastThreat).TotalSeconds<5?"pausa de TShock (5 s)":!CanHeal(p)?"revisar HP y máximo":
                    StrikeExtra==null?"adaptador de golpes desconectado":
                    life.Sync.Blocked?"esperando nueva lectura de HP":
                    life.Sync.Pending!=null?"esperando confirmación":p.TPlayer.statLife>=p.TPlayer.statLifeMax?"vida completa":
                    life.Sync.Capped(monotonic,RacialPassives.HealingCap(profile.State,rules))?"límite de HP por segundo":
                    "listo para golpes válidos";
                p.SendInfoMessage("Drenaje | "+drainStatus);
                p.SendInfoMessage($"Último envío de drenaje | espera en servidor {life.Sync.LastDelayMs} ms | fracción {life.Sync.Carry/10000d:F3} HP | por enviar {life.Sync.WaitingHp} HP");
                var recovery=RacialPassives.RecoveryExact(profile.State,rules,Main.dayTime,p.TPlayer.ZoneJungle,life.Sync.Active(monotonic),CurrentLunarEvent());
                double bps=RacialPassives.RateExact(profile.State,rules,p.TPlayer.statLife,Math.Max(1,(int)p.TPlayer.statLifeMax),Main.dayTime,life.Sync.Active(monotonic),CurrentLunarEvent());
                p.SendInfoMessage($"Esta vida | golpes procesados {life.Hits} | HP confirmados por drenaje {life.DrainHp} | regeneración {life.RecoveryHp} | inciertas {life.Uncertain}");
                p.SendInfoMessage($"Tasas teóricas | drenaje {bps/100:F2}% | regeneración "+(recovery.Hp>0?$"{recovery.Hp:F2} HP cada {RacialPassives.RecoveryIntervalMs(profile.State,recovery.Seconds)/1000d:F3}s":"inactiva"));
            }
            p.SendInfoMessage("Consulta /habilidades o /habilidad lista.");
            return;
        }
        if(action=="lista" && args.Parameters.Count<2)
        {
            foreach(var item in AbilityCatalog.ForRace(race.Id))
                DescribeSkill(p,profile.State,item,rules,now,status,monotonic);
            if(race.Id=="nigromante") ShowArmy(p,profile.State,life,monotonic);
            if(race.Id=="no_muerto") ShowNecrotic(p,token);
            if(race.Id=="vampiro") p.SendInfoMessage($"dios_sangre: Soberanía Carmesí | pasiva nivel 100 | {(RacialPassives.BloodGod(profile.State)?"desbloqueada":"bloqueada")} | Ira nativa, daño PvE x2, resistencia +50 pp, absorción 100%, regeneración mínima 10% HP/s día y noche con sangre.");
            return;
        }
        string code=command=="frenesi"|| (action=="usar"&&args.Parameters.Count==1)
            ?race.Skill:args.Parameters.Count==2?Races.Normalize(args.Parameters[1]):"";
        if(race.Id=="no_muerto"&&code=="proteccion_necrotica")
        {
            if(action=="info") ShowNecrotic(p,token);
            else p.SendInfoMessage("Protección necrótica es una pasiva innata; no se usa, aprende ni mejora por comando.");
            return;
        }
        if(!AbilityCatalog.All.TryGetValue(code,out var spec)||spec.Race!=race.Id||
            action is not ("info" or "usar" or "aprender" or "mejorar"))
        { p.SendErrorMessage("Habilidad no disponible. Usa /habilidad lista, info <id>, usar <id>, aprender <id> o mejorar <id>."); return; }
        if(action=="info")
        { DescribeSkill(p,profile.State,spec,rules,now,status,monotonic); return; }
        if(view.Value.BloodDue) { p.SendErrorMessage("Guardando consumo de sangre. Intenta nuevamente."); return; }
        if(!SkillAllowed(p))
        { p.SendErrorMessage("Habilidad requiere origins.skill, SSC, vida."); return; }
        if((DateTime.UtcNow-p.LastThreat).TotalSeconds<5)
        { p.SendErrorMessage("TShock bloquea temporalmente habilidades."); return; }
        if(action is "aprender" or "mejorar")
        {
            if(status.Active!=null||status.Pending!=null)
            { p.SendErrorMessage("Hay una habilidad activa o pendiente."); return; }
            var (training,why)=AbilityCatalog.Train(profile,spec,Living(p),action=="aprender");
            if(training==null) { p.SendErrorMessage(why); return; }
            Submit(p,token,training,(current,receipt)=>
                current.SendSuccessMessage($"Habilidad entrenada: {spec.Id} | rango {AbilityCatalog.Rank(receipt.Current.State,spec)} | puntos {receipt.Current.State.FreePoints}"),expectedEpoch:life.Epoch);
            return;
        }
        var (change,reason)=AbilityCatalog.Activate(profile,spec,rules,now,Living(p));
        if(change==null) { p.SendErrorMessage(reason); return; }
        var termsUse=AbilityCatalog.Terms(profile.State,spec,rules);
        if(!life.Abilities.TryBegin(spec.Id,monotonic))
        { p.SendErrorMessage("Hay una habilidad activa o pendiente; no se acumulan."); return; }
        Submit(p,token,change,(current,receipt)=>
        {
            if(!SkillAllowed(current) || (spec.Kind==AbilityKind.Transformacion&&_core?.Config?.Mode!="active"))
            { current.SendErrorMessage("Estado cambiado; gasto confirmado, efecto cancelado."); return; }
            if((DateTime.UtcNow-current.LastThreat).TotalSeconds<5)
            { current.SendErrorMessage("Gasto confirmado; efecto bloqueado temporalmente por TShock."); return; }
            long start=Environment.TickCount64;
            if(!life.Abilities.Complete(spec.Id,start,termsUse.Duration)) return;
            current.SetBuff(spec.Buff,checked(termsUse.Duration*60));
            if(spec.ExtraBuff>0&&spec.ExtraBuff!=spec.Buff)
                current.SetBuff(spec.ExtraBuff,checked(termsUse.Duration*60));
            if(spec.Kind==AbilityKind.Activa&&rules.Mode=="active" && _core?.Config?.Mode=="active")
            {
                life.Sync.Activate(start,termsUse.Duration);
                int copy=RacialPassives.Adaptation(receipt.Current.State);
                if(copy>0&&copy!=spec.Buff) current.SetBuff(copy,Math.Min(10,termsUse.Duration)*60);
            }
            Interlocked.Increment(ref _buffs);
            current.SendSuccessMessage($"Habilidad enviada: {spec.Name} | {race.Resource} {RacialSkills.Resource(receipt.Current.State)}/100");
        },()=>life.Abilities.Abandon(spec.Id),life.Epoch);
    }

    private static void DescribeSkill(TSPlayer p,Progress progress,AbilitySpec spec,Rules rules,long now,
        (string? Active,string? Pending,long Until) status,long monotonic)
    {
        var terms=AbilityCatalog.Terms(progress,spec,rules);
        int rank=AbilityCatalog.Rank(progress,spec);
        var state=AbilityCatalog.State(progress,spec,rules,now,SkillAllowed(p),status.Active,status.Pending);
        long ready=progress.Abilities.GetValueOrDefault(spec.Id).ReadyUtc;
        string remaining=spec.Id==status.Active?$" | activa {(Math.Max(0,status.Until-monotonic)+999)/1000}s":"";
        p.SendInfoMessage($"{spec.Id}: {spec.Name} | {spec.Kind} | rango {rank}/{spec.MaxRank} | {state}{remaining}");
        p.SendInfoMessage($"Coste {terms.Cost} | duración {terms.Duration}s | cooldown {terms.Cooldown}s | espera {Math.Max(0,ready-now)}s | nivel {spec.LevelFor(1)} | stacks {spec.MaxStacks} | {spec.Trigger}");
        if(rank<spec.MaxRank)
            p.SendInfoMessage($"Siguiente rango: nivel {spec.LevelFor(rank+1)}, 1 punto | /habilidad {(rank==0?"aprender":"mejorar")} {spec.Id}");
    }

    private ProfileView? ProgressView(TSPlayer p)
    {
        var core=_core;
        if(!p.RealPlayer||!p.IsLoggedIn||p.Account==null||core?.Config==null)
        { p.SendErrorMessage("Inicia sesión."); return null; }
        var view=core.Profiles?.Inspect(p.Index,Identity(p));
        if(view is not { Error:false,Saved:{ } profile }||!Races.Known(profile.State.Race))
        { p.SendErrorMessage("Elige una raza primero o espera que cargue el perfil."); return null; }
        return view;
    }

    private static bool CanProgress(TSPlayer p)=>Living(p)&&Main.ServerSideCharacter;

    private static void ShowXp(TSPlayer p,Progress state)
    {
        ShowAscension(p,state);
        var e=state.Evolution;
        string next=state.Level>=ExperienceEngine.MaxLevel?"nivel máximo":$"faltan {ExperienceEngine.Remaining(state)} XP";
        p.SendInfoMessage($"Nivel {state.Level}/{ExperienceEngine.MaxLevel} | XP {state.Xp} | {next} | rango {EvolutionEngine.Rank(state.Level)}");
        p.SendInfoMessage($"Evolución {EvolutionEngine.RacialHierarchy(state)??EvolutionEngine.Name(state)} | bajas {e.Kills} | élites {e.Elites} | jefes {e.Bosses} | minijefes {e.Minibosses}");
    }

    private void GeneticsCommand(CommandArgs args)
    {
        var view=ProgressView(args.Player);
        if(view?.Saved is not { } profile) return;
        var state=profile.State;
        if(!Races.Known(state.Race)) { args.Player.SendInfoMessage("Elige una raza primero."); return; }
        var quality=(GeneticQuality)state.Evolution.GeneticQuality;
        args.Player.SendInfoMessage($"Genética {GeneticsEngine.Name(quality)} | multiplicador x{GeneticsEngine.BasisPoints(quality)/10000d:F2} | rasgo {GeneticsEngine.Trait(state.Race)}");
    }

    private void AttributeCommand(CommandArgs args)=>AttributesFor(args.Player,args.Parameters);
    private void AttributesFor(TSPlayer p,IReadOnlyList<string> parameters)
    {
        var view=ProgressView(p);
        if(view?.Saved is not { } profile) return;
        var state=profile.State;
        if(parameters.Count==1&&Races.Normalize(parameters[0])=="pesca")
        {
            var unlocked=LuckEngine.NativeBonuses(state,true);
            bool eligible=_core is { } currentCore&&NativeLuckEligible(currentCore,p,out _);
            bool rod=p.TPlayer.HeldItem.fishingPole>0;
            p.SendInfoMessage($"Pesca ORIGINS | {(eligible?"activa":"pausada")} | {(rod?"caña seleccionada":"selecciona una caña")}");
            double points=AttributeEngine.Effective(state,"suerte");
            p.SendInfoMessage($"Cada apertura | extra {LuckEngine.ChestChance(points):P1} | raro entre extras {LuckEngine.RareChance(points):P1}");
            p.SendInfoMessage("Con caña: Lucky +0.2 desde 40 y +0.3 desde 100 efectivos. Persiste al guardar la caña.");
            p.SendInfoMessage($"Lucky (base +0.1 suerte nativa): {(unlocked.Lucky?"desbloqueado":"2 puntos efectivos")} | Pesca (+15 poder): {(unlocked.Fishing?"desbloqueado":"5 puntos efectivos")}");
            p.SendInfoMessage($"Sónar: {(unlocked.Sonar?"desbloqueado":"10 puntos efectivos")} | Cajas: {(unlocked.Crate?"desbloqueado":"20 puntos efectivos")}");
            p.SendInfoMessage("Los efectos de pesca requieren caña seleccionada y espacio para buffs. No atraviesan restricciones de bioma, cebo ni progresión.");
            return;
        }
        if(parameters.Count==1&&Races.Normalize(parameters[0]) is "dano" or "daño")
        {
            bool enabled=_core?.Config?.Mode=="active"&&CanDamage(p)&&StrikeExtra!=null;
            bool infernal=RacialEffects.InfernalMultiplier(state,Underworld(p.TPlayer))>1;
            p.SendInfoMessage($"Daño ORIGINS | {(enabled?"activo":"pausado")} | Fuerza {AttributeEngine.Points(state,"fuerza")}/{AttributeEngine.MaxPoints} | +{AttributeEngine.DamagePercent(state,false):F3}%");
            if(state.Race=="demonio") p.SendInfoMessage($"Dominio infernal | {(enabled&&infernal?"activo x1.25":"inactivo")}.");
            if(_damageReports.TryGetValue(view.Value.Session,out var hit)&&_lifeEpoch.GetValueOrDefault(view.Value.Session,-1)==hit.Epoch)
                p.SendInfoMessage($"Último golpe | base {hit.Raw} | enviado {hit.Scaled} | HP efectivo {hit.Applied} | crítico {(hit.Critical?"sí":"no")} | dominio {(hit.Infernal?"sí":"no")}");
            else p.SendInfoMessage("Último golpe | sin golpes PvE validados en esta vida.");
            return;
        }
        if(parameters.Count==0||(parameters.Count==1&&parameters[0]=="lista"))
        {
            p.SendInfoMessage($"Atributos | libres {state.FreePoints} | afinidad {AttributeEngine.Affinity(state.Race)}");
            foreach(var stat in AttributeEngine.All)
                p.SendInfoMessage($"{stat}: {AttributeEngine.Points(state,stat)}/{AttributeEngine.MaxPoints} | efectivos {AttributeEngine.Effective(state,stat):F3}");
            var luck=LuckEngine.Terms(state,p.TPlayer.luck);
            p.SendInfoMessage($"Suerte ORIGINS +{LuckEngine.Bonus(state):F2} | nativa efectiva {luck.Native:F2} | oportunidades extra {luck.Extra:F2} | XP +{AttributeEngine.Effective(state,"suerte")*.5:F2}%");
            p.SendInfoMessage("Bonos nativos de suerte y pesca: /atributos pesca.");
            p.SendInfoMessage($"Vitalidad | curación x{AttributeEngine.HealingFactor(state):F3} | frecuencia x{AttributeEngine.RecoveryFrequency(state):F2} | pulso base +{AttributeEngine.VitalPulse(state):F2} HP/5s");
            var protection=RacialEffects.Protection(state,CurrentLunarEvent());
            p.SendInfoMessage($"Daño +{AttributeEngine.DamagePercent(state,false):F3}% | crítico +{AttributeEngine.DamagePercent(state,true):F3}% | absorción +{AttributeEngine.DrainBps(state)/100:F3} pp");
            p.SendInfoMessage($"Defensa racial +{protection.DefenseFlat:F3} | reducción {protection.Resistance:F3}% | velocidad +{AttributeEngine.Speed(state):F3}%");
            p.SendInfoMessage($"Resistencia (atributo) {AttributeEngine.Resistance(state):F3}% | efecto nativo 10% {(AttributeEngine.NativeResistance(state)?"desbloqueado":"a partir del 10%")}.");
            p.SendInfoMessage("Protección: Endurance nativo al umbral; compensa solo la reducción restante de daño no letal validado. Sin alterar escudo vanilla.");
            if(_health.TryGetValue(view.Value.Session,out var health))
                p.SendInfoMessage($"HP protegidos confirmados esta vida: {health.ProtectedHp}");
            if(state.Race=="demonio") p.SendInfoMessage($"Dominio infernal | {(_core?.Config?.Mode=="active"&&CanDamage(p)&&Underworld(p.TPlayer)?"activo x1.25":"inactivo")} | +25% solo en Inframundo.");
            p.SendInfoMessage("Usa /atributos asignar <atributo> <cantidad> o /atributos dano|pesca. Gasto permanente de puntos libres.");
            return;
        }
        if(parameters.Count!=3||parameters[0]!="asignar"||!int.TryParse(parameters[2],out int amount))
        { p.SendErrorMessage("Uso: /atributos lista, /atributos dano, /atributos pesca o /atributos asignar <atributo> <cantidad>.");return; }
        if(!CanProgress(p)||!p.HasPermission("origins.skill")||view.Value.BloodDue)
        { p.SendErrorMessage("Asignación requiere vida, SSC, origins.skill y perfil al día.");return; }
        string id=Races.Normalize(parameters[1]);
        var (change,reason)=AttributeEngine.Assign(profile,id,amount,Living(p));
        if(change==null) { p.SendErrorMessage(reason);return; }
        Submit(p,view.Value.Session,change,(current,receipt)=>current.SendSuccessMessage($"Atributo asignado: {id} | {AttributeEngine.Points(receipt.Current.State,id)} | libres {receipt.Current.State.FreePoints}"),
            expectedEpoch:_lifeEpoch.GetValueOrDefault(view.Value.Session,-1));
    }

    private void VampireCommand(CommandArgs args)=>VampireFor(args.Player,args.Parameters);
    private void VampireFor(TSPlayer p,IReadOnlyList<string> parameters)
    {
        var view=ProgressView(p);
        if(view?.Saved is not { } profile) return;
        var state=profile.State;
        if(state.Race!="vampiro") { p.SendErrorMessage("Solo vampiros.");return; }
        if(parameters.Count==0||(parameters.Count==1&&parameters[0]=="lista"))
        {
            p.SendInfoMessage("Especialización: "+VampirePaths.Name(VampirePaths.Current(state)));
            p.SendInfoMessage("Berserker: hasta +25% daño según vida perdida | Noble: +10% daño y regeneración, +8 defensa, +10 pp resistencia | Sanguíneo: +2 pp absorción, +20% regeneración.");
            p.SendInfoMessage($"Primordial: {(VampirePaths.Primordial(state)?"Desbloqueado":VampirePaths.Eligible(state)?"Disponible":"Bloqueado")} | HP absorbidos {state.Evolution.AbsorbedHp}/100000 | lunas de sangre {state.Evolution.BloodMoons}/30");
            p.SendInfoMessage("Elección permanente: /especializacion confirmar berserker|noble|sanguineo. Secreto: /especializacion primordial confirmar.");
            return;
        }
        if(!CanProgress(p)||!p.HasPermission("origins.skill")||view.Value.BloodDue)
        { p.SendErrorMessage("Requiere vida, SSC, origins.skill y perfil al día.");return; }
        bool primordial=parameters.Count==2&&parameters[0]=="primordial"&&parameters[1]=="confirmar";
        bool choose=parameters.Count==2&&parameters[0]=="confirmar";
        if(!primordial&&!choose) { p.SendErrorMessage("Consulta /especializacion lista.");return; }
        var (change,reason)=primordial?VampirePaths.Unlock(profile,Living(p)):VampirePaths.Choose(profile,VampirePaths.Parse(parameters[1]),Living(p));
        if(change==null) { p.SendErrorMessage(reason);return; }
        Submit(p,view.Value.Session,change,(current,receipt)=>current.SendSuccessMessage(primordial?"Vampiro Primordial desbloqueado.":"Especialización confirmada: "+VampirePaths.Name(VampirePaths.Current(receipt.Current.State))),
            expectedEpoch:_lifeEpoch.GetValueOrDefault(view.Value.Session,-1));
    }

    private void XpCommand(CommandArgs args)
    {
        var view=ProgressView(args.Player);
        if(view?.Saved is { } profile) ShowXp(args.Player,profile.State);
    }

    private static void ShowAscension(TSPlayer p,Progress state)
    {
        if(!EvolutionEngine.Humanoid(state)) return;
        p.SendSuccessMessage("Humanoid | +50% XP base y +1 punto adicional por nivel. Conservas tu rama.");
        p.SendInfoMessage("Supervivencia absoluta | personaje clásico | cada 10% de adaptación da 20% de probabilidad de rescate. Consume la adaptación.");
        p.SendInfoMessage("Adaptación al daño | +2 a 5 puntos por impacto hasta 50%. Tras 10 s sin golpes pierde 2 puntos cada 2 s. Consulta /recurso.");
        p.SendInfoMessage("Adaptación | daño +35% y +0,5% por punto de Adaptabilidad hasta +75% en total.");
        p.SendInfoMessage("Resiliencia superior | con Determinación recuperas 10% del daño, 50% a media vida y 80% al 25% de vida o menos. Valores base.");
    }

    private void EvolutionCommand(CommandArgs args)
    {
        var p=args.Player;var view=ProgressView(p);
        if(view?.Saved is not { } profile) return;
        var state=profile.State;var token=view.Value.Session;
        var action=args.Parameters.FirstOrDefault()?.ToLowerInvariant()??"lista";
        var now=Environment.TickCount64;
        if(action=="primordial"&&state.Race=="vampiro") { VampireFor(p,args.Parameters);return; }
        if(action=="lista"&&args.Parameters.Count<=1)
        {
            ShowXp(p,state);
            if(state.Race=="vampiro")
            {
                p.SendInfoMessage("Jerarquía racial: "+EvolutionEngine.RacialHierarchy(state));
                p.SendInfoMessage("Especialización: "+VampirePaths.Name(VampirePaths.Current(state))+" | /especializacion lista");
                p.SendInfoMessage($"Vampiro Primordial: {(VampirePaths.Primordial(state)?"Desbloqueado":VampirePaths.Eligible(state)?"Disponible":"Bloqueado")}");
                return;
            }
            foreach(var branch in EvolutionEngine.ForRace(state.Race))
            {
                if(branch.Secret && !EvolutionEngine.Eligible(state,branch) && EvolutionEngine.Current(state)!=branch) continue;
                string status=EvolutionEngine.Current(state)==branch?"Elegida":EvolutionEngine.Eligible(state,branch)?"Disponible":"Bloqueada";
                p.SendInfoMessage($"{branch.Id} | {status} | nivel {branch.Level} | bajas {branch.Kills} | élites {branch.Elites} | jefes {branch.Bosses} | {branch.Focus}");
            }
            p.SendInfoMessage("Usa /evolucion elegir <id> y /evolucion confirmar. Elección permanente.");
            return;
        }
        if(action=="cancelar"&&args.Parameters.Count==1)
        { _evolutions.Cancel(token);p.SendInfoMessage("Evolución cancelada.");return; }
        if(!CanProgress(p)||view.Value.BloodDue)
        { p.SendErrorMessage("Evolución requiere vida, SSC y perfil al día.");return; }
        if(action=="elegir"&&args.Parameters.Count==2)
        {
            if(!EvolutionEngine.All.TryGetValue(Races.Normalize(args.Parameters[1]),out var branch)||!_evolutions.Select(token,profile,branch,now))
            { p.SendErrorMessage("Evolución no disponible.");return; }
            p.SendInfoMessage("Usa /evolucion confirmar en 60 segundos: "+branch.Id);return;
        }
        if(action=="confirmar"&&args.Parameters.Count==1)
        {
            var branch=_evolutions.Confirm(token,profile,now);
            if(branch==null) { p.SendErrorMessage("No hay evolución válida.");return; }
            var (change,reason)=EvolutionEngine.Choose(profile,branch,Living(p));
            if(change==null) { p.SendErrorMessage(reason);return; }
            Submit(p,token,change,(current,receipt)=>current.SendSuccessMessage("Evolución confirmada: "+EvolutionEngine.Name(receipt.Current.State)),
                expectedEpoch:_lifeEpoch.GetValueOrDefault(token,-1));return;
        }
        p.SendInfoMessage("Uso: /evolucion lista, elegir <id>, confirmar, cancelar.");
    }

    private void MissionCommand(CommandArgs args)
    {
        var p=args.Player;var view=ProgressView(p);
        if(view?.Saved is not { } profile||_core?.Config is not { } rules) return;
        if(args.Parameters.Count==0)
        {
            foreach(var mission in EvolutionEngine.Missions)
            {
                var e=profile.State.Evolution;
                string status=(e.Missions&mission.Bit)!=0?"Reclamada":mission.Count(e)>=mission.Required?"Disponible":"Incompleta";
                p.SendInfoMessage($"{mission.Id}: {mission.Name} | {mission.Count(e)}/{mission.Required} | {mission.Xp} XP base | {status}");
            }
            p.SendInfoMessage("Usa /misiones reclamar <id>.");return;
        }
        if(args.Parameters.Count!=2||args.Parameters[0].ToLowerInvariant()!="reclamar")
        { p.SendErrorMessage("Uso: /misiones reclamar <id>.");return; }
        var selected=EvolutionEngine.Missions.FirstOrDefault(m=>m.Id==Races.Normalize(args.Parameters[1]));
        if(selected==null||!CanProgress(p)||view.Value.BloodDue)
        { p.SendErrorMessage("Misión no disponible.");return; }
        var (change,reason)=EvolutionEngine.Claim(profile,selected,rules,Living(p));
        if(change==null) { p.SendErrorMessage(reason);return; }
        var token=view.Value.Session;
        long gained=change.Next.Xp-profile.State.Xp;
        Submit(p,token,change,(current,receipt)=>current.SendSuccessMessage($"Misión reclamada: {selected.Id} | +{gained} XP"),
            expectedEpoch:_lifeEpoch.GetValueOrDefault(token,-1));
    }

    private void BloodStatus(TSPlayer p,ProfileView view,Rules rules)
    {
        if(view.Saved is not { } profile || profile.State.Race!="vampiro") return;
        string stage=RacialPassives.Stage(profile.State,rules);
        string clock=rules.Mode!="active" ? "pausado (observación)" : !Living(p) ? "pausado (sin vida)" :
            view.BloodDue ? "guardando" : $"próximo consumo en {view.SecondsToDecay}s";
        p.SendInfoMessage($"Sangre {profile.State.Blood}/100 | etapa {stage} | {clock}{(profile.State.Blood==0?" | drenaje suspendido":"")}");
        var lunar=LunarHeritage.Calculate(profile.State.Evolution.LunarNights,LunarEvent.None);
        p.SendInfoMessage($"Herencia Lunar | {profile.State.Evolution.LunarNights} noches | daño +{lunar.Damage:F2}% | absorción +{lunar.DrainBps/100:F3} pp | regeneración x{lunar.Regeneration:F3}");
        p.SendInfoMessage($"Calendario | mundo {(Main.dayTime?"día":"noche")} | anocheceres con sesión vampira conectada | lunas de sangre completas {profile.State.Evolution.BloodMoons}");
        p.SendInfoMessage($"Defensa teórica +{lunar.DefenseFlat:F3} | resistencia teórica {lunar.Resistance:F3}% | cupo {RacialPassives.HealingCap(profile.State,rules)} HP/s | protección racial progresiva en PvE no letal; Resistencia nativa al 10%.");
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
        p.SendInfoMessage($"Etapa {state.Stage} | Puntos libres {state.FreePoints} | Atributos {AttributeEngine.DisplayTotal(state)} | Habilidades {state.Abilities.Count}");
        if (state.Race != "sin_elegir")
            {
            p.SendInfoMessage($"Sangre {state.Blood} | Determinación {state.Determination}");
            if(Races.All.TryGetValue(state.Race,out var spec))
                p.SendInfoMessage($"{spec.Resource}: {RacialSkills.Resource(state)}/100 | {spec.SkillName}");
            if(state.Race=="vampiro" && core.Config is { } rules) BloodStatus(p,view,rules);
            ShowAscension(p,state);
            if(state.Race=="nigromante" && HealthFor(view.Session,_lifeEpoch.GetValueOrDefault(view.Session,-1)) is { } armyLife)
                ShowArmy(p,state,armyLife,Environment.TickCount64);
            if(state.Race=="no_muerto") ShowNecrotic(p,view.Session);
            if(state.Race=="demonio") p.SendInfoMessage($"Pasiva infernal | lava, bloques calientes y En llamas | {(core.Config?.Mode=="active"&&CanInfernal(p)?"Piel de obsidiana automática":"pausada")}");
            if(state.Race=="demonio")
            {
                p.SendInfoMessage($"Dominio infernal | +25% daño en Inframundo | {(core.Config?.Mode=="active"&&CanDamage(p)&&Underworld(p.TPlayer)?"activo":"inactivo")}.");
                if(core.Config?.Mode=="active"&&CanInfernal(p)&&_lavaContacts.TryGetValue(view.Session,out var lava))
                    p.SendInfoMessage($"Contacto con lava | {(lava.Touching?"detectado; inmunidad reforzada":"sin contacto")} | entradas {lava.Entries}");
                else p.SendInfoMessage("Contacto con lava | detección pausada");
            }
            ShowXp(p,state);
            if(state.Race=="slime") p.SendInfoMessage($"Absorciones registradas: {state.Attributes.Where(x=>x.Key.StartsWith("abs_",StringComparison.Ordinal)).Sum(x=>(long)x.Value)}");
        }
        p.SendInfoMessage($"Visitas {profile.Visits} | Conectado {Duration(view.Connected)} | Con vida {Duration(view.Alive)}");
    }

    private void OwnerCommand(CommandArgs args)=>OwnerFor(args.Player,args.Parameters);

    private static bool IsOwner(TSPlayer p)
    {
        if(p is not { RealPlayer:true,IsLoggedIn:true,Active:true,Account:not null } ||
            p.Account.ID<=0 || !OwnerOperations.Allowed(true,true,true,p.Group?.Name,p.Account.Group)) return false;
        try
        {
            var saved=Host.UserAccounts.GetUserAccountByID(p.Account.ID);
            return saved!=null&&saved.ID==p.Account.ID&&saved.Registered==p.Account.Registered&&
                OwnerOperations.Allowed(true,true,true,p.Group?.Name,saved.Group);
        }
        catch(Exception e) { Error("autorización owner",e);return false; }
    }

    private void OwnerFor(TSPlayer caller,IReadOnlyList<string> args)
    {
        // Only the TShock server singleton may bypass player authentication.
        bool console=ReferenceEquals(caller,TSPlayer.Server);
        if(!console&&!IsOwner(caller)) { caller.SendErrorMessage("Solo grupo owner o consola del servidor.");return; }
        var core=_core;
        if(core?.Config is not { } rules||core.Profiles is not { } profiles)
        { caller.SendErrorMessage("ORIGINS suspendido.");return; }
        Account issuer=default;
        Session token=default;
        if(!console)
        {
            issuer=Identity(caller);
            if(profiles.Inspect(caller.Index,issuer) is not { Error:false,Saved:not null } session)
            { caller.SendErrorMessage("Sesión owner no disponible.");return; }
            token=session.Session;
        }
        string actor=console?"console":issuer.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var action=args.FirstOrDefault()?.ToLowerInvariant();
        if(action is null or "ayuda")
        {
            caller.SendInfoMessage("/originsowner calidad <cuenta> inferior|comun|superior|noble|ancestral|primordial|divina");
            caller.SendInfoMessage("/originsowner modo active|observe (global y persistente)");
            caller.SendInfoMessage("/originsowner perfil <cuenta> | xp <cuenta> <cantidad> | puntos <cuenta> <cantidad>");
            caller.SendInfoMessage("/originsowner recurso <cuenta> <0..100> | noches <cuenta> <cantidad> (vampiro). Cuentas conectadas.");
            return;
        }
        if(action=="modo")
        {
            if(args.Count!=2||args[1] is not ("active" or "observe"))
            { caller.SendErrorMessage("Uso: /originsowner modo active|observe");return; }
            try
            {
                core.SetMode(args[1]);
                Info($"OWNER actor={actor} modo={args[1]} anterior={rules.Mode}");
                caller.SendSuccessMessage("OWNER modo guardado: "+args[1]);
            }
            catch(Exception e)
            {
                core.Mark(Signal.Fault);
                Error("cambio de modo",e);
                caller.SendErrorMessage("No se pudo guardar el modo. Revisa la configuración y los permisos de escritura.");
            }
            return;
        }
        if(action is not ("perfil" or "xp" or "puntos" or "recurso" or "noches" or "calidad")||args.Count!=(action=="perfil"?2:3))
        { caller.SendErrorMessage("Uso: /originsowner ayuda.");return; }
        var matches=Host.Players.Where(x=>x is { RealPlayer:true,IsLoggedIn:true,Active:true,Account:not null }&&
            string.Equals(x.Account.Name,args[1],StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(matches.Length!=1) { caller.SendErrorMessage("Cuenta conectada no encontrada o ambigua.");return; }
        var target=matches[0];
        if(profiles.Inspect(target.Index,Identity(target)) is not { Error:false,Saved:{ } profile } view)
        { caller.SendErrorMessage("Perfil objetivo no disponible.");return; }
        var state=profile.State;
        if(action=="perfil")
        {
            Info($"OWNER actor={actor} objetivo={profile.AccountId} acción=perfil");
            caller.SendInfoMessage($"OWNER perfil | {state.Race} | calidad {GeneticsEngine.Name((GeneticQuality)state.Evolution.GeneticQuality)} | nivel {state.Level} | XP {state.Xp} | libres {state.FreePoints} | recurso {RacialSkills.Resource(state)} | noches {state.Evolution.LunarNights}");
            return;
        }
        if(rules.Mode!="active"||view.BloodDue)
        { caller.SendErrorMessage("Requiere modo active y perfil al día.");return; }
        int amount;
        if(action=="calidad")
        {
            amount=Races.Normalize(args[2]) switch { "inferior"=>0,"comun"=>1,"superior"=>2,"noble"=>3,"ancestral"=>4,"primordial"=>5,"divina"=>6,_=>-1 };
            if(amount<0) { caller.SendErrorMessage("Calidad inválida. Consulta /originsowner ayuda.");return; }
        }
        else if(!int.TryParse(args[2],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out amount))
        { caller.SendErrorMessage("Cantidad inválida.");return; }
        var (change,reason)=console
            ?OwnerOperations.PrepareConsole(profile,rules,action,amount)
            :OwnerOperations.Prepare(profile,rules,issuer.Id,action,amount);
        if(change==null) { caller.SendErrorMessage(reason);return; }
        // The normal serialized, revision-checked writer owns every mutation.
        try
        {
            var task=profiles.ApplyAsync(target.Index,view.Session,change);
            _=task.ContinueWith(t=>
            {
                var outcome=t.Status==TaskStatus.RanToCompletion?t.Result.Result.ToString():"Error";
                if(t.IsFaulted) _=t.Exception;
                Info($"OWNER actor={actor} objetivo={profile.AccountId} acción={action} cantidad={amount} resultado={outcome}");
                _completed.Enqueue(()=>
                {
                    if(!console&&(!ReferenceEquals(Host.Players[caller.Index],caller)||!IsOwner(caller)||
                        profiles.Inspect(caller.Index,issuer)?.Session!=token)) return;
                    if(t.Status==TaskStatus.RanToCompletion&&t.Result.Result==Commit.Saved)
                        caller.SendSuccessMessage("OWNER confirmado: "+action);
                    else caller.SendErrorMessage("OWNER cambio no confirmado. Consulta el perfil.");
                });
            },TaskScheduler.Default);
        }
        catch(InvalidOperationException) { caller.SendErrorMessage("Perfil ocupado. Intenta nuevamente."); }
    }

    private void HandleCommand(CommandArgs args)
    {
        var core = _core;
        if (core == null) return;
        var p = args.Player;
        if(args.Parameters.Count>0&&string.Equals(args.Parameters[0],"owner",StringComparison.OrdinalIgnoreCase))
        { OwnerFor(p,args.Parameters.Skip(1).ToArray());return; }
        if(args.Parameters.Count>0&&args.Parameters[0]=="atributos") { AttributesFor(p,args.Parameters.Skip(1).ToArray());return; }
        if(args.Parameters.Count>0&&args.Parameters[0]=="especializacion") { VampireFor(p,args.Parameters.Skip(1).ToArray());return; }
        string action = args.Parameters.Count switch
        {
            0 => "estado",
            1 => args.Parameters[0].ToLowerInvariant(),
            _ => "?"
        };
        var config = core.Config;
        if (action == "estado")
        {
            p.SendInfoMessage($"ORIGINS 0.12.31-dev | {config?.Mode ?? "suspendido"} | fase 12 dev | /origins perfil");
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
                    p.SendInfoMessage($"Combate validado {Interlocked.Read(ref _validHits)} | bajas verificadas {Interlocked.Read(ref _validKills)} | habilidades enviadas {Interlocked.Read(ref _buffs)} | cola rechazada {Interlocked.Read(ref _rewardRejected)}");
                    p.SendInfoMessage($"Protección necrótica | activaciones {Interlocked.Read(ref _necroticActivations)} | Shadow {Interlocked.Read(ref _necroticShadow)} | Ninja {Interlocked.Read(ref _necroticNinja)} | Cerebro {Interlocked.Read(ref _necroticBrain)} | cuadros inmunes servidor {Interlocked.Read(ref _necroticNativeFrames)} | daño reportado {Interlocked.Read(ref _necroticFallbackHits)}");
                    p.SendInfoMessage($"Lava racial | entradas detectadas {Interlocked.Read(ref _lavaEntries)} | refuerzos {Interlocked.Read(ref _lavaReinforcements)}");
                    p.SendInfoMessage($"Daño ORIGINS | golpes aumentados {Interlocked.Read(ref _damageBoosted)} | NPC sincronizados {Interlocked.Read(ref _damageSynced)} | textos {Interlocked.Read(ref _damageTexts)}");
                    p.SendInfoMessage($"Curación enviada {Interlocked.Read(ref _healSent)} | sincronizadas {Interlocked.Read(ref _healConfirmed)} | HP {Interlocked.Read(ref _hpConfirmed)} | inciertas {Interlocked.Read(ref _healUnknown)} | rechazadas {Interlocked.Read(ref _healRejected)}");
                    p.SendInfoMessage($"Protección racial | HP compensados confirmados {Interlocked.Read(ref _protectedHp)}");
                    var perf=_updates.Snapshot();
                    p.SendInfoMessage($"Rendimiento Origins | ticks {perf.Samples} | media {perf.MeanMs:F3} ms | pico {perf.PeakMs:F3} ms | sobre 16.7 ms {perf.OverBudget} | cola HP {Volatile.Read(ref _healQueued)} | respuestas {_completed.Count}");
                    if (core.Profiles is { } profiles)
                        p.SendInfoMessage($"Perfiles cargados {profiles.Loaded} | guardados {profiles.Saves} | cola {profiles.Waiting} | fallos de datos {profiles.Failures}");
                    break;
                case "guardar":
                    if (core.Profiles == null || config == null) p.SendErrorMessage("Núcleo suspendido.");
                    else p.SendInfoMessage($"Guardado solicitado para {core.Profiles.SaveAll()} perfiles. Verifica con origins diagnostico.");
                    break;
                case "recargar":
                    core.Load(false);
                    p.SendSuccessMessage("ORIGINS | configuración validada y aplicada en "+core.Config?.Mode+".");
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
                CleanPictures();
                _minionBirths.Clear();
                _primarySummons.Clear();
                _core = null;
                _subscriptions?.Dispose();
                _subscriptions = null;
                core?.Dispose();
                _choices.Clear(); _evolutions.Clear(); _tokens.Clear(); _lifeEpoch.Clear(); _health.Clear(); _hpReports.Clear(); _hurtEvidence.Clear(); _protectionLosses.Clear(); _damageReports.Clear(); _damageSync.Clear(); _damageText.Clear(); _lavaContacts.Clear(); _necrotic.Clear(); _necroticHits.Clear();
                while(_healHits.TryDequeue(out _)) {}
                while(_completed.TryDequeue(out _)) {}
                _worldReady = false;
                if (core != null) Info("Cierre completado. Eventos y comando retirados.");
            }
        }
        base.Dispose(disposing);
    }
}

