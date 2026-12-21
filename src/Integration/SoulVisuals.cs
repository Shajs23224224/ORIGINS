using OTAPI;
using System.Collections.Concurrent;
using Microsoft.Xna.Framework;
using Origins.Application;
using Origins.Core;
using Terraria;
using Terraria.DataStructures;
using TShockAPI;
using Host = TShockAPI.TShock;

namespace Origins.Integration;

public sealed partial class OriginsPlugin
{
    private sealed record MinionBirth(uint Key,int Owner,int Type,Session Token,long Order);
    private sealed record SoulPicture(int Slot,uint Key,int Type,long Birth);
    private sealed class SoulGroup
    {
        public int Source=-1,Visual=-1;
        public long Epoch;
        public readonly List<SoulPicture> Pictures=[];
    }
    private readonly ConcurrentDictionary<int,MinionBirth> _minionBirths=new();
    private readonly Dictionary<Session,SoulGroup> _soulGroups=[];
    private readonly ConcurrentDictionary<Session,(int Count,int Source,int Visual)> _soulStatus=new();
    private readonly ConcurrentDictionary<int,SoulPicture> _soulPictures=new();
    private long _minionOrder;

    private void ObserveMinion(Projectile q,HookEvents.Terraria.Projectile.FinalizeProjectileEventArgs e)
    {
        if(!e.ContinueExecution||!q.active||!q.minion||q.sentry||q.hostile||
           q.minionSlots<=0||q.owner<0||q.owner>=Main.maxPlayers||q.key.Spawner!=q.owner||
           !_tokens.TryGetValue(q.owner,out var token)) return;
        _minionBirths[q.whoAmI]=new(q.key.bits,q.owner,q.type,token,Interlocked.Increment(ref _minionOrder));
    }

    private void FreezePicture(Projectile q,HookEvents.Terraria.Projectile.UpdateEventArgs e)
    {
        // No vanilla AI, hits, terrain interaction, or child projectile creation.
        if(_soulPictures.TryGetValue(q.whoAmI,out var pic)&&Matches(q,pic))
            e.ContinueExecution=false;
    }

    private static bool Matches(Projectile q,SoulPicture pic)=>
        q.active&&q.key.bits==pic.Key&&q.owner==255&&q.type==pic.Type;
    private int RecentMinion(int slot,Session token)
    {
        int type=-1;
        long newest=long.MinValue;
        for(int i=0;i<Main.maxProjectiles;i++)
        {
            var q=Main.projectile[i];
            if(!q.active||q.owner!=slot||q.hostile||q.sentry||!q.minion||q.minionSlots<=0||q.originalDamage<=0) continue;
            long order=0;
            if(_minionBirths.TryGetValue(i,out var birth)&&birth.Key==q.key.bits&&birth.Owner==slot&&birth.Type==q.type&&birth.Token==token)
                order=birth.Order;
            if(order>=newest) { newest=order; type=q.type; }
        }
        return type;
    }

    private void RemovePicture(SoulPicture pic)
    {
        if(_soulPictures.TryGetValue(pic.Slot,out var current)&&current==pic)
        {
            _soulPictures.TryRemove(pic.Slot,out _);
            var q=Main.projectile[pic.Slot];
            if(!Matches(q,pic)) return;
            q.active=false;
            NetMessage.TrySendData(29,-1,-1,null,(int)pic.Key,float.NaN,float.NaN);
        }
    }

    private void ClearGroup(SoulGroup group)
    {
        foreach(var picture in group.Pictures) RemovePicture(picture);
        group.Pictures.Clear();
    }

    private void CleanPictures(HashSet<Session>? seen=null)
    {
        foreach(var pair in _soulGroups.ToArray())
            if(seen==null||!seen.Contains(pair.Key))
            {
                ClearGroup(pair.Value);
                _soulGroups.Remove(pair.Key);
                _soulStatus.TryRemove(pair.Key,out _);
            }
    }

