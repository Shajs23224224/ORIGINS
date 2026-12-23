using Terraria;
using Terraria.ID;
namespace Origins.Core;

[Flags] internal enum ArmorPower { None=0,Solar=1,Beetle=2,Holy=4 }
internal sealed class ReserveArmor
{
    internal static ArmorPower Identify(int head,int body,int legs)
    {
        if((head,body,legs)==(2763,2764,2765))return ArmorPower.Solar;
        if((head,body,legs)==(2199,2201,2202))return ArmorPower.Beetle;
        if(head is ItemID.HallowedHelmet or ItemID.HallowedMask or ItemID.HallowedHood or ItemID.HallowedHeadgear
            or ItemID.AncientHallowedHelmet or ItemID.AncientHallowedMask or ItemID.AncientHallowedHood or ItemID.AncientHallowedHeadgear
           && body is ItemID.HallowedPlateMail or ItemID.AncientHallowedPlateMail
           && legs is ItemID.HallowedGreaves or ItemID.AncientHallowedGreaves)return ArmorPower.Holy;
        return ArmorPower.None;
    }
    internal static ArmorPower Detect(Player p)
    {
        if(p.CurrentLoadoutIndex is <0 or >2)return 0;
        var native=Identify(p.GetEffectiveArmor(0).type,p.GetEffectiveArmor(1).type,p.GetEffectiveArmor(2).type);
        ArmorPower extra=0;
        for(int k=0;k<3;k++)if(k!=p.CurrentLoadoutIndex)
        {
            var r=p.Loadouts[k].Armor;
            if(r[0].IsAir||r[1].IsAir||r[2].IsAir)continue;
            extra|=Identify(r[0].type,r[1].type,r[2].type);
        }
        return extra&~native;
    }
    private ArmorPower powers;
    private int solar,bugs;
    private long nextSun,nextBug,ready,expires;
    private static void Charge(bool on,bool was,long now,int period,ref int count,ref long next)
    {
        if(!on||!was){count=0;next=now+period;return;}
        while(count<3&&now>=next){count++;next+=period;}
    }
    internal void Update(ArmorPower active,long now)
    {
        Charge((active&ArmorPower.Solar)!=0,(powers&ArmorPower.Solar)!=0,now,3000,ref solar,ref nextSun);
        Charge((active&ArmorPower.Beetle)!=0,(powers&ArmorPower.Beetle)!=0,now,3000,ref bugs,ref nextBug);
        if((active&ArmorPower.Holy)==0)expires=0;
        powers=active;
    }
    internal void Strike(long now)
    {
        if((powers&ArmorPower.Holy)!=0&&now>=ready&&now>=expires)expires=now+30000;
    }
    internal bool Dodge(long now)
    {
        if(now>=expires)return false;
        expires=0;ready=now+30000;return true;
    }
    internal (int Saved,bool Burst) Absorb(int remaining,long now)
    {
        if(remaining<=0)return default;
        bool burst=solar>0;
        int saved=(int)Math.Floor(remaining*(1-(burst?.8:1)*(1-.15*bugs))+1e-8);
        if(burst){nextSun=now+3000;solar--;}
        if(bugs>0)bugs--;
        nextBug=now+3000;
        return (Math.Clamp(saved,0,remaining-1),burst);
    }
    internal string Status(long now)=>"Reserva | Solar "+((powers&ArmorPower.Solar)!=0?$"{solar}/3":"—")+
        " | Escarabajos "+((powers&ArmorPower.Beetle)!=0?$"{bugs}/3":"—")+
        " | Sagrada "+((powers&ArmorPower.Holy)==0?"—":expires>now?"lista":ready>now?$"recarga {(ready-now+999)/1000} s":"ataca para activar");
}
