using Origins.Application;
using Origins.Core;
using Terraria;
using Terraria.ID;
using TShockAPI;
using Host = TShockAPI.TShock;

namespace Origins.Integration;

public sealed partial class OriginsPlugin
{
    private readonly Pulse _armyPulse=new(250);
    [ThreadStatic] private static NPC? _soulTarget;

    private sealed class Army
    {
        public int Phase,Harvest,LastDamage;
        public long Expires,Refresh;
        public int Bonus(long now)=>now<Expires?Harvest:0;
        public void Credit(long now,bool boss,int rank)
        {
            Harvest=Math.Min(20,Bonus(now)+(boss?5:1));
            Expires=now+1000L*Necromancer.HarvestSeconds(rank);
        }
    }

    private static SummonRole SourceRole(Projectile q)=>
        q.type>=ProjectileID.Count?SummonRole.None:SummonSources.Role(q.type,q.minion,q.sentry,q.minionSlots,q.hostile);

    private static (int Count,int Power,bool Contact) Minions(int slot,NPC? target=null)
    {
        bool contact=false;
        var families=new Dictionary<int,(int Count,int Power,bool Companion,int BodyPower)>();
        for(int i=0;i<Main.maxProjectiles;i++)
        {
            var q=Main.projectile[i];
            if(!q.active||q.owner!=slot||q.hostile||q.type<=0||q.type>=ProjectileID.Count) continue;
            var role=SourceRole(q);
            if(role!=SummonRole.None)
            {
                int family=SummonSources.Family(q.type);
                int power=SummonSources.Power(q.originalDamage,q.damage);
                var f=families.GetValueOrDefault(family);
                if(role==SummonRole.Primary) { f.Count++; f.Power+=power; }
                else { f.Companion=true; f.BodyPower=Math.Max(f.BodyPower,power); }
                families[family]=f;
            }
            // Packet 28 does not identify the projectile. Spatial evidence is approximate.
            if(target!=null&&(role!=SummonRole.None||ProjectileID.Sets.MinionShot[q.type]||ProjectileID.Sets.SentryShot[q.type])&&
               Math.Abs(q.Center.X-target.Center.X)<(q.width+target.width)/2+40 &&
               Math.Abs(q.Center.Y-target.Center.Y)<(q.height+target.height)/2+40) contact=true;
        }
        int count=0,total=0;
        foreach(var family in families.Values)
        {
            if(family.Count>0)
            {
                count+=family.Count;
                total+=family.Power>0?family.Power:family.BodyPower*family.Count;
            }
            else if(family.Companion)
            {
                count++;
                total+=family.BodyPower;
            }
        }
        return (count,count==0?0:total/count,contact);
    }

    private static int ArmyLimit(Progress s,HealthLife life,long now)=>
        Necromancer.Capacity(s.Level,life.Abilities.Inspect(now).Active=="legion");

    private void ShowArmy(TSPlayer p,Progress s,HealthLife life,long now)
    {
        int limit=ArmyLimit(s,life,now);
        var m=Minions(p.Index);
        string reason=_core?.Config?.Mode!="active"?"requiere modo active":
            !Main.ServerSideCharacter?"requiere SSC":!p.HasPermission("origins.skill")?"falta origins.skill":
            !CanDamage(p)?"en pausa":m.Count==0?"invoca un esbirro o centinela con un báculo":"activo";
        int souls=reason=="activo"?Math.Max(0,limit-m.Count):0;
        p.SendInfoMessage($"{Necromancer.Rank(s.Level).Name} | Cupo {limit} | Nativos {m.Count} | Almas {souls} | {reason}");
        if(_tokens.TryGetValue(p.Index,out var token)) ShowAppearance(p,token);
        p.SendInfoMessage($"Ejército +{2*Math.Min(375,m.Count+souls)}% | Cosecha +{life.Army.Bonus(now)}% | Vínculo 3% | Último daño de almas {life.Army.LastDamage}");
    }

    private void Armies(Runtime core,long now)
    {
        if(core.Config?.Mode!="active"||StrikeExtra==null||!Main.ServerSideCharacter) { CleanPictures(); return; }
        var seen=new HashSet<Session>();
        foreach(var pair in _tokens)
        {
            if(Host.Players[pair.Key] is not { } p ||
               core.Profiles?.Inspect(pair.Key,Identity(p)) is not { Error:false,Saved:{ State:{ Race:"nigromante" } state } } v ||
               v.Session!=pair.Value || !CanDamage(p) || (DateTime.UtcNow-p.LastThreat).TotalSeconds<5 ||
               HealthFor(pair.Value,_lifeEpoch.GetValueOrDefault(pair.Value,-1)) is not { } life) continue;
            seen.Add(pair.Value);
            var army=life.Army;
            var actor=p.TPlayer;
            if(now>=army.Refresh)
            {
                army.Refresh=now+2000;
                foreach(int buff in new[]{BuffID.Summoning,BuffID.Bewitched})
                {
                    int index=Array.IndexOf(actor.buffType,buff);
                    if(index<0||actor.buffTime[index]<180) p.SetBuff(buff,360);
                }
            }
            var m=Minions(p.Index);
            if(m.Count<=0) { DrawSouls(p,pair.Value,life.Epoch,0,null,now); continue; }
            int extra=Math.Max(0,ArmyLimit(state,life,now)-m.Count);
            int wave=Necromancer.Wave(extra,army.Phase);
            army.Phase=(army.Phase+1)%4;

            NPC? target=null;
            float best=800*800;
            for(int i=0;i<Main.maxNPCs;i++)
            {
                var n=Main.npc[i];
                if(!n.active||n.life<=0||n.realLife>=0||n.SpawnedFromStatue||!n.CanBeChasedBy(actor)) continue;
                float distance=(n.Center-actor.Center).LengthSquared();
                if(distance>=best || !Collision.CanHitLine(actor.position,actor.width,actor.height,n.position,n.width,n.height)) continue;
                target=n; best=distance;
            }
            DrawSouls(p,pair.Value,life.Epoch,extra,target,now);
            if(target==null||wave==0||m.Power<=0) continue;
            int before=target.life;
            _soulTarget=target;
            try
            {
                target.PlayerInteraction(p.Index);
                target.StrikeNPC(Math.Min(5000,wave*m.Power),0,actor.direction,false,false,0,actor);
                army.LastDamage=Math.Clamp(before-target.life,0,before);
                NetMessage.TrySendData(23,-1,-1,null,target.whoAmI);
            }
            finally { _soulTarget=null; }
        }
        CleanPictures(seen);
    }
}
