using Terraria.ID;
using Origins.Application;
namespace Origins.Core;

// Native luck is saturated at 1 by Terraria's RollLuck. Additional luck is
// represented by independent uniform opportunities, not extra loot spawns.
internal static class LuckEngine
{
    public static double Bonus(Progress p)=>AttributeEngine.Effective(p,"suerte")*.05;
    public static double DropBonus(Progress p)=>AttributeEngine.Effective(p,"suerte")*.01;
    public static (float Native,double Extra) Terms(Progress p,float vanilla)
    {
        double bonus=Bonus(p);
        if(bonus<=0||!float.IsFinite(vanilla)) return (vanilla,0);
        double total=vanilla+bonus;
        double overflow=Math.Max(0,total-1)-Math.Max(0,vanilla-1);
        return ((float)Math.Clamp(total,-1,1),Math.Max(0,overflow)+DropBonus(p));
    }
    // Native client-compatible fishing perks; no synthetic catches or item grants.
    // Points beyond these vanilla unlocks continue scaling server RollLuck and XP.
    public static (bool Lucky,bool Fishing,bool Sonar,bool Crate) NativeBonuses(Progress p,bool holdingRod)
    {
        double effective=AttributeEngine.Effective(p,"suerte");
        return (effective>=2,holdingRod&&effective>=5,holdingRod&&effective>=10,holdingRod&&effective>=20);
    }
    public static int FishingLuckTicks(double points,bool rod)=>!rod||points<40?180:points<100?18600:36600;
    public static double ChestChance(double points)=>points<=0?0:.8*points/(points+60);
    public static double RareChance(double points)=>points<=0?0:.6*points/(points+100);
    public const int NativeLeaseTicks=180;
    public const int NativeRefreshTicks=120;
    public static bool ShouldRefreshNative(int remaining,bool alreadyPresent,bool hasSpace)
        => (alreadyPresent||hasSpace)&&remaining<=NativeRefreshTicks;

    // Minimum preserves the native low-result luck convention and never
    // creates another item or calls the original drop rule twice.
    public static int Improve(int original,int range,double extra,Func<int,int> next,Func<double> unit)
    {
        if(range<=1||original<=0||original>=range||!double.IsFinite(extra)||extra<=0) return original;
        // For large investments sample the exact minimum of N uniform rolls
        // in O(log range), avoiding thousands of RNG calls per loot check.
        if(extra>8)
        {
            int n=(int)Math.Floor(extra);
            if(unit()<extra-n) n++;
            double u=unit();
            int lo=0,hi=original;
            while(lo<hi)
            {
                int mid=lo+(hi-lo)/2;
                double cdf=1-Math.Pow(1-(mid+1d)/range,n);
                if(u<cdf) hi=mid; else lo=mid+1;
            }
            return lo;
        }
        int whole=(int)Math.Floor(Math.Min(extra,8));
        double fractional=Math.Min(extra,8)-whole;
        int result=original;
        for(int i=0;i<whole&&result>0;i++) result=Math.Min(result,next(range));
        if(result>0&&fractional>0&&unit()<fractional)
            result=Math.Min(result,next(range));
        return result;
    }
}


internal sealed class ChestVisits
{
    private readonly (long Generation,int IndexPlusOne)[] states=new (long,int)[256];
    public bool Opened(int slot,long generation,int id)
    {
        var previous=states[slot];
        states[slot]=(generation,id+1);
        return id>=0&&(previous.Generation!=generation||previous.IndexPlusOne!=id+1);
    }
    internal sealed record Pool(string Name,int[] Common,int[] Rare);
    private static readonly Pool Basic=new("Madera y otros",[ItemID.HealingPotion,ItemID.Torch,ItemID.Wood,ItemID.Rope,ItemID.WoodenArrow,ItemID.Shuriken],[ItemID.BandofRegeneration,ItemID.MagicMirror,ItemID.CloudinaBottle,ItemID.HermesBoots,ItemID.Aglet]);
    private static readonly Pool Gold=new("Dorado",[ItemID.ObsidianSkinPotion,ItemID.SpelunkerPotion,ItemID.ShinePotion,ItemID.IronskinPotion,ItemID.MiningPotion],[ItemID.BandofRegeneration,ItemID.MagicMirror,ItemID.CloudinaBottle,ItemID.HermesBoots,ItemID.Extractinator,ItemID.LavaCharm]);
    private static readonly Pool Jungle=new("Selva",[ItemID.JungleSpores,ItemID.Stinger,ItemID.Vine,ItemID.Moonglow],[ItemID.AnkletoftheWind,ItemID.FeralClaws,ItemID.StaffofRegrowth,ItemID.FiberglassFishingPole]);
    private static readonly Pool Frost=new("Hielo",[ItemID.SnowBlock,ItemID.IceBlock,ItemID.Shiverthorn,ItemID.WarmthPotion],[ItemID.IceSkates,ItemID.BlizzardinaBottle,ItemID.FlurryBoots,ItemID.IceMirror]);
    private static readonly Pool Ocean=new("Agua",[ItemID.FishingPotion,ItemID.SonarPotion,ItemID.CratePotion,ItemID.JourneymanBait],[ItemID.BreathingReed,ItemID.Flipper,ItemID.Trident,ItemID.FiberglassFishingPole,ItemID.MasterBait]);
    private static readonly Pool Sky=new("Cielo",[ItemID.Feather,ItemID.FeatherfallPotion,ItemID.GravitationPotion,ItemID.FallenStar],[ItemID.Starfury,ItemID.ShinyRedBalloon,ItemID.LuckyHorseshoe]);
    private static readonly Pool Fire=new("Sombra",[ItemID.ObsidianSkinPotion,ItemID.Obsidian,ItemID.Fireblossom,ItemID.HellfireArrow],[ItemID.DarkLance,ItemID.Sunfury,ItemID.FlowerofFire,ItemID.Flamelash,ItemID.LavaCharm]);
    private static readonly Pool Sand=new("Desierto",[ItemID.AntlionMandible,ItemID.Cactus,ItemID.Waterleaf,ItemID.SandBlock],[ItemID.FlyingCarpet,ItemID.SandstorminaBottle,ItemID.PharaohsMask,ItemID.Extractinator]);
    private static readonly Pool Evil=new("Corrupción",[ItemID.RottenChunk,ItemID.WormTooth,ItemID.ShadowScale],[ItemID.Musket,ItemID.Vilethorn,ItemID.BallOHurt,ItemID.ScourgeoftheCorruptor]);
    private static readonly Pool Blood=new("Carmesí",[ItemID.Vertebrae,ItemID.TissueSample,ItemID.ObsidianSkinPotion],[ItemID.TheUndertaker,ItemID.CrimsonRod,ItemID.PanicNecklace,ItemID.VampireKnives]);
    private static readonly Pool Light=new("Bendición",[ItemID.CrystalShard,ItemID.SoulofLight,ItemID.PixieDust],[ItemID.LightShard,ItemID.FairyBell,ItemID.RainbowGun]);
    public static Pool Select(int tile,int style,bool plant,bool hard)
    {
        if(tile==467) return style is 10 or 12?Sand:Basic;
        if(tile!=21) return Basic;
        return style switch
        {
            1 or 2=>Gold,3 or 4=>Fire,10 or 18=>Jungle,11 or 22=>Frost,
            13=>Sky,17=>Ocean,19 when plant=>Evil,20 when plant=>Blood,21 when hard&&plant=>Light,
            _=>Basic
        };
    }
}
