namespace Origins.Core;

internal enum GeneticQuality { Inferior, Common, Superior, Noble, Ancestral, Primordial, Divine }

internal static class GeneticsEngine
{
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
    public static double Attribute(double baseline,double permanent,double temporary,double penalty,
        double racialAdvantage,GeneticQuality quality)
        => baseline+permanent+temporary+penalty+Advantage(racialAdvantage,quality);
}
