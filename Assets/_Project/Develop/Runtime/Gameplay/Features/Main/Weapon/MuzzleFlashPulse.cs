using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon
{
    public sealed class MuzzleFlashPulse : MonoBehaviour
    {
        [SerializeField] private Light flashLight;
        [SerializeField] private Renderer flashRenderer;

        private float _peakIntensity = 3.5f;
        private float _duration = .07f;
        private float _peak, _time, _span;
        private int _shotFrame;

        private void Awake()
        {
            // The profile is drawn by the muzzle graph. This component only lights nearby surfaces.
            if (flashRenderer) flashRenderer.enabled = false;
            Stop();
        }

        public void Configure(float peakIntensity, float duration)
        {
            _peakIntensity = Mathf.Max(0f, peakIntensity);
            _duration = Mathf.Clamp(duration, .01f, .125f);
        }

        public void Pulse() => Pulse(new Color(1f, .79f, .48f), 1f, 1f);

        public void Pulse(Color tint, float energy, float duration)
        {
            if (!flashLight) return;
            _shotFrame = Time.frameCount;
            // At the real barrel socket the support hand can be less than 15 cm from the light.
            _peak = _peakIntensity * energy * .215f;
            _time = _span = Mathf.Max(.008f, _duration * duration);
            flashLight.color = tint;
            flashLight.range = Mathf.Lerp(.53f, 2.85f, energy * .63f);
            flashLight.intensity = _peak;
            flashLight.enabled = _peak > 0;
        }

        public void Stop()
        {
            _time = 0f;
            if (flashLight) flashLight.enabled = false;
        }

        private void LateUpdate()
        {
            if (_time <= 0f || _shotFrame == Time.frameCount) return;
            _time = Mathf.Max(0f, _time - Time.deltaTime);
            float t = _time / _span;
            flashLight.intensity = _peak * t * t;
            if (_time <= 0f) Stop();
        }
    }
}
