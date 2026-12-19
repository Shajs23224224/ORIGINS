using Origins.Application;

namespace Origins.Core;

// Membership, not a permission node: inheritance and wildcards do not authorize.
internal static class OwnerOperations
{
    public static bool Allowed(bool real,bool logged,bool active,string? effective,string? persisted)=>
        real&&logged&&active&&string.Equals(effective,"owner",StringComparison.Ordinal)&&
        string.Equals(persisted,"owner",StringComparison.Ordinal);

    public static (Change? Change,string Reason) Prepare(Profile profile,Rules rules,long actor,string action,int amount)
    {
        if(actor<=0||actor>int.MaxValue) return (null,"Propietario no válido.");
        return PrepareAuthorized(profile,rules,actor.ToString(System.Globalization.CultureInfo.InvariantCulture),action,amount);
    }

    public static (Change? Change,string Reason) PrepareConsole(Profile profile,Rules rules,string action,int amount)
        =>PrepareAuthorized(profile,rules,"console",action,amount);

    private static (Change? Change,string Reason) PrepareAuthorized(Profile profile,Rules rules,string source,string action,int amount)
    {
        var p=profile.State;
        if(!Races.Known(p.Race))
            return (null,"Perfil o propietario no válido.");
        if(action=="calidad"?amount is <0 or >6:action=="recurso"?amount is <0 or >100:amount is <1 or >1000000)
            return (null,"Cantidad inválida.");
        Progress next;
        switch(action)
        {
            case "calidad":
                next=p with { Evolution=p.Evolution with { GeneticQuality=amount } };
                break;
            case "xp":
                if(p.Xp>long.MaxValue-amount) return (null,"Límite de XP alcanzado.");
                long xp=p.Xp+amount;
                int level=Math.Max(p.Level,ExperienceEngine.Level(xp));
                int bonus=p.Race=="humano"?Math.Max(0,level/10-p.Level/10):0;
                next=p with { Xp=xp,Level=level,FreePoints=(int)Math.Min(1000000,(long)p.FreePoints+level-p.Level+bonus) };
                next=next with { Stage=RacialPassives.Stage(next,rules) };
                break;
            case "puntos":
                if(p.FreePoints>1000000-amount) return (null,"Límite de puntos alcanzado.");
                next=p with { FreePoints=p.FreePoints+amount };
                break;
            case "recurso":
                if(p.Race is not ("humano" or "vampiro")&&!p.Attributes.ContainsKey(RacialSkills.ResourceKey)&&p.Attributes.Count>=128)
                    return (null,"Capacidad de atributos agotada.");
                next=RacialSkills.SetResource(p,amount);
                if(amount==100) next=next with { Attributes=next.Attributes.Remove("or_res_frac") };
                break;
            case "noches":
                if(p.Race!="vampiro") return (null,"Noches: solo vampiros.");
                if(p.Evolution.LunarNights>long.MaxValue-amount) return (null,"Límite de noches alcanzado.");
                next=p with { Evolution=p.Evolution with { LunarNights=p.Evolution.LunarNights+amount } };
                break;
            default: return (null,"Acción desconocida.");
        }
        return (new(Guid.NewGuid(),"owner_"+action+"_"+source,profile.Revision,next),"");
    }
}
