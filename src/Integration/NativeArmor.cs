using Terraria;
using TShockAPI;
namespace Origins.Integration;
public sealed partial class OriginsPlugin
{
    private void NativeHolyFrames(TSPlayer p)
    {
        try
        {
            p.TPlayer.ShadowDodge();
            NetMessage.SendData(62,-1,-1,null,p.Index,2f);
        }
        catch(Exception e){Error("Protección sagrada de reserva",e);}
    }
    private void NativeSolarBurst(TSPlayer p)
    {
        var actor=p.TPlayer;
        if(Main.myPlayer!=255)return;
        try
        {
            // Server-owned so a client cannot independently apply a second strike.
            int index=Projectile.NewProjectile(new Terraria.DataStructures.EntitySource_Parent(actor),
                actor.Center.X,actor.Center.Y,0f,0f,608,(int)(150f*actor.meleeDamage),15f,Main.myPlayer);
            if(index<0||index>=Main.maxProjectiles)return;
            var burst=Main.projectile[index];
            if(!burst.active||burst.type!=608||burst.owner!=255)return;
            NetMessage.SendData(27,-1,-1,null,index);
            burst.Kill();
        }
        catch(Exception e){Error("Explosión solar de reserva",e);}
    }
}
