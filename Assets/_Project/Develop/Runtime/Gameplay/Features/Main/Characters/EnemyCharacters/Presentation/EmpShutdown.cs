using UnityEngine;
using UnityEngine.Rendering;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Presentation
{
    // One instance per affected robot. The overlay shares the original mesh and bone transforms.
    internal sealed class EmpShutdown
    {
        private static readonly int Outage = Shader.PropertyToID("_Outage");
        private static readonly int Off = Animator.StringToHash("Base Layer.PowerOff");
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private readonly MaterialPropertyBlock _block = new();
        private readonly SkinnedMeshRenderer _body, _overlay;
        private readonly ParticleSystemRenderer[] _jets;
        private readonly Animator _animator;
        private readonly bool _canPose;
        private float _speed, _start, _end;
        private bool _frozen;
        public bool Active { get; private set; }
        public bool SensorsOn { get; private set; }

        public EmpShutdown(EnemyBase owner, SkinnedMeshRenderer body, Material scan)
        {
            _animator = owner.Animator;
            _canPose = _animator && _animator.HasState(0, Off) && _animator.HasState(0, Idle);
            _jets = System.Array.FindAll(owner.GetComponentsInChildren<ParticleSystemRenderer>(true),
                r => r.enabled && (r.name == "Jet" || r.name == "Embers"));
            _body = body;
            if (!_body || !scan) return;
            var shell = new GameObject("EMP shutdown scan");
            shell.layer = body.gameObject.layer;
            shell.transform.SetParent(body.transform, false);
            _overlay = shell.AddComponent<SkinnedMeshRenderer>();
            _overlay.enabled = false;
            _overlay.sharedMesh = body.sharedMesh;
            _overlay.rootBone = body.rootBone;
            _overlay.bones = body.bones;
            _overlay.localBounds = body.localBounds;
            _overlay.shadowCastingMode = ShadowCastingMode.Off;
            _overlay.receiveShadows = false;
            _overlay.lightProbeUsage = LightProbeUsage.Off;
            _overlay.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var slots = new Material[body.sharedMesh.subMeshCount];
            System.Array.Fill(slots, scan);
            _overlay.sharedMaterials = slots;
        }

        public void Begin(float duration)
        {
            _end = Mathf.Max(_end, Time.time + duration);
            if (!Active)
            {
                if (_canPose)
                {
                    _speed = _animator.speed;
                    _animator.CrossFadeInFixedTime(Off, .09f, 0, 0);
                }
                foreach (var r in _jets) if (r) r.enabled = false;
                Active = true;
                _frozen = false;
                _start = Time.time;
            }
            Tick();
        }

        public void Tick()
        {
            float age = Time.time - _start;
            float left = _end - Time.time;
            if (left <= 0f) { Finish(false); return; }
            if (_canPose && !_frozen && age >= .52f)
            {
                _animator.speed = 0f;
                _frozen = true;
            }
            SensorsOn = (age > .075f && age < .121f) ||
                        (left < .32f && left > .255f) || left < .115f;
            if (!_overlay) return;
            if (age > .54f && left > .42f) { _overlay.enabled = false; return; }
            Bounds b = _body.bounds;
            _block.SetVector(Outage, new Vector4(b.min.y, 1f / Mathf.Max(.1f,b.size.y), age, left));
            _overlay.SetPropertyBlock(_block);
            _overlay.enabled = true;
        }


        public void Finish(bool death)
        {
            // The scan is a separate renderer; a defeated bot must not retain it.
            if (_overlay)
            {
                _overlay.enabled = false;
                _overlay.SetPropertyBlock(null);
                if (death) Object.Destroy(_overlay.gameObject);
            }
            SensorsOn = false;

            if (!Active) return;
            Active = false;
            _end = 0;
            if (_canPose && _animator)
            {
                _animator.speed = _speed;
                if (!death) _animator.CrossFadeInFixedTime(Idle, .19f, 0, 0);
            }
            if (!death)
                foreach (var r in _jets) if (r) r.enabled = true;
        }
    }
}