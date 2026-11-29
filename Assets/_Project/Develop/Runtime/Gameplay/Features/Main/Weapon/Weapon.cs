using System;
using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon
{
    public sealed class Weapon : IWeapon
    {
        private readonly WeaponConfig _config;
        private readonly IFireMode _fireMode;
        private readonly Transform _firePoint;
        private readonly IDamageble _attacker;
        private readonly GameObject _bulletPrefab;
        private readonly HitImpactService _hitImpacts;
        private readonly BulletTracerService _tracers;

        private Camera _aimCamera;
        private Func<Transform> _visualMuzzle;
        private Func<Action, bool> _scheduleShot;
        private Func<bool> _isAimingProvider;
        private int _magazineBonus;
        private float _spreadScale = 1f;
        private int _ammo;
        private int _reserveAmmo;
        private float _nextShotTime;
        private float _reloadEndTime;
        private float _currentSpreadDegrees;
        private float _lastShotTime = -999f;

        public event Action AmmoChanged;
        public event Action Fired;

        public Weapon(
            WeaponConfig config,
            IFireMode fireMode,
            Transform firePoint,
            IDamageble attacker,
            GameObject bulletPrefab = null,
            int? initialAmmo = null,
            int? initialReserveAmmo = null,
            Camera aimCamera = null,
            HitImpactService hitImpacts = null,
            BulletTracerService tracers = null)
        {
            _config = config;
            _fireMode = fireMode;
            _firePoint = firePoint;
            _attacker = attacker;
            _bulletPrefab = bulletPrefab;
            _aimCamera = aimCamera;
            _hitImpacts = hitImpacts;
            _tracers = tracers;
            _ammo = Mathf.Clamp(initialAmmo ?? config.MagazineSize, 0, config.MagazineSize);
            _reserveAmmo = Mathf.Max(0, initialReserveAmmo ?? config.ReserveAmmo);
            _currentSpreadDegrees = GetMinSpread(false);
        }

        public WeaponType Type => _config.Type;
        public int Ammo => _config.FireMode == WeaponFireMode.Stun && Time.time >= _nextShotTime ? MagazineSize : _ammo;
        public int ReserveAmmo => _reserveAmmo;
        public int MagazineSize => _config.MagazineSize + _magazineBonus;
        public int ReserveCapacity => _config.ReserveAmmo;
        public bool CanShoot => IsReloading == false && Ammo > 0 && Time.time >= _nextShotTime;
        public bool IsReloading => _reloadEndTime > 0f && Time.time < _reloadEndTime;
        public bool IsAutomatic => _config.IsAutomatic;
        public float ChargeNormalized => Mathf.Clamp01(1f - (_nextShotTime - Time.time) / Mathf.Max(_config.FireInterval, .01f));
        public float ReloadDuration => _config.ReloadDuration;

        public void SetVisualMuzzle(Func<Transform> visualMuzzle) => _visualMuzzle = visualMuzzle;
        public void SetShotScheduler(Func<Action, bool> scheduleShot) => _scheduleShot = scheduleShot;
        public Sprite HudIconActive => _config.HudIconActive;
        public GameObject ViewPrefab => _config.ViewPrefab;
        public Vector3 ViewLocalPosition => _config.ViewLocalPosition;
        public Vector3 ViewLocalEulerAngles => _config.ViewLocalEulerAngles;
        public Vector3 ViewLocalScale => _config.ViewLocalScale == Vector3.zero
            ? Vector3.one
            : _config.ViewLocalScale;

        public void SetAimCamera(Camera aimCamera)
        {
            _aimCamera = aimCamera;
        }

        public void SetAimingProvider(Func<bool> isAimingProvider)
        {
            _isAimingProvider = isAimingProvider;
        }

        public void Tick(float deltaTime)
        {
            UpdateSpreadRecovery(deltaTime);

            if (Ammo != _ammo)
                SetAmmo(Ammo);

            if (_reloadEndTime <= 0f || IsReloading)
                return;

            int needed = MagazineSize - _ammo;
            int taken = Mathf.Min(needed, _reserveAmmo);
            _ammo += taken;
            _reserveAmmo -= taken;
            _reloadEndTime = 0f;
            AmmoChanged?.Invoke();
        }

        public void Shoot()
        {
            if (CanShoot == false)
                return;

            if (_scheduleShot != null && _scheduleShot(FireNow))
                return;

            FireNow();
        }

        private void FireNow()
        {
            if (!CanShoot)
                return;

            bool isAiming = _isAimingProvider != null && _isAimingProvider();
            float spread = GetSpreadForShot(isAiming);

            _fireMode.Fire(new WeaponFireContext(
                _firePoint,
                _attacker,
                _config,
                _bulletPrefab,
                _aimCamera,
                _hitImpacts,
                isAiming,
                _tracers,
                spread * _spreadScale,
                _visualMuzzle?.Invoke()));

            ApplySpreadKick(isAiming);
            _lastShotTime = Time.time;
            _ammo = Ammo - 1;
            _nextShotTime = Time.time + _config.FireInterval;
            AmmoChanged?.Invoke();
            Fired?.Invoke();
        }

        public void Reload()
        {
            if (IsReloading || _ammo >= MagazineSize || _reserveAmmo <= 0)
                return;

            _reloadEndTime = Time.time + _config.ReloadDuration;
            AmmoChanged?.Invoke();
        }

        public void SetModifiers(int magazineBonus, float spreadScale)
        {
            _magazineBonus = magazineBonus;
            _spreadScale = spreadScale;
            SetAmmo(_ammo);
        }

        public void SetAmmo(int ammo)
        {
            _ammo = Mathf.Clamp(ammo, 0, MagazineSize);
            AmmoChanged?.Invoke();
        }

        public void SetReserveAmmo(int reserveAmmo)
        {
            _reserveAmmo = Mathf.Max(0, reserveAmmo);
            AmmoChanged?.Invoke();
        }

        private float GetSpreadForShot(bool isAiming)
        {
            float min = GetMinSpread(isAiming);
            float max = GetMaxSpread(isAiming);
            _currentSpreadDegrees = Mathf.Clamp(_currentSpreadDegrees, min, max);
            return _currentSpreadDegrees;
        }

        private void ApplySpreadKick(bool isAiming)
        {
            float max = GetMaxSpread(isAiming);
            _currentSpreadDegrees = Mathf.Min(
                max,
                _currentSpreadDegrees + Mathf.Max(0f, _config.SpreadPerShotDegrees));
        }

        private void UpdateSpreadRecovery(float deltaTime)
        {
            if (Time.time - _lastShotTime < _config.SpreadRecoveryDelay)
                return;

            bool isAiming = _isAimingProvider != null && _isAimingProvider();
            float min = GetMinSpread(isAiming);
            float recovery = Mathf.Max(0f, _config.SpreadRecoveryPerSecond) * deltaTime;
            _currentSpreadDegrees = Mathf.MoveTowards(_currentSpreadDegrees, min, recovery);
        }

        private float GetMinSpread(bool isAiming)
        {
            return Mathf.Max(0f, isAiming ? _config.AimSpreadDegrees : _config.HipSpreadDegrees);
        }

        private float GetMaxSpread(bool isAiming)
        {
            float min = GetMinSpread(isAiming);
            float max = isAiming ? _config.MaxAimSpreadDegrees : _config.MaxHipSpreadDegrees;
            return Mathf.Max(min, max);
        }
    }
}
