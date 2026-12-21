namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType
{
    public enum WeaponType
    {
        Ak74 = 0,
        Usp = 1,
        Smg = Ak74,
        Shotgun = 3,
        // Save files may contain the legacy MP5 name as a dictionary key.
        MP5 = Shotgun,
        StunGun = 4,
    }
}
