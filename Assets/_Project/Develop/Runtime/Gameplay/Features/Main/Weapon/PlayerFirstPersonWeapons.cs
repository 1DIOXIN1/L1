using System;
using System.Linq;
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

        [Header("Weapon Sounds")]
        [SerializeField] private AudioSource shotAudio;
        [SerializeField] private AudioSource reloadAudio;
        [SerializeField] private AudioClip[] rifleShotSounds;
        [SerializeField] private AudioClip pistolShotSound;
        [SerializeField] private AudioClip shockerShotSound;
        [SerializeField] private AudioClip rifleReloadSound;
        [SerializeField] private AudioClip pistolReloadSound;
        [SerializeField, Range(0f, 1f)] private float rifleShotVolume = .7f;
        [SerializeField, Range(0f, 1f)] private float pistolShotVolume = .7f;
        [SerializeField, Range(0f, 1f)] private float shockerShotVolume = .5f;
        [SerializeField, Range(0f, 1f)] private float reloadVolume = .65f;

        private int _lastRifleShot = -1;
        private Player _player;
        private Transform _mount;
        private IWeapon _weapon;
        private Kit _rifleKit;
        private Kit _shockerKit;
        private Kit _pistolKit;
        private Kit _active;
        private Kit _requested;
        private GameObject _legacy;
        private bool _visible = true;
        private bool _holstering;
        private bool _reloading;
        private float _busyUntil;
        private uint _lastJumpSequence;
        private bool _playingJump;
        private Action _pendingShockerShot;

        public void Initialize(Player player, Camera camera)
        {
            _player = player;
            _lastJumpSequence = player.JumpSequence;
            _mount = new GameObject("Hero First Person").transform;
            _mount.SetParent(camera.transform, false);
        }

        public bool Supports(WeaponType type) => type switch
        {
            WeaponType.Ak74 => assaultRifle != null,
            WeaponType.StunGun => shocker != null,
            WeaponType.Usp => pistol != null,
            _ => false
        };

        public void Show(IWeapon weapon, GameObject legacy)
        {
            if (reloadAudio != null)
                reloadAudio.Stop();
            _pendingShockerShot = null;
            _weapon = weapon;
            _legacy = legacy;
            _requested = weapon?.Type switch
            {
                WeaponType.Ak74 when assaultRifle != null => _rifleKit ??= Create(assaultRifle, "AR_Muzzle"),
                WeaponType.StunGun when shocker != null => _shockerKit ??= Create(shocker, "Shocker_Muzzle"),
                WeaponType.Usp when pistol != null => _pistolKit ??= Create(pistol, "Pistol_Muzzle"),
                _ => null
            };

            _requested?.BindCharge(weapon as Weapon);

            if (_legacy != null)
                _legacy.SetActive(_active == null);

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
            if (_pendingShockerShot != null || !_visible || _player.IsControlLocked || _player.CurrentHealth <= 0)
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
            if (_weapon.IsAutomatic)
            {
                _active.Play("Fire");
                _busyUntil = Time.time + .18f;
            }
            else
            {
                _busyUntil = Time.time + _active.Play("Fire", restart: true);
            }
        }

        public void PlayShotSound(WeaponType type)
        {
            if (shotAudio == null)
                return;
            AudioClip clip = null;
            float volume = 0f;
            if (type == WeaponType.Ak74 && rifleShotSounds != null && rifleShotSounds.Length > 0)
            {
                int count = rifleShotSounds.Length;
                int index = UnityEngine.Random.Range(0, count > 1 && _lastRifleShot >= 0 ? count - 1 : count);
                if (count > 1 && _lastRifleShot >= 0 && index >= _lastRifleShot)
                    index++;
                _lastRifleShot = index;
                clip = rifleShotSounds[index];
                volume = rifleShotVolume;
            }
            else if (type == WeaponType.Usp)
            {
                clip = pistolShotSound;
                volume = pistolShotVolume;
            }
            else if (type == WeaponType.StunGun)
            {
                clip = shockerShotSound;
                volume = shockerShotVolume;
            }
            if (clip != null)
                shotAudio.PlayOneShot(clip, volume);
        }

        private void PlayReloadSound(float duration)
        {
            if (reloadAudio == null)
                return;
            AudioClip clip = _weapon.Type == WeaponType.Ak74 ? rifleReloadSound
                : _weapon.Type == WeaponType.Usp ? pistolReloadSound : null;
            reloadAudio.Stop();
            if (clip == null)
                return;
            reloadAudio.clip = clip;
            reloadAudio.volume = reloadVolume;
            reloadAudio.pitch = clip.length / Mathf.Max(duration, .01f);
            reloadAudio.Play();
        }

        private void OnDisable()
        {
            if (shotAudio != null)
                shotAudio.Stop();
            if (reloadAudio != null)
                reloadAudio.Stop();
        }

        public void Clear()
        {
            OnDisable();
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
            bool visible = !_player.IsControlLocked && _player.CurrentHealth > 0;
            if (_visible != visible)
            {
                _visible = visible;
                _active?.SetVisible(visible);
            }

            if (!_visible || _active == null)
            {
                _pendingShockerShot = null;
                _playingJump = false;
                return;
            }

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

            if (_weapon.IsReloading && _active.HasClip("Reload"))
            {
                _playingJump = false;
                if (!_reloading)
                {
                    float duration = _weapon is Weapon weapon ? weapon.ReloadDuration : _active.Duration("Reload");
                    float speed = _active.Duration("Reload") / Mathf.Max(duration, .01f);
                    _active.Play("Reload", speed, restart: true);
                    PlayReloadSound(duration);
                    _reloading = true;
                }
                return;
            }

            if (_reloading)
            {
                if (reloadAudio != null)
                    reloadAudio.Stop();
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
                _active.Play(_player.PlanarMoveDirection.sqrMagnitude > .01f ? "Move" : "Idle");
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
                _legacy.SetActive(true);
        }

        private sealed class Kit
        {
            private static readonly int FireState = Animator.StringToHash("Base Layer.Fire");
            // The imported Shocker trigger reaches its pressed pose on frame 5 at 24 fps.
            private const float ShockerTriggerTime = 5f / 24f;

            private readonly GameObject _root;
            private readonly Animator _animator;
            private readonly Renderer[] _renderers;
            private readonly AnimationClip[] _clips;
            private string _state;
            private float _stateDuration;

            public Kit(GameObject root, string muzzleName)
            {
                _root = root;
                _animator = root.GetComponentInChildren<Animator>(true);
                _renderers = root.GetComponentsInChildren<Renderer>(true);
                _clips = _animator.runtimeAnimatorController.animationClips;
                Muzzle = root.GetComponentsInChildren<Transform>(true).First(t => t.name == muzzleName);
            }

            public Transform Muzzle { get; }

            public void BindCharge(Weapon weapon) => _root.GetComponent<ShockerChargeDisplay>()?.Bind(weapon);

            public bool HasClip(string name) => _clips.Any(c => c.name == name);
            public float Duration(string name) => _clips.First(c => c.name == name).length;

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

            public float Play(string name, float speed = 1f, bool restart = false, bool immediate = false)
            {
                if (_state == name && !restart)
                    return _stateDuration;

                float blendDuration = .065f;
                if (_state == "Idle" && name == "Move")
                    blendDuration = .20f;
                else if (_state == "Move" && name == "Idle")
                    blendDuration = .16f;

                _state = name;
                _stateDuration = Duration(name) / speed;
                int hash = Animator.StringToHash("Base Layer." + name);
                _animator.speed = speed;
                if (immediate)
                    _animator.Play(hash, 0, 0f);
                else
                    _animator.CrossFadeInFixedTime(hash, blendDuration, 0, 0f);
                return _stateDuration;
            }
        }
    }
}
