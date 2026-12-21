using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponFireType;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes
{
    public sealed class PelletHitscanFireMode : IFireMode
    {
        private readonly RaycastShoot _shots;

        public PelletHitscanFireMode(DamageableRegistry targets) => _shots = new RaycastShoot(targets);

        public ShotFeedback Fire(WeaponFireContext context) => _shots.Fire(context, context.Config.PelletsPerShot);
    }
}
