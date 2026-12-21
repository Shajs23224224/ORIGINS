using Origins.Application;
using Terraria.ID;

namespace Origins.Core;

internal sealed record RaceSpec(string Id, string Name, string Resource, string Skill, string SkillName,
    int Buff, int Cost, int Duration, int Cooldown, string Description, bool Secret = false);

internal static class Races
{
    // Durations and cooldowns in seconds. Vanilla buff IDs are resolved against the pinned server.
    internal static readonly IReadOnlyDictionary<string,RaceSpec> All = new RaceSpec[]
    {
        new("humano","Humano","Determinación","superacion","Superación",BuffID.Ironskin,20,20,90,"Fortaleza y adaptación"),
        new("vampiro","Vampiro","Sangre","frenesi","Frenesí",BuffID.Regeneration,30,15,180,"Recuperación nocturna y absorción"),
        new("demonio","Demonio","Ira infernal","furia","Furia infernal",BuffID.Wrath,25,15,100,"Inmunidad a lava y bloques calientes; furia ofensiva"),
        new("angel","Ángel","Gracia divina","bendicion","Bendición celestial",BuffID.Lifeforce,25,20,120,"Vitalidad temporal"),
        new("elfo","Elfo","Esencia natural","afinidad","Afinidad natural",BuffID.Swiftness,20,25,90,"Movilidad temporal"),
        new("no_muerto","No muerto","Esencia necrótica","necrosis","Cuerpo necrótico",BuffID.Endurance,25,20,110,"Resistencia temporal, recuperación nocturna y Protección necrótica crítica"),
        new("licantropo","Licántropo","Instinto bestial","instinto","Instinto depredador",BuffID.Rage,25,20,100,"Ferocidad temporal"),
        new("draconido","Dracónido","Núcleo dracónico","llama","Llama dracónica",BuffID.Inferno,30,15,120,"Aura de fuego temporal"),
        new("nigromante","Nigromante","Esencia necrótica","legion","Legión de los muertos",BuffID.Summoning,25,60,120,"Invocador | Ejército eterno, Vínculo necrótico y Cosecha de almas"),
        new("enano","Enano","Tenacidad","fortaleza","Fortaleza ancestral",BuffID.Mining,20,25,90,"Minería temporal"),
        new("slime","Slime","Biomasa","amorfo","Cuerpo amorfo",BuffID.Regeneration,20,20,90,"Regeneración y registro de absorciones",true)
    }.ToDictionary(x=>x.Id,StringComparer.Ordinal);
    internal static bool Known(string code) => All.ContainsKey(code);
    internal static bool Allowed(string code, bool secret) => All.TryGetValue(code,out var race) && (!race.Secret || secret);
    internal static string Normalize(string input) => input.Trim().ToLowerInvariant()
        .Replace("á","a").Replace("é","e").Replace("í","i").Replace("ó","o").Replace("ú","u")
        .Replace('-','_').Replace(' ','_');

    internal static Change Choose(Profile profile, string code, bool secret, Rules rules, int? geneticRoll=null)
    {
        if(profile.State.Race != "sin_elegir" || !Allowed(code,secret))
            throw new InvalidOperationException("Elección inválida.");
        var race=All[code];
        var state=profile.State with { Race=code, Blood=code=="vampiro"?rules.Blood.Initial:0,
            Evolution=profile.State.Evolution with { GeneticQuality=(int)GeneticsEngine.Roll(geneticRoll??System.Security.Cryptography.RandomNumberGenerator.GetInt32(10000)) },
            Abilities=profile.State.Abilities.SetItem(race.Skill,new Skill(1,0)) };
        state=RacialSkills.SetResource(state,code=="vampiro"?rules.Blood.Initial:50);
        return new(Guid.NewGuid(), "race_select", profile.Revision, state);
    }
}

internal sealed class RaceChoices
{
    private readonly object _lock=new();
    private readonly Dictionary<Session,(string Race,long Expires)> _items=[];
    public bool Select(Session token, Profile p, string code, bool secret, long now)
    {
        lock(_lock)
        {
            foreach(var pair in _items.Where(x=>x.Value.Expires<=now).ToArray()) _items.Remove(pair.Key);
            if(p.AccountId!=token.AccountId || p.State.Race!="sin_elegir" || !Races.Allowed(code,secret)) return false;
            _items[token]=(code,checked(now+60000)); return true;
        }
    }
    public string? Confirm(Session token,Profile p,bool secret,long now)
    {
        lock(_lock)
            return _items.Remove(token,out var chosen) && chosen.Expires>now &&
                p.AccountId==token.AccountId && p.State.Race=="sin_elegir" && Races.Allowed(chosen.Race,secret)?chosen.Race:null;
    }
    public void Cancel(Session token) { lock(_lock) _items.Remove(token); }
    public void Clear() { lock(_lock) _items.Clear(); }
}
