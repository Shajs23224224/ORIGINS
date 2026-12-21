namespace Origins.Core;

internal enum GeneticQuality { Inferior, Common, Superior, Noble, Ancestral, Primordial, Divine }

internal static class GeneticsEngine
{
    public static GeneticQuality Roll(int roll) => roll switch
    {
        <0 or >=10000 => throw new ArgumentOutOfRangeException(nameof(roll)),
        <1000 => GeneticQuality.Inferior,
        <7000 => GeneticQuality.Common,
        <8500 => GeneticQuality.Superior,
        <9400 => GeneticQuality.Noble,
        <9800 => GeneticQuality.Ancestral,
        <9980 => GeneticQuality.Primordial,
        _ => GeneticQuality.Divine
    };
    public static string Trait(string race) => race switch
    {
        "humano"=>"Superación crítica", "vampiro"=>"Absorción sanguínea",
        "demonio"=>"Vitalidad infernal", "angel"=>"Gracia regenerativa",
        "elfo"=>"Simbiosis natural", "no_muerto"=>"Regeneración necrótica",
        "licantropo"=>"Depredación nocturna", "draconido"=>"Vitalidad dracónica",
        "nigromante"=>"Afinidad con los muertos","enano"=>"Tenacidad regenerativa", "slime"=>"Absorción adaptativa",
        _=>"Sin rasgo"
    };
    public static string Name(GeneticQuality quality) => quality switch
    {
        GeneticQuality.Inferior=>"Inferior", GeneticQuality.Common=>"Común",
        GeneticQuality.Superior=>"Superior", GeneticQuality.Noble=>"Noble",
        GeneticQuality.Ancestral=>"Ancestral", GeneticQuality.Primordial=>"Primordial",
        GeneticQuality.Divine=>"Divina", _=>"Desconocida"
    };
    public static int BasisPoints(GeneticQuality quality) => quality switch
    {
        GeneticQuality.Inferior=>9000,
        GeneticQuality.Common=>10000,
        GeneticQuality.Superior=>10500,
        GeneticQuality.Noble=>11000,
        GeneticQuality.Ancestral=>11500,
        GeneticQuality.Primordial=>12000,
        GeneticQuality.Divine=>12500,
        _=>throw new ArgumentOutOfRangeException(nameof(quality))
    };
    public static double Advantage(double racialAdvantage,GeneticQuality quality)
    {
        if(!double.IsFinite(racialAdvantage)) throw new ArgumentOutOfRangeException(nameof(racialAdvantage));
        return racialAdvantage<=0?racialAdvantage:racialAdvantage*BasisPoints(quality)/10000d;
    }
    public static int Accumulate(ref double fraction,double amount)
    {
        if(!double.IsFinite(amount)||amount<0||amount>int.MaxValue-1) throw new ArgumentOutOfRangeException(nameof(amount));
        double total=fraction+amount;
        int whole=(int)Math.Floor(total+1e-9);
        fraction=Math.Max(0,total-whole);
        return whole;
    }
    public static double Attribute(double baseline,double permanent,double temporary,double penalty,
        double racialAdvantage,GeneticQuality quality)
        => baseline+permanent+temporary+penalty+Advantage(racialAdvantage,quality);
}
