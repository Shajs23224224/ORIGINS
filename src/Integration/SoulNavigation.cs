using Microsoft.Xna.Framework;
using Origins.Core;
using Terraria;

namespace Origins.Integration;
public sealed partial class OriginsPlugin
{
    // One bounded search per formation, never one per soul.
    private sealed class Navigation
    {
        public readonly List<Vector2> Path=[];
        public readonly Dictionary<(int,int),long> Failed=[];
        public Vector2 Goal;
        public int Slot=-1,Generation=-1;
        public void Clear() { Path.Clear(); Failed.Clear(); Slot=-1; }
    }

    private static bool Walkable(Vector2 p)=>p.X>48&&p.Y>48&&p.X<Main.rightWorld-48&&p.Y<Main.bottomWorld-48&&
        !Collision.SolidCollision(p-new Vector2(4,4),8,8);
    private static bool Pass(Vector2 a,Vector2 b)=>Walkable(b)&&
        Collision.CanHitLine(a-new Vector2(4,4),8,8,b-new Vector2(4,4),8,8)&&ClearPath(a,b);

    private static bool Detour(Navigation nav,Vector2 start,NPC npc,Vector2 origin,float leash,float reach)
    {
        nav.Path.Clear();
        nav.Slot=npc.whoAmI; nav.Generation=npc.generation; nav.Goal=npc.Center;
        var open=new PriorityQueue<(int x,int y),float>();
        var parent=new Dictionary<(int,int),(int,int)>();
        var depth=new Dictionary<(int,int),int>();
        Vector2 Point((int x,int y) cell)=>start+new Vector2(cell.x*16,cell.y*16);
        open.Enqueue((0,0),0); depth[(0,0)]=0;
        ReadOnlySpan<(int x,int y)> directions=[(1,0),(-1,0),(0,-1),(0,1)];
        int budget=720;
        while(budget-->0&&open.TryDequeue(out var cell,out _))
        {
            Vector2 pos=Point(cell);
            if(cell!=(0,0)&&(npc.Center-pos).LengthSquared()<=reach*reach&&ClearPath(pos,npc.Center))
            {
                while(cell!=(0,0)) { nav.Path.Add(Point(cell)); cell=parent[cell]; }
                nav.Path.Reverse();
                return true;
            }
            foreach(var d in directions)
            {
                var next=(cell.x+d.x,cell.y+d.y);
                if(depth.ContainsKey(next)) continue;
                Vector2 q=Point(next);
                if((q-origin).LengthSquared()>leash*leash||!Pass(pos,q)) continue;
                parent[next]=cell;
                depth[next]=depth[cell]+1;
                open.Enqueue(next,depth[next]*16+1.35f*(npc.Center-q).Length());
            }
        }
        return false;
    }

    private static NPC? Seek(Army army,Player actor,Projectile native,Vector2 origin,SoulCombat combat,long now,out bool routing)
    {
        routing=false;
        var nav=army.Nav;
        bool mobile=combat.Speed>0&&!native.sentry;
        bool shooter=combat.Kind==SoulAttackKind.Ranged;
        float leash=mobile?Math.Min(1440,combat.Detection+(shooter?560:320)):combat.Detection;
        if(!mobile||army.Target<0||(army.Position-origin).LengthSquared()>leash*leash)
        { army.Position=origin; nav.Path.Clear(); }
        var start=army.Position;
        var candidates=new List<(float score,NPC npc)>();
        for(int i=0;i<Main.maxNPCs;i++)
        {
            var n=Main.npc[i];
            if(!n.active||n.life<=0||n.realLife>=0||n.SpawnedFromStatue||!n.CanBeChasedBy(actor)) continue;
            float home=(n.Center-origin).Length();
            if(home>leash||(n.Center-actor.Center).LengthSquared()>1500*1500) continue;
            bool marked=actor.MinionAttackTargetNPC==i;
            bool locked=army.Target==i&&army.TargetGeneration==n.generation;
            float local=(n.Center-start).Length(),ally=(n.Center-native.Center).Length();
            if(!marked&&!locked&&Math.Min(home,Math.Min(local,ally))>combat.Detection+(mobile&&shooter?400:0)) continue;
            float score=.55f*local+.25f*ally+.2f*home-(locked?144:0)-(marked?4000:0);
            candidates.Add((score,n));
        }
        candidates.Sort((a,b)=>a.score.CompareTo(b.score));
        if(nav.Failed.Count>64) nav.Failed.Clear();
        bool searched=false;
        foreach(var (_,n) in candidates)
        {
            if(combat.ThroughWalls||ClearPath(start,n.Center)) { nav.Path.Clear(); return n; }
            if(!mobile) continue;
            var key=(n.whoAmI,n.generation);
            if(nav.Failed.GetValueOrDefault(key)>now) continue;
            bool cached=nav.Slot==n.whoAmI&&nav.Generation==n.generation&&nav.Path.Count>0&&
                (nav.Goal-n.Center).LengthSquared()<96*96&&Pass(start,nav.Path[0]);
            if(!cached)
            {
                if(searched) continue;
                searched=true;
                if(!Detour(nav,start,n,origin,leash,shooter?combat.Reach:combat.Detection))
                { nav.Failed[key]=now+1250; continue; }
            }
            float remaining=combat.Speed*.25f;
            while(remaining>0&&nav.Path.Count>0)
            {
                int i=nav.Path.Count-1;
                while(i>0&&!Pass(army.Position,nav.Path[i])) i--;
                Vector2 delta=nav.Path[i]-army.Position;
                float len=delta.Length();
                var next=len<=remaining?nav.Path[i]:army.Position+delta*(remaining/len);
                if(!Pass(army.Position,next)) { nav.Path.Clear(); break; }
                army.Position=next;
                if(len<=remaining) nav.Path.RemoveRange(0,i+1);
                remaining-=len;
            }
            routing=true;
            return n;
        }
        return null;
    }
}
