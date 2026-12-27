using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter
{
    public sealed class PlayerAudio
    {
        private readonly AudioSource _source;
        private readonly AudioSource _reloadSource;
        private readonly PlayerAudioConfig _config;
        private readonly PlayerMotor _motor;
        private IWeapon _weapon;
        private float _stepTravel;
        private bool _wasSliding;
        private bool _wasReloading;
        private uint _jumpSequence;
        private int _lastStep = -1;
        private int _lastRifleShot = -1, _lastPistol = -1, _lastShotgun = -1, _lastZap = -1;
        private int _lastQuietRifle = -1, _lastQuietPistol = -1, _lastInsert = -1;
        private int _loaded;
        private uint _gateRevision;
        private ShellReloadStage _lastShellStage;
        private int _lastJump = -1;
        private int _lastLanding = -1;

        public PlayerAudio(AudioSource source, PlayerAudioConfig config, PlayerMotor motor, AudioSource reloadSource = null)
        {
            _source = source;
            _reloadSource = reloadSource;
            _config = config;
            _motor = motor;
            _jumpSequence = motor.JumpSequence;
        }

        public void SetWeapon(IWeapon weapon)
        {
            if (_weapon != null)
                _weapon.Fired -= PlayShot;
            if (_reloadSource != null)
                _reloadSource.Stop();
            if (weapon != null && _weapon != null && weapon != _weapon)
                Play(_config.draw, _config.ReloadVolume * .54f);
            _wasReloading = false;
            _gateRevision = uint.MaxValue;
            _lastShellStage = ShellReloadStage.None;
            _loaded = weapon?.Ammo ?? 0;
            _weapon = weapon;
            if (_weapon != null)
                _weapon.Fired += PlayShot;
        }

        public void Tick(float deltaTime)
        {
            TickReload();
            if (_motor.IsSliding && !_wasSliding)
                Play(_config.Slide, _config.SlideVolume);
            _wasSliding = _motor.IsSliding;

            if (_jumpSequence != _motor.JumpSequence)
            {
                _jumpSequence = _motor.JumpSequence;
                _stepTravel = 0f;
                Play(Choose(_config.Jump, ref _lastJump), _config.JumpVolume);
                return;
            }
            if (_motor.JustLanded)
            {
                _stepTravel = 0f;
                Play(Choose(_config.Landing, ref _lastLanding),
                    _config.LandingVolume * Mathf.Lerp(.55f, 1.3f, _motor.LandingStrength));
                return;
            }
            if (_wasSliding || !_motor.IsGrounded || _motor.PlanarSpeed < .01f)
            {
                _stepTravel = 0f;
                return;
            }
            _stepTravel += _motor.PlanarSpeed * deltaTime;
            if (_stepTravel < _config.StepDistance)
                return;
            _stepTravel %= _config.StepDistance;
            float volume = _motor.IsCrouching ? _config.CrouchVolume : _config.StepVolume;
            Play(Choose(_config.Footsteps, ref _lastStep) ?? _config.Footstep, volume);
        }

        private void TickReload()
        {
            bool reloading = _weapon != null && _weapon.IsReloading;
            if (_weapon is Weapon.Weapon gun && gun.Type == WeaponType.Shotgun)
            {
                if (gun.CurrentShellStage == ShellReloadStage.Start && _lastShellStage != ShellReloadStage.Start)
                    Play(_config.draw, _config.ReloadVolume * .39f);

                // SG_LoadingGate begins opening at frame 10 of the 32-frame insert loop.
                // Each consecutive insert has a new revision, even without a stage change.
                if (gun.CurrentShellStage == ShellReloadStage.Insert &&
                    gun.ShellReloadRevision != _gateRevision && gun.ShellStageProgress >= 10f / 32f)
                {
                    _gateRevision = gun.ShellReloadRevision;
                    if (gun.ShellStageProgress < 31f / 48f)
                        Play(_config.shellGate, _config.ReloadVolume);
                }

                // Seats are driven by the ammo commit. Cancelling an unseated shell stays silent.
                if (gun.Ammo > _loaded && (reloading || _wasReloading))
                    Play(Choose(_config.shellInserts, ref _lastInsert), _config.ReloadVolume);
                if (gun.CurrentShellStage == ShellReloadStage.End && _lastShellStage != ShellReloadStage.End)
                    Play(_config.shellLock, _config.ReloadVolume * .77f);
                _lastShellStage = gun.CurrentShellStage;
                _loaded = gun.Ammo;
                _wasReloading = reloading;
                return;
            }

            if (_reloadSource != null && reloading != _wasReloading && _weapon != null)
            {
                _reloadSource.Stop();
                AudioClip clip = _weapon.Type == WeaponType.Ak74 ? _config.RifleReload
                    : _weapon.Type == WeaponType.Usp ? _config.PistolReload : null;
                if (reloading && clip != null)
                {
                    float duration = _weapon is _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.Weapon weapon ? weapon.ReloadDuration : clip.length;
                    _reloadSource.clip = clip;
                    _reloadSource.pitch = clip.length / Mathf.Max(duration, .01f);
                    _reloadSource.volume = _config.ReloadVolume;
                    _reloadSource.Play();
                }
            }
            _wasReloading = reloading;
        }

        private void PlayShot()
        {
            bool suppressed = _weapon is Weapon.Weapon gun && gun.Suppressed;
            _loaded = _weapon.Ammo;
            switch (_weapon.Type)
            {
                case WeaponType.StunGun:
                    Play(Choose(_config.discharges, ref _lastZap) ?? _config.Zap, _config.ZapVolume);
                    break;
                case WeaponType.Ak74:
                    AudioClip rifle = suppressed ? Choose(_config.suppressedRifle, ref _lastQuietRifle) : null;
                    Play(rifle ?? Choose(_config.RifleShots, ref _lastRifleShot) ?? _config.Shot,
                        _config.RifleVolume * (suppressed ? .66f : 1f));
                    break;
                case WeaponType.Usp:
                    AudioClip pistol = suppressed ? Choose(_config.suppressedPistol, ref _lastQuietPistol) : null;
                    Play(pistol ?? Choose(_config.pistolShots, ref _lastPistol) ?? _config.PistolShot ?? _config.Shot,
                        _config.PistolVolume * (suppressed ? .65f : 1f));
                    break;

                case WeaponType.Shotgun:
                    Play(Choose(_config.shotgunShots, ref _lastShotgun) ?? _config.Shot, _config.ShotVolume);
                    break;
                default:
                    Play(_config.Shot, _config.ShotVolume);
                    break;
            }
        }

        private void Play(AudioClip clip, float volume)
        {
            if (_source != null && clip != null)
                _source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private static AudioClip Choose(AudioClip[] clips, ref int lastIndex)
        {
            if (clips == null || clips.Length == 0)
                return null;
            int index = Random.Range(0, clips.Length > 1 && lastIndex >= 0 ? clips.Length - 1 : clips.Length);
            if (clips.Length > 1 && lastIndex >= 0 && index >= lastIndex)
                index++;
            lastIndex = index;
            return clips[index];
        }
    }
}