    private SoulPicture? CreatePicture(int type,Vector2 center,Vector2 velocity,long now)
    {
        if(_soulPictures.Count>=SoulAppearance.Global ||
           Main.projectile.Take(Main.maxProjectiles).Count(q=>!q.active)<=SoulAppearance.Reserve) return null;
        var q=Projectile.NewProjectileSetup();
        q.SetDefaults(type);
        q.owner=255;
        q.Center=center;
        q.velocity=velocity;
        q.damage=q.originalDamage=0;
        q.friendly=q.hostile=q.tileCollide=false;
        q.timeLeft=180;
        q.aiStyle=0;
        var picture=new SoulPicture(q.whoAmI,q.key.bits,type,now);
        _soulPictures[q.whoAmI]=picture;
        NetMessage.TrySendData(27,-1,-1,null,q.whoAmI);
        return picture;
    }

    private void DrawSouls(TSPlayer player,Session token,long epoch,int extra,NPC? target,long now)
    {
        int source=RecentMinion(player.Index,token);
        if(source<0||extra<=0)
        {
            if(_soulGroups.Remove(token,out var old)) ClearGroup(old);
            _soulStatus.TryRemove(token,out _);
            return;
        }
        int visual=SoulAppearance.ForMinion(source);
        if(!_soulGroups.TryGetValue(token,out var group))
            _soulGroups[token]=group=new SoulGroup { Epoch=epoch };
        if(group.Epoch!=epoch||group.Source!=source||group.Visual!=visual)
        {
            ClearGroup(group);
            group.Source=source; group.Visual=visual; group.Epoch=epoch;
        }
        int desired=SoulAppearance.Count(extra,group.Pictures.Count+SoulAppearance.Global-_soulPictures.Count);
        while(group.Pictures.Count>desired)
        {
            RemovePicture(group.Pictures[^1]);
            group.Pictures.RemoveAt(group.Pictures.Count-1);
        }
        if(desired==0) { _soulStatus[token]=(0,source,visual); return; }
        // Orbit at rest; converge around the actual target during attack waves.
        Vector2 anchor=target?.Center??(player.TPlayer.Center+new Vector2(0,-30));
        for(int i=0;i<desired;i++)
        {
            float angle=(float)(now%8000/8000d*Math.Tau+i*Math.Tau/desired);
            float radius=target==null?56+12*(i%3):Math.Clamp(Math.Max(target.width,target.height)*.5f+20+8*(i%3),32,120);
            Vector2 center=anchor+new Vector2(MathF.Cos(angle)*radius,MathF.Sin(angle)*radius*.65f);
            // Keep all visuals inside the valid world area.
            center.X=Math.Clamp(center.X,Main.leftWorld+32,Main.rightWorld-32);
            center.Y=Math.Clamp(center.Y,Main.topWorld+32,Main.bottomWorld-32);
            Vector2 velocity=new(-MathF.Sin(angle)*2,MathF.Cos(angle)*1.3f);
            SoulPicture? picture=i<group.Pictures.Count?group.Pictures[i]:null;
            if(picture!=null&&(!Matches(Main.projectile[picture.Slot],picture)||now-picture.Birth>=1000))
            {
                RemovePicture(picture);
                picture=null;
            }
            // The client owns the visual lifetime of each type. Refresh the key
            // periodically so a locally expired picture cannot vanish forever.
            if(picture==null)
            {
                picture=CreatePicture(visual,center,velocity,now);
                if(picture==null)
                {
                    while(group.Pictures.Count>i)
                    {
                        RemovePicture(group.Pictures[^1]); group.Pictures.RemoveAt(group.Pictures.Count-1);
                    }
                    break;
                }
                if(i==group.Pictures.Count) group.Pictures.Add(picture);
                else group.Pictures[i]=picture;
            }
            else
            {
                var q=Main.projectile[picture.Slot];
                q.Center=center;
                q.velocity=velocity;
                NetMessage.TrySendData(27,-1,-1,null,q.whoAmI);
            }
        }
        _soulStatus[token]=(group.Pictures.Count,source,visual);
    }

    private void ShowAppearance(TSPlayer p,Session token)
    {
        if(_soulStatus.TryGetValue(token,out var status))
            p.SendInfoMessage($"Almas visibles {status.Count} | Referencia {status.Source} | Efecto {status.Visual} ({Lang.GetProjectileName(status.Visual).Value})");
    }
}
