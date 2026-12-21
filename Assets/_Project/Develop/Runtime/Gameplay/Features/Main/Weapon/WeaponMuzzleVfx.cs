using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon
{
    public sealed class WeaponMuzzleVfx : MonoBehaviour
    {
        [SerializeField] private ParticleSystem muzzleFlash;
        [SerializeField] private ParticleSystem muzzleSmoke;
        [SerializeField] private ParticleSystem casingEject;
        [SerializeField] private MuzzleFlashPulse flashPulse;

        public ParticleSystem MuzzleFlash => muzzleFlash;
        public ParticleSystem MuzzleSmoke => muzzleSmoke;
        public ParticleSystem CasingEject => casingEject;
        public MuzzleFlashPulse FlashPulse => flashPulse;

        private Mesh _brass, _hull;
        private Material _caseMaterial;
        private ParticleSystemRenderer _caseRenderer;
        private WeaponType _lastEject;
        private bool _initialized;
        private Transform _ejectPort, _ejectView;
        private WeaponType _pendingCase;
        private float _ejectTime;

        private void Awake()
        {
            Prepare(muzzleFlash, 18);
            Prepare(muzzleSmoke, 36);
            Prepare(casingEject, 16);
            var main = casingEject.main;
            main.startRotation3D = true;
            main.gravityModifier = 1f;
            var overLife = casingEject.colorOverLifetime;
            overLife.enabled = false;
            var size = casingEject.sizeOverLifetime;
            size.enabled = false;
            _caseRenderer = casingEject.GetComponent<ParticleSystemRenderer>();
            _caseRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            _caseRenderer.alignment = ParticleSystemRenderSpace.World;
            _brass = Casing(false);
            _hull = Casing(true);
            _caseRenderer.mesh = _brass;
            _caseMaterial = new Material(_caseRenderer.sharedMaterial) { name = "Ejected brass" };
            _caseMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
            _caseMaterial.SetColor("_BaseColor", Color.white);
            _caseMaterial.DisableKeyword("_EMISSION");
            _caseRenderer.sharedMaterial = _caseMaterial;
            var streak = muzzleFlash.GetComponent<ParticleSystemRenderer>();
            var map = muzzleSmoke.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture;
            if (map)
            {
                var glow = new MaterialPropertyBlock();
                glow.SetTexture("_BaseMap", map);
                glow.SetColor("_EmissionColor", Color.black);
                streak.SetPropertyBlock(glow);
            }
            streak.renderMode = ParticleSystemRenderMode.Stretch;
            streak.lengthScale = 1.65f;
            streak.velocityScale = .008f;
            _initialized = true;
        }

        private static void Prepare(ParticleSystem system, int capacity)
        {
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.transform.localPosition = Vector3.zero;
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = capacity;
            var shape = system.shape;
            shape.enabled = false;
            var emission = system.emission;
            emission.enabled = false;
        }

        public void ResetShot()
        {
            if (!_initialized) return;
            _ejectPort = null;
            muzzleFlash.Clear();
            muzzleSmoke.Clear();
            flashPulse.Stop();
        }

        public void Shoot(WeaponType type, bool suppressed, Transform port, Transform view)
        {
            if (!_initialized) return;
            bool zap = type == WeaponType.StunGun;
            bool heavy = type == WeaponType.Shotgun;
            bool pistol = type == WeaponType.Usp;
            float energy = zap ? .64f : suppressed ? .095f : heavy ? 1.48f : pistol ? .65f : .89f;
            Color light = zap ? new Color(.21f, .69f, 1f) :
                heavy ? new Color(1f, .54f, .23f) : new Color(1f, .76f, .43f);
            flashPulse.Pulse(light, energy, zap ? 1.34f : heavy ? 1f : suppressed ? .33f : .61f);

            int sparks = zap ? 6 : suppressed ? 1 : heavy ? 11 : pistol ? 3 : 5;
            for (int i = 0; i < sparks; i++)
            {
                Vector3 spread = Random.insideUnitSphere * (heavy ? 1.6f : .89f);
                muzzleFlash.Emit(new ParticleSystem.EmitParams {
                    position = transform.position,
                    velocity = transform.forward * Random.Range(1.7f, 4.7f) * (suppressed ? .31f : 1f) + spread,
                    startColor = light, startSize = Random.Range(.0035f, .008f) * Mathf.Sqrt(energy),
                    startLifetime = Random.Range(.025f, .071f)
                }, 1);
            }
            if (zap) return;
            for (int i = 0; i < (heavy ? 5 : suppressed || pistol ? 1 : 2); i++)
                muzzleSmoke.Emit(new ParticleSystem.EmitParams {
                    position = transform.position + transform.forward * .026f,
                    velocity = transform.forward * Random.Range(.36f, .76f) + Vector3.up * .39f + Random.insideUnitSphere * .21f,
                    startColor = new Color(.53f, .54f, .57f, suppressed ? .064f : heavy ? .17f : .115f),
                    startSize = Random.Range(.048f, .098f) * (heavy ? 1.38f : 1f),
                    startLifetime = Random.Range(.17f, .36f)
                }, 1);
            if (!port || !view) return;
            _pendingCase = type;
            _ejectPort = port;
            _ejectView = view;
            // Shotgun bolt reaches the rear of its travel on frame 6 of the 60 Hz clip.
            _ejectTime = Time.time + (heavy ? .093f : pistol ? .051f : .024f);
        }

        private void LateUpdate()
        {
            if (!_ejectPort || !_ejectView || Time.time < _ejectTime) return;
            Transform port = _ejectPort;
            Transform view = _ejectView;
            _ejectPort = null;
            WeaponType type = _pendingCase;
            bool heavy = type == WeaponType.Shotgun;
            bool pistol = type == WeaponType.Usp;
            if (_lastEject != type)
            {
                casingEject.Clear();
                _caseRenderer.mesh = heavy ? _hull : _brass;
                _lastEject = type;
            }
            Vector3 side = view.right * Random.Range(1.52f, 2.45f);
            Vector3 velocity = side + Vector3.up * Random.Range(.86f, 1.42f) - view.forward * Random.Range(.14f, .43f);
            casingEject.Emit(new ParticleSystem.EmitParams {
                position = port.position, velocity = velocity * (heavy ? .82f : 1f),
                rotation3D = view.eulerAngles, angularVelocity3D = Random.onUnitSphere * Random.Range(640f, 1000f),
                startColor = Color.white, startSize = heavy ? .055f : pistol ? .022f : .034f,
                startLifetime = .535f
            }, 1);
        }

        // Two shared, capped 8-sided meshes per player. No per-shot objects or Rigidbodies.
        private static Mesh Casing(bool shell)
        {
            const int sides = 8, rings = 5;
            var v = new Vector3[sides * rings + 2];
            var colors = new Color[v.Length];
            var triangles = new int[sides * rings * 6];
            Color brass = new Color(.93f, .65f, .265f);
            for (int i = 0; i < sides; ++i)
            {
                float a = i * (2f * Mathf.PI / sides);
                for (int j = 0; j < rings; ++j)
                {
                    float r = (shell ? .175f : .134f) * (j == 0 ? 1.12f : j == 4 ? .93f : 1f);
                    float z = j == 0 ? -.5f : j == 1 ? -.435f : j == 2 ? -.262f : j == 3 ? -.248f : .5f;
                    int k = j * sides + i, l = j * sides + (i + 1) % sides;
                    v[k] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
                    Color color = j > 2 && shell ? new Color(.75f, .082f, .035f) : brass;
                    colors[k] = Color.Lerp(Color.black, color, .64f + .36f * Mathf.Cos(a));
                    int t = k * 6;
                    if (j < rings - 1)
                    {
                        triangles[t] = k; triangles[t+1] = l; triangles[t+2] = k + sides;
                        triangles[t+3] = l; triangles[t+4] = l + sides; triangles[t+5] = k + sides;
                    }
                    else
                    {
                        triangles[t] = k; triangles[t+1] = l; triangles[t+2] = v.Length - 1;
                        triangles[t+3] = l % sides; triangles[t+4] = i; triangles[t+5] = v.Length - 2;
                    }
                }
            }
            v[v.Length - 2] = Vector3.back * .5f;
            v[v.Length - 1] = Vector3.forward * .5f;
            colors[v.Length - 2] = brass;
            colors[v.Length - 1] = Color.black;
            var mesh = new Mesh { name = shell ? "Spent hull" : "Spent casing", vertices = v, colors = colors, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            if (_caseMaterial) Destroy(_caseMaterial);
            if (_brass) Destroy(_brass);
            if (_hull) Destroy(_hull);
        }
    }
}
