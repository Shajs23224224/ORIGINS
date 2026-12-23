using Origins.Application;
using Origins.Core;
using TShockAPI;

namespace Origins.Integration;
public sealed partial class OriginsPlugin
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Session,AlienFusion> hackerLinks=new();
    private AlienFusion Gear(Session token,Progress state)=>state.Race=="hacker"?
        hackerLinks.GetOrAdd(token,_=>new AlienFusion(virtualProtection:false)):GetAlien(token,state).Fusion;
    private void HackerCommand(CommandArgs args)
    {
        var view=ProgressView(args.Player);
        if(view?.Saved is not { } profile||profile.State.Race!="hacker")
        {args.Player.SendErrorMessage("Comando exclusivo de Hacker.");return;}
        var action=args.Parameters.FirstOrDefault()?.ToLowerInvariant()??"fusion";
        FusionCommand(args,profile.State,Gear(view.Value.Session,profile.State),action);
    }
    private void FusionCommand(CommandArgs args,Progress state,AlienFusion fusion,string action)
    {
        var p=args.Player;
        if(!AlienFusion.Enabled(state)){p.SendErrorMessage(state.Race=="hacker"?"Fusión requiere Hacker nivel 10 o superior.":"Fusión requiere Alien nivel 100 o superior.");return;}
        if(_core?.Config?.Mode!="active"||!AlienAllowed(p))
        {p.SendErrorMessage("Fusión requiere modo active, SSC, estar vivo y permiso origins.skill.");return;}
        var input=args.Parameters;
        string cmd=state.Race=="hacker"?"/hacker":"/alien";
        if(action is "llenar" or "equipar" or "quitar" or "arrastre")
        {
            FusionFor(p,input.ToArray());return;
        }
        if(action=="defensa")
        {
            if(input.Count==2&&input[1].Equals("nativa",StringComparison.OrdinalIgnoreCase))fusion.NativeOnly();
            else if(input.Count==2&&input[1].Equals("virtual",StringComparison.OrdinalIgnoreCase))fusion.AllProtection();
            else if(input.Count==2&&input[1].Equals("auto",StringComparison.OrdinalIgnoreCase))fusion.AutoProtection();
            else if(input.Count!=1){p.SendErrorMessage(cmd+" defensa nativa/auto/virtual");return;}
            p.SendInfoMessage($"Protección virtual de reserva: {(fusion.ReserveProtection?"ACTIVA":"DESACTIVADA")} | vínculos manuales: {(fusion.VirtualProtection?"ACTIVA":"DESACTIVADA")}. Defensa nativa del servidor: {p.TPlayer.statDefense}.");
            p.SendInfoMessage("La protección virtual de los conjuntos inactivos compensa daño; no aumenta el número de defensa del cliente.");
            return;
        }
        if(action=="llenarvirtual")
        {
            if(input.Count!=2||!int.TryParse(input[1],out int id)||id<=0)
            {p.SendErrorMessage(cmd+" llenarvirtual <ID del accesorio>");return;}
            fusion.VirtualProtection=true;
            p.SendInfoMessage($"Vínculos virtuales nuevos: {fusion.Fill(p.TPlayer,id)}. No modifican el contador de defensa nativa.");
        }
        if(action=="limpiar"){fusion.Clear();p.SendInfoMessage("Vínculos retirados. Tu inventario sigue intacto.");return;}
        if(action is "vincular" or "desvincular")
        {
            bool add=action=="vincular";
            int bag=0;
            if(input.Count!=(add?4:3)||!int.TryParse(input[1],out int set)||set is <1 or >3||
               !int.TryParse(input[2],out int slot)||slot is <1 or >8||
               (add&&(!int.TryParse(input[3],out bag)||bag is <1 or >50)))
            {p.SendErrorMessage($"{cmd} vincular <equipo 1-3> <accesorio 1-8> <inventario 1-50> o {cmd} desvincular <equipo> <accesorio>");return;}
            if(!add){p.SendInfoMessage(fusion.Unbind(set-1,slot+2)?"Vínculo retirado.":"Sin vínculo.");return;}
            string error=fusion.Bind(p.TPlayer,set-1,slot+2,bag-1);
            if(error!=""){p.SendErrorMessage(error);return;}
            fusion.VirtualProtection=true;
            p.SendSuccessMessage($"Vínculo virtual E{set} A{slot} al inventario {bag}. No equipa un objeto ni aumenta la defensa nativa.");
        }
        List<string> lines=new();
        var sources=fusion.Breakdown(p.TPlayer,state,lines);
        var b=sources.Total;
        var applied=sources.Protection(fusion.ReserveProtection,fusion.VirtualProtection);
        p.SendInfoMessage($"Fusión automática | Equipo activo {p.TPlayer.CurrentLoadoutIndex+1} | Defensa nativa (servidor): {p.TPlayer.statDefense}.");
        p.SendInfoMessage($"Reserva automática: {sources.ReservePieces} piezas, {sources.SetBonuses} bonos de conjunto | defensa equivalente {sources.Reserve.Defense}, resistencia {sources.Reserve.Resist} pp, regen {sources.Reserve.HpPerSecond:F1} HP/s.");
        p.SendInfoMessage($"Vínculos manuales: {sources.ActiveLinks} | defensa equivalente {sources.Links.Defense}, resistencia {sources.Links.Resist} pp, regen {sources.Links.HpPerSecond:F1} HP/s.");
        p.SendInfoMessage($"Extras virtuales (no nativos): defensa equivalente {b.Defense}, resistencia {b.Resist} pp; regen {b.HpPerSecond:F1} HP/s.");
        p.SendInfoMessage($"Protección aplicada por compensación: defensa {applied.Defense}, resistencia {applied.Resist} pp antes del tope | reserva {(fusion.ReserveProtection?"ACTIVA":"DESACTIVADA")} | vínculos {(fusion.VirtualProtection?"ACTIVA":"DESACTIVADA")}.");
        p.SendInfoMessage($"Daño adicional % (crítico en pp) | cuerpo a cuerpo {b.Melee} ({b.MeleeCrit}), distancia {b.Ranged} ({b.RangedCrit}), magia {b.Magic} ({b.MagicCrit}), invocación {b.Summon}.");
        if(b.Brains>0||b.Shields>0)p.SendInfoMessage($"Cerebros {b.Brains} | probabilidad {b.DodgeChance*100:F2}% cada 4 s | Escudos de paladín {b.Shields} (defensa adicional, sin redirección virtual).");
        if(_tokens.TryGetValue(p.Index,out var session)&&HealthFor(session,_lifeEpoch.GetValueOrDefault(session,-1)) is { } life)
        {
            long now=Environment.TickCount64;
            lock(life.Armor){
                life.Armor.Update(fusion.ReserveProtection?ReserveArmor.Detect(p.TPlayer):0,now);
                p.SendInfoMessage(life.Armor.Status(now));
            }
        }
        if(input.Count==2&&input[1]=="detalle")foreach(string line in lines)p.SendInfoMessage(line);
        else p.SendInfoMessage($"{cmd} llenar 938 (real) | {cmd} equipar 2 5 (real) | {cmd} llenarvirtual 938 | {cmd} vincular 1 8 5 (virtual) | {cmd} defensa nativa/auto/virtual | {cmd} limpiar");
    }
}
