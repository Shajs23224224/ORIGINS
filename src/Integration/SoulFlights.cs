using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Origins.Core;
using Origins.Application;
namespace Origins.Integration;
public sealed partial class OriginsPlugin
{
    private sealed record Flight(Vector2 Position,Vector2 Velocity,long At,long End,SoulPicture? Picture);
    private void ClearFlights(SoulGroup group)
    {
        foreach(var f in group.Flights) if(f.Picture!=null) RemovePicture(f.Picture);
        group.Flights.Clear();
    }
    private static bool ClearPath(Vector2 a,Vector2 b)=>Collision.CanHitLine(a-new Vector2(2,2),4,4,b-new Vector2(2,2),4,4);
    private void AnimateStrike(Session token,Army army,NPC target,int wave,SoulCombat combat)
    {
        if(!_soulGroups.TryGetValue(token,out var g)||g.Pictures.Count==0) return;
        int count=Math.Min(wave,g.Pictures.Count);
        for(int i=0;i<count;i++)
        {
            var pic=g.Pictures[g.Cursor++%g.Pictures.Count];
            if(g.Cursor>=1000000) g.Cursor=0;
            var q=Main.projectile[pic.Slot];
            if(!Matches(q,pic)) continue;
            var delta=target.Center-q.Center;
            if(combat.Kind==SoulAttackKind.Area)
            {
                float a=i*MathF.Tau/count;
                q.Center=combat.Speed==0&&army.Family!=ProjectileID.RainbowCrystal?army.Position:target.Center;
                q.velocity=new Vector2(MathF.Cos(a),MathF.Sin(a))*(combat.Area/15);
            }
            else
            {
                // Lunge, leap or cling depending on the active family.
                if(army.Family==ProjectileID.VenomSpider) { q.Center=target.Center; q.velocity=Vector2.Zero; }
                else if(army.Family is ProjectileID.BabySlime or ProjectileID.FlinxMinion or ProjectileID.VampireFrog)
                { q.Center=target.Center-new Vector2(0,16); q.velocity=new Vector2(0,2); }
                else { q.velocity=delta/5; }
            }
            NetMessage.TrySendData(27,-1,-1,null,q.whoAmI);
        }
    }
    private int ResolveShots(Session token,Army army,NPC target,int count,int extra,long now,SoulCombat combat)
    {
        if(!_soulGroups.TryGetValue(token,out var group)) return 0;
        if(group.Target!=target.whoAmI||group.Generation!=target.generation||group.Weapon!=army.Family)
        {
            ClearFlights(group);
            group.Target=target.whoAmI; group.Generation=target.generation; group.Weapon=army.Family;
        }
        var weapon=SoulWeapon.For(army.Family);
        int hits=0;
        for(int i=group.Flights.Count-1;i>=0;i--)
        {
            var f=group.Flights[i];
            var delta=target.Center-f.Position;
            Vector2 v=f.Velocity;
            if(weapon.Guided&&delta.LengthSquared()>1) v=Vector2.Normalize(delta)*weapon.Speed;
            Vector2 step=v*(Math.Clamp(now-f.At,0L,500L)*.06f);
            float t=Math.Clamp(Vector2.Dot(delta,step)/Math.Max(.001f,step.LengthSquared()),0,1);
            var near=f.Position+step*t;
            var diff=target.Center-near;
            bool hit=Math.Abs(diff.X)<=target.width*.5f+4&&Math.Abs(diff.Y)<=target.height*.5f+4;
            var next=hit?near:f.Position+step;
            bool clear=now<=f.End&&ClearPath(f.Position,next);
            if(clear&&!hit&&Vector2.Dot(target.Center-next,v)>0)
            {
                group.Flights[i]=f with {Position=next,Velocity=v,At=now};
                if(f.Picture is {} pic&&Matches(Main.projectile[pic.Slot],pic))
                {
                    var q=Main.projectile[pic.Slot]; q.Center=next; q.velocity=v;
                    if(weapon.Guided) NetMessage.TrySendData(27,-1,-1,null,q.whoAmI);
                }
                continue;
            }
            if(clear&&hit) hits++;
            if(f.Picture!=null) RemovePicture(f.Picture);
            group.Flights.RemoveAt(i);
        }
        for(int i=0;i<count&&group.Flights.Count<extra*4;i++)
        {
            int index=group.Cursor++%Math.Max(1,extra);
            if(group.Cursor>=1000000) group.Cursor=0;
            Vector2 from=army.Position;
            if(index<group.Pictures.Count)
            {
                var body=group.Pictures[index];
                if(Matches(Main.projectile[body.Slot],body)) from=Main.projectile[body.Slot].Center;
            }
            var dir=target.Center-from;
            if(!ClearPath(from,target.Center)) continue;
            if(dir.LengthSquared()<1) dir=Vector2.UnitX;
            var velocity=Vector2.Normalize(dir)*weapon.Speed;
            long end=now+500+(long)((combat.Reach+120)*1000/(60*weapon.Speed));
            var pic=group.Flights.Count<64?CreatePicture(weapon.Sprite,from,velocity,end):null;
            group.Flights.Add(new(from,velocity,now,end,pic));
        }
        return hits;
    }
}
