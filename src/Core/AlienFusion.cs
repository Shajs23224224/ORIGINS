using Origins.Application;
using Terraria;

namespace Origins.Core;

internal readonly record struct FusionStats(int Defense,int Resist,int Regen,int Melee,int Ranged,
    int Magic,int Summon,int MeleeCrit,int RangedCrit,int MagicCrit,int Brains=0,int Shields=0)
{
    public static FusionStats operator +(FusionStats a,FusionStats b)=>new(
        a.Defense+b.Defense,a.Resist+b.Resist,a.Regen+b.Regen,a.Melee+b.Melee,a.Ranged+b.Ranged,
        a.Magic+b.Magic,a.Summon+b.Summon,a.MeleeCrit+b.MeleeCrit,a.RangedCrit+b.RangedCrit,a.MagicCrit+b.MagicCrit,a.Brains+b.Brains,a.Shields+b.Shields);
    public double DodgeChance=>1-Math.Pow(5d/6,Brains);
    public bool Dodge(double roll)=>Brains>0&&roll>=0&&roll<DodgeChance;
    public double HpPerSecond=>Regen*.5;
    public LunarBonus Protect(LunarBonus b)=>b with {DefenseFlat=b.DefenseFlat+Defense,Resistance=Math.Min(95,b.Resistance+Resist)};
    public (int Damage,int Crit) Attack(Item held,Projectile? shot)
    {
        if(shot!=null)
        {
            if(shot.minion||shot.sentry||Terraria.ID.ProjectileID.Sets.MinionShot[shot.type])return (Summon,0);
            if(shot.magic)return (Magic,MagicCrit);
            if(shot.ranged)return (Ranged,RangedCrit);
            if(shot.melee)return (Melee,MeleeCrit);
        }
        return held.summon?(Summon,0):held.magic?(Magic,MagicCrit):held.ranged?(Ranged,RangedCrit):
            held.melee?(Melee,MeleeCrit):(Math.Min(Math.Min(Melee,Ranged),Math.Min(Magic,Summon)),0);
    }
}

// Reserve equipment and explicit inventory links are distinct sources. Physical
// stacking still uses vanilla; these totals must never include its active slots.
internal readonly record struct FusionBreakdown(FusionStats Reserve,FusionStats Links,int ReservePieces,int SetBonuses,int ActiveLinks)
{
    internal FusionStats Total=>Reserve+Links;
    internal FusionStats Protection(bool reserveEnabled,bool linksEnabled)=>
        (reserveEnabled?Reserve:default)+(linksEnabled?Links:default);
}

