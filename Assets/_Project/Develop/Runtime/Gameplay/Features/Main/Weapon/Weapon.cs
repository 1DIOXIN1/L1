using System;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon
{
    internal enum ShellReloadStage { None, Start, Insert, End }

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
        private float _aimSpreadScale = 1f;
        private float _spreadKickScale = 1f;
        private Vector3 _recoilScale = Vector3.one;
        private int _burstIndex;
        private readonly Player _player;
        private int _ammo;
        private int _reserveAmmo;
        private float _nextShotTime;
        private float _reloadEndTime;

        // The socket's Seated marker is frame 31 of the 48-frame source loop.
        private const float ShellSeatPoint = 31f / 48f;
        private Vector3 _shellClipSeconds = new(20f / 60f, 32f / 60f, 20f / 60f);
        private ShellReloadStage _shellStage;
        private float _shellElapsed;
        private bool _shellInserted;
        private uint _shellRevision;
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
            _player = attacker as Player;
            _bulletPrefab = bulletPrefab;
            _aimCamera = aimCamera;
            _hitImpacts = hitImpacts;
            _tracers = tracers;
            _ammo = Mathf.Clamp(initialAmmo ?? config.MagazineSize, 0, config.MagazineSize);
            _reserveAmmo = Mathf.Max(0, initialReserveAmmo ?? config.ReserveAmmo);

        }

        public WeaponAttachments Attachments { get; private set; }
        internal WeaponConfig Config => _config;
        internal ShotFeedback LastHit { get; private set; }
        internal Vector2 LastKick { get; private set; }
        internal float PeakTime => Mathf.Max(.018f, _config.kickPeakTime * _recoilScale.z);
        internal float Travel { get; private set; }
        internal float CurrentSpread => GetSpreadForShot(_isAimingProvider?.Invoke() == true);
        internal bool Suppressed => (Attachments & WeaponAttachments.Suppressor) != 0;

        public WeaponType Type => _config.Type;
        public int Ammo => _config.FireMode == WeaponFireMode.Stun && Time.time >= _nextShotTime ? MagazineSize : _ammo;
        public int ReserveAmmo => _reserveAmmo;
        public int MagazineSize => _config.MagazineSize + _magazineBonus;
        public int ReserveCapacity => _config.ReserveAmmo;
        public bool CanShoot => Ammo > 0 && Time.time >= _nextShotTime &&
            (!IsReloading || Type == WeaponType.Shotgun);
        public bool IsReloading => Type == WeaponType.Shotgun
            ? _shellStage != ShellReloadStage.None
            : _reloadEndTime > 0f && Time.time < _reloadEndTime;
        internal ShellReloadStage CurrentShellStage => _shellStage;
        internal uint ShellReloadRevision => _shellRevision;
        internal float ShellStageSeconds
        {
            get
            {
                if (_shellStage == ShellReloadStage.None) return 0f;
                float nominal = Mathf.Max(.01f, ReloadDuration);
                return nominal * _shellClipSeconds[(int)_shellStage - 1] /
                    (_shellClipSeconds.x + _shellClipSeconds.y + _shellClipSeconds.z);
            }
        }
        internal float ShellStageProgress => _shellStage != ShellReloadStage.None
            ? Mathf.Clamp01(_shellElapsed / ShellStageSeconds)
            : 0f;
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

            if (Type == WeaponType.Shotgun)
            {
                TickShellReload(deltaTime);
                return;
            }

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

            // Firing interrupts only the per-shell reload; unseated rounds remain in reserve.
            // The shot below publishes the final ammo state in a single notification.
            if (_shellStage != ShellReloadStage.None)
                EnterShellStage(ShellReloadStage.None);

            bool isAiming = _isAimingProvider != null && _isAimingProvider();
            float spread = GetSpreadForShot(isAiming);

            float now = Time.time;
            bool sustained = IsAutomatic && now - _lastShotTime < _config.FireInterval * 1.7f;
            _burstIndex = sustained ? _burstIndex + 1 : 0;
            ComputeKick(isAiming);
            LastHit = _fireMode.Fire(new WeaponFireContext(
                _firePoint,
                _attacker,
                _config,
                _bulletPrefab,
                _aimCamera,
                _hitImpacts,
                isAiming,
                _tracers,
                spread,
                Suppressed,
                _visualMuzzle?.Invoke()));

            ApplySpreadKick(isAiming);
            _lastShotTime = now;
            _ammo = Ammo - 1;
            // Keep the cadence between frames, but never bank shots while idle.
            float late = sustained ? Mathf.Clamp(now - _nextShotTime, 0f, _config.FireInterval * .45f) : 0f;
            _nextShotTime = now + _config.FireInterval - late;
            AmmoChanged?.Invoke();
            Fired?.Invoke();
        }

        public void Reload()
        {
            if (IsReloading || _ammo >= MagazineSize || _reserveAmmo <= 0)
                return;

            if (Type == WeaponType.Shotgun)
                EnterShellStage(ShellReloadStage.Start);
            else
                _reloadEndTime = Time.time + _config.ReloadDuration;
            AmmoChanged?.Invoke();
        }

        internal void ConfigureShellReload(float start, float loop, float end)
        {
            if (Type == WeaponType.Shotgun && !IsReloading && start > 0f && loop > 0f && end > 0f)
                _shellClipSeconds = new Vector3(start, loop, end);
        }

        internal void CancelShellReload()
        {
            if (_shellStage == ShellReloadStage.None) return;
            EnterShellStage(ShellReloadStage.None);
            AmmoChanged?.Invoke();
        }

        private void EnterShellStage(ShellReloadStage stage)
        {
            _shellStage = stage;
            _shellElapsed = 0f;
            _shellInserted = false;
            unchecked { _shellRevision++; }
        }

        private void TickShellReload(float deltaTime)
        {
            if (_shellStage == ShellReloadStage.None) return;
            _shellElapsed += Mathf.Max(0f, deltaTime);
            float duration = ShellStageSeconds;

            if (_shellStage == ShellReloadStage.Insert && !_shellInserted &&
                _shellElapsed >= duration * ShellSeatPoint)
            {
                _shellInserted = true;
                if (_ammo < MagazineSize && _reserveAmmo > 0)
                {
                    _ammo++;
                    _reserveAmmo--;
                    AmmoChanged?.Invoke();
                }
            }

            if (_shellElapsed < duration) return;
            if (_shellStage == ShellReloadStage.End)
            {
                EnterShellStage(ShellReloadStage.None);
                AmmoChanged?.Invoke();
            }
            else
            {
                EnterShellStage(_ammo < MagazineSize && _reserveAmmo > 0
                    ? ShellReloadStage.Insert : ShellReloadStage.End);
            }
        }

        public void SetModifiers(WorkbenchWeapon entry, WeaponAttachments attachments)
        {
            if (entry == null || entry.Type != Type) return;
            Attachments = attachments;
            _magazineBonus = entry.MagazineSize(attachments) - _config.MagazineSize;
            _spreadScale = entry.SpreadScale(attachments);
            _aimSpreadScale = entry.AimSpreadScale(attachments);
            _spreadKickScale = entry.SpreadKickScale(attachments);
            _recoilScale = entry.RecoilScale(attachments);
            SetAmmo(_ammo);
        }

        private void ComputeKick(bool aiming)
        {
            float stance = _player == null ? 1f : _player.IsSliding ? 1.16f :
                !_player.IsGrounded ? 1.21f : _player.IsCrouching ? .82f : 1f;
            float intensity = stance * (aiming ? _config.aimedKick : 1f);
            float ramp = Mathf.Clamp01(_burstIndex / 6f);
            // Sustained fire climbs in a learnable shallow S. Small variations avoid a mechanical loop.
            float drift = IsAutomatic
                ? Mathf.Sin(_burstIndex * .64f + .22f) * (.44f + ramp * .56f)
                : UnityEngine.Random.Range(-.7f, .8f);
            float pitch = _config.verticalKick * _config.SpreadClimbBias * _recoilScale.x * (1f + .34f * ramp);
            float yaw = _config.lateralKick * _recoilScale.y * (drift + UnityEngine.Random.Range(-.21f, .21f));
            LastKick = new Vector2(pitch * UnityEngine.Random.Range(.96f, 1.04f), yaw) * intensity;
            Travel = _config.rearTravel * Mathf.Sqrt(_recoilScale.x) * intensity;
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
            // Bloom is excess spread. Switching to ADS must not carry the hip minimum into the first shot.
            float min = GetMinSpread(isAiming);
            float max = GetMaxSpread(isAiming);
            float movement = 0f;
            if (_player != null)
            {
                movement = _player.IsSliding ? 1.6f : !_player.IsGrounded ? 2f :
                    Mathf.Clamp01(_player.PlanarMoveDirection.magnitude);
                if (_player.IsCrouching) movement *= .55f;
            }
            float penalty = _config.movingPenalty * movement * (isAiming ? .48f : 1f);
            return Mathf.Min(max, min + _currentSpreadDegrees + penalty) * _spreadScale;
        }

        private void ApplySpreadKick(bool isAiming)
        {
            float limit = GetMaxSpread(isAiming) - GetMinSpread(isAiming);
            float step = _config.SpreadPerShotDegrees * (isAiming ? .58f : 1f);
            _currentSpreadDegrees = Mathf.Min(limit, _currentSpreadDegrees + Mathf.Max(0f, step) * _spreadKickScale);
        }

        private void UpdateSpreadRecovery(float deltaTime)
        {
            if (Time.time - _lastShotTime < _config.SpreadRecoveryDelay) return;
            float recovery = Mathf.Max(0f, _config.SpreadRecoveryPerSecond) / Mathf.Max(.25f, _recoilScale.z);
            _currentSpreadDegrees = Mathf.MoveTowards(_currentSpreadDegrees, 0f, recovery * deltaTime);
        }

        private float GetMinSpread(bool isAiming)
        {
            return Mathf.Max(0f, isAiming ? _config.AimSpreadDegrees * _aimSpreadScale : _config.HipSpreadDegrees);
        }

        private float GetMaxSpread(bool isAiming)
        {
            float min = GetMinSpread(isAiming);
            float max = isAiming ? _config.MaxAimSpreadDegrees * _aimSpreadScale : _config.MaxHipSpreadDegrees;
            return Mathf.Max(min, max);
        }
    }
}
