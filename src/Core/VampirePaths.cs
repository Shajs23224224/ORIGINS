using Origins.Application;
namespace Origins.Core;
internal enum VampirePath { None, Berserker, Noble, Sanguine }
internal readonly record struct VampirePathBonus(double DamageMultiplier,double DrainBps,double HealingMultiplier,double Defense,double Resistance);
internal static class VampirePaths
{
    internal const string SpecKey="or_vamp_spec", PrimordialKey="or_vamp_prim";
    public static VampirePath Current(Progress p)=>p.Race=="vampiro"
        ?(VampirePath)Math.Clamp(p.Attributes.GetValueOrDefault(SpecKey),0,3):VampirePath.None;
    public static bool Primordial(Progress p)=>p.Race=="vampiro"&&p.Attributes.GetValueOrDefault(PrimordialKey)==1;
    public static bool Eligible(Progress p)=>p.Race=="vampiro"&&!Primordial(p)&&EvolutionEngine.VampirePrimordialMilestones(p.Evolution.AbsorbedHp,p.Evolution.BloodMoons);
    public static string Name(VampirePath path)=>path switch
        { VampirePath.Berserker=>"Berserker",VampirePath.Noble=>"Noble",VampirePath.Sanguine=>"Sanguíneo",_=>"Sin especialización" };
    public static VampirePath Parse(string id)=>Races.Normalize(id) switch
        { "berserker"=>VampirePath.Berserker,"noble"=>VampirePath.Noble,"sanguineo"=>VampirePath.Sanguine,_=>VampirePath.None };
    public static (Change? Change,string Reason) Choose(Profile profile,VampirePath path,bool alive)
    {
        var p=profile.State;
        if(!alive||p.Race!="vampiro"||(int)path<1||(int)path>3) return (null,"Especialización no disponible.");
        if(Current(p)!=VampirePath.None) return (null,"Especialización permanente ya elegida.");
        if(p.Attributes.Count>=128&&!p.Attributes.ContainsKey(SpecKey)) return (null,"Capacidad de atributos agotada.");
        return (new(Guid.NewGuid(),"vampire_specialize",profile.Revision,p with { Attributes=p.Attributes.SetItem(SpecKey,(int)path) }),"");
    }
    public static (Change? Change,string Reason) Unlock(Profile profile,bool alive)
    {
        var p=profile.State;
        if(!alive||!Eligible(p)) return (null,"Primordial no disponible o ya desbloqueado.");
        if(p.Attributes.Count>=128&&!p.Attributes.ContainsKey(PrimordialKey)) return (null,"Capacidad de atributos agotada.");
        return (new(Guid.NewGuid(),"vampire_primordial",profile.Revision,p with { Attributes=p.Attributes.SetItem(PrimordialKey,1) }),"");
    }
    public static VampirePathBonus Bonus(Progress p,int hp,int max)
    {
        double missing=max>0?1-Math.Clamp(hp/(double)max,0,1):0;
        var b=Current(p) switch
        {
            VampirePath.Berserker=>new VampirePathBonus(1+.25*missing,0,1,0,0),
            VampirePath.Noble=>new VampirePathBonus(1.1,0,1.1,8,10),
            VampirePath.Sanguine=>new VampirePathBonus(1,200,1.2,0,0),
            _=>new VampirePathBonus(1,0,1,0,0)
        };
        return Primordial(p)?b with { DamageMultiplier=b.DamageMultiplier*1.1,DrainBps=b.DrainBps+100,
            HealingMultiplier=b.HealingMultiplier*1.1,Defense=b.Defense+8,Resistance=b.Resistance+10 }:b;
    }
}
