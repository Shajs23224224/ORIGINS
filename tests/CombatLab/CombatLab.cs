using Terraria;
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
    private int _damageGeneration=-1;
    private Microsoft.Xna.Framework.Vector2? _dryPosition;
    public override void Initialize()
    {
        _command=new Command(Handle,"originslab");
        Commands.ChatCommands.Add(_command);
        ServerApi.Hooks.GameUpdate.Register(this,Update);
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
        }
        base.Dispose(disposing);
    }
}
