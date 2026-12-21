using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponFireType;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes
{
    public sealed class StunFireMode : IFireMode
    {
        private readonly RaycastShoot _shots;

        public StunFireMode(DamageableRegistry targets) => _shots = new RaycastShoot(targets);

        public ShotFeedback Fire(WeaponFireContext context) => _shots.Fire(context, stun: true);
    }
}
