using Origins.Application;
using Origins.Core;
using Origins.Domain;
using Terraria;
using Terraria.ID;
using TShockAPI;
using Host=TShockAPI.TShock;
namespace Origins.Integration;

public sealed partial class OriginsPlugin
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<long,long> _survivalReady=new();
    private readonly Pulse _rescuePulse=new(250);
    private bool RescueDeath(GetDataHandlers.KillMeEventArgs args)
    {
        var p=args.Player;
        if(args.Handled||p.Index!=args.PlayerId||args.Damage<=0||!_worldReady||!Main.ServerSideCharacter||
           _core?.Config?.Mode!="active"||!p.RealPlayer||!p.Active||!p.IsLoggedIn||p.Account==null||
           p.IgnoreSSCPackets||p.IsBeingDisabled()||!p.HasPermission("origins.skill")||
           p.TPlayer.difficulty!=0||p.TPlayer.ghost||p.Dead||
           !_tokens.TryGetValue(p.Index,out var token)||token.AccountId!=p.Account.ID||
           !_lifeEpoch.TryGetValue(token,out long epoch)||!_health.TryGetValue(token,out var life)||life.Epoch!=epoch||
           _core.Profiles?.Inspect(p.Index,Identity(p)) is not {Error:false,Saved:{ } profile} view||
           view.Session!=token||!EvolutionEngine.Humanoid(profile.State)) return false;
        long now=Environment.TickCount64;
        Rescue rescue;
        lock(life.Adaptation)
        {
            if(_survivalReady.GetValueOrDefault(token.AccountId)>now) return false;
            if(AbsoluteSurvival.Roll(profile.State,life.Adaptation.Current(now),p.TPlayer.statLifeMax,Random.Shared.Next(100)) is not { } rolled) return false;
            rescue=rolled;
            life.Adaptation.Reset();
            _survivalReady[token.AccountId]=now+rescue.CooldownMs;
        }
        var location=p.TPlayer.position;
        args.Handled=true;
        _completed.Enqueue(()=>
        {
            if(!_tokens.TryGetValue(p.Index,out var current)||current!=token||
               _lifeEpoch.GetValueOrDefault(token,-1)!=epoch||!p.Active||p.Account?.ID!=token.AccountId||
               Host.Players[p.Index]!=p) return;
            InvalidateLife(p.Index);
            var fresh=HealthFor(token,_lifeEpoch[token]);
            if(fresh==null) return;
            var actor=p.TPlayer;
            p.Dead=false;
            p.RespawnTimer=0;
            actor.dead=false;
            actor.respawnTimer=0;
            actor.statLife=Math.Max(1,Math.Min(rescue.Hp,(int)actor.statLifeMax));
            fresh.GuardUntil=Environment.TickCount64+rescue.ImmunityMs;
            _core?.Profiles?.Life(p.Index,token.AccountId,true);
            // A local death may already be on screen. Keep the existing bed spawn.
            p.Spawn(PlayerSpawnContext.ReviveFromDeath,0);
            if(float.IsFinite(location.X)&&float.IsFinite(location.Y)&&location.X>0&&location.Y>0&&
               location.X<Main.maxTilesX*16-actor.width&&location.Y<Main.maxTilesY*16-actor.height&&
               !Collision.SolidCollision(location,actor.width,actor.height))
                p.Teleport(location.X,location.Y);
            NetMessage.SendData(16,-1,-1,null,p.Index);
            Guard(p,rescue.ImmunityMs);
            p.SendSuccessMessage($"Supervivencia absoluta | {actor.statLife} HP | protección {rescue.ImmunityMs/1000d:F1} s | recarga {rescue.CooldownMs/1000d:F1} s");
        });
        return true;
    }

    private static void Guard(TSPlayer p,long remaining)
    {
        var actor=p.TPlayer;
        actor.immune=true;
        actor.immuneTime=Math.Max(actor.immuneTime,(int)((remaining*60+999)/1000));
        // Native dodge notification. Local invulnerability depends on the client.
        NetMessage.SendData(62,p.Index,-1,null,p.Index,1f);
    }

    private void UpdateSurvival(Runtime core,long now)
    {
        foreach(var pair in _survivalReady)
            if(pair.Value<=now) _survivalReady.TryRemove(pair);
        if(core.Config?.Mode!="active") return;
        foreach(var pair in _tokens)
        {
            var token=pair.Value;
            if(!_health.TryGetValue(token,out var life)||life.Epoch!=_lifeEpoch.GetValueOrDefault(token,-1)||
               Host.Players[pair.Key] is not { } p||p.Account?.ID!=token.AccountId||!CanHeal(p)) continue;
            if(life.GuardUntil>now) { Guard(p,life.GuardUntil-now);continue; }
            if(p.TPlayer.difficulty!=0||4L*p.TPlayer.statLife>p.TPlayer.statLifeMax||
               life.Adaptation.Current(now)<10||_survivalReady.ContainsKey(token.AccountId)||life.NextPrecaution>now||
               core.Profiles?.Inspect(pair.Key,Identity(p)) is not {Error:false,Saved:{ } profile} view||
               view.Session!=token||!EvolutionEngine.Humanoid(profile.State)) continue;
            life.NextPrecaution=now+1000;
            RefreshNativeProtection(p,BuffID.Endurance);
        }
    }
}
