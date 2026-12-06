using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Detection;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Noise
{
    [RequireComponent(typeof(BoxCollider), typeof(AudioSource))]
    public sealed class BrokenGlass : MonoBehaviour, IDamageble
    {
        [SerializeField] private GameObject pane;
        [SerializeField, Min(0f)] private float hearingRadius = 16f;
        [SerializeField, Min(0.1f)] private float stepDistance = 0.8f;

        private NoiseService _noise;
        private DamageableRegistry _targets;
        private BoxCollider _surface;
        private AudioSource _crunch;
        private Bounds _stepArea;
        private Vector3? _lastStep;

        public DamageAffiliation Affiliation => DamageAffiliation.Neutral;

        public void Initialize(float skinWidth, NoiseService noise, DamageableRegistry targets)
        {
            _noise = noise;
            _targets = targets;
            _crunch = GetComponent<AudioSource>();
            _surface = GetComponent<BoxCollider>();
            _targets.Register(this, _surface);

            _stepArea = new Bounds(_surface.center, _surface.size);
            _stepArea.Expand(Vector3.up * (2f * skinWidth + 0.12f));
        }

        public void CheckStep(Vector3 foot)
        {
            if (!_stepArea.Contains(transform.InverseTransformPoint(foot)))
            {
                _lastStep = null;
                return;
            }

            if (_lastStep.HasValue && (foot - _lastStep.Value).sqrMagnitude < stepDistance * stepDistance)
                return;

            _lastStep = foot;
            EmitCrunch(foot);
        }

        public void TakeDamage(int damage)
        {
            if (damage <= 0 || !pane.activeSelf)
                return;

            pane.SetActive(false);
            _surface.enabled = false;
            _targets.Unregister(_surface);
            EmitCrunch(transform.position);
        }

        private void EmitCrunch(Vector3 position)
        {
            _crunch.Play();
            _noise.Emit(position, hearingRadius, new NoiseStimulus(position, 0.8f, NoiseStimulusType.BrokenGlass));
        }

        private void OnDestroy() => _targets?.Unregister(this);
    }
}
