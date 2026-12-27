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
        private Transform _optic, _head;
        private CharacterController _player;
        private LineRenderer[] _lines;
        private Vector3[][] _shape, _points;
        private HitImpactService _effects;
        private Vector3 _aim, _direction, _lastMark, _lastNormal;
        private float _headWeight;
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
            for (var joint = _optic.parent; joint; joint = joint.parent)
                if (joint.name == "Head") { _head = joint; break; }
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
            _direction = AimDirection(_aim);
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
            Sounds?.Engage();
            Firing = true;
        }

        private void OnDisable()
        {
            _headWeight = 0f;
            StopBeam();
        }

        // The lens sits above the neck pivot. Compensate for that offset so
        // pitching the entire head keeps the sight line on the tracked point.
        private Vector3 AimDirection(Vector3 point)
        {
            if (!_head) return (point - _optic.position).normalized;
            Vector3 delta = point - _head.position;
            float distance = delta.magnitude;
            if (distance < .001f) return _optic.forward;
            Vector3 offset = Quaternion.Inverse(_optic.rotation) * (_optic.position - _head.position);
            float elevation = Mathf.Asin(Mathf.Clamp(delta.y / distance, -1f, 1f))
                            - Mathf.Asin(Mathf.Clamp(offset.y / distance, -1f, 1f));
            elevation = Mathf.Clamp(elevation, -1.39626f, 1.39626f);
            delta.y = 0f;
            Vector3 flat = delta.sqrMagnitude > .000001f ? delta.normalized : transform.forward;
            return flat * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
        }

        private void PoseHead(Vector3 direction, float weight)
        {
            if (!_head || weight <= 0f || direction.sqrMagnitude < .5f) return;
            var correction = Quaternion.LookRotation(direction, transform.up) * Quaternion.Inverse(_optic.rotation);
            _head.rotation = Quaternion.Slerp(Quaternion.identity, correction, weight) * _head.rotation;
        }

        internal void StopBeam()
        {
            if (Firing)
            {
                Sounds?.EndAttack();
                if (Animator) Animator.speed = _savedAnimatorSpeed;
                _aimHistory.Clear();
            }
            Firing = false;
            if (_lines != null)
                foreach (var line in _lines) if (line) line.enabled = false;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!_optic || Context == null || !IsAlive || IsGameplaySuspended || !Context.Player)
            {
                _headWeight = 0f;
                if (Firing) StopBeam();
                return;
            }
            if (!Firing)
            {
                var pose = Animator.GetCurrentAnimatorStateInfo(0);
                bool charging = pose.IsName("Attack") && pose.normalizedTime < FireTime;
                _headWeight = Mathf.MoveTowards(_headWeight, charging ? 1f : 0f, Time.deltaTime * 4f);
                if (charging) _direction = AimDirection(AimPoint);
                PoseHead(_direction, Mathf.SmoothStep(0f, 1f, _headWeight));
                return;
            }
            var state = Animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName("Attack"))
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
            Vector3 desired = AimDirection(_aim);
            if (desired.sqrMagnitude < .5f || _direction.sqrMagnitude < .5f) { StopBeam(); return; }
            _direction = Vector3.RotateTowards(_direction, desired, AimTurnSpeed * Mathf.Deg2Rad * dt, 0f);
            Vector3 turn = _direction;
            turn.y = 0f;
            RotateTowards(turn, dt);
            _headWeight = 1f;
            PoseHead(_direction, 1f);
            origin = _optic.position;
            Vector3 dir = _head ? _optic.forward : _direction;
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
