using _Project.Develop.Runtime.Configs.Meta.Weapon;
using System;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using _Project.Develop.Runtime.Configs.Meta.Impact;
using _Project.Develop.Runtime.Utilities.AssetsManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Impact
{
    public sealed class BulletTracerService : IDisposable
    {
        private const string PrefabPath = "Prefabs/Impact/BulletTracer";

        private readonly BulletTracerConfig _config;
        private readonly GameObject _prefab;
        private readonly Queue<BulletTracer> _pool = new();
        private readonly List<ActiveTracer> _active = new();
        private readonly Transform _root;
        private UnityEngine.VFX.VisualEffect _shocker;
        private bool _disposed;

        public BulletTracerService(BulletTracerConfig config, ResourcesAssetsLoader assetsLoader)
        {
            _config = config;
            _prefab = assetsLoader.Load<GameObject>(PrefabPath);

            GameObject rootObject = new GameObject("BulletTracerPool");
            Object.DontDestroyOnLoad(rootObject);
            _root = rootObject.transform;

            for (int i = 0; i < _config.PoolSize; i++)
                _pool.Enqueue(CreateTracer());
        }

        public void Play(Vector3 start, Vector3 end, Camera viewCamera = null)
        {
            if (_disposed)
                return;

            if ((end - start).sqrMagnitude < 0.01f)
                return;

            Vector3 tracerStart = start;
            if (viewCamera != null && _config.ViewSideOffset > 0f)
            {
                tracerStart += viewCamera.transform.right * _config.ViewSideOffset;
                tracerStart += viewCamera.transform.up * (-_config.ViewSideOffset * 0.25f);
            }

            BulletTracer tracer = Rent();
            tracer.Show(_config.Width, _config.EndWidthRatio, _config.Color);

            Vector3 path = end - tracerStart;
            float pathLength = path.magnitude;
            Vector3 direction = pathLength > 0.0001f ? path / pathLength : Vector3.forward;
            float seed = Mathf.Min(_config.SeedLength, pathLength * 0.08f);
            tracer.SetEndpoints(tracerStart, tracerStart + direction * seed);

            _active.Add(new ActiveTracer
            {
                Tracer = tracer,
                Start = tracerStart,
                End = end,
                Duration = _config.Duration,
                TrailLength = _config.TrailLength,
                HoldDuration = _config.HoldDuration,
                SeedLength = _config.SeedLength,
                Elapsed = 0f,
                Finishing = false
            });
        }

        private Texture2D _shotTexture;
        private MaterialPropertyBlock _shotProfile;

        private void BuildShotProfile()
        {
            const int w = 128, h = 32;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; ++y)
            for (int x = 0; x < w; ++x)
            {
                float u = x / (w - 1f), v = 2f * y / (h - 1f) - 1f;
                float core = Mathf.Exp(-34f * v * v);
                float head = Mathf.Exp(-100f * (u - .87f) * (u - .87f));
                float glow = Mathf.Exp(-4.6f * v * v);
                Color c = Color.Lerp(new Color(1f, .52f, .19f), Color.white, Mathf.Clamp01(core * u + head));
                c.a = Mathf.Pow(u, 1.15f) * Mathf.SmoothStep(0f, 1f, (1f - u) * 13f) *
                    (.73f * core + .27f * glow + head * glow * .3f);
                pixels[y * w + x] = c;
            }
            _shotTexture = new Texture2D(w, h, TextureFormat.RGBA32, true)
                { name = "Player tracer profile", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            _shotTexture.SetPixels32(pixels);
            _shotTexture.Apply(true, true);
            _shotProfile = new MaterialPropertyBlock();
            _shotProfile.SetTexture("_BaseMap", _shotTexture);
        }

        internal void PlayShot(Vector3 muzzle, Vector3 hit, WeaponConfig config, bool suppressed, Camera view)
        {
            if (_disposed || !config) return;
            Vector3 path = hit - muzzle;
            float distance = path.magnitude;
            if (distance < .32f || view && Vector3.Dot(view.transform.forward, path) <= 0f) return;
            if (_shotProfile == null) BuildShotProfile();
            Color tint = config.tracerTint;
            if (suppressed) tint.a *= .54f;
            _shotProfile.SetColor("_BaseColor", tint);
            var tracer = Rent();
            tracer.ShowShot(_shotProfile);
            float length = Mathf.Min(config.tracerLength * (suppressed ? .68f : 1f), distance * .38f);
            float seed = Mathf.Min(length * .59f, distance * .17f);
            var state = new ActiveTracer {
                Tracer = tracer, Start = muzzle, End = hit, PlayerShot = true, FirstFrame = Time.frameCount,
                Duration = Mathf.Clamp((distance - seed) / Mathf.Max(1f, config.tracerSpeed), .025f, .175f),
                TrailLength = length, SeedLength = seed, Width = config.tracerWidth * (suppressed ? .85f : 1f),
                HoldDuration = .018f
            };
            DrawShot(state, distance, seed, 1f);
            _active.Add(state);
        }

        private static void DrawShot(ActiveTracer state, float distance, float head, float fade)
        {
            Vector3 direction = (state.End - state.Start) / distance;
            float tail = Mathf.Max(0, head - state.TrailLength * fade);
            state.Tracer.SetEndpoints(state.Start + direction * tail, state.Start + direction * head);
            // Keep the near-camera segment thin even when the shooter is looking down the sight.
            state.Tracer.ShapeShot(state.Width * Mathf.Clamp((tail + .79f) / 3.8f, .125f, 1.65f), fade);
        }

        private Texture2D _guardTexture;
        private MaterialPropertyBlock _guardProfile;

        private void BuildGuardProfile()
        {
            // UV.x runs from the transparent tail to the hot tip. Shared by the entire pool.
            const int w = 128, h = 32;
            var pixels = new Color32[w*h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f), v = 2f*y / (h - 1f) - 1f;
                float core = Mathf.Exp(-23f*v*v);
                float fade = Mathf.Pow(u, 1.6f) * Mathf.SmoothStep(0f,1f,(1f-u)*9f);
                Color c = Color.Lerp(new Color(1f,.21f,.035f), new Color(1f,.85f,.62f), core*u);
                c.a = fade * (.62f * core + .38f * Mathf.Exp(-5f*v*v));
                pixels[y*w+x] = c;
            }
            _guardTexture = new Texture2D(w,h,TextureFormat.RGBA32,true) {
                name = "Guard tracer profile", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4
            };
            _guardTexture.SetPixels32(pixels);
            _guardTexture.Apply(true,true);
            _guardProfile = new MaterialPropertyBlock();
            _guardProfile.SetTexture("_BaseMap", _guardTexture);
            _guardProfile.SetColor("_BaseColor", new Color(1.35f,1.35f,1.35f,1f));
        }

        internal void PlayGuard(Vector3 from, Vector3 to, float width, GuardEnemy source)
        {
            if (_disposed) return;
            Vector3 path = to - from;
            float length = path.magnitude;
            var tracer = Rent();
            if (_guardProfile == null) BuildGuardProfile();
            tracer.ShowGuard(width, _guardProfile);
            float seed = 0f;
            tracer.SetEndpoints(from, from + path.normalized * seed);
            _active.Add(new ActiveTracer {
                Tracer = tracer, Start = from, End = to, SeedLength = seed,
                Duration = length / 69f,
                TrailLength = Mathf.Min(length * .27f, .88f), HoldDuration = .008f,
                Guard = true, Source = source, World = source.gameObject.scene.GetPhysicsScene()
            });
        }

        public void PlayShocker(Vector3 muzzle, Vector3 aimPoint, Camera viewCamera)
        {
            if (_disposed)
                return;

            Vector3 arc = aimPoint - muzzle;
            float length = arc.magnitude;
            if (length < 0.01f)
                return;

            if (_shocker == null)
            {
                var prefab = Resources.Load<GameObject>("Prefabs/VFX/ShockerShot");
                if (prefab == null)
                    return;
                _shocker = Object.Instantiate(prefab, _root).GetComponent<UnityEngine.VFX.VisualEffect>();
            }

            Vector3 direction = arc / length;
            Vector3 center = muzzle + arc * 0.5f;
            Vector3 toCamera = viewCamera != null ? viewCamera.transform.position - center : Vector3.up;
            Vector3 normal = Vector3.ProjectOnPlane(toCamera, direction);
            if (normal.sqrMagnitude < 0.0001f)
            {
                Vector3 fallback = Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.right;
                normal = Vector3.ProjectOnPlane(fallback, direction);
            }

            Transform effectTransform = _shocker.transform;
            effectTransform.SetPositionAndRotation(center, Quaternion.LookRotation(normal, direction));
            effectTransform.localScale = new Vector3(1f, length * 0.5f, 1f);
            _shocker.Reinit();
            _shocker.Play();
        }

        public void Tick(float deltaTime)
        {
            if (_disposed || _active.Count == 0)
                return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveTracer state = _active[i];
                // The bootstrap may run after Player.Update. Keep the muzzle segment for one rendered frame.
                if (state.PlayerShot && state.FirstFrame == Time.frameCount) continue;
                state.Elapsed += deltaTime;

                if (state.PlayerShot)
                {
                    float distance = (state.End - state.Start).magnitude;
                    float fade = 1f - Mathf.Clamp01((state.Elapsed - state.Duration) / state.HoldDuration);
                    if (fade <= 0f) { FinishAt(i, state.Tracer); continue; }
                    DrawShot(state, distance, Mathf.Lerp(state.SeedLength, distance, state.Elapsed / state.Duration), fade);
                    _active[i] = state;
                    continue;
                }

                if (state.Finishing)
                {
                    if (state.Elapsed < state.HoldDuration)
                    {
                        _active[i] = state;
                        continue;
                    }

                    FinishAt(i, state.Tracer);
                    continue;
                }

                float t = Mathf.Clamp01(state.Elapsed / state.Duration);
                float eased = state.Guard ? t : 1f - (1f - t) * (1f - t);
                Vector3 head = Vector3.Lerp(state.Start, state.End, eased);
                Vector3 path = state.End - state.Start;
                float pathLength = path.magnitude;
                Vector3 direction = pathLength > 0.0001f ? path / pathLength : Vector3.forward;
                float traveled = pathLength * eased;
                RaycastHit contact = default;
                if (state.Guard)
                {
                    if (!state.Source || !state.World.IsValid()) { FinishAt(i, state.Tracer); continue; }
                    float segment = traveled - state.Traveled;
                    if (segment > 0f && state.World.Raycast(state.Start + direction * state.Traveled,
                        direction, out contact, segment, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    {
                        head = contact.point;
                        traveled = state.Traveled + contact.distance;
                        t = 1f;
                    }
                    state.Traveled = traveled;
                }
                Vector3 tail = head - direction * Mathf.Min(
                    state.TrailLength,
                    Mathf.Max(traveled, state.SeedLength * 0.5f));

                state.Tracer.SetEndpoints(tail, head);

                if (t < 1f)
                {
                    _active[i] = state;
                    continue;
                }

                state.Finishing = true;
                state.Elapsed = 0f;
                _active[i] = state;
                if (contact.collider && state.Source) state.Source.ResolveContact(contact);
                if (i >= _active.Count) return;
            }
        }

        public void ClearActive()
        {
            if (_shocker != null)
                _shocker.Reinit();

            for (int i = 0; i < _active.Count; i++)
            {
                BulletTracer tracer = _active[i].Tracer;
                tracer.Hide();
                if (_disposed == false)
                    _pool.Enqueue(tracer);
            }

            _active.Clear();
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            ClearActive();
            _pool.Clear();
            if (_shotTexture) Object.Destroy(_shotTexture);
            if (_guardTexture) Object.Destroy(_guardTexture);
            Object.Destroy(_root.gameObject);
        }

        private void FinishAt(int index, BulletTracer tracer)
        {
            tracer.Hide();
            _active.RemoveAt(index);
            if (_disposed == false)
                _pool.Enqueue(tracer);
        }

        private BulletTracer Rent()
        {
            if (_pool.Count > 0)
                return _pool.Dequeue();

            return CreateTracer();
        }

        private BulletTracer CreateTracer()
        {
            GameObject instance = Object.Instantiate(_prefab, _root);
            instance.name = "BulletTracer";
            return instance.GetComponent<BulletTracer>();
        }

        private struct ActiveTracer
        {
            public BulletTracer Tracer;
            public Vector3 Start;
            public Vector3 End;
            public float Duration;
            public float TrailLength;
            public float HoldDuration;
            public float SeedLength;
            public float Elapsed;
            public bool Finishing;
            public bool PlayerShot;
            public int FirstFrame;
            public float Width;
            public bool Guard;
            public GuardEnemy Source;
            public PhysicsScene World;
            public float Traveled;
        }
    }
}
