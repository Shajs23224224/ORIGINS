using Origins.Application;
namespace Origins.Core;
internal static class AttributeEngine
{
    public const int MaxPoints=100_000;
    public static readonly IReadOnlyList<string> All=Array.AsReadOnly(new[]{"fuerza","vitalidad","resistencia","agilidad","inteligencia","espiritu","destreza","dominio","suerte","adaptabilidad"});
    public static string Affinity(string race)=>race switch
    {
        "humano"=>"adaptabilidad","vampiro"=>"espiritu","demonio"=>"fuerza","angel"=>"vitalidad",
        "elfo"=>"agilidad","no_muerto"=>"resistencia","licantropo"=>"destreza","draconido"=>"inteligencia",
        "nigromante"=>"inteligencia","enano"=>"dominio","slime"=>"suerte",_=>""
    };
    private static readonly IReadOnlyDictionary<string,string> Keys=All.ToDictionary(x=>x,x=>"or_stat_"+x,StringComparer.Ordinal);
    // Preserve historical display without treating old rows as allocated phase-12 stats.
    public static long DisplayTotal(Progress p)=>All.Sum(id=>(long)Points(p,id))+
        p.Attributes.Where(x=>!x.Key.StartsWith("or_",StringComparison.Ordinal)&&
            !x.Key.StartsWith("abs_",StringComparison.Ordinal)&&x.Key!=RacialSkills.ResourceKey).Sum(x=>(long)x.Value);
    public static string Key(string id)=>Keys[id];
    public static int Points(Progress p,string id)=>Keys.TryGetValue(id,out var key)?Math.Clamp(p.Attributes.GetValueOrDefault(key),0,MaxPoints):0;
    public static double Effective(Progress p,string id)
    {
        int n=Points(p,id);
        return n>0&&id==Affinity(p.Race)?GeneticsEngine.Attribute(n,0,0,0,n*.2,(GeneticQuality)p.Evolution.GeneticQuality):n;
    }
    public static (Change? Change,string Reason) Assign(Profile profile,string id,int amount,bool alive)
    {
        var p=profile.State;
        if(!alive||!Races.Known(p.Race)||!All.Contains(id)) return (null,"Atributo o estado no válido.");
        if(amount<=0||amount>MaxPoints||amount>p.FreePoints) return (null,"Puntos libres insuficientes o cantidad inválida.");
        int current=Points(p,id);
        if(amount>MaxPoints-current) return (null,$"Máximo {MaxPoints} puntos por atributo.");
        if(!p.Attributes.ContainsKey(Key(id))&&p.Attributes.Count>=128) return (null,"Capacidad de atributos agotada.");
        return (new(Guid.NewGuid(),"attribute_assign",profile.Revision,p with { FreePoints=p.FreePoints-amount,Attributes=p.Attributes.SetItem(Key(id),current+amount) }),"");
    }
    public static double DamagePercent(Progress p,bool critical)=>
        (EvolutionEngine.Humanoid(p)?35+Math.Min(40,Points(p,"adaptabilidad")*.5):0)+Effective(p,"fuerza")*.5+(critical?Effective(p,"destreza")*.5:0);
    public static double HealingFactor(Progress p)=>1+Effective(p,"vitalidad")*.005;
    public static double VitalPulse(Progress p)=>Effective(p,"vitalidad")*.05;
    // +4% de frecuencia de regeneración por punto efectivo de Vitalidad.
    public static double RecoveryFrequency(Progress p)=>1+Effective(p,"vitalidad")*.04;
    public static double DrainBps(Progress p)=>Effective(p,"espiritu")*5;
    // Resistencia no concede defensa plana; concede reducción porcentual.
    public static double Resistance(Progress p)=>Effective(p,"resistencia")*.25;
    public static bool NativeResistance(Progress p)=>Resistance(p)>=10;
    public static double Speed(Progress p)=>Effective(p,"agilidad")*.5;
    public static double DurationFactor(Progress p)=>1+Effective(p,"inteligencia")*.01;
    public static double CooldownFactor(Progress p)=>Math.Max(0,1-Effective(p,"dominio")*.0025);
    // Persistent millionths of XP/resource. No investment preserves previous rewards.
    public static Progress RewardFraction(Progress p,string id,string carryKey,int raw,out int extra)
    {
        extra=0; double percent=Effective(p,id)*.5;
        if(raw<=0||percent<=0||(!p.Attributes.ContainsKey(carryKey)&&p.Attributes.Count>=128)) return p;
        long units=Math.Clamp(p.Attributes.GetValueOrDefault(carryKey),0,999999)+(long)Math.Round(raw*percent*10000,MidpointRounding.AwayFromZero);
        extra=(int)Math.Min(int.MaxValue,units/1000000);
        int remainder=(int)(units%1000000);
        return p with { Attributes=remainder==0?p.Attributes.Remove(carryKey):p.Attributes.SetItem(carryKey,remainder) };
    }
}

