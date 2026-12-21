namespace Origins.Core;

internal static class Necromancer
{
    public static (string Name,int Slots) Rank(int level)=>level switch
    {
        >=1000=>("Nigromante Primordial",250),
        >=500=>("Dios de la Nigromancia",200),
        >=250=>("Emperador de la Muerte",150),
        >=100=>("Señor de la Muerte",100),
        >=50=>("Lich",60),
        >=25=>("Archinigromante",35),
        _=>("Nigromante",20)
    };

    public static int Capacity(int level,bool legion)
    {
        int n=Rank(level).Slots;
        return legion?n+n/2:n;
    }

    public static int Damage(int damage,int count,int souls) =>
        (int)Math.Clamp(Math.Round(damage*(1+0.02*Math.Clamp(count,0,375)+0.01*Math.Clamp(souls,0,20))),0,10000);

    public static int Wave(int count,int phase)=>count/4+(phase<count%4?1:0);
    public static int HarvestSeconds(int bonus)=>10+2*bonus;
}