// One instance per authenticated session. No native item or SSC slot writes.
internal sealed class AlienFusion(bool virtualProtection=true,bool reserveProtection=true)
{
    private volatile bool _virtualProtection=virtualProtection;
    private volatile bool _reserveProtection=reserveProtection;
    // Keep the legacy property specifically for manual virtual links. Physical
    // commands/masks can switch it off without disabling the automatic reserve.
    internal bool VirtualProtection {get=>_virtualProtection;set=>_virtualProtection=value;}
    internal bool ReserveProtection {get=>_reserveProtection;set=>_reserveProtection=value;}
    internal void NativeOnly(){VirtualProtection=false;ReserveProtection=false;}
    internal void AutoProtection(){VirtualProtection=false;ReserveProtection=true;}
    internal void AllProtection(){VirtualProtection=true;ReserveProtection=true;}
    internal FusionStats Protection(Player p,Progress state)
    {
        bool reserve=ReserveProtection,manual=VirtualProtection;
        return !reserve&&!manual?default:Breakdown(p,state).Protection(reserve,manual);
    }
    internal static bool Enabled(Progress state)=>(Alien.Is(state)&&state.Level>=100)||(state.Race=="hacker"&&state.Level>=10);
    internal readonly record struct Link(int Bag,int Type,int Prefix);
    private readonly Dictionary<(int Set,int Slot),Link> links=new();
    private static Item[] Row(Player p,int set)=>set==p.CurrentLoadoutIndex?p.armor:p.Loadouts[set].Armor;
    private static bool Valid(Player p,int slot,Item item)=>!item.IsAir&&item.stack==1&&!item.vanity&&
        (!item.expertOnly||Main.expertMode)&&p.IsItemSlotUnlockedAndUsable(slot)&&p.UpdateEquips_CanItemGrantBenefits(slot,item);
    private static bool Empty(Player p,int set,int slot)=>slot==10||p.IsItemSlotUnlockedAndUsable(slot)&&
        Row(p,set)[slot].IsAir&&(set!=p.CurrentLoadoutIndex||p.GetEffectiveArmor(slot).IsAir);
    internal static FusionStats Value(int type,int prefix)
    {
        var stats=FusionCatalog.Piece(type)+FusionCatalog.Prefix(prefix);
        return stats with {Brains=type==3223?1:0,Shields=type==938?1:0};
    }
    private static FusionStats Value(Item item)
    {
        var stats=FusionCatalog.Piece(item.type);
        // The static catalogue contains measured numeric deltas. Use the
        // actual base defense as a fallback for any newer/uncatalogued armor,
        // then add the prefix exactly once.
        stats=stats with {Defense=Math.Max(stats.Defense,item.defense)};
        stats+=FusionCatalog.Prefix(item.accessory?item.prefix:0);
        return stats with {Brains=item.type==3223?1:0,Shields=item.type==938?1:0};
    }
    // Slot 10 is virtual. Never address armor[10], the social helmet.
    private static bool Linkable(Player p,int slot,Item item)=>item.accessory&&!item.IsAir&&item.stack==1&&!item.vanity&&
        (!item.expertOnly||Main.expertMode)&&(slot==10||Valid(p,slot,item));
    internal int Fill(Player p,int type)
    {
        int added=0;
        lock(links)
        {
            for(int bag=0;bag<50;bag++)
            {
                var item=p.inventory[bag];
                if(item.type!=type||!Linkable(p,10,item)||Value(item)==default||links.Values.Any(v=>v.Bag==bag))continue;
                for(int j=0;j<24;j++)
                {
                    int set=j/8,slot=3+j%8;
                    if(links.ContainsKey((set,slot))||!Empty(p,set,slot))continue;
                    links.Add((set,slot),new(bag,type,item.prefix));added++;break;
                }
            }
        }
        return added;
    }
    internal string Bind(Player p,int set,int slot,int bag)
    {
        if(set is <0 or >2||slot is <3 or >10||bag is <0 or >=50)return "Índices fuera de rango.";
        if(!Empty(p,set,slot))return "La ranura debe estar desbloqueada y vacía, sin equipo compartido.";
        var item=p.inventory[bag];
        if(!Linkable(p,slot,item)||Value(item)==default)return "Elige un accesorio con un bono de combate compatible.";
        lock(links)
        {
            if(links.ContainsKey((set,slot)))return "Ranura vinculada. Desvincúlala primero.";
            if(links.Values.Any(v=>v.Bag==bag))return "Esa casilla del inventario ya está vinculada.";
            links.Add((set,slot),new(bag,item.type,item.prefix));
            return "";
        }
    }
    internal bool Reserved(int set,int slot){lock(links)return links.ContainsKey((set,slot));}
    internal bool BagReserved(int bag){lock(links)return links.Values.Any(v=>v.Bag==bag);}
    internal bool Unbind(int set,int slot){lock(links)return links.Remove((set,slot));}
    internal int UnbindType(int type)
    {
        lock(links)
        {
            var keys=links.Where(x=>x.Value.Type==type).Select(x=>x.Key).ToArray();
            foreach(var key in keys)links.Remove(key);
            return keys.Length;
        }
    }
    internal int UnbindBag(int bag)
    {
        lock(links)
        {
            var keys=links.Where(x=>x.Value.Bag==bag).Select(x=>x.Key).ToArray();
            foreach(var key in keys)links.Remove(key);
            return keys.Length;
        }
    }
    internal void Clear(){lock(links)links.Clear();}
    internal FusionStats Read(Player p,Progress state,List<string>? report=null)=>Breakdown(p,state,report).Total;
    internal FusionBreakdown Breakdown(Player p,Progress state,List<string>? report=null)
    {
        if(!Enabled(state)||p.CurrentLoadoutIndex is <0 or >2)return default;
        FusionStats reserve=default,manual=default;
        int reservePieces=0,setBonuses=0,activeLinks=0;
        Span<int> shared=stackalloc int[10];
        for(int i=0;i<10;i++)
        {
            p.GetEffectiveArmor(i,out int? origin);
            shared[i]=origin??-1;
        }
        Span<int> armor=stackalloc int[3];
        for(int set=0;set<3;set++)
        {
            if(set==p.CurrentLoadoutIndex)continue;
            armor.Clear();
            var row=Row(p,set);
            for(int i=0;i<10;i++)
            {
                var item=row[i];
                if(!Valid(p,i,item))continue;
                if(i<3)armor[i]=item.type;
                if(shared[i]==set)
                {
                    report?.Add($"Equipo {set+1} · ranura {i+1} · ID {item.type} · ya aplicado nativamente (compartido)");
                    continue;
                }
                var stats=Value(item);
                reserve+=stats;
                reservePieces++;
                report?.Add($"Equipo {set+1} · {(i<3?"armadura":"accesorio")} · ID {item.type} prefijo {item.prefix}"+(stats==default?" · sin bono numérico compatible":""));
            }
            var bonus=FusionCatalog.Set(armor[0],armor[1],armor[2]);
            if(bonus!=default&&(shared[0]!=set||shared[1]!=set||(armor[2]!=0&&shared[2]!=set&&FusionCatalog.Set(armor[0],armor[1],0)==default)))
            {
                reserve+=bonus;
                setBonuses++;
                report?.Add($"Equipo {set+1} · bono de conjunto de armadura (defensa {bonus.Defense}, resistencia {bonus.Resist} pp, regen {bonus.HpPerSecond:F1} HP/s)");
            }
        }
        lock(links)
        {
            foreach(var ((set,slot),link) in links)
            {
                var item=p.inventory[link.Bag];
                bool ok=item.type==link.Type&&item.prefix==link.Prefix&&Linkable(p,slot,item)&&Empty(p,set,slot);
                if(ok){manual+=Value(item);activeLinks++;}
                report?.Add($"Vínculo E{set+1} A{slot-2} · inventario {link.Bag+1} · ID {link.Type} prefijo {link.Prefix} · "+(ok?"activo":"en pausa"));
            }
        }
        return new(reserve,manual,reservePieces,setBonuses,activeLinks);
    }
}
