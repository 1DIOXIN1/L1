using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes
{
    public enum ShotFeedback { None, Armor, Stun, Sensor, Destroyed }

    public readonly struct WeaponFireContext
    {
        public WeaponFireContext(
            Transform firePoint,
            IDamageble attacker,
            WeaponConfig config,
            GameObject bulletPrefab,
            Camera aimCamera,
            HitImpactService hitImpacts,
            bool isAiming,
            BulletTracerService tracers,
            float currentSpreadDegrees, bool suppressed = false, Transform visualMuzzle = null)
        {
            FirePoint = firePoint;
            VisualMuzzle = visualMuzzle != null ? visualMuzzle : firePoint;
            Attacker = attacker;
            Config = config;
            BulletPrefab = bulletPrefab;
            AimCamera = aimCamera;
            HitImpacts = hitImpacts;
            IsAiming = isAiming;
            Tracers = tracers;
            CurrentSpreadDegrees = currentSpreadDegrees;
            Suppressed = suppressed;
        }

        public Transform FirePoint { get; }
        public Transform VisualMuzzle { get; }
        public IDamageble Attacker { get; }
        public WeaponConfig Config { get; }
        public GameObject BulletPrefab { get; }
        public Camera AimCamera { get; }
        public HitImpactService HitImpacts { get; }
        public bool Suppressed { get; }
        public bool IsAiming { get; }
        public BulletTracerService Tracers { get; }
        public float CurrentSpreadDegrees { get; }
    }
}
