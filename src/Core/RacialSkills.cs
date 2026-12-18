using Origins.Application;

namespace Origins.Core;

internal static class RacialSkills
{
    internal const string ResourceKey="recurso_racial";
    internal const int Capacity=100;
    public static int Resource(Progress state) => Math.Clamp(state.Race switch
    {
        "humano"=>state.Determination, "vampiro"=>state.Blood,
        _=>state.Attributes.GetValueOrDefault(ResourceKey,0)
    },0,Capacity);

    public static Progress SetResource(Progress state,int value)
    {
        value=Math.Clamp(value,0,Capacity);
        return state.Race switch
        {
            "humano"=>state with { Determination=value },
            "vampiro"=>state with { Blood=value },
            _=>state with { Attributes=state.Attributes.SetItem(ResourceKey,value) }
        };
    }

    public static (int Cost,int Duration,int Cooldown) Terms(RaceSpec race,Rules rules) =>
        race.Id=="vampiro" ? (rules.Frenzy.Cost,rules.Frenzy.DurationSeconds,rules.Frenzy.CooldownSeconds) :
            (race.Cost,race.Duration,race.Cooldown);

    public static (Change? Change,string Reason) Activate(Profile profile,Rules rules,long now,bool alive)
    {
        if(!alive || now<0 || !Races.All.TryGetValue(profile.State.Race,out var race)) return (null,"Raza o estado no válido.");
        var terms=Terms(race,rules);
        var skill=profile.State.Abilities.GetValueOrDefault(race.Skill,new Skill(1,0));
        if(race.Id=="vampiro" && Resource(profile.State)==0) return (null,"Recurso insuficiente.");
        if(skill.ReadyUtc>now) return (null,$"Enfriamiento: {skill.ReadyUtc-now}s.");
        if(Resource(profile.State)<terms.Cost) return (null,"Recurso insuficiente.");
        if(now>long.MaxValue-terms.Cooldown) return (null,"Reloj fuera de rango.");
        var next=SetResource(profile.State,Resource(profile.State)-terms.Cost);
        next=next with { Abilities=next.Abilities.SetItem(race.Skill,new Skill(Math.Max(1,skill.Rank),now+terms.Cooldown)) };
        return (new(Guid.NewGuid(),"racial_skill",profile.Revision,next),"");
    }

    // Solo se invoca con bajas verificadas. Nunca desde el paquete de golpe ni desde un NPC ambiental.
    public static Change? Reward(Profile profile,Rules rules,int npcType,bool boss)
    {
        var state=profile.State;
        if(npcType<=0 || !Races.Known(state.Race)) return null;
        int value=state.Race=="vampiro"?(boss?rules.Blood.BossKill:rules.Blood.NormalKill):(boss?10:3);
        var next=SetResource(state,Resource(state)+value);
        long xp=state.Xp>long.MaxValue-(boss?100:5)?long.MaxValue:state.Xp+(boss?100:5);
        int level=Math.Max(state.Level,(int)Math.Min(100,1+xp/1000));
        next=next with { Xp=xp,Level=level,FreePoints=(int)Math.Min(1000000,(long)state.FreePoints+level-state.Level) };
        next=next with { Stage=RacialPassives.Stage(next,rules) };
        if(state.Race=="slime")
        {
            string key="abs_"+npcType;
            var attrs=next.Attributes;
            if(attrs.ContainsKey(key)|| (attrs.Count<128 && attrs.Keys.Count(k=>k.StartsWith("abs_",StringComparison.Ordinal))<64))
                next=next with { Attributes=attrs.SetItem(key,Math.Min(1000000,attrs.GetValueOrDefault(key,0)+1)) };
        }
        return new(Guid.NewGuid(),"racial_kill",profile.Revision,next);
    }
}
