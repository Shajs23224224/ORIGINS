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
    private NPC? _target;
    private Command? _command;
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
            if(request.Mode.StartsWith("hp",StringComparison.Ordinal))
            {
                if(request.Mode!="hp-read") Main.dayTime=request.Mode!="hp-night";
                if(request.Mode=="hp-jungle") last.TPlayer.ZoneJungle=true;
                Console.WriteLine($"[OriginsCombatLab] HP {last.Name} {last.TPlayer.statLife}/{last.TPlayer.statLifeMax}");
                return;
            }
            int x=Math.Clamp((int)last.TPlayer.position.X+40,32,Main.maxTilesX*16-32);
            int y=Math.Clamp((int)last.TPlayer.position.Y,32,Main.maxTilesY*16-32);
            if(request.Mode is "short" or "broad")
            {
                Main.dayTime=true;
                var actor=last.TPlayer;
                var item=new Item();
                item.SetDefaults(request.Mode=="short"?ItemID.CopperShortsword:ItemID.CopperBroadsword);
                actor.inventory[actor.selectedItem]=item;
                if(_target==null || !_target.active || _target.life<=0)
                {
                    int index=NPC.NewNPC(new EntitySource_DebugCommand(),x,y,NPCID.BlueSlime);
                    _target=Main.npc[index];
                }
                var slime=_target;
                slime.position=actor.position;
                slime.position.X+=30;
                int start=slime.life;
                int def=slime.defense;
                slime.StrikeNPC(item.damage,item.knockBack,1,false,false,0,actor);
                int left=Math.Max(0,slime.life);
                Console.WriteLine($"COPPER {request.Mode} item={item.type} base={item.damage} slime={slime.type} defense={def} before={start} after={left} damage={start-left}");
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
