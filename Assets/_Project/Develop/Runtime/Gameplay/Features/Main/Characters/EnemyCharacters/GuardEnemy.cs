using _Project.Develop.Runtime.Configs.Meta.Enemy.AttackBehaviors;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Core;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters
{
    public class GuardEnemy : EnemyBase
    {
        protected override EnemyType Type => EnemyType.Guard;

        [SerializeField, Range(0, 75)] private float elevationLimit = 48f;
        [SerializeField, Min(1)] private float trackingSpeed = 155f;

        [Header("Guard FX")]
        [SerializeField, Range(.15f, 1f)] private float pulseSize = .43f;
        [SerializeField, Range(.015f, .065f)] private float streakWidth = .038f;

        private Gun _left, _right;
        private CharacterController _target;
        private RangedBurstBehaviorConfig _attack;
        private HitImpactService _impacts;
        [SerializeField, Range(15, 40)] private int tracerRate = 24;
        private int _pulse, _pulseCount, _hitCredit;
        private float _next, _interval;
        private int _damageBudget, _damageDealt, _focusedCount;
        private Vector3 _trackingPoint;
        private bool _hasTrackingPoint;

        private void Awake()
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "VFX_Minigun_L") _left = new Gun(child);
                if (child.name == "VFX_Minigun_R") _right = new Gun(child);
            }
        }

        internal bool HasPair => _left != null && _right != null;
        internal void CancelVolley()
        {
            if (_attack == null) return;
            Sounds?.EndAttack();
            _attack = null;
            _left.SetStream(false);
            _right.SetStream(false);
        }

        internal void StartVolley(RangedBurstBehaviorConfig config, HitImpactService impacts)
        {
            if (!HasPair || !IsAlive || IsGameplaySuspended) return;
            Sounds?.Engage();
            _attack = config;
            _impacts = impacts;
            _damageBudget = config.Damage;
            _damageDealt = 0;
            _hasTrackingPoint = false;
            _next = 0f;
            // Guard_Attack fires from 1.75 to 3.50 in the five second clip.
            _pulse = 0;
            _pulseCount = Mathf.Max(1, Mathf.RoundToInt(tracerRate * 1.75f));
            _focusedCount = Mathf.Max(1, _pulseCount - Mathf.RoundToInt(.24f * tracerRate));
            _hitCredit = _focusedCount / 2;
            _interval = 1.75f / (_pulseCount * Mathf.Max(.1f, Animator.speed));
            _left.SetStream(false);
            _right.SetStream(false);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!HasPair || Context == null || !IsAlive || !Context.Player || IsGameplaySuspended)
            {
                CancelVolley();
                return;
            }
            if (Time.deltaTime <= 0f) return;
            bool tracking = StateMachine.CurrentStateId == EnemyStateId.Infiltration &&
                            !Context.IsSearchingLastKnown && !Context.IsAlarmResponder;
            if (!tracking && _attack == null) return;
            if (!_target) _target = Context.Player.GetComponent<CharacterController>();
            Vector3 point = _target ? _target.bounds.center : Context.Player.position + Vector3.up;
            if (_attack != null)
            {
                if (!_hasTrackingPoint) _trackingPoint = point;
                _hasTrackingPoint = true;
                _trackingPoint = Vector3.Lerp(_trackingPoint, point, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
            float step = trackingSpeed * Time.deltaTime;
            _left.Track(point, transform, elevationLimit, step);
            _right.Track(point, transform, elevationLimit, step);
            if (_attack == null) return;
            if (!AnimatorPresenter.IsPlayingAttack())
            {
                CancelVolley();
                return;
            }
            _next -= Time.deltaTime;
            if (_next > 0f) return;
            // Alternate barrels. Only real contacts contribute to the integer health budget.
            int due = Mathf.Min(_pulseCount - _pulse, 1 + Mathf.FloorToInt(-_next / _interval));
            _next += due * _interval;
            for (int i = 0; i < due; i++, _pulse++)
            {
                Trace((_pulse & 1) == 0 ? _left : _right, point);
                if (_attack == null) return;
            }
            if (_pulse >= _pulseCount) CancelVolley();
        }

        private readonly RaycastHit[] _sightHits = new RaycastHit[12];

        private bool ClearPath(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            float distance = delta.magnitude;
            if (distance < .001f) return true;
            int n = gameObject.scene.GetPhysicsScene().Raycast(start, delta / distance,
                _sightHits, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (n == _sightHits.Length) return false;
            for (int i = 0; i < n; i++)
            {
                Transform part = _sightHits[i].collider.transform;
                if (!part.IsChildOf(transform) && !part.IsChildOf(Context.Player)) return false;
            }
            return true;
        }

        private void Trace(Gun gun, Vector3 target)
        {
            Vector3 start = gun.Muzzle.position;
            Vector3 center = transform.position + transform.up * Vector3.Dot(start - transform.position, transform.up);
            // A protruding barrel must not shoot from inside or beyond cover.
            if (!ClearPath(center, start) || !ClearPath(center, target) || !ClearPath(start, target))
            {
                gun.SetStream(false);
                return;
            }
            Vector3 aim = _trackingPoint;
            int lead = _pulseCount - _focusedCount;
            if (_pulse < lead)
            {
                // Short warning sweep across the floor in front of the player.
                float u = (float)_pulse / lead;
                Vector3 ground = target - Vector3.up * (_target ? _target.bounds.extents.y : .9f);
                aim = Vector3.Lerp(ground, new Vector3(start.x, ground.y, start.z), .35f * (1f - u));
                aim += transform.right * (gun == _left ? -.46f : .46f) * (1f - u);
                aim.y -= .06f;
            }
            else
            {
                float radius = Mathf.Min(.22f, Vector3.Distance(start, target) * .014f);
                aim += (transform.right * Mathf.Sin(_pulse * 2.4f) + Vector3.up * Mathf.Cos(_pulse * 1.7f)) * radius;
            }
            Vector3 direction = (aim - start).normalized;
            if (Vector3.Dot(direction, transform.forward) < .35f || Vector3.Dot(direction, gun.Muzzle.forward) < .82f)
            {
                gun.SetStream(false);
                return;
            }
            if (Random.value > _attack.Accuracy)
                direction = (direction + transform.right * (Random.value < .5f ? -.4f : .4f)).normalized;

            gun.SetStream(true);
            gun.Emit(pulseSize);
            float travel = Mathf.Max(35f, _attack.MaxAttackDistance * 2f);
            _impacts?.GuardReport(start);
            if (Tracers != null)
                Tracers.PlayGuard(start, start + direction * travel, streakWidth, this);
            else if (gameObject.scene.GetPhysicsScene().Raycast(start, direction, out RaycastHit hit,
                travel, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                ResolveContact(hit);
        }

        internal void ResolveContact(RaycastHit hit)
        {
            if (!hit.collider || hit.collider.transform.IsChildOf(transform)) return;
            if (hit.collider == _target || (Context.Player && hit.collider.transform.IsChildOf(Context.Player)))
            {
                _hitCredit += _damageBudget;
                int amount = Mathf.Min(_hitCredit / _focusedCount, _damageBudget - _damageDealt);
                _hitCredit %= _focusedCount;
                if (amount > 0 && DamageUtility.TryApplyDamage(hit.collider, amount, this))
                    _damageDealt += amount;
                return;
            }
            _impacts?.PlayGuardContact(hit);
        }

        private sealed class Gun
        {
            internal readonly Transform Muzzle;
            private readonly Transform _joint;
            private readonly ParticleSystem _flash, _smoke;
            private float _pitch, _yaw;

            internal Gun(Transform muzzle)
            {
                Muzzle = muzzle;
                _joint = muzzle.parent.parent;
                foreach (ParticleSystem ps in muzzle.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var emission = ps.emission;
                    emission.enabled = false;
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    switch (ps.name)
                    {
                        case "MuzzleFlash":
                            _flash = ps;
                            PinFlashToMuzzle(ps);
                            break;
                        case "Smoke":
                            _smoke = ps;
                            break;
                        case "Sparks":
                        case "Tracers":
                            // Both legacy systems drew billboards with a star texture in world space.
                            // Contacts and streaks are already rendered by the actual tracer service.
                            var draw = ps.GetComponent<ParticleSystemRenderer>();
                            if (draw) draw.enabled = false;
                            break;

                    }
                }
            }

            private static void PinFlashToMuzzle(ParticleSystem ps)
            {
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startSpeed = 0f;
                main.gravityModifier = 0f;
                var shape = ps.shape;
                shape.enabled = false;
                var noise = ps.noise;
                noise.enabled = false;
                var velocity = ps.velocityOverLifetime;
                velocity.enabled = false;
                var force = ps.forceOverLifetime;
                force.enabled = false;
            }

            // Only smoke streams. The flash is emitted once per actual approved shot.
            private bool _streaming;
            internal void SetStream(bool active)
            {
                if (_streaming == active) return;
                _streaming = active;
                SetEmission(_smoke, active);
                if (!active && _flash) _flash.Clear(false);
            }

            private static void SetEmission(ParticleSystem ps, bool active)
            {
                if (!ps) return;
                var emission = ps.emission;
                emission.enabled = active;
                if (active && !ps.isPlaying) ps.Play(false);
            }

            internal void Track(Vector3 target, Transform body, float limit, float step)
            {
                // Animator writes Weapon_L/R every frame. Preserve its roll and Barrel spin.
                Vector3 axis = Muzzle.position - Muzzle.parent.position;
                if (axis.sqrMagnitude < .0001f) return;
                Vector3 offset = Muzzle.position - _joint.position;
                Vector3 lateral = Vector3.ProjectOnPlane(offset, axis);
                Vector3 dir = body.InverseTransformDirection(target - _joint.position - lateral).normalized;
                _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.y,-1,1)) * Mathf.Rad2Deg,-limit,limit),step);
                _yaw = Mathf.MoveTowards(_yaw, Mathf.Clamp(Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,-32f,32f),step);
                Vector3 forward = body.rotation * Quaternion.Euler(_pitch,_yaw,0f) * Vector3.forward;
                _joint.rotation = Quaternion.FromToRotation(axis, forward) * _joint.rotation;
            }

            internal void Emit(float flashSize)
            {
                if (_flash)
                {
                    if (!_flash.isPlaying) _flash.Play(false);
                    float scale = flashSize * Random.Range(.74f, 1.17f);
                    var burst = new ParticleSystem.EmitParams {
                        startSize = scale, startLifetime = .068f,
                        startColor = new Color32(255, 133, 43, 135),
                        rotation = Random.Range(0f, 360f), position = Vector3.zero,
                        velocity = Vector3.zero, applyShapeToPosition = false
                    };
                    _flash.Emit(burst, 1);
                    burst.startSize = scale * .68f;
                    burst.startLifetime = .038f;
                    burst.startColor = new Color32(255, 234, 173, 255);
                    burst.rotation += 47f;
                    _flash.Emit(burst, 2);
                }
            }
        }
    }
}
