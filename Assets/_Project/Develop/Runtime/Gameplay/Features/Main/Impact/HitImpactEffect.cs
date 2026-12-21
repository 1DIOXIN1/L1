using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using _Project.Develop.Runtime.Configs.Meta.Impact;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Impact
{
    public sealed class HitImpactEffect : MonoBehaviour
    {
        [SerializeField] private ParticleSystem particles;
        [SerializeField] private Transform decalRoot;
        [SerializeField] private ParticleSystem robotParticles;
        [SerializeField] private Renderer[] decalRenderers;

        private MaterialPropertyBlock _decalPropertyBlock;
        private Material _burnMaterial;
        private Material[] _normalDecalMaterials;
        private bool[] _normalDecalEnabled;
        private Transform _burnSurface;
        private Vector3 _burnLocalPosition;
        private Quaternion _burnLocalRotation;

        private ParticleSystem _flash, _sparks, _chips, _smoke;
        private int _dustCount;

        private static void Burst(ParticleSystem system, int count)
        {
            if (!system) return;
            var emission = system.emission;
            if (emission.burstCount == 0) return;
            var burst = emission.GetBurst(0);
            burst.count = count;
            emission.SetBurst(0, burst);
        }

        private static void Style(ParticleSystem system, int count, Color tint, float size, float speed)
        {
            if (!system) return;
            var main = system.main;
            main.startColor = tint;
            main.startSize = new ParticleSystem.MinMaxCurve(size * .58f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .48f, speed);
            Burst(system, count);
        }

        private void ConfigureMetal(EnemyBase target, WeaponType? weapon, bool sensor, int pellets, bool destroyed)
        {
            // Each rental overwrites all four layers, including the neutral profile used by AI faults.
            bool shock = weapon == WeaponType.StunGun;
            float weight = weapon == WeaponType.Usp ? .75f :
                weapon == WeaponType.Shotgun ? Mathf.Min(1.34f, .52f + .12f * pellets) : 1f;
            if (!target && !shock) weight *= .61f;
            if (destroyed) weight *= 1.24f;
            Color spark = target switch
            {
                SawDroneEnemy _ => new Color(1f, .47f, .13f),
                TeacherEnemy _ => new Color(.55f, .87f, 1f),
                ChefEnemy _ => new Color(1f, .62f, .23f),
                _ => new Color(1f, .78f, .37f)
            };
            if (sensor) spark = new Color(1f, .28f, .08f);
            if (shock) spark = new Color(.18f, .8f, 1f);
            Color flash = Color.Lerp(spark, Color.white, sensor || destroyed ? .79f : .38f);
            Style(_flash, 1, flash, weight * (sensor ? .265f : .185f), 0);
            Style(_sparks, Mathf.RoundToInt((shock ? 14 : sensor ? 13 : 8) * weight),
                spark, .117f * Mathf.Sqrt(weight), (shock ? 4.65f : 3.65f) * Mathf.Sqrt(weight));
            Style(_chips, shock ? 0 : Mathf.RoundToInt((destroyed ? 7 : 3) * weight),
                new Color(.235f, .22f, .19f), .028f * weight, 2.25f * weight);
            Style(_smoke, shock ? 1 : destroyed ? 5 : 2, new Color(.36f, .38f, .42f, shock ? .13f : .29f),
                .14f * weight, .48f);
        }

        public void Show(
            Vector3 point,
            Vector3 normal,
            HitImpactSurfaceSettings settings,
            float decalSize,
            float surfaceOffset,
            float minDecalScale,
            bool robotHit = false, bool guard = false,
            WeaponType? weapon = null, EnemyBase target = null, bool sensor = false, int pellets = 1, bool destroyed = false)
        {
            Vector3 safeNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            transform.position = point + safeNormal * surfaceOffset;
            transform.rotation = Quaternion.LookRotation(safeNormal);

            ParticleSystem.MainModule main = particles.main;
            main.startSize = settings.ParticleSize;
            main.startColor = settings.ParticleColor;

            bool useRobot = robotParticles && (robotHit || weapon == WeaponType.StunGun ||
                weapon.HasValue && settings.Surface == SurfaceType.Metal);
            particles.gameObject.SetActive(!useRobot);
            if (robotParticles != null)
                robotParticles.gameObject.SetActive(useRobot);
            bool showDecal = !robotHit && settings.SpawnDecal;
            decalRoot.gameObject.SetActive(showDecal);
            if (showDecal)
            {
                decalRoot.localScale = Vector3.one * Mathf.Max(minDecalScale, decalSize);
                if (weapon.HasValue)
                {
                    transform.Rotate(0, 0, Random.Range(0f, 360f), Space.Self);
                    ApplyDecalColor(Color.Lerp(Color.white, settings.DecalColor, .27f), true);
                }
                else if (guard)
                {
                    transform.Rotate(0, 0, Random.Range(0f, 360f), Space.Self);
                    ApplyDecalColor(new Color(.29f,.22f,.17f,1f), true);
                }
                else ApplyDecalColor(settings.DecalColor);
            }

            gameObject.SetActive(true);
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (robotParticles != null)
                robotParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (useRobot)
            {
                ConfigureMetal(target, weapon, sensor, pellets, destroyed);
                robotParticles.Play(true);
            }
            else
            {
                Burst(particles, weapon == WeaponType.Shotgun ? 4 : weapon.HasValue ? 8 : _dustCount);
                particles.Play(true);
                if (guard) particles.Emit(6);
            }
        }

        internal void ShowMark(RaycastHit hit, float offset, bool scorch)
        {
            transform.SetPositionAndRotation(hit.point + hit.normal * offset,
                Quaternion.LookRotation(hit.normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
            particles.gameObject.SetActive(false);
            if (robotParticles) robotParticles.gameObject.SetActive(false);
            decalRoot.gameObject.SetActive(true);
            decalRoot.localScale = scorch ? Vector3.one * .52f : new Vector3(.38f, .046f, .1f);
            ApplyDecalColor(scorch ? new Color(.09f,.05f,.025f,.72f) : new Color(.18f,.18f,.19f,.86f), true);
            gameObject.SetActive(true);
        }

        internal void ShowBurn(RaycastHit hit, Vector3 from, float offset, Material material, SurfaceType surface)
        {
            Vector3 travel = Vector3.ProjectOnPlane(hit.point - from, hit.normal);
            float length = travel.magnitude;
            Vector3 tangent = length > .001f ? travel / length
                : Vector3.Cross(hit.normal, Mathf.Abs(hit.normal.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            transform.SetPositionAndRotation(hit.point - travel * .5f + hit.normal * offset,
                Quaternion.LookRotation(hit.normal, Vector3.Cross(hit.normal, tangent)));
            _burnSurface = hit.collider.transform;
            _burnLocalPosition = _burnSurface.InverseTransformPoint(transform.position);
            _burnLocalRotation = Quaternion.Inverse(_burnSurface.rotation) * transform.rotation;
            particles.gameObject.SetActive(false);
            if (robotParticles) robotParticles.gameObject.SetActive(false);
            decalRoot.gameObject.SetActive(true);
            decalRoot.localScale = new Vector3(length + .062f, .145f, 1f);
            _burnMaterial = material;
            Renderer front = decalRenderers[0];
            front.sharedMaterial = material;
            for (int i = 0; i < decalRenderers.Length; i++) decalRenderers[i].enabled = i == 0;
            _decalPropertyBlock.Clear();
            _decalPropertyBlock.SetFloat("_SurfaceKind", (float)surface);
            _decalPropertyBlock.SetFloat("_EdgeFade", .062f / (length + .062f));
            _decalPropertyBlock.SetFloat("_Heat", 1f);
            front.SetPropertyBlock(_decalPropertyBlock);
            gameObject.SetActive(true);
        }

        internal void FollowBurn()
        {
            if (_burnSurface) transform.SetPositionAndRotation(_burnSurface.TransformPoint(_burnLocalPosition),
                _burnSurface.rotation * _burnLocalRotation);
        }

        internal void CoolBurn(float age)
        {
            if (!_burnMaterial) return;
            Renderer front = decalRenderers[0];
            front.GetPropertyBlock(_decalPropertyBlock);
            _decalPropertyBlock.SetFloat("_Heat", 1f - Mathf.Clamp01(age));
            front.SetPropertyBlock(_decalPropertyBlock);
        }

        public void StopEmitting()
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (robotParticles != null)
                robotParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        public void Hide()
        {
            if (_burnMaterial)
            {
                _burnMaterial = null;
                _burnSurface = null;
                for (int i = 0; i < decalRenderers.Length; i++)
                {
                    var renderer = decalRenderers[i];
                    renderer.sharedMaterial = _normalDecalMaterials[i];
                    renderer.enabled = _normalDecalEnabled[i];
                    renderer.SetPropertyBlock(null);
                }
            }
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (robotParticles != null)
                robotParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
        }

        private void Awake()
        {
            _dustCount = particles.emission.burstCount > 0 ? Mathf.RoundToInt(particles.emission.GetBurst(0).count.constantMax) : 0;
            if (robotParticles)
            {
                foreach (var layer in robotParticles.GetComponentsInChildren<ParticleSystem>(true))
                {
                    switch (layer.name)
                    {
                        case "Flash": _flash = layer; break;
                        case "Sparks": _sparks = layer; break;
                        case "MetalChips": _chips = layer; break;
                        case "Smoke": _smoke = layer; break;
                    }
                }
            }
            _decalPropertyBlock = new MaterialPropertyBlock();
            _normalDecalMaterials = new Material[decalRenderers.Length];
            _normalDecalEnabled = new bool[decalRenderers.Length];
            for (int i = 0; i < decalRenderers.Length; i++)
            {
                _normalDecalMaterials[i] = decalRenderers[i].sharedMaterial;
                _normalDecalEnabled[i] = decalRenderers[i].enabled;
            }
            gameObject.SetActive(false);
        }

        private void ApplyDecalColor(Color color, bool direct = false)
        {
            float opacity = color.a;
            if (!direct) color = Color.Lerp(Color.white, color, 0.15f);
            color.a = opacity;
            for (int i = 0; i < decalRenderers.Length; i++)
            {
                Renderer renderer = decalRenderers[i];
                renderer.GetPropertyBlock(_decalPropertyBlock);
                _decalPropertyBlock.SetColor("_Color", color);
                _decalPropertyBlock.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(_decalPropertyBlock);
            }
        }
    }
}
