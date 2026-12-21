using Origins.Application;
using Origins.Core;
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Items;
using TShockAPI;
using Host = TShockAPI.TShock;

namespace Origins.Integration;

public sealed partial class OriginsPlugin
{
    private readonly Pulse _armyPulse=new(250);
    [ThreadStatic] private static NPC? _soulTarget;
    [ThreadStatic] private static int _soulNativeCount;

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

    private readonly record struct SoulAttack(int Damage,float Knockback,Projectile? Source);
    private sealed class SummonFamily
    {
        public int Count;
        public long PrimaryOrder=long.MinValue;
        public Projectile? Primary,Body;
    }

    private (int Count,SoulAttack Attack,bool Contact) Minions(int slot,Session token,NPC? target=null)
    {
        bool contact=false;
        var families=new Dictionary<int,SummonFamily>();
        int reference=RecentMinion(slot,token);
        for(int i=0;i<Main.maxProjectiles;i++)
        {
            var q=Main.projectile[i];
            if(!q.active||q.owner!=slot||q.hostile||q.type<=0||q.type>=ProjectileID.Count) continue;
            var role=SourceRole(q);
            if(role!=SummonRole.None)
            {
                int family=SummonSources.Family(q.type);
                if(!families.TryGetValue(family,out var f)) families[family]=f=new();
                if(role==SummonRole.Primary)
                {
                    f.Count++;
                    long order=0;
                    if(_minionBirths.TryGetValue(i,out var birth)&&birth.Key==q.key.bits&&birth.Token==token)
                        order=birth.Order;
                    bool counterFamily=family is ProjectileID.AbigailCounter or ProjectileID.StormTigerGem;
                    if(f.Primary==null || (counterFamily
                        ? q.originalDamage>f.Primary.originalDamage||q.originalDamage==f.Primary.originalDamage&&order>=f.PrimaryOrder
                        : order>=f.PrimaryOrder))
                    { f.Primary=q; f.PrimaryOrder=order; }
                }
                else if(f.Body==null||q.damage>=f.Body.damage) f.Body=q;
            }
            if(target!=null&&(role!=SummonRole.None||ProjectileID.Sets.MinionShot[q.type]||ProjectileID.Sets.SentryShot[q.type])&&
               Math.Abs(q.Center.X-target.Center.X)<(q.width+target.width)/2+40 &&
               Math.Abs(q.Center.Y-target.Center.Y)<(q.height+target.height)/2+40) contact=true;
        }
        int count=families.Values.Sum(f=>Math.Max(f.Count,1));
        if(!families.TryGetValue(reference,out var selected)) return (count,default,contact);
        var source=selected.Body??selected.Primary!;
        var actor=Main.player[slot];
        int power=SummonSources.Power(source.originalDamage,source.damage);
        // Terraria's hidden counters get the original item damage (including
        // its prefix), while the visible body inherits the strongest counter.
        // Use its current player-scaled damage even during a body transition.
        if(reference is ProjectileID.AbigailCounter or ProjectileID.StormTigerGem &&
           selected.Primary is { originalDamage:>0 } counter)
            power=SummonSources.Power(counter.originalDamage,
                (int)(counter.originalDamage*actor.minionDamage+0.000005f));
        else if(power==0&&selected.Primary is { } primary)
            power=SummonSources.Power(primary.originalDamage,primary.damage);
        power=(int)Math.Clamp(power*source.Damage_GetProjectileSpecificDamageMultiplier(),0f,5000f);
        power=SummonSources.StackDamage(reference,power,selected.Count,Main.hardMode,source.scale);
        // The actual projectile carries the weapon's prefixed knockback and
        // equipment bonuses. Counters supply it until their body materializes.
        float kb=SummonSources.Knockback(source.knockBack);
        return (count,new(power,kb,source),contact);
    }

    private static int ArmyLimit(Progress s,HealthLife life,long now)=>
        Necromancer.Capacity(s.Level,life.Abilities.Inspect(now).Active=="legion");

    private void ShowArmy(TSPlayer p,Progress s,HealthLife life,long now)
    {
        int limit=ArmyLimit(s,life,now);
        var m=_tokens.TryGetValue(p.Index,out var session)?Minions(p.Index,session):default;
        string reason=_core?.Config?.Mode!="active"?"requiere modo active":
            !Main.ServerSideCharacter?"requiere SSC":!p.HasPermission("origins.skill")?"falta origins.skill":
            !CanDamage(p)?"en pausa":m.Count==0?"invoca un esbirro o centinela con un báculo":"activo";
        int souls=reason=="activo"?Math.Max(0,limit-m.Count):0;
        p.SendInfoMessage($"{Necromancer.Rank(s.Level).Name} | Cupo {limit} | Nativos {m.Count} | Almas {souls} | {reason}");
        if(_tokens.TryGetValue(p.Index,out var token)) ShowAppearance(p,token);
        if(m.Attack.Source!=null)
            p.SendInfoMessage(FormattableString.Invariant($"Alma por golpe {m.Attack.Damage} | Retroceso {m.Attack.Knockback:0.##} | Antes de bonificación racial y defensa | 1 ataque/s por alma"));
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
            var m=Minions(p.Index,pair.Value);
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
            if(target==null||wave==0||m.Attack.Damage<=0) continue;
            int before=target.life;
            _soulTarget=target;
            _soulNativeCount=m.Count;
            try
            {
                target.PlayerInteraction(p.Index);
                // One real NPC strike per soul, so defense and knockback are
                // evaluated for every attack rather than once on a giant hit.
                int generation=target.generation;
                int direction=target.Center.X>=actor.Center.X?1:-1;
                for(int hit=0;hit<wave&&target.active&&target.life>0&&target.generation==generation;hit++)
                {
                    int damage=m.Attack.Damage;
                    bool crit=false;
                    if(m.Attack.Source is { } source)
                    {
                        var tags=TagDamageChanges.None;
                        actor.TagEffectStack.ModifyHit(source,target,ref tags);
                        if(tags.AddProjectileTagDamage)
                        {
                            damage+=(int)((tags.AddedBaseDamage+source.bonusTagDamage)*ProjectileID.Sets.SummonTagDamageMultiplier[source.type]);
                            damage+=tags.AddedFlatDamage;
                            damage=(int)(damage*tags.TotalDamageMultiplier);
                            crit=tags.Crit??false;
                        }
                        damage=Main.DamageVar(Math.Max(1,damage),actor.luck);
                        damage+=target.checkArmorPenetration(actor.GetArmorPenetration(false)+source.armorPenetration,0f);
                    }
                    target.StrikeNPC(Math.Clamp(damage,1,5000),m.Attack.Knockback,direction,crit,false,0,actor);
                }
                army.LastDamage=Math.Clamp(before-target.life,0,before);
                NetMessage.TrySendData(23,-1,-1,null,target.whoAmI);
            }
            finally { _soulTarget=null; _soulNativeCount=0; }
        }
        CleanPictures(seen);
    }
}
