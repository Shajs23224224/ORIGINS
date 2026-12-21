using Origins.Application;
using Terraria.ID;

namespace Origins.Core;

internal enum AbilityKind { Activa, Pasiva, Transformacion }
internal enum AbilityState { Bloqueada, Disponible, Pendiente, Activa, Enfriamiento }
internal sealed record AbilitySpec(string Race,string Id,string Name,AbilityKind Kind,int MaxRank,
    int MinLevel,int Cost,int Duration,int Cooldown,int Buff,int ExtraBuff,string Trigger)
{
    // Todas las habilidades temporales comparten una única ranura por vida.
    public int MaxStacks => Kind==AbilityKind.Pasiva?0:1;
    public int LevelFor(int rank) => Kind==AbilityKind.Transformacion?MinLevel+3*(rank-1):rank==1?MinLevel:3*(rank-1);
}

// Catálogo explícito: los identificadores de las activas de fases 4–7 no cambian.
internal static class AbilityCatalog
{
    private static readonly (string Race,string Passive,string PassiveName,string Trigger,string Form,string FormName,int Buff,int Extra)[] Definitions =
    [
        ("humano","resiliencia","Resiliencia","Impacto crítico vital","forma_heroica","Forma heroica",BuffID.Endurance,BuffID.Wrath),
        ("vampiro","sed_nocturna","Sed nocturna","Impacto y noche","forma_nocturna","Forma nocturna",BuffID.Swiftness,BuffID.Rage),
        ("demonio","sacrificio","Sacrificio infernal","Impacto bajo Furia y baja","forma_infernal","Forma infernal",BuffID.Inferno,BuffID.Rage),
        ("angel","luz_vital","Luz vital","Pulso diurno","forma_celestial","Forma celestial",BuffID.Regeneration,BuffID.Endurance),
        ("elfo","savia","Savia ancestral","Pulso en jungla","forma_silvestre","Forma silvestre",BuffID.Regeneration,BuffID.Swiftness),
        ("no_muerto","vigor_necrotico","Vigor necrótico","Pulso y baja nocturnos","forma_lich","Forma lich",BuffID.Ironskin,BuffID.Regeneration),
        ("licantropo","olfato","Olfato depredador","Impacto nocturno","forma_bestial","Forma bestial",BuffID.Swiftness,BuffID.Wrath),
        ("draconido","calor_interno","Calor interno","Impacto bajo Llama y baja","forma_draconica","Forma dracónica",BuffID.Wrath,BuffID.Endurance),
        ("nigromante","ejercito_eterno","Ejército eterno","Esbirros +2% por unidad | Vínculo 3% | Cosecha por bajas","forma_espectral","Forma espectral",BuffID.Endurance,BuffID.Regeneration),
        ("enano","aguante","Aguante ancestral","Baja con HP bajo y pulso activo","forma_titan","Forma titán",BuffID.Ironskin,BuffID.Endurance),
        ("slime","adaptacion","Adaptación","Impacto y especies registradas","forma_colosal","Forma colosal",BuffID.Endurance,BuffID.Swiftness)
    ];

    public static readonly IReadOnlyDictionary<string,AbilitySpec> All = Build();
    private static readonly IReadOnlyDictionary<string,AbilitySpec> Passives = All.Values
        .Where(x=>x.Kind==AbilityKind.Pasiva).ToDictionary(x=>x.Race,StringComparer.Ordinal);

    private static IReadOnlyDictionary<string,AbilitySpec> Build()
    {
        var list=new Dictionary<string,AbilitySpec>(StringComparer.Ordinal);
        foreach(var d in Definitions)
        {
            var r=Races.All[d.Race];
            int max=d.Race=="vampiro"?1:3;
            var active=new AbilitySpec(r.Id,r.Skill,r.SkillName,AbilityKind.Activa,max,1,r.Cost,r.Duration,r.Cooldown,r.Buff,0,"Comando");
            var passive=new AbilitySpec(r.Id,d.Passive,d.PassiveName,AbilityKind.Pasiva,max,1,0,0,0,0,0,d.Trigger);
            var transform=new AbilitySpec(r.Id,d.Form,d.FormName,AbilityKind.Transformacion,3,6,40,18,180,d.Buff,d.Extra,"Comando; modo active");
            foreach(var skill in new[]{active,passive,transform}) list.Add(skill.Id,skill);
        }
        return list;
    }

    public static IEnumerable<AbilitySpec> ForRace(string race) => All.Values.Where(x=>x.Race==race);

    public static int Rank(Progress p,AbilitySpec spec)
    {
        if(p.Race!=spec.Race) return 0;
        int innate=spec.Kind==AbilityKind.Transformacion?0:1;
        return Math.Clamp(p.Abilities.GetValueOrDefault(spec.Id,new Skill(innate,0)).Rank,innate,spec.MaxRank);
    }

    public static int PassiveBonus(Progress p)
    {
        // Innata de rango 1 para fichas antiguas; no necesita migrar filas.
        return Passives.TryGetValue(p.Race,out var spec)?Rank(p,spec)-1:0;
    }

    public static (int Cost,int Duration,int Cooldown) Terms(Progress p,AbilitySpec spec,Rules rules)
    {
        if(spec.Race=="vampiro"&&spec.Kind==AbilityKind.Activa)
            return AdjustedTerms(p,rules.Frenzy.Cost,rules.Frenzy.DurationSeconds,rules.Frenzy.CooldownSeconds);
        int rank=Math.Max(1,Rank(p,spec));
        return AdjustedTerms(p,spec.Cost,spec.Duration+(spec.Kind==AbilityKind.Pasiva?0:2*(rank-1)),spec.Cooldown);
    }

