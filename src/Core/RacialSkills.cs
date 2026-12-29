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
        if(!Races.All.TryGetValue(profile.State.Race,out var race) || race.External)
            return (null,"Esta raza utiliza un sistema de habilidades externo.");
        return AbilityCatalog.Activate(profile,AbilityCatalog.All[race.Skill],rules,now,alive);
    }

    // Solo se invoca con bajas verificadas. Nunca desde el paquete de golpe ni desde un NPC ambiental.
    public static Change? Reward(Profile profile,Rules rules,int npcType,bool boss,int maxHp=100,bool complete=true)
    {
        var state=profile.State;
        if(!Races.Known(state.Race) || Races.All[state.Race].External) return null;
        var reward=ExperienceEngine.Classify(npcType,maxHp,boss,complete);
        if(reward.Class==EnemyClass.None) return null;
        int value=state.Race=="vampiro"?(reward.BossResource?rules.Blood.BossKill:rules.Blood.NormalKill):(reward.BossResource?10:3);
        state=AttributeEngine.RewardFraction(state,"adaptabilidad","or_res_frac",value,out int extra);
        var next=SetResource(state,Resource(state)+value+extra);
        if(Resource(next)==Capacity) next=next with { Attributes=next.Attributes.Remove("or_res_frac") };
        next=next with { Evolution=ExperienceEngine.Credit(state.Evolution,reward) };
        next=ExperienceEngine.AddXp(next,rules,reward.Xp,reward.Class);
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
