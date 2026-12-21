using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.Configs.Meta.Impact;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Utilities.AssetsManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Impact
{
    public sealed class HitImpactService : IDisposable
    {
        private const string PrefabPath = "Prefabs/Impact/HitImpactEffect";

        private readonly HitImpactConfig _config;
        private readonly GameObject _prefab;
        private readonly DamageableRegistry _damageables;
        private readonly Queue<HitImpactEffect> _pool = new();
        private readonly List<ActiveImpact> _active = new();
        private readonly Transform _root;
        private bool _disposed;
        private Texture2D _burnStrip;
        private Material _scorchMaterial, _emberMaterial;
        private ParticleSystem _burnEmbers;

        public HitImpactService(
            HitImpactConfig config,
            ResourcesAssetsLoader assetsLoader,
            DamageableRegistry damageables, PlayerAudioConfig sounds = null)
        {
            _config = config;
            _damageables = damageables;
            _sounds = sounds;
            _prefab = assetsLoader.Load<GameObject>(PrefabPath);

            GameObject rootObject = new GameObject("HitImpactPool");
            Object.DontDestroyOnLoad(rootObject);
            _root = rootObject.transform;

            for (int i = 0; i < _config.PoolSize; i++)
                _pool.Enqueue(CreateEffect());
        }

        internal void MarkSurface(Vector3 start, Vector3 direction, float reach, bool scorch)
        {
            if (_disposed || _pool.Count == 0 ||
                !Physics.Raycast(start, direction, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.rigidbody || _damageables.TryGet(hit.collider, out _) || hit.collider.GetComponentInParent<Character>())
                return;
            var mark = Rent();
            mark.ShowMark(hit, _config.SurfaceOffset, scorch);
            _active.Add(new ActiveImpact { Effect = mark, Lifetime = _config.DecalDuration, ParticlesStopped = true });
        }

        internal void Burn(RaycastHit hit, Vector3 from)
        {
            if (_disposed || !hit.collider || _damageables.TryGet(hit.collider, out _)
                || hit.collider.GetComponentInParent<Character>()) return;
            if (!EnsureBurnMaterial()) return;
            int count = 0;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (!_active[i].BurnMark || ++count < 112) continue;
                _active[i].Effect.Hide();
                _pool.Enqueue(_active[i].Effect);
                _active.RemoveAt(i);
                break;
            }
            var mark = Rent();
            mark.ShowBurn(hit, from, Mathf.Clamp(_config.SurfaceOffset, .002f, .009f),
                _scorchMaterial, ResolveSurface(hit.collider));
            _active.Add(new ActiveImpact { Effect = mark, Lifetime = Mathf.Max(40f, _config.DecalDuration),
                ParticlesStopped = true, Heat = 1f, BurnMark = true,
                BurnSurface = hit.collider, BurnLocalPoint = hit.collider.transform.InverseTransformPoint(hit.point) });
        }

        internal void RefreshBurnContact(RaycastHit hit)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var impact = _active[i];
                if (!impact.BurnMark || impact.BurnSurface != hit.collider) continue;
                Vector3 world = hit.collider.transform.TransformPoint(impact.BurnLocalPoint);
                if ((world - hit.point).sqrMagnitude > .018f) continue;
                impact.Heat = 1f;
                impact.Lifetime = Mathf.Max(40f, _config.DecalDuration);
                impact.Effect.CoolBurn(0f);
                _active[i] = impact;
                return;
            }
        }

        private bool EnsureBurnMaterial()
        {
            if (_scorchMaterial) return true;
            var shader = Resources.Load<Shader>("Prefabs/Impact/Materials/TeacherScorch");
            if (!shader || !shader.isSupported) return false;
            _burnStrip = MakeBurnStrip();
            _scorchMaterial = new Material(shader) { name = "Teacher scorch", hideFlags = HideFlags.DontSave };
            _scorchMaterial.SetTexture("_MainTex", _burnStrip);
            return true;
        }

        internal void EmitBurnEmbers(RaycastHit hit, Vector3 movement)
        {
            if (_disposed || !EnsureBurnMaterial()) return;
            if (!_burnEmbers)
            {
                var obj = new GameObject("Teacher impact embers");
                obj.transform.SetParent(_root, false);
                _burnEmbers = obj.AddComponent<ParticleSystem>();
                _burnEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _burnEmbers.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.loop = true;
                main.maxParticles = 72;
                main.gravityModifier = .55f;
                main.scalingMode = ParticleSystemScalingMode.Shape;
                var emit = _burnEmbers.emission;
                emit.enabled = false;
                var shape = _burnEmbers.shape;
                shape.enabled = false;
                var color = _burnEmbers.colorOverLifetime;
                color.enabled = true;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.98f,.38f,.17f), 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.7f, .38f), new GradientAlphaKey(0, 1) });
                color.color = fade;
                var renderer = obj.GetComponent<ParticleSystemRenderer>();
                _emberMaterial = new Material(_scorchMaterial.shader) { name = "Teacher embers", hideFlags = HideFlags.DontSave };
                _emberMaterial.SetFloat("_Particle", 1f);
                renderer.sharedMaterial = _emberMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .06f;
                renderer.lengthScale = 1.8f;
                renderer.maxParticleSize = .032f;
                _burnEmbers.Play();
            }
            int count = movement.sqrMagnitude > .02f ? 5 : 3;
            Vector3 tangent = Vector3.ProjectOnPlane(movement, hit.normal).normalized;
            for (int i = 0; i < count; i++)
            {
                Vector3 jitter = UnityEngine.Random.insideUnitSphere;
                var p = new ParticleSystem.EmitParams
                {
                    position = hit.point + hit.normal * .025f + jitter * .016f,
                    velocity = hit.normal * UnityEngine.Random.Range(.28f, 1.22f) + tangent * .24f + jitter * .57f + Vector3.up * .39f,
                    startSize = UnityEngine.Random.Range(.012f, .025f),
                    startLifetime = UnityEngine.Random.Range(.14f, .44f),
                    startColor = new Color(1f, UnityEngine.Random.Range(.25f,.54f), .091f, .98f)
                };
                _burnEmbers.Emit(p, 1);
            }
        }

        private static Texture2D MakeBurnStrip()
        {
            const int width = 128, height = 48;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true, true)
            {
                name = "Teacher scorch strip", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                float u = x / (width - 1f);
                float v = Mathf.Abs(y / (height - 1f) * 2f - 1f + .085f * (Mathf.PerlinNoise(u * 5.4f, 2.1f) - .5f));
                float grain = Mathf.PerlinNoise(x * .23f + 1f, y * .35f + .3f);
                float flecks = Mathf.PerlinNoise(x * .49f + 8.3f, y * .48f);
                float soot = Mathf.Clamp01((1.02f - v + (grain - .5f) * .31f) * 1.8f);
                float charMask = Mathf.Clamp01((.61f - v + (grain - .5f) * .24f) * 4.7f);
                float core = Mathf.Clamp01((.25f - v + (flecks - .5f) * .135f) * 7f);
                pixels[y * width + x] = new Color32((byte)(soot * 255f), (byte)(core * 255f),
                    (byte)(grain * 255f), (byte)(charMask * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private ParticleSystem _faultSmoke;

        internal void PlayFault(Vector3 point, Collider body)
        {
            if (_disposed || !body) return;
            Vector3 normal = (Vector3.up + UnityEngine.Random.insideUnitSphere).normalized;
            Play(point, normal, body);
        }

        internal void PlaySmoke(GameObject prefab, Vector3 point, bool critical)
        {
            if (!EnsureSmokeEmitter(prefab)) return;
            _faultSmoke.Emit(new ParticleSystem.EmitParams {
                position = point, velocity = Vector3.up * .74f + UnityEngine.Random.insideUnitSphere * .14f,
                startSize = critical ? .44f : .28f, startLifetime = 1.15f,
                startColor = new Color(.32f,.33f,.36f,critical ? .68f : .45f)
            }, 1);
        }

        internal void PlaySteam(GameObject prefab, Vector3 point, Vector3 forward)
        {
            if (!EnsureSmokeEmitter(prefab)) return;
            for (int i = 0; i < 2; i++)
            {
                _faultSmoke.Emit(new ParticleSystem.EmitParams {
                    position = point + UnityEngine.Random.insideUnitSphere * .024f,
                    velocity = forward * UnityEngine.Random.Range(.43f, .9f) + Vector3.up * UnityEngine.Random.Range(.75f, 1.2f),
                    startSize = UnityEngine.Random.Range(.15f,.25f), startLifetime = UnityEngine.Random.Range(.53f,.78f),
                    startColor = new Color(.8f,.86f,.91f,.38f)
                }, 1);
            }
        }

        private bool EnsureSmokeEmitter(GameObject prefab)
        {
            if (_disposed || !prefab) return false;
            if (!_faultSmoke)
            {
                _faultSmoke = Object.Instantiate(prefab.GetComponent<ParticleSystem>(), _root);
                var main = _faultSmoke.main;
                main.stopAction = ParticleSystemStopAction.None;
                _faultSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 96;
                main.loop = true;
                var emission = _faultSmoke.emission;
                emission.enabled = false;
                _faultSmoke.Play(false);
            }
            return true;
        }

        public void Play(RaycastHit hit)
        {
            Play(hit.point, hit.normal, hit.collider);
        }

        internal void PlayGuardContact(RaycastHit hit)
        {
            if (_disposed) return;
            // Keep a bounded set of marks, leaving the rest of the pool for normal impacts.
            int count = 0;
            for (int i = _active.Count - 1; i >= 0; --i)
            {
                if (!_active[i].GuardMark || ++count < 24) continue;
                var oldest = _active[i].Effect;
                oldest.Hide();
                _pool.Enqueue(oldest);
                _active.RemoveAt(i);
                break;
            }
            Play(hit.point, hit.normal, hit.collider, true);
        }

        public void Play(Vector3 point, Vector3 normal, Collider collider)
            => Play(point, normal, collider, false);

        internal void PlayShot(Vector3 point, Vector3 normal, Collider collider, WeaponType weapon,
            bool sensor, int pellets, bool destroyed)
        {
            if (_disposed) return;
            int count = 0;
            for (int i = _active.Count - 1; i >= 0; --i)
            {
                if (!_active[i].PlayerMark || ++count < 32) continue;
                var oldest = _active[i].Effect;
                oldest.Hide();
                _pool.Enqueue(oldest);
                _active.RemoveAt(i);
            }
            Play(point, normal, collider, false, weapon, sensor, pellets, destroyed);
        }

        private void Play(Vector3 point, Vector3 normal, Collider collider, bool guard,
            WeaponType? weapon = null, bool sensor = false, int pellets = 1, bool destroyed = false)
        {
            if (_disposed)
                return;

            EnemyBase target = collider ? collider.GetComponentInParent<EnemyBase>() : null;
            bool robotHit = target != null;
            SurfaceType surface = robotHit ? SurfaceType.Metal : ResolveSurface(collider);
            if (weapon.HasValue && surface == SurfaceType.Default && collider)
                surface = InferSurface(collider);
            if (_sounds && (weapon.HasValue || guard) && (robotHit || Time.time >= _nextDebris))
            {
                _nextDebris = Time.time + .049f;
                AudioClip sound = surface == SurfaceType.Wood ? _sounds.woodHit : _sounds.stoneHit;
                if (weapon == WeaponType.StunGun) sound = _sounds.arcHit;
                else if (destroyed) sound = _sounds.destroyed;
                else if (sensor) sound = _sounds.sensorHit;
                else if (surface == SurfaceType.Metal && _sounds.metalHits?.Length > 0)
                    sound = _sounds.metalHits[++_lastMetal % _sounds.metalHits.Length];
                Sound(point, sound, _sounds.impactVolume * (robotHit ? 1f : .58f));
            }
            HitImpactSurfaceSettings settings = _config.GetSurface(surface);
            if (weapon.HasValue && (!collider || collider.attachedRigidbody || weapon == WeaponType.StunGun ||
                collider.GetComponentInParent<Animator>()))
                settings = new HitImpactSurfaceSettings(settings.Surface, settings.ParticleColor,
                    settings.DecalColor, settings.ParticleSize, false);

            float size = guard ? .19f : _config.DecalSize;
            if (weapon.HasValue)
                size *= (weapon == WeaponType.Shotgun ? .29f : weapon == WeaponType.Usp ? .43f : .52f) *
                    UnityEngine.Random.Range(.87f, 1.15f);
            HitImpactEffect effect = Rent();
            effect.Show(point, normal, settings, size,
                weapon.HasValue ? .0035f : guard ? .006f : _config.SurfaceOffset,
                weapon.HasValue ? .025f : _config.MinDecalScale,
                robotHit, guard, weapon, target, sensor, pellets, destroyed);

            float particleDuration = robotHit || weapon.HasValue ? Mathf.Max(0.55f, _config.ParticleDuration) : _config.ParticleDuration;
            float lifetime = !robotHit && settings.SpawnDecal
                ? Mathf.Max(particleDuration, _config.DecalDuration)
                : particleDuration;

            _active.Add(new ActiveImpact
            {
                Effect = effect,
                PlayerMark = weapon.HasValue && !robotHit && settings.SpawnDecal,
                GuardMark = guard,
                ParticleStopTimer = guard ? .09f : particleDuration,
                Lifetime = lifetime,
                ParticlesStopped = false
            });
        }

        public void Tick(float deltaTime)
        {
            if (_disposed || _active.Count == 0)
                return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveImpact impact = _active[i];

                if (impact.ParticlesStopped == false)
                {
                    impact.ParticleStopTimer -= deltaTime;
                    if (impact.ParticleStopTimer <= 0f)
                    {
                        impact.Effect.StopEmitting();
                        impact.ParticlesStopped = true;
                    }
                }

                if (impact.BurnMark) impact.Effect.FollowBurn();
                if (impact.Heat > 0f)
                {
                    impact.Heat = Mathf.Max(0, impact.Heat - deltaTime / 2.6f);
                    impact.Effect.CoolBurn(1f - impact.Heat);
                }
                impact.Lifetime -= deltaTime;
                if (impact.Lifetime > 0f)
                {
                    _active[i] = impact;
                    continue;
                }

                impact.Effect.Hide();
                _active.RemoveAt(i);
                if (_disposed == false)
                    _pool.Enqueue(impact.Effect);
            }
        }

        public void ClearActive()
        {
            if (_faultSmoke) _faultSmoke.Clear();
            if (_burnEmbers) _burnEmbers.Clear();
            for (int i = 0; i < _active.Count; i++)
            {
                HitImpactEffect effect = _active[i].Effect;
                effect.Hide();
                if (_disposed == false)
                    _pool.Enqueue(effect);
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
            if (_burnStrip) Object.Destroy(_burnStrip);
            if (_scorchMaterial) Object.Destroy(_scorchMaterial);
            if (_emberMaterial) Object.Destroy(_emberMaterial);
            Object.Destroy(_root.gameObject);
        }

        private readonly PlayerAudioConfig _sounds;
        private readonly AudioSource[] _voices = new AudioSource[10];
        private int _voice, _lastMetal;
        private float _nextDebris, _nextGuard;

        internal void GuardReport(Vector3 point)
        {
            if (!_sounds || _disposed || Time.time < _nextGuard) return;
            _nextGuard = Time.time + .077f;
            Sound(point, _sounds.guardShot, _sounds.guardVolume);
        }

        private void Sound(Vector3 p, AudioClip clip, float gain)
        {
            if (!clip) return;
            _voice = (_voice + 1) % _voices.Length;
            var src = _voices[_voice];
            if (!src)
            {
                src = _voices[_voice] = new GameObject("Combat sound").AddComponent<AudioSource>();
                src.transform.SetParent(_root, false);
                src.spatialBlend = .94f;
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 2f;
                src.maxDistance = 32f;
                src.dopplerLevel = 0f;
            }
            src.transform.position = p;
            src.pitch = UnityEngine.Random.Range(.94f, 1.06f);
            src.volume = Mathf.Clamp01(gain);
            src.clip = clip;
            src.Play();
        }

        private readonly Dictionary<Collider, SurfaceType> _surfaceCache = new();

        private SurfaceType InferSurface(Collider collider)
        {
            if (_surfaceCache.TryGetValue(collider, out var type)) return type;
            if (_surfaceCache.Count >= 256) _surfaceCache.Clear();
            var mesh = collider.GetComponentInParent<Renderer>();
            string label = (collider.name + " " + (collider.sharedMaterial ? collider.sharedMaterial.name : "") +
                " " + (mesh && mesh.sharedMaterial ? mesh.sharedMaterial.name : "")).ToLowerInvariant();
            type = label.Contains("metal") || label.Contains("steel") || label.Contains("iron") ||
                   label.Contains("pipe") || label.Contains("металл") || label.Contains("vent") ||
                   label.Contains("barrel") || label.Contains("rail") ? SurfaceType.Metal :
                   label.Contains("wood") || label.Contains("дерев") || label.Contains("plank") ||
                   label.Contains("pallet") ? SurfaceType.Wood : SurfaceType.Concrete;
            _surfaceCache[collider] = type;
            return type;
        }

        private SurfaceType ResolveSurface(Collider collider)
        {
            if (collider == null)
                return SurfaceType.Default;

            SurfaceTag tag = collider.GetComponentInParent<SurfaceTag>();
            if (tag != null)
                return tag.Surface;

            if (_damageables.TryGet(collider, out _))
                return SurfaceType.Flesh;

            return SurfaceType.Default;
        }

        private HitImpactEffect Rent()
        {
            if (_pool.Count > 0)
                return _pool.Dequeue();

            return CreateEffect();
        }

        private HitImpactEffect CreateEffect()
        {
            GameObject instance = Object.Instantiate(_prefab, _root);
            instance.name = "HitImpact";
            return instance.GetComponent<HitImpactEffect>();
        }

        private struct ActiveImpact
        {
            public HitImpactEffect Effect;
            public float ParticleStopTimer;
            public float Lifetime, Heat;
            public bool GuardMark, BurnMark, PlayerMark;
            public Collider BurnSurface;
            public Vector3 BurnLocalPoint;
            public bool ParticlesStopped;
        }
    }
}
