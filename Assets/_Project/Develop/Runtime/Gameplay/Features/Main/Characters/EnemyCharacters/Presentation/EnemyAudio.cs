using UnityEngine;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Detection;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Presentation
{
    [DisallowMultipleComponent]
    public sealed class EnemyAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip motor, spot, powerOff, windup, sustain, release, dash;
        [SerializeField, Range(0, 1)] private float driveGain = .14f, attackGain = .42f;

        private EnemyBase _owner;
        private AudioSource _drive, _weapon, _cue;
        private Vector3 _lastPosition;
        private float _yaw, _nextAlert, _level, _pitch;
        private bool _airborne, _engaged, _charging, _dead, _alerted;

        internal void Bind(EnemyBase owner)
        {
            _owner = owner;
            _airborne = owner is GuardEnemy || owner is SawDroneEnemy;
            _lastPosition = transform.position;
            _yaw = transform.eulerAngles.y;
            _pitch = .97f + Mathf.Repeat(GetInstanceID() * .013f, .06f);
            if (!_drive)
            {
                _drive = Voice(18, 190);
                _drive.clip = motor;
                _drive.loop = true;
                _weapon = Voice(32, 90);
                _cue = Voice(24, 126);
            }
            Silence();
            _dead = _alerted = false;
        }

        private AudioSource Voice(float range, int priority)
        {
            var v = gameObject.AddComponent<AudioSource>();
            v.playOnAwake = false;
            v.spatialBlend = 1;
            v.dopplerLevel = 0;
            v.reverbZoneMix = .18f;
            v.rolloffMode = AudioRolloffMode.Linear;
            v.minDistance = 1.6f;
            v.maxDistance = range;
            v.priority = priority;
            return v;
        }

        private bool Ready => isActiveAndEnabled && _owner && !_dead && !_owner.IsGameplaySuspended;

        private void Update()
        {
            if (!_owner || _dead) return;
            if (_owner.IsGameplaySuspended)
            {
                if (_drive.isPlaying || _cue.isPlaying || _weapon.isPlaying) Silence();
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            var target = _owner.Context.Player;
            float distance = target ? (target.position - transform.position).sqrMagnitude : float.MaxValue;
            bool alert = _owner.Context.Awareness.Phase == DetectionPhase.Alerted;
            if (alert && !_alerted && Time.time >= _nextAlert && distance < 576f)
            {
                _cue.PlayOneShot(spot, .26f);
                _nextAlert = Time.time + 4f;
            }
            _alerted = alert;

            Vector3 p = transform.position;
            float yaw = transform.eulerAngles.y;
            float turn = Mathf.Abs(Mathf.DeltaAngle(_yaw, yaw)) / (250f * dt);
            float motion = Mathf.Clamp01(Mathf.Max(Vector3.Distance(p, _lastPosition) / (dt * 3.2f), turn * .5f));
            _lastPosition = p;
            _yaw = yaw;
            _level = Mathf.MoveTowards(_level, motion, dt * 4f);
            float gain = distance < 324f ? driveGain * Mathf.Lerp(_airborne ? .39f : 0f, 1f, _level) : 0f;
            if (_engaged || _charging) gain *= .48f;
            _drive.volume = Mathf.MoveTowards(_drive.volume, gain, dt * .79f);
            _drive.pitch = _pitch * Mathf.Lerp(.84f,1.12f,_level);
            if (_drive.volume > .001f && !_drive.isPlaying)
            {
                _drive.timeSamples = (int)(motor.samples * Mathf.Repeat(GetInstanceID() * .039f, 1));
                _drive.Play();
            }
            else if (_drive.volume <= .001f && _drive.isPlaying) _drive.Stop();
            if (_engaged) _weapon.volume = Mathf.MoveTowards(_weapon.volume, attackGain, dt * (_owner is ChefEnemy ? 1.8f : 6f));
        }

        internal void Charge()
        {
            if (!Ready || _charging || _engaged) return;
            _charging = true;
            PlayWeapon(windup, false, attackGain);
        }

        internal void Engage()
        {
            if (!Ready || _engaged || !sustain) return;
            _charging = false;
            _engaged = true;
            if (_owner is ChefEnemy) _cue.PlayOneShot(windup, .47f);
            // The five-second optic blast has a unique opening transient.
            bool beam = _owner is TeacherEnemy;
            PlayWeapon(sustain, !beam, beam ? attackGain : 0f);
        }

        internal void Rush()
        {
            if (Ready && dash) _cue.PlayOneShot(dash, .46f);
        }

        internal void Cut()
        {
            if (!Ready) return;
            _charging = false;
            PlayWeapon(release, false, .43f);
        }

        private void PlayWeapon(AudioClip clip, bool loop, float gain)
        {
            _weapon.Stop();
            _weapon.loop = loop;
            _weapon.clip = clip;
            _weapon.volume = gain;
            _weapon.Play();
        }

        internal void EndAttack()
        {
            if (!_weapon || _dead) return;
            if (_charging || _engaged) _weapon.Stop();
            if (_engaged && Ready) _cue.PlayOneShot(release, .32f);
            _charging = _engaged = false;
        }

        internal void Shutdown()
        {
            if (_dead || !_cue) return;
            Silence();
            _dead = true;
            if (isActiveAndEnabled) _cue.PlayOneShot(powerOff, .37f);
        }

        private void OnDisable() => Silence();

        private void Silence()
        {
            _charging = _engaged = false;
            _level = 0;
            if (_drive) { _drive.Stop(); _drive.volume = 0; }
            if (_weapon) _weapon.Stop();
            if (_cue) _cue.Stop();
        }
    }
}
