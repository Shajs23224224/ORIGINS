using Terraria;
using OTAPI;
using Terraria.ID;
using Terraria.DataStructures;
using TerrariaApi.Server;
using TShockAPI;
using System.Collections.Concurrent;

namespace Origins.CombatLab;

// Solo laboratorio aislado. No se incluye en la DLL ni en el ZIP de Origins.
[ApiVersion(2,1)]
public sealed class CombatLab(Main game) : TerrariaPlugin(game)
{
    public override string Name=>"OriginsCombatLab";
    public override string Author=>"ORIGINS tests";
    public override Version Version=>new(1,0);
    private readonly ConcurrentQueue<(string First,string Last,string Mode)> _requests=new();
    private Command? _command;
    private int _damageNpc=-1;
    private int _fixtureGeneration;
    private readonly HashSet<uint> _fixtureKeys=[];
    private void FreezeFixture(Projectile q,HookEvents.Terraria.Projectile.UpdateEventArgs e)
    {
        if(q.active&&_fixtureKeys.Contains(q.key.bits)) e.ContinueExecution=false;
    }
    private NPC? _abigailTarget;
    private int _abigailHits;
    private float _abigailKB;
    private void AbigailStrike(NPC n,HookEvents.Terraria.NPC.StrikeNPCEventArgs e)
    {
        if(ReferenceEquals(n,_abigailTarget)&&e.entity is Player)
        { _abigailHits++; _abigailKB=e.knockBack; }
    }
    private int _damageGeneration=-1;
    private Microsoft.Xna.Framework.Vector2? _dryPosition;
    public override void Initialize()
    {
        _command=new Command(Handle,"originslab");
        Commands.ChatCommands.Add(_command);
        ServerApi.Hooks.GameUpdate.Register(this,Update);
        HookEvents.Terraria.Projectile.Update+=FreezeFixture;
        HookEvents.Terraria.NPC.StrikeNPC+=AbigailStrike;
    }
    // Inspect the exact deployed server's native method bodies. This does not
    // copy the game code. It verifies the flag constant at the send call.
    private static int NativeDodgeFlag(string name)
    {
        var fields=typeof(System.Reflection.Emit.OpCodes).GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);
        var codes=fields.Where(f=>f.FieldType==typeof(System.Reflection.Emit.OpCode))
            .Select(f=>(System.Reflection.Emit.OpCode)f.GetValue(null)!)
            .GroupBy(o=>o.Value).ToDictionary(g=>g.Key,g=>g.First());
        foreach(var method in typeof(Player).GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
            .Where(m=>m.Name.Contains(name,StringComparison.Ordinal)))
        {
            var il=method.GetMethodBody()?.GetILAsByteArray();
            if(il==null) continue;
            int packetAt=-1000,flag=0;
            for(int i=0;i<il.Length;)
            {
                int at=i;
                short key=il[i]==0xfe?unchecked((short)(0xfe00|il[i+1])):(short)il[i];
                i+=il[at]==0xfe?2:1;
                var op=codes[key];
                int n=op.OperandType switch
                {
                    System.Reflection.Emit.OperandType.InlineNone=>0,
                    System.Reflection.Emit.OperandType.ShortInlineI or System.Reflection.Emit.OperandType.ShortInlineBrTarget or System.Reflection.Emit.OperandType.ShortInlineVar=>1,
                    System.Reflection.Emit.OperandType.InlineVar=>2,
                    System.Reflection.Emit.OperandType.InlineI8 or System.Reflection.Emit.OperandType.InlineR=>8,
                    System.Reflection.Emit.OperandType.InlineSwitch=>4+4*BitConverter.ToInt32(il,i),
                    _=>4
                };
                if((op==System.Reflection.Emit.OpCodes.Ldc_I4_S&&il[i]==62)||
                    (op==System.Reflection.Emit.OpCodes.Ldc_I4&&BitConverter.ToInt32(il,i)==62))
                { packetAt=at;flag=0; }
                if(op==System.Reflection.Emit.OpCodes.Ldc_R4&&at-packetAt<100)
                {
                    float value=BitConverter.ToSingle(il,i);
                    if(value>=1f&&value<=16f&&value==(int)value) flag=(int)value;
                }
                if((op==System.Reflection.Emit.OpCodes.Call||op==System.Reflection.Emit.OpCodes.Callvirt)&&at-packetAt<100&&flag>0)
                {
                    try
                    {
                        var callee=method.Module.ResolveMethod(BitConverter.ToInt32(il,i));
                        if(callee?.DeclaringType?.Name=="NetMessage"&&callee.Name.Contains("SendData",StringComparison.Ordinal)) return flag;
                    }
                    catch(ArgumentException) { }
                }
                i+=n;
            }
        }
        return 0;
    }
    private void Handle(CommandArgs args)
    {
        if(args.Player.RealPlayer || args.Parameters.Count!=3) return;
        _requests.Enqueue((args.Parameters[0],args.Parameters[1],args.Parameters[2]));
    }
    private void Update(EventArgs args)
    {
        if(!_requests.TryDequeue(out var request)) return;
        try
        {
            var first=TShock.Players.FirstOrDefault(p=>p is { IsLoggedIn:true,Active:true } && p.Name==request.First);
            var last=TShock.Players.FirstOrDefault(p=>p is { IsLoggedIn:true,Active:true } && p.Name==request.Last);
            if(first==null || last==null) throw new InvalidOperationException("Jugadores de laboratorio ausentes.");
            if(request.Mode is "calendar-dawn" or "calendar-dusk" or "calendar-blood")
            {
                Main.dayTime=request.Mode=="calendar-dawn";
                Main.time=0;
                Main.bloodMoon=request.Mode=="calendar-blood";
                Console.WriteLine($"CALENDAR {request.Mode}");
                return;
            }
            if(request.Mode.StartsWith("abigail-"))
            {
                if(request.Mode=="abigail-report")
                {
                    Console.WriteLine(FormattableString.Invariant($"ABIGAIL_REPORT {_abigailHits} KB {_abigailKB:0.##} HP {_abigailTarget?.life}"));
                    return;
                }
                if(_abigailTarget!=null) _abigailTarget.active=false;
                foreach(var old in Main.projectile.Where(q=>q.active&&q.owner==last.Index&&(q.minion||q.sentry)))
                    old.active=false;
                _fixtureKeys.Clear();
                Main.hardMode=false;
                if(request.Mode=="abigail-clear")
                {
                    _abigailTarget=null;
                    Console.WriteLine("ABIGAIL_CLEAR");
                    return;
                }
                string[] parts=request.Mode.Split('-');
                bool ruthless=parts[1]=="ruthless";
                int counters=int.Parse(parts[2]);
                Main.hardMode=parts[3]=="hard";
                var actor=last.TPlayer;
                var item=new Item();
                item.SetDefaults(5114);
                if(ruthless&&!item.Prefix(PrefixID.Ruthless)) throw new InvalidOperationException("Prefijo no aplicado");
                for(int i=0;i<=counters;i++)
                {
                    int generation=++_fixtureGeneration;
                    var q=Projectile.NewProjectileSetup(new ProjectileKey(last.Index,11+generation%100,generation));
                    q.SetDefaults(i==counters?ProjectileID.AbigailMinion:ProjectileID.AbigailCounter);
                    q.owner=last.Index;
                    q.Center=actor.Center;
                    q.originalDamage=item.damage;
                    q.damage=actor.GetWeaponDamage(item);
                    q.knockBack=actor.GetWeaponKnockback(item,item.knockBack);
                    _fixtureKeys.Add(q.key.bits);
                    q.FinalizeProjectile();
                }
                int idx=NPC.NewNPC(new EntitySource_DebugCommand(),(int)actor.Center.X,(int)actor.Center.Y,NPCID.BlueSlime);
                _abigailTarget=Main.npc[idx];
                _abigailTarget.Center=actor.Center;
                _abigailTarget.life=_abigailTarget.lifeMax=20000;
                _abigailTarget.defense=100;
                _abigailTarget.aiStyle=-1;
                _abigailTarget.noGravity=true;
                _abigailTarget.knockBackResist=0.5f;
                _abigailHits=0;
                _abigailKB=-1;
                Console.WriteLine(FormattableString.Invariant($"ABIGAIL_FIXTURE {item.damage} KB {item.knockBack:0.##} PREFIX {item.prefix} COUNTERS {counters} HARD {Main.hardMode}"));
                return;
            }
            if(request.Mode=="summon-catalog")
            {
                var assembly=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="Origins");
                var support=assembly.GetType("Origins.Core.SummonSources")!;
                var appearance=assembly.GetType("Origins.Core.SoulAppearance")!;
                var role=support.GetMethod("Role")!;
                var family=support.GetMethod("Family")!;
                var specific=appearance.GetMethod("Specific")!;
                var rows=new List<string>();
                var failures=new List<string>();
                var valid=new HashSet<int>();
                for(int projId=1;projId<ProjectileID.Count;projId++)
                {
                    var native=new Projectile(); native.SetDefaults(projId);
                    if((!native.minion&&!native.sentry)||projId==ProjectileID.StardustGuardian) continue;
                    var kind=role.Invoke(null,[projId,native.minion,native.sentry,native.minionSlots,native.hostile])!.ToString();
                    int visual=(int)specific.Invoke(null,[projId])!;
                    if(kind=="None"||visual<=0) { failures.Add("source:"+projId); continue; }
                    var picture=new Projectile(); picture.SetDefaults(visual);
                    if(picture.minion||picture.sentry||picture.hostile||!picture.friendly||Main.projHostile[visual])
                    { failures.Add("visual:"+projId+":"+visual); continue; }
                    valid.Add(projId);
                    rows.Add($"{projId}:{family.Invoke(null,[projId])}:{visual}");
                }
                int items=0;
                var unmapped=new List<string>();
                for(int itemId=1;itemId<ItemID.Count;itemId++)
                {
                    var item=new Item(); item.SetDefaults(itemId);
                    if((!item.summon&&!item.sentry&&!item.DD2Summon)||item.damage<=0||
                       item.shoot<=0||item.shoot>=ProjectileID.Count||ProjectileID.Sets.IsAWhip[item.shoot]) continue;
                    if(valid.Contains(item.shoot)) items++;
                    else unmapped.Add($"{itemId}:{item.shoot}");
                }
                Console.WriteLine($"SUMMON_CATALOG {items} {rows.Count} ERRORS {failures.Count} UNSUPPORTED {unmapped.Count} TYPES {string.Join(',',rows)}");
                if(failures.Count>0||unmapped.Count>0)
                    Console.WriteLine($"SUMMON_DETAILS {string.Join(',',failures)} | {string.Join(',',unmapped)}");
                return;
            }
            if(request.Mode.StartsWith("summon-morph-"))
            {
                int fixtureType=int.Parse(request.Mode.Split('-')[^1]);
                var q=Main.projectile.Last(q=>q.active&&q.owner==last.Index&&q.key.bits!=0&&
                    _fixtureKeys.Contains(q.key.bits)&&q.type==ProjectileID.VenomSpider);
                q.SetDefaults(fixtureType);
                q.owner=last.Index;
                q.Center=last.TPlayer.Center;
                q.originalDamage=q.damage=10;
                Console.WriteLine($"SUMMON_MORPH {fixtureType}");
                return;
            }
            if(request.Mode.StartsWith("summon-fixture-")||request.Mode.StartsWith("summon-add-")||request.Mode.StartsWith("summon-zero-"))
            {
                if(!request.Mode.StartsWith("summon-add-"))
                {
                    foreach(var old in Main.projectile.Where(q=>q.active&&q.owner==last.Index&&(q.minion||q.sentry)))
                        old.active=false;
                    _fixtureKeys.Clear();
                }
                int fixtureType=int.Parse(request.Mode.Split('-')[^1]);
                int generation=++_fixtureGeneration;
                var q=Projectile.NewProjectileSetup(new ProjectileKey(last.Index,11+generation%100,generation));
                q.SetDefaults(fixtureType);
                q.owner=last.Index;
                q.Center=last.TPlayer.Center;
                q.originalDamage=q.damage=request.Mode.StartsWith("summon-zero-")?0:10;
                _fixtureKeys.Add(q.key.bits);
                q.FinalizeProjectile();
                Console.WriteLine($"SUMMON_FIXTURE {fixtureType}");
                return;
            }
            if(request.Mode=="soul-check")
            {
                var pictures=Main.projectile.Where(q=>q.active&&q.owner==255&&q.key.Spawner==255&&
                    (q.type==ProjectileID.Bubble||q.type==ProjectileID.ImpFireball)&&!q.minion).ToArray();
                Console.WriteLine($"SOUL_CHECK {pictures.Length} {pictures.Count(q=>q.damage==0&&q.originalDamage==0&&!q.friendly&&!q.hostile&&!q.tileCollide)}");
                return;
            }
            if(request.Mode=="minion-clear")
            {
                foreach(var q in Main.projectile.Where(q=>q.active&&q.owner==last.Index&&(q.minion||q.sentry))) q.active=false;
                _fixtureKeys.Clear();
                Console.WriteLine("MINION_CLEAR");
                return;
            }
            if(request.Mode=="minion-imp")
            {
                var q=Projectile.NewProjectileSetup(new ProjectileKey(last.Index,9,1));
                q.SetDefaults(ProjectileID.FlyingImp);
                q.owner=last.Index;
                q.Center=last.TPlayer.Center;
                q.originalDamage=q.damage=10;
                q.FinalizeProjectile();
                Console.WriteLine("MINION_IMP "+q.whoAmI);
                return;
            }
            if(request.Mode=="minion")
            {
                var actor=last.TPlayer;
                var q=Projectile.NewProjectileSetup(new ProjectileKey(last.Index,10,1));
                q.SetDefaults(266);
                q.owner=last.Index;
                q.Center=actor.Center;
                q.originalDamage=q.damage=10;
                q.FinalizeProjectile();
                actor.AddBuff(64,18000);
                int idx=NPC.NewNPC(new EntitySource_DebugCommand(),(int)actor.Center.X,(int)actor.Center.Y,NPCID.BlueSlime);
                var enemy=Main.npc[idx];
                enemy.Center=actor.Center;
                enemy.life=enemy.lifeMax=2000;
                enemy.defense=0;
                enemy.aiStyle=-1;
                enemy.noGravity=true;
                Console.WriteLine($"MINION {idx} {enemy.life}");
                return;
            }
            if(request.Mode=="fishing-equip")
            {
                var actor=last.TPlayer;
                actor.inventory[actor.selectedItem].SetDefaults(2289);
                Console.WriteLine("FISHING_EQUIPPED "+actor.HeldItem.fishingPole);
                return;
            }
            if(request.Mode=="luck-rolls")
            {
                var actor=last.TPlayer;
                float old=actor.luck;
                int hits=0, invalid=0;
                try
                {
                    actor.luck=0;
                    for(int i=0;i<20000;i++)
                    {
                        int result=actor.RollLuck(100);
                        if(result==0) hits++;
                        if(result<0||result>=100||actor.luck!=0) invalid++;
                    }
                }
                finally { actor.luck=old; }
                Console.WriteLine($"LUCK_ROLLS {hits} INVALID {invalid}");
                return;
            }
            if(request.Mode=="dodge-api")
            {
                foreach(var name in new[]{"ShadowDodge","NinjaDodge","BrainOfConfusionDodge"})
                {
                    var method=typeof(Player).GetMethod(name,System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,null,Type.EmptyTypes,null);
                    if(method==null) throw new InvalidOperationException("Método nativo ausente: "+name);
                    int flag=NativeDodgeFlag(name);
                    var actor=last.TPlayer;
                    actor.immune=false;actor.immuneTime=0;Array.Clear(actor.hurtCooldowns);
                    int hpBeforeDodge=actor.statLife;
                    method.Invoke(actor,null);
                    int frames=Math.Max(actor.immuneTime,actor.hurtCooldowns.Max());
                    Console.WriteLine($"DODGE_API {name} FLAG {flag} FRAMES {frames} HP_UNCHANGED {hpBeforeDodge==actor.statLife}");
                }
                last.TPlayer.immune=false;last.TPlayer.immuneTime=0;Array.Clear(last.TPlayer.hurtCooldowns);
                Console.WriteLine("DODGE_API END");
                return;
            }
            if(request.Mode=="dodge-state")
            {
                var actor=last.TPlayer;
                Console.WriteLine($"DODGE_STATE {actor.immuneTime} {actor.hurtCooldowns.Max()} HP {actor.statLife}");
                return;
            }
            if(request.Mode.StartsWith("hp",StringComparison.Ordinal))
            {
                Main.dayTime=request.Mode!="hp-night";
                if(request.Mode=="hp-jungle") last.TPlayer.ZoneJungle=true;
                Console.WriteLine($"[OriginsCombatLab] HP {last.Name} {last.TPlayer.statLife}/{last.TPlayer.statLifeMax}");
                return;
            }
            if(request.Mode=="lava-enter")
            {
                var player=last.TPlayer;
                _dryPosition=player.position;
                // Use an actual naturally generated lava pool; no fake wet flag,
                // no modifications to the world or client life.
                Microsoft.Xna.Framework.Vector2? wet=null;
                for(int tileY=Main.UnderworldLayer+8;tileY<Main.maxTilesY-10&&wet==null;tileY+=2)
                    for(int tileX=100;tileX<Main.maxTilesX-100;tileX+=4)
                    {
                        var candidate=new Microsoft.Xna.Framework.Vector2(tileX*16,tileY*16);
                        if(Collision.LavaCollision(candidate,player.width,player.height)&&
                            !Collision.SolidCollision(candidate,player.width,player.height))
                        { wet=candidate;break; }
                    }
                if(wet==null) throw new InvalidOperationException("No se encontró piscina natural de lava.");
                player.position=wet.Value; player.velocity=Microsoft.Xna.Framework.Vector2.Zero;
                Console.WriteLine($"LAVA_CONTACT {Collision.LavaCollision(player.position,player.width,player.height)}");
                return;
            }
            if(request.Mode=="lava-exit")
            {
                var player=last.TPlayer;
                if(_dryPosition==null) throw new InvalidOperationException("Posición seca ausente.");
                player.position=_dryPosition.Value; player.velocity=Microsoft.Xna.Framework.Vector2.Zero;
                Console.WriteLine($"LAVA_CONTACT {Collision.LavaCollision(player.position,player.width,player.height)}");
                return;
            }
            if(request.Mode=="lava-status")
            {
                var player=last.TPlayer;
                Console.WriteLine($"LAVA_STATUS {Collision.LavaCollision(player.position,player.width,player.height)} IMMUNE {player.lavaImmune}");
                return;
            }
            if(request.Mode=="damage-read")
            {
                if(_damageNpc<0||Main.npc[_damageNpc].generation!=_damageGeneration)
                    throw new InvalidOperationException("NPC de daño reciclado.");
                Console.WriteLine($"DAMAGE_READ {_damageNpc} {Main.npc[_damageNpc].life}");
                return;
            }
            if(request.Mode is "damage-surface" or "damage-hell")
            {
                bool hell=request.Mode=="damage-hell";
                // Choose a verified server coordinate rather than a client zone flag.
                last.TPlayer.position.Y=(Main.UnderworldLayer+(hell?20:-30))*16;
                int px=Math.Clamp((int)last.TPlayer.position.X+40,32,Main.maxTilesX*16-32);
                int py=(int)last.TPlayer.position.Y;
                int target=NPC.NewNPC(new EntitySource_DebugCommand(),px,py,NPCID.BlueSlime);
                if(target<0||target>=Main.maxNPCs) throw new InvalidOperationException("NPC de daño ausente.");
                var victim=Main.npc[target];
                victim.position=last.TPlayer.position+new Microsoft.Xna.Framework.Vector2(40,0);
                victim.life=victim.lifeMax=2000;
                victim.defense=0; victim.damage=0; victim.aiStyle=0;
                victim.noGravity=true; victim.noTileCollide=true; victim.velocity=Microsoft.Xna.Framework.Vector2.Zero;
                _damageNpc=target; _damageGeneration=victim.generation;
                Console.WriteLine($"DAMAGE_NPC {target} {victim.generation} {victim.life}");
                return;
            }
            int x=Math.Clamp((int)last.TPlayer.position.X+40,32,Main.maxTilesX*16-32);
            int y=Math.Clamp((int)last.TPlayer.position.Y,32,Main.maxTilesY*16-32);
            if(request.Mode=="protection-npc")
            {
                Main.dayTime=true;
                int target=NPC.NewNPC(new EntitySource_DebugCommand(),x,y,NPCID.BlueSlime);
                var source=Main.npc[target];
                source.position=last.TPlayer.position+new Microsoft.Xna.Framework.Vector2(24,0);
                source.damage=60;
                Console.WriteLine($"PROTECT_NPC {target} daño {source.damage}");
                return;
            }
            int type=request.Mode=="health-zombie"?NPCID.Zombie:request.Mode=="xp-boss"?NPCID.KingSlime:NPCID.BlueSlime;
            int id=NPC.NewNPC(new EntitySource_DebugCommand(),x,y,type);
            if(id<0||id>=Main.maxNPCs) throw new InvalidOperationException("No se creó el NPC.");
            var npc=Main.npc[id];
            npc.SpawnedFromStatue=request.Mode=="statue";
            if(request.Mode.StartsWith("health",StringComparison.Ordinal)) { Main.dayTime=request.Mode!="health-night"; npc.life=npc.lifeMax=200; }
            if(request.Mode=="xp-strong") npc.life=npc.lifeMax=350;
            if(request.Mode=="xp-elite") npc.life=npc.lifeMax=1200;
            if(request.Mode=="xp-boss") npc.life=npc.lifeMax=200;
            int before=npc.life;
            npc.StrikeNPC(5,0,1,false,false,0,first.TPlayer);
            int middle=npc.life;
            if(!npc.active||middle>=before||middle<=0) throw new InvalidOperationException("Primer golpe no válido.");
            npc.StrikeNPC(middle+100,0,1,false,false,0,last.TPlayer);
            if(npc.life>0 && npc.active) throw new InvalidOperationException("El segundo golpe no mató.");
            Console.WriteLine($"[OriginsCombatLab] caso {request.Mode} HP {before}/{middle}/{npc.life} finalizado");
        }
        catch(Exception e) { Console.WriteLine("[OriginsCombatLab] FALLO "+e); }
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)
        {
            if(_command!=null) Commands.ChatCommands.Remove(_command);
            ServerApi.Hooks.GameUpdate.Deregister(this,Update);
            HookEvents.Terraria.Projectile.Update-=FreezeFixture;
            HookEvents.Terraria.NPC.StrikeNPC-=AbigailStrike;
        }
        base.Dispose(disposing);
    }
}