    private static (int Cost,int Duration,int Cooldown) AdjustedTerms(Progress p,int cost,int duration,int cooldown)
    {
        int seconds=(int)Math.Clamp(Math.Round(GeneticsEngine.Advantage(duration,(GeneticQuality)p.Evolution.GeneticQuality)*AttributeEngine.DurationFactor(p),MidpointRounding.AwayFromZero),0,86400);
        int ready=(int)Math.Ceiling(cooldown*AttributeEngine.CooldownFactor(p));
        if(AttributeEngine.Points(p,"dominio")>0||AttributeEngine.Points(p,"inteligencia")>0) ready=Math.Max(ready,seconds);
        return (cost,seconds,ready);
    }

    public static AbilityState State(Progress p,AbilitySpec spec,Rules rules,long utc,bool alive,string? active=null,string? pending=null)
    {
        if(p.Race!=spec.Race||Rank(p,spec)==0||p.Level<spec.LevelFor(1)) return AbilityState.Bloqueada;
        if(spec.Id==pending) return AbilityState.Pendiente;
        if(spec.Id==active) return AbilityState.Activa;
        if(p.Abilities.GetValueOrDefault(spec.Id).ReadyUtc>utc) return AbilityState.Enfriamiento;
        if(!alive || (spec.Kind==AbilityKind.Pasiva && (rules.Mode!="active"||RacialSkills.Resource(p)==0)) ||
           (spec.Kind!=AbilityKind.Pasiva &&
           (active!=null||pending!=null||RacialSkills.Resource(p)<Terms(p,spec,rules).Cost||
           (p.Race=="vampiro"&&RacialSkills.Resource(p)==0))) ||
           (spec.Kind==AbilityKind.Transformacion&&rules.Mode!="active")) return AbilityState.Bloqueada;
        return AbilityState.Disponible;
    }

    public static (Change? Change,string Reason) Activate(Profile profile,AbilitySpec spec,Rules rules,long now,bool alive)
    {
        var p=profile.State;
        if(!alive||now<0||p.Race!=spec.Race) return (null,"Raza o estado no válido.");
        if(spec.Kind==AbilityKind.Pasiva) return (null,"Habilidad pasiva: se activa por su condición.");
        int rank=Rank(p,spec);
        if(rank==0||p.Level<spec.LevelFor(1)) return (null,"Habilidad bloqueada. Aprende la habilidad primero.");
        if(spec.Kind==AbilityKind.Transformacion&&rules.Mode!="active") return (null,"Transformación requiere modo active.");
        var terms=Terms(p,spec,rules);
        var previous=p.Abilities.GetValueOrDefault(spec.Id,new Skill(rank,0));
        if(p.Race=="vampiro"&&RacialSkills.Resource(p)==0) return (null,"Recurso insuficiente.");
        if(previous.ReadyUtc>now) return (null,$"Enfriamiento: {previous.ReadyUtc-now}s.");
        if(RacialSkills.Resource(p)<terms.Cost) return (null,"Recurso insuficiente.");
        if(now>long.MaxValue-terms.Cooldown) return (null,"Reloj fuera de rango.");
        var next=RacialSkills.SetResource(p,RacialSkills.Resource(p)-terms.Cost);
        next=next with { Abilities=next.Abilities.SetItem(spec.Id,new Skill(rank,now+terms.Cooldown)) };
        return (new(Guid.NewGuid(),"racial_skill",profile.Revision,next),"");
    }

    public static (Change? Change,string Reason) Train(Profile profile,AbilitySpec spec,bool alive,bool learn)
    {
        var p=profile.State;
        if(!alive||p.Race!=spec.Race) return (null,"Raza o estado no válido.");
        int rank=Rank(p,spec);
        if(learn&&rank!=0) return (null,"Habilidad ya aprendida.");
        if(!learn&&rank==0) return (null,"Aprende la habilidad primero.");
        if(rank>=spec.MaxRank) return (null,"Rango máximo.");
        if(p.Level<spec.LevelFor(rank+1)) return (null,$"Requiere nivel {spec.LevelFor(rank+1)}.");
        if(p.FreePoints<1) return (null,"Necesitas un punto libre.");
        long ready=p.Abilities.GetValueOrDefault(spec.Id).ReadyUtc;
        var next=p with { FreePoints=p.FreePoints-1,Abilities=p.Abilities.SetItem(spec.Id,new Skill(rank+1,ready)) };
        return (new(Guid.NewGuid(),"skill_train",profile.Revision,next),"");
    }
}

// El gasto es persistente; la reserva y el efecto son temporales y exclusivos de una vida.
// Un callback de SQLite nunca puede iniciar dos habilidades ni heredar una reserva.
internal sealed class AbilityLife
{
    private readonly object gate=new();
    private string? active,pending;
    private long until;
    private bool cancelled;
    public (string? Active,string? Pending,long Until) Inspect(long now)
    {
        lock(gate)
        {
            if(now>=until) { active=null; until=0; }
            return (active,pending,until);
        }
    }
    public bool TryBegin(string id,long now)
    {
        lock(gate)
        {
            if(cancelled||pending!=null||(active!=null&&now<until)) return false;
            active=null;until=0;pending=id;return true;
        }
    }
    public bool Complete(string id,long now,int duration)
    {
        lock(gate)
        {
            if(cancelled||pending!=id||duration<=0||now>long.MaxValue-1000L*duration) return false;
            pending=null;active=id;until=now+1000L*duration;return true;
        }
    }
    public void Abandon(string id) { lock(gate) if(pending==id) pending=null; }
    public void Cancel() { lock(gate) { cancelled=true;pending=null;active=null;until=0; } }
}

