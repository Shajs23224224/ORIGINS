using Terraria.ID;
namespace Origins.Core;
internal readonly record struct SoulWeapon(int Sprite,float Speed,bool Guided=false)
{
    // Pixels per game tick. Avoid client AI that requires a parent projectile.
    public static SoulWeapon For(int family)=>SummonSources.Family(family) switch
    {
        ProjectileID.Hornet=>new(ProjectileID.HornetStinger,10),
        ProjectileID.FlyingImp=>new(ProjectileID.ImpFireball,11),
        ProjectileID.Pygmy=>new(ProjectileID.PygmySpear,10),
        ProjectileID.StardustCellMinion=>new(ProjectileID.PulseBolt,13,true),
        ProjectileID.Retanimini=>new(ProjectileID.MiniRetinaLaser,16),
        ProjectileID.UFOMinion=>new(ProjectileID.UFOLaser,24),
        ProjectileID.Tempest=>new(ProjectileID.MiniSharkron,10),
        ProjectileID.PalworldMinionFoxsparks or ProjectileID.PalworldMinionTrustyFoxsparks=>new(ProjectileID.PalworldMinionFoxsparksFireball,10),
        ProjectileID.ClayPotMinion or ProjectileID.ForbiddenMinion=>new(ProjectileID.ForbiddenMinionShot,10),
        ProjectileID.FrostHydra=>new(ProjectileID.FrostBlastFriendly,14),
        ProjectileID.SpiderHiver=>new(ProjectileID.SpiderEgg,10),
        ProjectileID.MoonlordTurret=>new(ProjectileID.MiniRetinaLaser,30),
        ProjectileID.DD2FlameBurstTowerT1=>new(ProjectileID.DD2FlameBurstTowerT1Shot,10),
        ProjectileID.DD2FlameBurstTowerT2=>new(ProjectileID.DD2FlameBurstTowerT2Shot,12),
        ProjectileID.DD2FlameBurstTowerT3=>new(ProjectileID.DD2FlameBurstTowerT3Shot,14),
        ProjectileID.DD2BallistraTowerT1 or ProjectileID.DD2BallistraTowerT2 or ProjectileID.DD2BallistraTowerT3=>new(ProjectileID.DD2BallistraProj,17),
        ProjectileID.HoundiusShootius=>new(ProjectileID.HoundiusShootiusFireball,13),
        ProjectileID.DeadCellsBarnacle=>new(ProjectileID.DeadCellsBarnacleShot,12),
        _=>default
    };
}
