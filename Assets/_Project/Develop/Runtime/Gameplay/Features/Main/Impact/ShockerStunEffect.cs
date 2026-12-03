using System;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Impact
{
    public sealed class ShockerStunEffect : MonoBehaviour
    {
        [Serializable]
        public struct SurfacePoint
        {
            public Vector3 position;
            public Vector3 normal;
        }

        [SerializeField] private MeshFilter[] arcCores;
        [SerializeField] private MeshFilter[] arcHalos;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ParticleSystem embers;
        [SerializeField] private ParticleSystem contacts;
        [SerializeField] private ParticleSystem corona;
        [SerializeField] private Light contactLight;
        private float _lightUntil;

        private sealed class Arc
        {
            public Mesh core;
            public Mesh halo;
            public MeshRenderer coreRenderer;
            public MeshRenderer haloRenderer;
            public float ends;
            public float duration;
        }

        private Arc[] _arcs;
        private SurfacePoint[] _points;
        private float _until;
        private float _nextStrike;
        private int _slot;
        private MaterialPropertyBlock _properties;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public void PlayFor(float duration, SurfacePoint[] points)
        {
            if (_properties == null)
                _properties = new MaterialPropertyBlock();
            _points = points;
            foreach (ParticleSystem system in new[] { sparks, embers, contacts, corona })
                system.Play();
            _until = Mathf.Max(_until, Time.time + duration);
            if (_arcs == null)
            {
                _arcs = new Arc[arcCores.Length];
                for (int i = 0; i < _arcs.Length; i++)
                {
                    var arc = new Arc
                    {
                        core = new Mesh { name = "Stun core" },
                        halo = new Mesh { name = "Stun corona" },
                        coreRenderer = arcCores[i].GetComponent<MeshRenderer>(),
                        haloRenderer = arcHalos[i].GetComponent<MeshRenderer>()
                    };
                    arc.core.MarkDynamic();
                    arc.halo.MarkDynamic();
                    arcCores[i].sharedMesh = arc.core;
                    arcHalos[i].sharedMesh = arc.halo;
                    _arcs[i] = arc;
                }
            }
            enabled = true;
            _nextStrike = Time.time;
            // Fill the body immediately, then replace individual discharges at different times.
            for (int i = 0; i < _arcs.Length; i++)
                Strike();
        }

        private void Update()
        {
            float remaining = _until - Time.time;
            if (remaining <= 0f)
            {
                StopImmediate();
                return;
            }

            float fade = Mathf.SmoothStep(0f, 1f, remaining / 0.45f);
            if (Time.time >= _nextStrike)
            {
                _nextStrike = Time.time + UnityEngine.Random.Range(0.018f, 0.027f);
                Strike();
            }

            contactLight.intensity = Mathf.Clamp01((_lightUntil - Time.time) / 0.065f) * 1.4f * fade;
            foreach (Arc arc in _arcs)
            {
                float life = Mathf.Clamp01((arc.ends - Time.time) / arc.duration);
                float pulse = Mathf.Sqrt(life) * (0.72f + 0.28f * Mathf.Sin(Time.time * 89f + arc.ends * 17f));
                Tint(arc.coreRenderer, new Color(8f, 6f, 2.4f) * (pulse * fade));
                Tint(arc.haloRenderer, new Color(1.7f, 0.65f, 0.025f) * (pulse * fade));
            }
        }

        private void Tint(MeshRenderer renderer, Color color)
        {
            color.a = 1f;
            _properties.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(_properties);
        }

        private void Strike()
        {
            int start = (UnityEngine.Random.Range(0, _points.Length)) % _points.Length;
            SurfacePoint a = _points[start];
            int end = start;
            float best = float.NegativeInfinity;
            for (int i = 0; i < _points.Length; i++)
            {
                float distance = Vector3.Distance(a.position, _points[i].position);
                if (i == start || Vector3.Dot(a.normal, _points[i].normal) < -0.15f)
                    continue;
                float score = -Mathf.Abs(distance - 0.34f) + UnityEngine.Random.value * 0.12f;
                if (score > best)
                {
                    best = score;
                    end = i;
                }
            }

            SurfacePoint b = _points[end];
            var path = new Vector3[11];
            Vector3 direction = (b.position - a.position).normalized;
            Vector3 side = Vector3.Cross(direction, a.normal).normalized;
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / (float)(path.Length - 1);
                Vector3 normal = Vector3.Lerp(a.normal, b.normal, t).normalized;
                float envelope = Mathf.Sin(t * Mathf.PI);
                path[i] = Vector3.Lerp(a.position, b.position, t)
                    + normal * (0.028f + envelope * 0.045f)
                    + side * (UnityEngine.Random.Range(-0.035f, 0.035f) * envelope);
            }

            Vector3 n = Vector3.Lerp(a.normal, b.normal, 0.5f).normalized;
            var branch = new Vector3[5];
            for (int i = 0; i < branch.Length; i++)
                branch[i] = path[5] + (side * 0.11f + n * 0.035f) * (i / 4f)
                    + direction * UnityEngine.Random.Range(-0.023f, 0.023f);
            Arc arc = _arcs[_slot];
            _slot = (_slot + 1) % _arcs.Length;
            BuildTubes(arc.core, path, branch, 0.006f);
            BuildTubes(arc.halo, path, branch, 0.016f);
            arc.duration = UnityEngine.Random.Range(0.32f, 0.48f);
            arc.ends = Time.time + arc.duration;

            float fade = Mathf.Clamp01((_until - Time.time) / 0.45f);
            contactLight.transform.localPosition = path[0] + a.normal * 0.06f;
            _lightUntil = Time.time + 0.065f;
            Emit(contacts, path[0], a.normal, 1, fade);
            Emit(corona, path[8], b.normal, 1, fade);
            Emit(sparks, path[0], a.normal, UnityEngine.Random.Range(2, 5), fade);
            Emit(embers, path[8], b.normal, 2, fade);
        }

        private static void BuildTubes(Mesh mesh, Vector3[] path, Vector3[] branch, float radius)
        {
            const int sides = 5;
            var vertices = new Vector3[(path.Length + branch.Length) * sides];
            var triangles = new int[(path.Length + branch.Length - 2) * sides * 6];
            int ringOffset = 0;
            int index = 0;
            foreach (Vector3[] points in new[] { path, branch })
            {
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 tangent = points[Mathf.Min(i + 1, points.Length - 1)] - points[Mathf.Max(0, i - 1)];
                    Vector3 axis = Vector3.Cross(tangent.normalized, Vector3.up).normalized;
                    if (axis.sqrMagnitude < 0.01f)
                        axis = Vector3.right;
                    Vector3 second = Vector3.Cross(tangent.normalized, axis).normalized;
                    float taper = points == branch ? Mathf.Lerp(0.8f, 0.15f, i / (float)(points.Length - 1)) : 1f;
                    for (int j = 0; j < sides; j++)
                    {
                        float angle = j * Mathf.PI * 2f / sides;
                        vertices[(ringOffset + i) * sides + j] = points[i] + radius * taper
                            * (axis * Mathf.Cos(angle) + second * Mathf.Sin(angle));
                        if (i == points.Length - 1)
                            continue;
                        int v = (ringOffset + i) * sides + j;
                        int next = (ringOffset + i) * sides + (j + 1) % sides;
                        triangles[index++] = v;
                        triangles[index++] = next;
                        triangles[index++] = v + sides;
                        triangles[index++] = next;
                        triangles[index++] = next + sides;
                        triangles[index++] = v + sides;
                    }
                }
                ringOffset += points.Length;
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        private void Emit(ParticleSystem system, Vector3 position, Vector3 normal, int count, float fade)
        {
            for (int i = 0; i < count; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = system == contacts || system == corona ? Vector3.zero :
                        (normal + UnityEngine.Random.insideUnitSphere * 0.65f) * UnityEngine.Random.Range(0.3f, 1.5f),
                    startColor = system.main.startColor.color * fade
                };
                system.Emit(emit, 1);
            }
        }

        public void StopImmediate()
        {
            _until = 0f;
            contactLight.intensity = 0f;
            if (_arcs != null)
                foreach (Arc arc in _arcs)
                {
                    arc.core.Clear();
                    arc.halo.Clear();
                }
            foreach (ParticleSystem system in new[] { sparks, embers, contacts, corona })
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            enabled = false;
        }

        private void OnDestroy()
        {
            if (_arcs == null)
                return;
            foreach (Arc arc in _arcs)
            {
                Destroy(arc.core);
                Destroy(arc.halo);
            }
        }
    }
}

