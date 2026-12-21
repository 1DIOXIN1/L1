using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters
{
    public class TeacherEnemy : EnemyBase
    {
        protected override EnemyType Type => EnemyType.Teacher;
        internal const float FireTime = .45f;
        private const float BeamDuration = 5f;
        private const float AimDelay = .30f;
        private const float LostSightGrace = 1.05f;
        private const float AimTurnSpeed = 54f;
        private readonly Queue<AimSample> _aimHistory = new Queue<AimSample>(24);
        private readonly RaycastHit[] _beamHits = new RaycastHit[32];
        private Transform _optic;
        private CharacterController _player;
        private LineRenderer[] _lines;
        private Vector3[][] _shape, _points;
        private HitImpactService _effects;
        private Vector3 _aim, _direction, _lastMark, _lastNormal;
        private Quaternion _opticRest;
        private float _elapsed, _lostSight, _nextAimSample, _savedAnimatorSpeed, _nextMark;
        private Collider _surface;
        private float _nextSpark;
        private int _damage, _ticks;
        internal bool Firing { get; private set; }

        internal Vector3 AimPoint
        {
            get
            {
                if (!_player) _player = Context.Player.GetComponent<CharacterController>();
                return _player ? _player.bounds.center : Context.Player.position + Vector3.up;
            }
        }

        private void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "VFX_OpticBeam") { _optic = t; break; }
            if (!_optic) return;
            _lines = _optic.GetComponentsInChildren<LineRenderer>(true);
            _shape = new Vector3[_lines.Length][];
            _points = new Vector3[_lines.Length][];
            for (int i = 0; i < _lines.Length; i++)
            {
                var line = _lines[i];
                line.enabled = false;
                var shape = _shape[i] = new Vector3[line.positionCount];
                _points[i] = new Vector3[shape.Length];
                line.GetPositions(shape);
                float length = Mathf.Max(.001f, shape[shape.Length - 1].z);
                for (int j = 0; j < shape.Length; j++)
                {
                    float u = shape[j].z / length;
                    float taper = Mathf.Clamp01(12f * Mathf.Min(u, 1f-u));
                    shape[j] = new Vector3(shape[j].x*taper, shape[j].y*taper, u);
                }
            }
        }

        internal void StartBeam(int damage, HitImpactService effects)
        {
            if (!_optic || !Context.Player || Firing) return;
            _aim = AimPoint;
            _direction = (_aim - _optic.position).normalized;
            _opticRest = _optic.localRotation;
            _elapsed = _lostSight = _nextAimSample = _nextMark = 0f;
            _aimHistory.Clear();
            _savedAnimatorSpeed = Animator.speed;
            var state = Animator.GetCurrentAnimatorStateInfo(0);
            // Stretch only the active portion of the existing authored attack clip.
            float liveSeconds = state.length * (.80f - FireTime);
            Animator.speed = _savedAnimatorSpeed * Mathf.Clamp(liveSeconds / BeamDuration, .05f, 1f);
            _effects = effects;
            _damage = damage;
            _ticks = 0;
            _surface = null;
            _nextSpark = 0;
            Firing = true;
        }

        private void OnDisable() => StopBeam();

        internal void StopBeam()
        {
            if (Firing)
            {
                if (Animator) Animator.speed = _savedAnimatorSpeed;
                if (_optic) _optic.localRotation = _opticRest;
                _aimHistory.Clear();
            }
            Firing = false;
            if (_lines != null)
                foreach (var line in _lines) if (line) line.enabled = false;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!Firing) return;
            var state = Animator.GetCurrentAnimatorStateInfo(0);
            if (!IsAlive || IsGameplaySuspended || !Context.Player || !state.IsName("Attack"))
            {
                StopBeam();
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _elapsed += dt;
            Vector3 origin = _optic.position;
            Vector3 target = AimPoint;
            Vector3 toPlayer = target - origin;
            float targetDistance = toPlayer.magnitude;
            bool visible = targetDistance > .01f &&
                (!Trace(origin, toPlayer / targetDistance, targetDistance, out RaycastHit sightHit) ||
                 sightHit.collider.transform.IsChildOf(Context.Player));
            if (visible)
            {
                _lostSight = 0f;
                if (_elapsed >= _nextAimSample)
                {
                    _aimHistory.Enqueue(new AimSample { At = _elapsed + AimDelay, Point = target });
                    _nextAimSample = _elapsed + .05f;
                }
            }
            else
            {
                _lostSight += dt;
            }
            if (_lostSight >= LostSightGrace)
            {
                StopBeam();
                return;
            }

            while (_aimHistory.Count > 0 && _aimHistory.Peek().At <= _elapsed)
                _aim = _aimHistory.Dequeue().Point;
            Vector3 desired = (_aim - origin).normalized;
            if (desired.sqrMagnitude < .5f || _direction.sqrMagnitude < .5f) { StopBeam(); return; }
            _direction = Vector3.RotateTowards(_direction, desired, AimTurnSpeed * Mathf.Deg2Rad * dt, 0f);
            Vector3 turn = _direction;
            turn.y = 0f;
            RotateTowards(turn, dt);
            Vector3 dir = _direction;
            origin = _optic.position;
            _optic.rotation = Quaternion.LookRotation(dir);
            bool contact = Trace(origin, dir, Mathf.Infinity, out RaycastHit hit);
            float distance = contact ? hit.distance : 3000f;
            for (int i = 0; i < _lines.Length; i++)
            {
                var line = _lines[i];
                var vertices = _points[i];
                Vector3 end = line.transform.InverseTransformPoint(origin + dir * distance);
                Vector3 start = line.transform.InverseTransformPoint(origin);
                for (int j = 0; j < vertices.Length; j++)
                {
                    Vector3 v = _shape[i][j];
                    vertices[j] = Vector3.LerpUnclamped(start, end, v.z) + new Vector3(v.x,v.y,0);
                }
                line.SetPositions(vertices);
                line.enabled = true;
            }

            // Consume missed ticks too, so re-entering the beam never deals banked damage.
            float progress = Mathf.Clamp01(_elapsed / BeamDuration);
            int due = Mathf.Min(_damage, 1 + Mathf.FloorToInt(progress * _damage));
            int amount = due - _ticks;
            _ticks = due;
            if (contact && hit.collider.transform.IsChildOf(Context.Player))
            {
                _surface = null;
                if (amount > 0) DamageUtility.TryApplyDamage(hit.collider, amount, this);
            }
            else if (contact && _effects != null)
            {
                MarkContact(hit, dir);
            }
            else _surface = null;

            if (_elapsed >= BeamDuration) StopBeam();
        }

        private bool Trace(Vector3 origin, Vector3 direction, float distance, out RaycastHit best)
        {
            int count = gameObject.scene.GetPhysicsScene().Raycast(origin, direction, _beamHits,
                distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            best = default;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = _beamHits[i];
                if (!hit.collider || hit.distance >= closest || hit.collider.transform.IsChildOf(transform)) continue;
                best = hit;
                closest = hit.distance;
            }
            return best.collider != null;
        }

        private void MarkContact(RaycastHit hit, Vector3 beamDirection)
        {
            Vector3 step = hit.point - _lastMark;
            bool newSurface = hit.collider != _surface || Vector3.Dot(hit.normal, _lastNormal) < .96f;
            if (newSurface || (_elapsed >= _nextMark && step.sqrMagnitude >= .0064f))
            {
                bool continuous = !newSurface && step.sqrMagnitude <= .64f;
                Vector3 start = continuous ? _lastMark : hit.point - Vector3.ProjectOnPlane(beamDirection, hit.normal).normalized * .085f;
                _effects.Burn(hit, start);
                _surface = hit.collider;
                _lastMark = hit.point;
                _lastNormal = hit.normal;
                _nextMark = _elapsed + .025f;
            }
            if (_elapsed >= _nextSpark)
            {
                _nextSpark = _elapsed + .13f;
                _effects.RefreshBurnContact(hit);
                _effects.EmitBurnEmbers(hit, newSurface ? Vector3.zero : step);
                if (Mathf.FloorToInt(_elapsed / .13f) % 3 == 0)
                    _effects.PlaySmoke(Context.Config.DeathSmokePrefab, hit.point + hit.normal * .045f, false);
            }
        }

        private struct AimSample
        {
            public float At;
            public Vector3 Point;
        }
    }
}
