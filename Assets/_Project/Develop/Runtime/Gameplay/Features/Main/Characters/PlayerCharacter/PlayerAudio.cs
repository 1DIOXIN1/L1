using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter
{
    public sealed class PlayerAudio
    {
        private readonly AudioSource _source;
        private readonly PlayerAudioConfig _config;
        private readonly PlayerMotor _motor;
        private IWeapon _weapon;
        private float _stepTravel;
        private bool _wasSliding;

        public PlayerAudio(AudioSource source, PlayerAudioConfig config, PlayerMotor motor)
        {
            _source = source;
            _config = config;
            _motor = motor;
        }

        public void SetWeapon(IWeapon weapon)
        {
            if (_weapon != null)
                _weapon.Fired -= PlayShot;

            _weapon = weapon;

            if (_weapon != null)
                _weapon.Fired += PlayShot;
        }

        public void Tick(float deltaTime)
        {
            if (_motor.IsSliding && !_wasSliding)
                _source.PlayOneShot(_config.Slide, _config.SlideVolume);

            _wasSliding = _motor.IsSliding;

            if (_wasSliding || !_motor.IsGrounded)
            {
                _stepTravel = 0f;
                return;
            }

            _stepTravel += _motor.PlanarSpeed * deltaTime;

            if (_stepTravel < _config.StepDistance)
                return;

            _stepTravel = 0f;
            float volume = _motor.IsCrouching ? _config.CrouchVolume : _config.StepVolume;
            _source.PlayOneShot(_config.Footstep, volume);
        }

        private void PlayShot()
        {
            AudioClip clip = _weapon.Type == WeaponType.StunGun ? _config.Zap : _config.Shot;
            _source.PlayOneShot(clip, _config.ShotVolume);
        }
    }
}
