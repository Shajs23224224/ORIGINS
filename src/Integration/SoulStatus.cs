using Terraria;
using Terraria.ID;
namespace Origins.Integration;
public sealed partial class OriginsPlugin
{
    // Only the status pass runs. Never spawn a second damaging projectile.
    private static Projectile SoulStatus(int family,int owner,int target)
    {
        int type=family switch
        {
            ProjectileID.FlyingImp=>ProjectileID.ImpFireball,
            ProjectileID.Hornet=>ProjectileID.HornetStinger,
            ProjectileID.Pygmy=>ProjectileID.PygmySpear,
            ProjectileID.SpiderHiver=>ProjectileID.BabySpider,
            ProjectileID.FrostHydra=>ProjectileID.FrostBlastFriendly,
            ProjectileID.StardustCellMinion=>ProjectileID.StardustCellMinionShot,
            ProjectileID.DeadCellsBarnacle=>ProjectileID.DeadCellsBarnacleShot,
            ProjectileID.PalworldMinionFoxsparks or ProjectileID.PalworldMinionTrustyFoxsparks=>ProjectileID.PalworldMinionFoxsparksFireball,
            ProjectileID.DD2FlameBurstTowerT1=>ProjectileID.DD2FlameBurstTowerT1Shot,
            ProjectileID.DD2FlameBurstTowerT2=>ProjectileID.DD2FlameBurstTowerT2Shot,
            ProjectileID.DD2FlameBurstTowerT3=>ProjectileID.DD2FlameBurstTowerT3Shot,
            ProjectileID.DD2ExplosiveTrapT1=>ProjectileID.DD2ExplosiveTrapT1Explosion,
            ProjectileID.DD2ExplosiveTrapT2=>ProjectileID.DD2ExplosiveTrapT2Explosion,
            ProjectileID.DD2ExplosiveTrapT3=>ProjectileID.DD2ExplosiveTrapT3Explosion,
            _=>family
        };
        var shot=new Projectile { type=type,owner=owner };
        if(type==ProjectileID.StardustCellMinionShot) shot.ai[1]=target;
        if(family==ProjectileID.PalworldMinionTrustyFoxsparks) shot.ai[1]=1;
        return shot;
    }
}
