namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes
{
    public interface IFireMode
    {
        ShotFeedback Fire(WeaponFireContext context);
    }
}
