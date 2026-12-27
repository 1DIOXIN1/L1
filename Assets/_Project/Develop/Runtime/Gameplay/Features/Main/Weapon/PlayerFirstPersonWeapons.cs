using System;
using System.Linq;
using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon
{
    public sealed class PlayerFirstPersonWeapons : MonoBehaviour
    {
        [SerializeField] private GameObject assaultRifle;
        [SerializeField] private GameObject shocker;
        [SerializeField] private GameObject pistol;
        [SerializeField] private GameObject shotgun;

        private Player _player;
        private Func<WeaponType, WeaponAttachments> _getAttachments;
        private Func<bool> _getAiming;
        private bool IsAiming => _getAiming?.Invoke() == true;
        private Transform _mount;
        private IWeapon _weapon;
        private Kit _rifleKit;
        private Kit _shockerKit;
        private Kit _pistolKit;
        private Kit _shotgunKit;
        private Kit _active;
        private Kit _requested;
        private GameObject _legacy;
        private bool _visible = true;
        private bool _phonePresented;
        private uint _lastShellRevision;
        private bool _aimingShellReload;

        private bool _holsteringForPhone;

        internal bool CanPresentSupply => !_phonePresented && !_holsteringForPhone && !_holstering &&
            !_reloading && _pendingShockerShot == null;

        internal void SetSupplyPresented(bool presented)
        {
            _visible = !presented && !_phonePresented && _player && !_player.IsControlLocked && _player.CurrentHealth > 0;
            if (_visible && !_holsteringForPhone) ActivateRequested();
            else _active?.SetVisible(false);
            if (_legacy) _legacy.SetActive(_visible && _active == null);
        }

        public float BeginPhoneHolster()
        {
            _pendingShockerShot = null;
            if (!_visible || _active == null || !_active.HasClip("Holster"))
                return 0f;

            (_weapon as Weapon)?.CancelShellReload();
            _holsteringForPhone = true;
            _playingJump = false;
            _reloading = false;
            if (_holstering)
                return Mathf.Max(0f, _busyUntil - Time.time);

            return _active.Play("Holster", 1.9f, restart: true);
        }

        public void SetPhonePresented(bool presented)
        {
            bool redraw = !presented && (_phonePresented || _holsteringForPhone);
            _holsteringForPhone = false;
            _phonePresented = presented;
            _visible = !presented && _player != null && !_player.UsingSupply && !_player.IsControlLocked && _player.CurrentHealth > 0;
            if (redraw && _visible)
            {
                ActivateRequested();
                return;
            }

            _active?.SetVisible(_visible);
            if (_legacy != null) _legacy.SetActive(!presented && !_player.UsingSupply);
        }
        private bool _holstering;
        private bool _reloading;
        private float _busyUntil;
        private uint _lastJumpSequence;
        private bool _playingJump;
        private Action _pendingShockerShot;

        public void Initialize(Player player, Camera camera,
            Func<WeaponType, WeaponAttachments> getAttachments = null, Func<bool> getAiming = null)
        {
            _player = player;
            _getAttachments = getAttachments;
            _getAiming = getAiming;
            _lastJumpSequence = player.JumpSequence;
            _mount = new GameObject("Hero First Person").transform;
            _mount.SetParent(camera.transform, false);
        }

        internal void ApplyViewMotion(Vector2 angles, float lift, Vector3 kick)
        {
            if (_mount == null) return;
            // Recoil only offsets the common mount. The authored finger, stock and bolt tracks stay intact.
            float scale = IsAiming ? .52f : 1f;
            float travel = Mathf.Min(.028f, kick.z);
            Vector3 offset = new Vector3(kick.y * .0014f, lift + travel * .17f, -travel);
            var tilt = Quaternion.Euler(angles.x - kick.x * .21f * scale,
                angles.y + kick.y * .35f * scale, kick.y * -.85f);
            _mount.SetLocalPositionAndRotation(offset, tilt);
        }

        internal Transform CasePort => _active?.CasePort;
        internal bool CanDisplayReticle => _visible && !_holstering && !_holsteringForPhone &&
            !_phonePresented && _active != null && !_reloading && !_playingJump && _active.Ready;

        internal float OpticVisibility(Camera camera)
        {
            if (!CanDisplayReticle || !IsAiming || !camera) return 0f;
            return _active.OpticVisibility(camera.transform);
        }

        public bool Supports(WeaponType type) => type switch
        {
            WeaponType.Ak74 => assaultRifle != null,
            WeaponType.StunGun => shocker != null,
            WeaponType.Usp => pistol != null,
            WeaponType.Shotgun => shotgun != null,
            _ => false
        };

        public void Show(IWeapon weapon, GameObject legacy)
        {
            _pendingShockerShot = null;
            _weapon = weapon;
            _legacy = legacy;
            _requested = weapon?.Type switch
            {
                WeaponType.Ak74 when assaultRifle != null => _rifleKit ??= Create(assaultRifle, "AR_Muzzle"),
                WeaponType.StunGun when shocker != null => _shockerKit ??= Create(shocker, "Shocker_Muzzle"),
                WeaponType.Usp when pistol != null => _pistolKit ??= Create(pistol, "Pistol_Muzzle"),
                WeaponType.Shotgun when shotgun != null => _shotgunKit ??= Create(shotgun, "SG_Muzzle"),
                _ => null
            };

            _requested?.BindCharge(weapon as Weapon);
            if (_requested != null)
            {
                _requested.SetAttachments(_getAttachments?.Invoke(weapon.Type) ?? WeaponAttachments.None);
                if (weapon is Weapon configured && configured.Type == WeaponType.Shotgun &&
                    _requested.HasClip("ReloadStart") && _requested.HasClip("ReloadLoop") && _requested.HasClip("ReloadEnd"))
                    configured.ConfigureShellReload(_requested.Duration("ReloadStart"),
                        _requested.Duration("ReloadLoop"), _requested.Duration("ReloadEnd"));
            }

            if (_legacy != null)
                _legacy.SetActive(!_player.UsingSupply && !_phonePresented && _active == null);

            if (_active == null || !_visible || _active == _requested)
            {
                ActivateRequested();
                return;
            }

            if (!_holstering)
            {
                _holstering = true;
                _busyUntil = Time.time + _active.Play("Holster", 1.9f);
            }
        }

        public Transform GetMuzzleForShot()
        {
            if (_requested == null)
                return null;

            if (_holstering)
                ActivateRequested();

            return _active?.Muzzle;
        }

        public bool ScheduleShockerShot(Action fire)
        {
            if (_pendingShockerShot != null || _holsteringForPhone || !_visible || _player.IsControlLocked || _player.CurrentHealth <= 0)
                return true;

            if (_holstering)
                ActivateRequested();

            if (_active == null || !_active.HasClip("Fire"))
                return false;

            _playingJump = false;
            _busyUntil = Time.time + _active.Play("Fire", restart: true, immediate: true);
            _pendingShockerShot = fire;
            return true;
        }

        public void Fire()
        {
            if (_requested == null)
                return;

            if (_holstering)
                ActivateRequested();

            _playingJump = false;
            if (_weapon.Type == WeaponType.Shotgun)
                _reloading = false;
            string fire = IsAiming && _active.HasClip("AimFire") ? "AimFire" : "Fire";
            // The import has one recoil per clip. Refresh it for every real shot including full auto.
            float speed = _weapon.IsAutomatic ? (IsAiming ? 1.33f : 1.86f) : 1f;
            float duration = _active.Play(fire, speed, restart: true);
            _busyUntil = Time.time + Mathf.Max(.05f, duration - (_weapon.IsAutomatic ? .042f : .024f));
        }

        public void Clear()
        {
            (_weapon as Weapon)?.CancelShellReload();
            _pendingShockerShot = null;
            _active?.SetActive(false);
            _active = null;
            _requested = null;
            _weapon = null;
            _legacy = null;
            _playingJump = false;
            _holstering = false;
            _reloading = false;
        }

        private void LateUpdate()
        {
            if (_player == null)
                return;

            bool jumped = _lastJumpSequence != _player.JumpSequence;
            _lastJumpSequence = _player.JumpSequence;
            bool visible = !_player.UsingSupply && !_phonePresented && !_player.IsControlLocked && _player.CurrentHealth > 0;
            if (_visible != visible)
            {
                _visible = visible;
                _active?.SetVisible(visible);
            }

            if (!_visible || _active == null)
            {
                if (!_visible) (_weapon as Weapon)?.CancelShellReload();
                _pendingShockerShot = null;
                _playingJump = false;
                return;
            }

            if (_holsteringForPhone)
                return;

            if (_holstering)
            {
                if (Time.time >= _busyUntil)
                    ActivateRequested();
                return;
            }

            if (_pendingShockerShot != null)
            {
                if (!_active.ReachedShockerTrigger())
                    return;

                Action fire = _pendingShockerShot;
                _pendingShockerShot = null;
                fire();
            }

            _active.SetAttachments(_getAttachments?.Invoke(_weapon.Type) ?? WeaponAttachments.None);
            if (_weapon is Weapon shellWeapon && shellWeapon.CurrentShellStage != ShellReloadStage.None)
            {
                PlayShellReload(shellWeapon);
                return;
            }

            string reload = IsAiming && _active.HasClip("AimReload") ? "AimReload" : "Reload";
            if (_weapon.IsReloading && _active.HasClip(reload))
            {
                _playingJump = false;
                if (!_reloading)
                {
                    float duration = _weapon is Weapon weapon ? weapon.ReloadDuration : _active.Duration(reload);
                    float speed = _active.Duration(reload) / Mathf.Max(duration, .01f);
                    _active.Play(reload, speed, restart: true);
                    _reloading = true;
                }
                return;
            }

            if (_reloading)
            {
                _reloading = false;
                _busyUntil = 0f;
            }

            if (jumped && Time.time >= _busyUntil && _active.HasClip("Jump"))
            {
                float speed = _active.Duration("Jump") / Mathf.Max(_player.JumpAirTime, .01f);
                _active.Play("Jump", speed, restart: true);
                _playingJump = true;
            }

            if (_playingJump)
            {
                if (!_player.IsGrounded)
                    return;

                _playingJump = false;
            }

            if (Time.time >= _busyUntil)
            {
                bool moving = _player.PlanarMoveDirection.sqrMagnitude > .01f;
                _active.PlayLocomotion(moving, moving && _player.IsSprinting, IsAiming);
            }
        }

        private void PlayShellReload(Weapon weapon)
        {
            _playingJump = false;
            if (!_reloading) _aimingShellReload = IsAiming;
            if (_reloading && _lastShellRevision == weapon.ShellReloadRevision) return;

            string phase = weapon.CurrentShellStage switch
            {
                ShellReloadStage.Start => "ReloadStart",
                ShellReloadStage.Insert => "ReloadLoop",
                ShellReloadStage.End => "ReloadEnd",
                _ => throw new ArgumentOutOfRangeException()
            };
            string aimed = "Aim" + phase;
            string clip = _aimingShellReload && _active.HasClip(aimed) ? aimed : phase;

            _reloading = true;
            _lastShellRevision = weapon.ShellReloadRevision;
            if (!_active.HasClip(clip)) return;
            float speed = _active.Duration(clip) / Mathf.Max(.01f, weapon.ShellStageSeconds);
            _active.Play(clip, speed, restart: true, immediate: true, normalizedTime: weapon.ShellStageProgress);
        }

        private Kit Create(GameObject prefab, string muzzleName)
        {
            GameObject instance = Instantiate(prefab, _mount, false);
            var kit = new Kit(instance, muzzleName);
            kit.SetActive(false);
            return kit;
        }

        private void ActivateRequested()
        {
            _active?.SetActive(false);
            _active = _requested;
            _playingJump = false;
            _holstering = false;
            _reloading = false;

            if (_active != null)
            {
                _active.SetActive(true);
                _active.SetVisible(_visible);
                _busyUntil = Time.time + _active.Play("Draw", 1.65f, restart: true, immediate: true);
            }

            if (_legacy != null)
                _legacy.SetActive(!_player.UsingSupply && !_phonePresented);
        }

        private sealed class Kit
        {
            private static readonly int FireState = Animator.StringToHash("Base Layer.Fire");
            // The imported Shocker trigger reaches its pressed pose on frame 5 at 24 fps.
            private const float ShockerTriggerTime = 5f / 24f;

            private readonly GameObject _root;
            private readonly Animator _animator;
            private readonly Renderer[] _renderers;
            private readonly System.Collections.Generic.Dictionary<string, AnimationClip> _clips;
            private string _state;
            private string _playedState;
            private float _stateDuration;
            private float _stateUntil;
            private readonly GameObject _stockMag;
            private readonly GameObject _bigMag;
            private readonly GameObject _suppressor;
            private readonly GameObject _sight;
            private readonly GameObject _ironSights;
            private readonly GameObject _grip;
            private readonly GameObject _stock;
            private readonly GameObject[] _recoilStock;
            private readonly Transform _muzzle;
            private readonly Transform _opticCenter, _standardFlash;
            public Transform CasePort { get; }
            public bool Ready => _state != null && _state != "Draw" && _state != "Holster"
                && _state != "Run" && _state != "RunIn" && _state != "RunOut";

            public float OpticVisibility(Transform view)
            {
                if (!_optic || !_opticCenter || (_state != "AimIn" && _state != "AimIdle" &&
                    _state != "AimMove" && _state != "AimFire")) return 0f;
                Vector3 p = view.InverseTransformPoint(_opticCenter.position);
                if (p.z <= .025f) return 0f;
                // The dot follows the sight line to infinity. Clip by the moving window, not the HUD bounds.
                float halfHeight = _muzzle.name == "Pistol_Muzzle" ? .006f :
                    _muzzle.name == "SG_Muzzle" ? .0088f : .0102f;
                float edge = Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(p.x) * .85f) / halfHeight;
                return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1f, edge));
            }
            private readonly Transform _suppressedMuzzle;
            private WeaponAttachments? _currentAttachments;
            private bool _extended, _optic, _hasGrip;

            public Kit(GameObject root, string muzzleName)
            {
                _root = root;
                _animator = root.GetComponentInChildren<Animator>(true);
                _renderers = root.GetComponentsInChildren<Renderer>(true);
                _clips = _animator.runtimeAnimatorController.animationClips
                    .GroupBy(c => c.name).ToDictionary(group => group.Key, group => group.First());
                var transforms = root.GetComponentsInChildren<Transform>(true);
                _muzzle = transforms.First(t => t.name == muzzleName);
                _opticCenter = transforms.FirstOrDefault(t => t.name.EndsWith("_Sight_Socket", StringComparison.Ordinal));
                // The rifle's imported flash socket has position keys beyond the end of the bare barrel.
                _standardFlash = transforms.FirstOrDefault(t => t.name == "R404_AR_BarrelTip") ??
                    transforms.FirstOrDefault(t => t.name.EndsWith("_MuzzleFlash_Socket", StringComparison.Ordinal));
                _suppressedMuzzle = transforms.FirstOrDefault(t => t.name.EndsWith("_SuppressedFlash_Socket", StringComparison.Ordinal));
                CasePort = transforms.FirstOrDefault(t => t.name.EndsWith("_Case_Socket", StringComparison.Ordinal));
                GameObject FindPart(string name) =>
                    transforms.FirstOrDefault(t => t.name == name && t.GetComponent<Renderer>() != null)?.gameObject;
                if (muzzleName == "Pistol_Muzzle")
                {
                    _stockMag = FindPart("R404_PST_Magazine");
                    _bigMag = FindPart("R404_PST_Att_MagExtended");
                    _suppressor = FindPart("R404_PST_Att_Suppressor");
                    _sight = FindPart("R404_PST_Att_RedDot");
                    if (!_suppressedMuzzle) _suppressedMuzzle = transforms.FirstOrDefault(t => t.name == "PST_MuzzleLong");
                }
                else if (muzzleName == "AR_Muzzle")
                {
                    _stockMag = FindPart("R404_AR_Magazine");
                    _bigMag = FindPart("R404_AR_Att_MagDrum");
                    _suppressor = FindPart("R404_AR_Att_Suppressor");
                    _sight = FindPart("R404_AR_Att_Sight");
                    _ironSights = FindPart("R404_AR_IronSights");
                    _grip = FindPart("R404_AR_Att_Foregrip");
                }
                else if (muzzleName == "SG_Muzzle")
                {
                    _sight = FindPart("R404_SG_Att_Sight");
                    _grip = FindPart("R404_SG_Att_PumpGrip");
                    _stock = FindPart("R404_SG_Stock");
                    _recoilStock = new[] { FindPart("R404_SG_Att_RecoilStock"),
                        FindPart("R404_SG_Att_RecoilButt"), FindPart("R404_SG_Att_RecoilSpring") };
                }
            }

            public Transform Muzzle => _suppressor != null && _suppressor.activeSelf && _suppressedMuzzle != null
                ? _suppressedMuzzle : _standardFlash ? _standardFlash : _muzzle;

            public void SetAttachments(WeaponAttachments attachments)
            {
                if (_currentAttachments == attachments) return;
                _currentAttachments = attachments;
                _extended = _bigMag != null && (attachments & WeaponAttachments.Magazine) != 0;
                _optic = _sight != null && (attachments & WeaponAttachments.Sight) != 0;
                _hasGrip = _grip != null && (attachments & WeaponAttachments.Grip) != 0;
                bool stock = _recoilStock != null && (attachments & WeaponAttachments.Stock) != 0;
                if (_stockMag != null) _stockMag.SetActive(!_extended);
                if (_bigMag != null) _bigMag.SetActive(_extended);
                if (_suppressor != null) _suppressor.SetActive((attachments & WeaponAttachments.Suppressor) != 0);
                if (_sight != null) _sight.SetActive(_optic);
                if (_ironSights != null) _ironSights.SetActive(!_optic);
                if (_grip != null) _grip.SetActive(_hasGrip);
                if (_stock != null) _stock.SetActive(!stock);
                if (_recoilStock != null)
                    foreach (GameObject part in _recoilStock)
                        if (part != null) part.SetActive(stock);
            }

            public void PlayLocomotion(bool moving, bool sprinting, bool aiming)
            {
                bool waiting = Time.time < _stateUntil;
                if (sprinting && !aiming && HasClip("Run"))
                {
                    if (_state == "Run") { Play("Run"); return; }
                    if (_state == "RunIn")
                    {
                        if (!waiting) Play("Run");
                        return;
                    }
                    Play(HasClip("RunIn") ? "RunIn" : "Run");
                    return;
                }

                if ((_state == "Run" || _state == "RunIn") && HasClip("RunOut"))
                {
                    Play("RunOut");
                    return;
                }
                if (_state == "RunOut" && waiting) return;

                if (aiming && HasClip("AimIdle"))
                {
                    if (_state == "AimIn" && waiting) return;
                    if ((_state == null || !_state.StartsWith("Aim", StringComparison.Ordinal) || _state == "AimOut") && HasClip("AimIn"))
                    {
                        Play("AimIn");
                        return;
                    }
                    Play(moving && HasClip("AimMove") ? "AimMove" : "AimIdle");
                    return;
                }

                if (_state == "AimOut" && waiting) return;
                if (_state != null && _state.StartsWith("Aim", StringComparison.Ordinal) && _state != "AimOut" && HasClip("AimOut"))
                {
                    Play("AimOut");
                    return;
                }
                Play(moving ? "Move" : "Idle");
            }

            public void BindCharge(Weapon weapon) => _root.GetComponent<ShockerChargeDisplay>()?.Bind(weapon);

            private string Resolve(string name)
            {
                bool sight = _optic && name.StartsWith("Aim", StringComparison.Ordinal);
                string fallback = "";
                string tag;
                switch (_muzzle.name)
                {
                    case "Pistol_Muzzle":
                        fallback = _extended ? "Extended" : "";
                        tag = sight ? (_extended ? "SightExtended" : "Sight") : fallback;
                        break;
                    case "SG_Muzzle":
                        fallback = _hasGrip ? "Grip" : "";
                        tag = sight ? (_hasGrip ? "SightGrip" : "Sight") : fallback;
                        break;
                    case "AR_Muzzle":
                        fallback = _hasGrip
                            ? (_extended && (name == "Reload" || name == "AimReload") ? "GD" : "G")
                            : (_extended ? "D" : "");
                        tag = sight ? "S" + fallback : fallback;
                        break;
                    default:
                        return name;
                }
                if (tag.Length > 0 && _clips.ContainsKey(tag + "_" + name))
                    return tag + "_" + name;
                return fallback.Length > 0 && _clips.ContainsKey(fallback + "_" + name)
                    ? fallback + "_" + name : name;
            }

            public bool HasClip(string name) => _clips.ContainsKey(Resolve(name));
            public float Duration(string name) => _clips[Resolve(name)].length;

            public bool ReachedShockerTrigger()
            {
                AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
                return state.fullPathHash == FireState && state.normalizedTime * state.length >= ShockerTriggerTime;
            }

            public void SetActive(bool active) => _root.SetActive(active);

            public void SetVisible(bool visible)
            {
                foreach (Renderer renderer in _renderers)
                    renderer.forceRenderingOff = !visible;
            }

            public float Play(string name, float speed = 1f, bool restart = false, bool immediate = false,
                float normalizedTime = 0f)
            {
                string actual = Resolve(name);
                if (_playedState == actual && !restart)
                    return _stateDuration;

                bool firing = name == "Fire" || name == "AimFire";
                float blendDuration = firing ? .022f : .065f;
                if (firing && (_state == "RunOut" || _state == "Draw" || _state == "AimIn"))
                    blendDuration = .066f;
                if (_state == "Idle" && name == "Move")
                    blendDuration = .20f;
                else if (_state == "Move" && name == "Idle")
                    blendDuration = .16f;

                _state = name;
                _playedState = actual;
                _stateDuration = Duration(name) / speed;
                _stateUntil = Time.time + _stateDuration;
                int hash = Animator.StringToHash("Base Layer." + actual);
                _animator.speed = speed;
                if (immediate)
                    _animator.Play(hash, 0, normalizedTime);
                else
                    _animator.CrossFadeInFixedTime(hash, blendDuration, 0, 0f);
                return _stateDuration;
            }
        }
    }
}
