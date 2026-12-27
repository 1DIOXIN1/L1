using System.Collections;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Detection;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Noise
{
    [RequireComponent(typeof(BoxCollider), typeof(AudioSource))]
    public sealed class MetalDetector : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float hearingRadius = 32f;
        [SerializeField] private GameObject alarmIndicators;
        [SerializeField] private Light warningLight;

        private NoiseService _noise;
        private CharacterController _player;
        private AudioSource _siren;
        private float _nextAlarm;

        public void Initialize(Player player, NoiseService noise)
        {
            _player = player.CharacterController;
            _noise = noise;
            _siren = GetComponent<AudioSource>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || other != _player || Time.time < _nextAlarm || _noise == null)
                return;

            // Investigate the lane that was crossed, at floor level, even after the player has moved away.
            Vector3 point = _player.bounds.center;
            point.y = _player.bounds.min.y;
            _noise.Emit(point, hearingRadius, new NoiseStimulus(point, 1f, NoiseStimulusType.Alarm));
            _nextAlarm = Time.time + 3f;
            _siren.Play();
            StartCoroutine(Flash());
        }

        private IEnumerator Flash()
        {
            alarmIndicators.SetActive(true);
            warningLight.enabled = true;
            float started = Time.time;
            while (Time.time - started < 2.64f)
            {
                float t = (Time.time - started) % 0.949f;
                float pulse = Mathf.Min(Mathf.Abs(t - 0.118f), Mathf.Abs(t - 0.409f));
                warningLight.intensity = 0.34f + 4.5f * (1f - Mathf.SmoothStep(0f, 1f, pulse / 0.168f));
                yield return null;
            }

            ResetSignal();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (_siren != null)
                _siren.Stop();
            ResetSignal();
        }

        private void ResetSignal()
        {
            if (warningLight != null)
                warningLight.enabled = false;
            if (alarmIndicators != null)
                alarmIndicators.SetActive(false);
        }
    }
}
