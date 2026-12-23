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
    private sealed record SoulPicture(int Slot,uint Key,int Type,long RefreshAt);
    private sealed class SoulGroup
    {
        public int Source=-1,Visual=-1;
        public long Epoch;
        public int Phase;
        public int Cursor,Target=-1,Generation,Weapon;
        public readonly List<Flight> Flights=[];
        public readonly List<SoulPicture> Pictures=[];
    }
    private readonly ConcurrentDictionary<int,MinionBirth> _minionBirths=new();
    private readonly ConcurrentDictionary<(Session Token,int Family),long> _primarySummons=new();
    private readonly Dictionary<Session,SoulGroup> _soulGroups=[];
    private readonly ConcurrentDictionary<Session,(int Count,int Source,int Visual)> _soulStatus=new();
    private readonly ConcurrentDictionary<int,SoulPicture> _soulPictures=new();
    private long _minionOrder;

    private void ObserveMinion(Projectile q,HookEvents.Terraria.Projectile.FinalizeProjectileEventArgs e)
    {
        var role=SourceRole(q);
        if(!e.ContinueExecution||!q.active||role==SummonRole.None||
           q.owner<0||q.owner>=Main.maxPlayers||q.key.Spawner!=q.owner||
           !_tokens.TryGetValue(q.owner,out var token)) return;
        long order=Interlocked.Increment(ref _minionOrder);
        _minionBirths[q.whoAmI]=new(q.key.bits,q.owner,q.type,token,order);
        if(role==SummonRole.Primary)
            _primarySummons.AddOrUpdate((token,SummonSources.Family(q.type)),order,(_,old)=>Math.Max(old,order));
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
        var primaryFamilies=new HashSet<int>();
        var companions=new List<(int Family,long Order)>();
        for(int i=0;i<Main.maxProjectiles;i++)
        {
            var q=Main.projectile[i];
            if(!q.active||q.owner!=slot) continue;
            var role=SourceRole(q);
            if(role==SummonRole.None) continue;
            int family=SummonSources.Family(q.type);
            long order=0;
            if(_minionBirths.TryGetValue(i,out var birth)&&birth.Key==q.key.bits&&birth.Owner==slot&&
               SummonSources.Family(birth.Type)==family&&birth.Token==token)
                order=birth.Order;
            if(role==SummonRole.Companion) { companions.Add((family,order)); continue; }
            primaryFamilies.Add(family);
            if(order>=newest) { newest=order; type=family; }
        }
        // A tiger changing tiers or an Abigail body materializing should not
        // supersede a newer staff cast while the original counter is present.
        foreach(var companion in companions)
        {
            if(primaryFamilies.Contains(companion.Family)) continue;
            long order=_primarySummons.GetValueOrDefault((token,companion.Family),companion.Order);
            if(order>=newest) { newest=order; type=companion.Family; }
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
        ClearFlights(group);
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

    private SoulPicture? CreatePicture(int type,Vector2 center,Vector2 velocity,long refreshAt)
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
        var picture=new SoulPicture(q.whoAmI,q.key.bits,type,refreshAt);
        _soulPictures[q.whoAmI]=picture;
        NetMessage.TrySendData(27,-1,-1,null,q.whoAmI);
        return picture;
    }

    private void DrawSouls(TSPlayer player,Session token,long epoch,int extra,NPC? target,long now,Vector2? origin=null,SoulCombat? combat=null,float travelProgress=1f)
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
        if(group.Epoch!=epoch||group.Visual!=visual)
        {
            ClearGroup(group);
            group.Visual=visual; group.Epoch=epoch;
        }
        group.Source=source;
        if(target==null) ClearFlights(group);
        // Keep a reserve for vanilla attacks and reclaim visual slots if the
        // rest of the world has filled the pool since our last update.
        for(int i=group.Pictures.Count-1;i>=0;i--)
        {
            var picture=group.Pictures[i];
            if(Matches(Main.projectile[picture.Slot],picture)) continue;
            RemovePicture(picture);
            group.Pictures.RemoveAt(i);
        }
        int free=Main.projectile.Take(Main.maxProjectiles).Count(q=>!q.active);
        int desired=SoulAppearance.Budget(extra,group.Pictures.Count,_soulPictures.Count,free);
        while(group.Pictures.Count>desired)
        {
            RemovePicture(group.Pictures[^1]);
            group.Pictures.RemoveAt(group.Pictures.Count-1);
        }
        if(desired==0) { _soulStatus[token]=(0,source,visual); return; }
        // Orbit at rest; converge around the actual target during attack waves.
        Vector2 starting=origin??player.TPlayer.Center;
        Vector2 anchor=starting+new Vector2(0,-30);
        if(target!=null)
        {
            Vector2 destination=target.Center;
            if(combat is { Kind:SoulAttackKind.Ranged } ranged)
            {
                Vector2 delta=target.Center-starting;
                float distance=delta.Length();
                if(distance>0.01f)
                    destination=starting+delta*(Math.Max(0,distance-ranged.Reach*.75f)/distance);
            }
            anchor=Vector2.Lerp(starting,destination,travelProgress);
        }
        for(int i=0;i<desired;i++)
        {
            float firstRadius=target==null?56:Math.Clamp(Math.Max(target.width,target.height)*.5f+20,32,120);
            var orbit=SoulAppearance.Orbit(i,desired,firstRadius);
            float angle=(float)(now%8000/8000d*Math.Tau)+orbit.Angle;
            float radius=orbit.Radius;
            if(target!=null) radius=combat?.Kind==SoulAttackKind.Ranged?Math.Min(radius,48):Math.Min(radius,18);
            Vector2 center=anchor+new Vector2(MathF.Cos(angle)*radius,MathF.Sin(angle)*radius*.65f);
            // Keep all visuals inside the valid world area.
            if(combat is { ThroughWalls:false }&&
               !Collision.CanHitLine(anchor-new Vector2(2,2),4,4,center-new Vector2(2,2),4,4))
                center=anchor;
            center.X=Math.Clamp(center.X,Main.leftWorld+32,Main.rightWorld-32);
            center.Y=Math.Clamp(center.Y,Main.topWorld+32,Main.bottomWorld-32);
            Vector2 velocity=new(-MathF.Sin(angle)*2,MathF.Cos(angle)*1.3f);
            SoulPicture? picture=i<group.Pictures.Count?group.Pictures[i]:null;
            bool replacing=picture!=null;
            if(picture!=null&&(!Matches(Main.projectile[picture.Slot],picture)||now>=picture.RefreshAt))
            {
                RemovePicture(picture);
                picture=null;
            }
            // The client owns the visual lifetime of each type. Refresh the key
            // periodically so a locally expired picture cannot vanish forever.
            if(picture==null)
            {
                // Initial replacements are spread over four pulses. Thereafter
                // refresh every second to recover locally expired effects.
                long refreshAt=now+(desired>80&&!replacing?250L*(1+i%4):1000);
                picture=CreatePicture(visual,center,velocity,refreshAt);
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
                // Alternate position packets for large armies. All pictures
                // remain allocated; this only reduces network update frequency.
                if(desired<=80||(i&1)==group.Phase)
                    NetMessage.TrySendData(27,-1,-1,null,q.whoAmI);
            }
        }
        group.Phase^=1;
        _soulStatus[token]=(group.Pictures.Count,source,visual);
    }

    private void ShowAppearance(TSPlayer p,Session token)
    {
        if(_soulStatus.TryGetValue(token,out var status))
            p.SendInfoMessage($"Almas visibles {status.Count} | Referencia {status.Source} | Efecto {status.Visual} ({Lang.GetProjectileName(status.Visual).Value})");
    }
}
