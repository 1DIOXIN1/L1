using System;
using System.Collections;
using System.Collections.Generic;
using _Project.Develop.Runtime.Configs.Meta.Enemy;
using _Project.Develop.Runtime.Configs.Meta.Enemy.AttackBehaviors;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.AttackBehaviors;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Core;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Detection;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Presentation;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;
using UnityEngine;
using UnityEngine.AI;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters
{
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class EnemyBase : Character
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Transform attackOrigin;
        [SerializeField] private Transform deathSmokeOrigin;
        [SerializeField] private Renderer[] deathFadeRenderers;
        [SerializeField] private ShockerStunEffect shockerStunVfx;
        [SerializeField] private ShockerStunEffect.SurfacePoint[] shockerStunPoints;

        // Bone-mounted hit zones are independent of navigation and scene collision.
        [Serializable]
        private struct ShotVolume
        {
            public Transform bone;
            public Vector3 center;
            public Quaternion orientation;
            public Vector3 halfSize;
            public bool round;
            public bool sensor;
        }

        [SerializeField] private ShotVolume[] shotVolumes;
        internal bool HasShotVolumes => shotVolumes != null && shotVolumes.Length > 0;
        internal Collider ShotCollider => _damageCollider;

        internal bool TraceBody(Ray ray, ref float nearest, out Vector3 normal, out bool sensor)
        {
            normal = Vector3.zero;
            sensor = false;
            if (!HasShotVolumes || !_damageCollider || !_damageCollider.enabled || IsDead || !isActiveAndEnabled)
                return false;

            Vector3 center = _damageCollider.bounds.center;
            float along = Mathf.Clamp(Vector3.Dot(center - ray.origin, ray.direction), 0f, nearest);
            float scale = Mathf.Abs(transform.lossyScale.x);
            if ((center - ray.GetPoint(along)).sqrMagnitude > 9f * scale * scale) return false;

            bool found = false;
            foreach (var part in shotVolumes)
            {
                if (!part.bone || !part.bone.gameObject.activeInHierarchy) continue;
                Quaternion rotation = part.bone.rotation * part.orientation;
                Quaternion inv = Quaternion.Inverse(rotation);
                Vector3 p = inv * (ray.origin - part.bone.TransformPoint(part.center));
                Vector3 d = inv * ray.direction;
                Vector3 r = part.halfSize * scale;
                if (r.x <= 0f || r.y <= 0f || r.z <= 0f) continue;
                Vector3 n;
                float t;
                if (part.round)
                {
                    Vector3 invR = new Vector3(1f / r.x, 1f / r.y, 1f / r.z);
                    Vector3 a = Vector3.Scale(p, invR), b = Vector3.Scale(d, invR);
                    float b2 = b.sqrMagnitude, ab = Vector3.Dot(a, b);
                    float det = ab * ab - b2 * (a.sqrMagnitude - 1f);
                    if (det < 0f) continue;
                    t = (-ab - Mathf.Sqrt(det)) / b2;
                    if (t <= 0f || t >= nearest) continue;
                    n = Vector3.Scale(a + b * t, invR).normalized;
                }
                else
                {
                    if (!new Bounds(Vector3.zero, 2f * r).IntersectRay(new Ray(p, d), out t)
                        || t <= 0f || t >= nearest) continue;
                    Vector3 contact = p + d * t;
                    float x = Mathf.Abs(contact.x / r.x), y = Mathf.Abs(contact.y / r.y), z = Mathf.Abs(contact.z / r.z);
                    n = x > y && x > z ? Vector3.right * Mathf.Sign(contact.x)
                        : y > z ? Vector3.up * Mathf.Sign(contact.y) : Vector3.forward * Mathf.Sign(contact.z);
                }
                nearest = t;
                normal = rotation * n;
                sensor = part.sensor;
                found = true;
            }
            return found;
        }

        internal void ReactToShot(Vector3 point, Vector3 direction, float energy, bool sensor)
        {
            if (IsDead || !_isInitialized || _isGameplaySuspended) return;
            _presence?.Impulse(point, direction, energy, sensor);
            if (sensor) SetDamageLight(1.2f);
        }

        private ShockerStunEffect _shockerStunInstance;
        private EmpShutdown _shutdown;
        private bool PowerCut => _shutdown != null && _shutdown.Active;

        [Header("Robot motion")]
        [SerializeField, Range(0, 1.5f)] private float motionWeight = 1f;
        internal EnemyAudio Sounds { get; private set; }
        private EnemyPresence _presence;

        private EnemyContext _context;
        private EnemyAnimatorPresenter _animatorPresenter;
        protected BulletTracerService Tracers => _attackBehaviorFactory?.Tracers;
        private EnemyAttackBehaviorFactory _attackBehaviorFactory;
        private IEnemyAttackBehavior[] _attackBehaviors = Array.Empty<IEnemyAttackBehavior>();
        private IEnemyAttackBehavior _activeAttackBehavior;
        private bool _isInitialized;
        private bool _isGameplaySuspended;
        private float _stunUntil;
        private bool _wasStoppedBeforeStun;
        private bool _playDeathAnimation = true;
        private bool _suppressCombatReaction;
        private bool _isDeathSequenceRunning;

        public EnemyStateMachine StateMachine { get; private set; }
        public bool IsAlive => IsDead == false;
        public EnemyContext Context => _context;
        public bool IsStunned => _stunUntil > 0f;
        public bool IsGameplaySuspended => _isGameplaySuspended || IsStunned;
        public Animator Animator => animator;
        public EnemyAnimatorPresenter AnimatorPresenter => _animatorPresenter;
        public override DamageAffiliation Affiliation => DamageAffiliation.Enemy;
        protected abstract EnemyType Type { get; }

        private DamageableRegistry _damageableRegistry;
        private Collider _damageCollider;

        public void Initialize(
            EnemyAIService aiService,
            EnemyConfig config,
            Transform player,
            GameObject projectilePrefab,
            IReadOnlyList<Transform> patrolPoints,
            EnemyAttackBehaviorFactory attackBehaviorFactory,
            DamageableRegistry damageableRegistry)
        {
            _attackBehaviorFactory = attackBehaviorFactory;
            _damageableRegistry = damageableRegistry;

            NavMeshAgent agent = GetComponent<NavMeshAgent>();
            EnemyPreset preset = config.GetPreset(Type);

            ConfigureAgent(agent, preset);
            EnsureDamageCollider(agent);
            _damageableRegistry.Register(this, _damageCollider);

            _animatorPresenter = new EnemyAnimatorPresenter(animator, agent);

            _context = new EnemyContext(
                this,
                player,
                config,
                preset,
                agent,
                aiService,
                projectilePrefab,
                patrolPoints,
                damageableRegistry);

            CreateAttackBehaviors(preset);

            StateMachine = new EnemyStateMachine();
            RegisterStates(StateMachine);
            StateMachine.Initialize(_context, EnemyStateId.Patrol);

            Sounds = GetComponent<EnemyAudio>();
            Sounds?.Bind(this);
            _presence = new EnemyPresence(this, Type, _attackBehaviorFactory.Impacts);
            InitializeHealth(preset);
            aiService.Register(this);
            _isInitialized = true;
            SetDamageLight(0);
        }

        protected virtual IEnemyAttackPresentation CreatePresentation()
            => new DefaultEnemyAttackPresentation(_animatorPresenter);

        protected virtual void RegisterStates(EnemyStateMachine stateMachine)
        {
            stateMachine.RegisterState(new PatrolEnemyState());
            stateMachine.RegisterState(new DetectingEnemyState());
            stateMachine.RegisterState(new InfiltrationEnemyState());
        }

        public void EnterDetecting()
        {
            if (_isInitialized == false || IsDead)
                return;

            if (StateMachine.CurrentStateId == EnemyStateId.Infiltration)
                return;

            if (StateMachine.CurrentStateId == EnemyStateId.Detecting)
                return;

            StateMachine.ChangeState(EnemyStateId.Detecting);
        }

        public void ApplyStimulus(NoiseStimulus stimulus)
        {
            if (_isInitialized == false || IsDead)
                return;

            // Noise updates the search point even if combat has already started.
            // A confirmed visual target always takes precedence over a sound.
            if (PowerCut || stimulus.SuspicionAmount <= 0f) return;
            if (StateMachine.CurrentStateId == EnemyStateId.Infiltration)
            {
                if (!_context.Awareness.IsAlerted)
                {
                    _context.LastKnownPlayerPosition = stimulus.Position;
                    _context.HasLastKnownPlayerPosition = true;
                    _context.Awareness.NotifyStimulus(stimulus.SuspicionAmount);
                }
                return;
            }

            _context.Awareness.NotifyStimulus(stimulus.SuspicionAmount);
            _context.InvestigatePosition = stimulus.Position;
            _context.HasInvestigateTarget = true;
            _context.InvestigatingGlass = stimulus.Type == NoiseStimulusType.BrokenGlass;

            if (StateMachine.CurrentStateId != EnemyStateId.Detecting)
                EnterDetecting();
        }

        public void EnterCombatAsSpotter()
        {
            if (_isInitialized == false || IsDead)
                return;

            if (StateMachine.CurrentStateId == EnemyStateId.Infiltration && _context.IsAlarmResponder == false)
                return;

            _context.IsSpotter = true;
            _context.IsAlarmResponder = false;
            _context.SpotterTimer = 0f;
            _context.AlarmSpreadTriggered = false;
            _context.InfiltrationTriggered = true;
            _context.IsSearchingLastKnown = false;
            _context.Awareness.ForceAlerted();

            if (_context.Player != null)
            {
                _context.LastKnownPlayerPosition = _context.Player.position;
                _context.HasLastKnownPlayerPosition = true;
            }

            StateMachine.ChangeState(EnemyStateId.Infiltration);
            if (_context.Config.InfiltrationTriggerTime <= 0f)
            {
                _context.AlarmSpreadTriggered = true;
                _context.AIService.SpreadAlarm(this);
            }
        }

        public void EnterInfiltration()
        {
            if (_isInitialized == false || IsDead)
                return;

            if (StateMachine.CurrentStateId == EnemyStateId.Infiltration)
                return;

            _context.IsSpotter = false;
            _context.IsAlarmResponder = false;
            _context.InfiltrationTriggered = true;
            StateMachine.ChangeState(EnemyStateId.Infiltration);
        }

        public void EnterInfiltrationAsAlarmResponder(Vector3 alarmSourcePosition)
        {
            if (_isInitialized == false || IsDead)
                return;

            if (PowerCut || (StateMachine.CurrentStateId == EnemyStateId.Infiltration &&
                _context.Awareness.IsAlerted))
                return;

            _context.IsSpotter = false;
            _context.IsAlarmResponder = true;
            _context.AlarmSourcePosition = alarmSourcePosition;
            _context.LastKnownPlayerPosition = alarmSourcePosition;
            _context.HasLastKnownPlayerPosition = true;
            _context.IsSearchingLastKnown = false;
            _context.InfiltrationTriggered = true;
            _context.Awareness.NotifyAlarm();
            StateMachine.ChangeState(EnemyStateId.Infiltration);
        }

        public void TickCombat(float deltaTime) => _activeAttackBehavior.Tick(deltaTime);

        public void NotifyAttackAnimFire()
        {
            if (IsGameplaySuspended || IsDead)
                return;

            if (_activeAttackBehavior is IAnimFireReceiver animFireReceiver)
                animFireReceiver.OnAnimFire();
        }

        public void ResetCombat()
        {
            for (int i = 0; i < _attackBehaviors.Length; i++)
                _attackBehaviors[i].Reset();
        }

        public bool CanSeePlayer()
        {
            if (_context.Player == null)
                return false;

            Vector3 direction = _context.Player.position - transform.position;
            direction.y = 0f;

            if (!(this is TeacherEnemy && _context.Awareness.IsAlerted) &&
                direction.sqrMagnitude > _context.Preset.ViewRadius * _context.Preset.ViewRadius)
                return false;

            float halfAngle = _context.Preset.ViewAngle * 0.5f;
            if (Vector3.Angle(transform.forward, direction) > halfAngle)
                return false;

            return HasLineOfSightToPlayer();
        }

        public void LookAtPlayer()
        {
            LookAtPlayer(Time.deltaTime);
        }

        public void LookAtPlayer(float deltaTime)
        {
            if (_context.Player == null)
                return;

            Vector3 direction = _context.Player.position - transform.position;
            RotateTowards(direction, deltaTime);
        }

        public void ChasePlayer(float stoppingDistance)
        {
            if (_context.Player == null)
                return;

            NavMeshAgent agent = _context.Agent;
            agent.isStopped = false;
            agent.speed = _context.Preset.ChaseSpeed;
            agent.stoppingDistance = stoppingDistance;
            agent.SetDestination(_context.Player.position);
        }

        public void MoveAwayFromPlayer(float desiredDistance)
        {
            if (_context.Player == null)
                return;

            NavMeshAgent agent = _context.Agent;
            Vector3 away = transform.position - _context.Player.position;
            away.y = 0f;

            if (away.sqrMagnitude < 0.01f)
                away = -transform.forward;

            away.Normalize();
            Vector3 target = _context.Player.position + away * desiredDistance;

            agent.isStopped = false;
            agent.speed = _context.Preset.ChaseSpeed;
            agent.stoppingDistance = 0.25f;
            agent.SetDestination(target);
        }

        public void StopAgent()
        {
            NavMeshAgent agent = _context.Agent;
            if (!agent.isOnNavMesh)
                return;

            agent.isStopped = true;
            if (agent.hasPath && !IsStunned)
                agent.ResetPath();
        }

        public void SetGameplaySuspended(bool suspended)
        {
            _isGameplaySuspended = suspended;

            if (suspended)
            {
                StopAgent();
                ResetCombat();
            }
            else if (!IsStunned)
            {
                _context.Agent.isStopped = false;
            }
        }

        public void ApplyEmp(float duration, Material scan)
        {
            if (!_isInitialized || IsDead || duration <= 0f) return;
            ApplyStun(duration);
            if (_shockerStunInstance) _shockerStunInstance.StopImmediate();
            _shutdown ??= new EmpShutdown(this, GetComponentInChildren<SkinnedMeshRenderer>(), scan);
            _shutdown.Begin(duration);
            SetDamageLight(0);
        }

        public void ApplyStun(float duration, bool fromShocker = false, Camera view = null)
        {
            if (!_isInitialized || IsDead || duration <= 0f)
                return;

            bool alreadyStunned = IsStunned;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + duration);

            if (fromShocker && !PowerCut && shockerStunVfx != null && shockerStunPoints?.Length > 0)
            {
                if (_shockerStunInstance == null)
                    _shockerStunInstance = Instantiate(shockerStunVfx, transform, false);
                _shockerStunInstance.PlayFor(duration, shockerStunPoints);
            }

            if (!alreadyStunned)
            {
                NavMeshAgent agent = _context.Agent;
                if (agent.isOnNavMesh)
                {
                    _wasStoppedBeforeStun = !_isGameplaySuspended && agent.isStopped;
                    agent.isStopped = true;
                }

                ResetCombat();
                _animatorPresenter.PlayHit();
            }
        }

        private void UpdateStun()
        {
            if (!IsStunned)
                return;

            if (PowerCut)
            {
                bool wasLit = _shutdown.SensorsOn;
                if (Time.time >= _stunUntil) _shutdown.Finish(false);
                else _shutdown.Tick();
                if (!PowerCut || wasLit != _shutdown.SensorsOn) SetDamageLight(0);
            }

            NavMeshAgent agent = _context.Agent;
            if (Time.time < _stunUntil)
            {
                if (agent.isOnNavMesh)
                    agent.isStopped = true;

                return;
            }

            _stunUntil = 0f;
            if (agent.isOnNavMesh && !_isGameplaySuspended)
                agent.isStopped = _wasStoppedBeforeStun;
        }

        public void ExecuteStealthKill()
        {
            if (IsDead || _isDeathSequenceRunning)
                return;

            _playDeathAnimation = false;
            _suppressCombatReaction = true;
            TakeDamage(CurrentHealth);
        }

        public void RotateTowards(Vector3 direction, float deltaTime)
        {
            if (this is ChefEnemy chef && chef.HasDrivePath) return;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.01f)
                return;

            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                _context.Preset.RotationSpeed * deltaTime);
        }

        public Vector3 GetAttackOrigin()
        {
            return attackOrigin.position;
        }

        public Vector3 GetDirectionToPlayer()
        {
            if (_context.Player == null)
                return transform.forward;

            Vector3 target = _context.Player.position;
            return (target - GetAttackOrigin()).normalized;
        }

        public float DistanceToPlayer()
        {
            if (_context.Player == null)
                return float.MaxValue;

            return Vector3.Distance(transform.position, _context.Player.position);
        }

        public bool HasLineOfSightToPlayer()
        {
            Vector3 origin = GetAttackOrigin();
            Vector3 target = this is TeacherEnemy teacher ? teacher.AimPoint : _context.Player.position;
            Vector3 toTarget = target - origin;
            float distance = toTarget.magnitude;

            if (distance <= 0.001f)
                return true;

            Vector3 direction = toTarget / distance;
            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                direction,
                distance,
                ~0,
                QueryTriggerInteraction.Ignore);

            if (hits.Length == 0)
                return true;

            System.Array.Sort(hits, CompareHitsByDistance);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hitCollider = hits[i].collider;
                if (_context.Damageables.TryGet(hitCollider, out IDamageble damageble))
                {
                    if (damageble.Affiliation == DamageAffiliation.Enemy)
                        continue;

                    return damageble.Affiliation == DamageAffiliation.Player;
                }

                return false;
            }

            return true;
        }

        private static int CompareHitsByDistance(RaycastHit left, RaycastHit right)
            => left.distance.CompareTo(right.distance);

        protected override void OnDamaged(int damage)
        {
            if (_isInitialized == false || IsDead || _suppressCombatReaction)
                return;

            SetDamageLight(1f);
            _animatorPresenter.PlayHit();

            Vector3 sourcePosition = _context.Player != null
                ? _context.Player.position
                : transform.position;

            ApplyStimulus(new NoiseStimulus(
                sourcePosition,
                _context.Awareness.DamageSuspicionBurst,
                NoiseStimulusType.Damage));
        }

        protected override void HandleDeath()
        {
            if (_isDeathSequenceRunning)
                return;

            _presence?.Restore();
            _shutdown?.Finish(true);
            Sounds?.Shutdown();
            _isDeathSequenceRunning = true;
            SetDamageLight(-1f);
            if (_isInitialized && deathSmokeOrigin && Context.Player &&
                (Context.Player.position - transform.position).sqrMagnitude <= damageFxDistance * damageFxDistance)
                _attackBehaviorFactory.Impacts?.PlayFault(deathSmokeOrigin.position, _damageCollider);
            if (_shockerStunInstance != null)
                _shockerStunInstance.StopImmediate();
            StartCoroutine(DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            SetGameplaySuspended(true);
            _context.Agent.enabled = false;
            _context.AIService.Unregister(this);
            DisableColliders();
            EnemyDeathSmoke.Spawn(_context.Config.DeathSmokePrefab, deathSmokeOrigin.position);

            if (_playDeathAnimation && animator != null)
            {
                _animatorPresenter.PlayPowerOff();
                yield return WaitForPowerOffAnimation();
                animator.enabled = false;
            }

            yield return FadeOutAndDestroy();
        }

        private IEnumerator WaitForPowerOffAnimation()
        {
            // EMP freezes the animator at speed zero. Its cached state length can
            // still be Infinity on the frame in which Finish(true) restores speed.
            // Let the Animator evaluate once before reading the death state.
            yield return null;

            float enterTimeout = 0.5f;
            float elapsed = 0f;
            while (elapsed < enterTimeout)
            {
                if (animator.GetCurrentAnimatorStateInfo(0).IsName(EnemyAnimatorParameters.PowerOff))
                    break;

                elapsed += Time.deltaTime;
                yield return null;
            }

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            float waitSeconds = _context.Config.DeathAnimationFallbackSeconds;
            if (stateInfo.IsName(EnemyAnimatorParameters.PowerOff) &&
                stateInfo.length > 0.05f &&
                !float.IsInfinity(stateInfo.length) &&
                !float.IsNaN(stateInfo.normalizedTime) &&
                !float.IsInfinity(stateInfo.normalizedTime))
            {
                waitSeconds = stateInfo.length * Mathf.Clamp01(1f - stateInfo.normalizedTime);
            }

            // Never let an invalid animation duration strand a dead enemy.
            if (float.IsNaN(waitSeconds) || float.IsInfinity(waitSeconds) || waitSeconds < 0f)
                waitSeconds = 2f;

            yield return new WaitForSeconds(waitSeconds);
        }

        private IEnumerator FadeOutAndDestroy()
        {
            Renderer[] renderers = deathFadeRenderers != null && deathFadeRenderers.Length > 0
                ? deathFadeRenderers
                : GetComponentsInChildren<Renderer>(true);

            if (renderers.Length == 0)
            {
                Destroy(gameObject);
                yield break;
            }

            using EnemyDeathFade fade = new EnemyDeathFade(renderers, _context.Config.DeathFadeSeconds);
            while (fade.Tick(Time.deltaTime) == false)
                yield return null;

            Destroy(gameObject);
        }

        private void DisableColliders()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
                colliders[i].enabled = false;
        }

        private void CreateAttackBehaviors(EnemyPreset preset)
        {
            IReadOnlyList<EnemyAttackBehaviorConfig> configs = preset.AttackBehaviors;

            if (configs == null || configs.Count == 0)
                throw new InvalidOperationException(
                    $"Enemy preset '{preset.Id}' has no {nameof(EnemyPreset.AttackBehaviors)} configured.");

            IEnemyAttackPresentation presentation = CreatePresentation();
            _attackBehaviors = new IEnemyAttackBehavior[configs.Count];

            for (int i = 0; i < configs.Count; i++)
            {
                EnemyAttackBehaviorConfig behaviorConfig = configs[i];
                if (behaviorConfig == null)
                    throw new InvalidOperationException(
                        $"Enemy preset '{preset.Id}' has a null attack behavior at index {i}.");

                _attackBehaviors[i] = _attackBehaviorFactory.Create(behaviorConfig, this, presentation);
            }

            _activeAttackBehavior = _attackBehaviors[0];
        }

        [Header("Damage feedback")]
        [SerializeField, Min(0)] private float damageFxDistance = 32f;
        [SerializeField, Range(0, 2)] private float damageFlash = .65f;
        private float _nextFault, _nextSmoke, _flashUntil;
        private MaterialPropertyBlock _damageBlock;
        private static readonly int Glow = Shader.PropertyToID("_EmissionColor");
        private static readonly int Tint = Shader.PropertyToID("_BaseColor");

        internal void MarkAttackSurface(float reach, bool scorch)
        {
            Vector3 start = GetAttackOrigin();
            Vector3 direction = GetDirectionToPlayer();
            if (!scorch)
            {
                start += transform.forward * Mathf.Min(.7f, reach * .5f);
                direction = Vector3.down;
            }
            _attackBehaviorFactory.Impacts?.MarkSurface(start, direction, reach, scorch);
        }

        private void UpdateDamageFeedback()
        {
            float now = Time.time;
            if (_flashUntil == 0 && CurrentHealth > MaxHealth * .7f) return;
            if (_flashUntil > 0 && now >= _flashUntil) SetDamageLight(0);
            if (!Context.Player || CurrentHealth > MaxHealth * .7f || now < Mathf.Min(_nextFault, _nextSmoke))
                return;
            if ((Context.Player.position - transform.position).sqrMagnitude > damageFxDistance * damageFxDistance)
            {
                _nextFault = _nextSmoke = now + .6f;
                return;
            }
            float hp = (float)CurrentHealth / MaxHealth;
            bool critical = hp <= .15f;
            Vector3 point = deathSmokeOrigin ? deathSmokeOrigin.position : _damageCollider.bounds.center;
            if (now >= _nextFault)
            {
                _nextFault = now + UnityEngine.Random.Range(.7f, 1.4f) * (critical ? .45f : hp <= .4f ? 1.3f : 3.2f);
                _attackBehaviorFactory.Impacts?.PlayFault(point, _damageCollider);
                SetDamageLight(critical ? .8f : .32f);
            }
            if (now >= _nextSmoke)
            {
                _nextSmoke = now + (critical ? .14f : .36f);
                if (hp <= .4f)
                    _attackBehaviorFactory.Impacts?.PlaySmoke(Context.Config.DeathSmokePrefab, point, critical);
            }
        }

        private Material[][] _faultSlots;
        private float _eyeIntensity = .55f;

        private static bool IsEyeMaterial(Material material)
        {
            string n = material.name;
            return n.StartsWith("Drone_Light", StringComparison.Ordinal) ||
                   n.StartsWith("Chef_RedEye", StringComparison.Ordinal) ||
                   n.StartsWith("Teacher_Emission", StringComparison.Ordinal) ||
                   n.StartsWith("Saw_RedEye", StringComparison.Ordinal);
        }

        private Color EyeSignal(float boost = 0f)
        {
            float strength = _eyeIntensity + boost;
            return new Color(strength, .015f * strength, .004f * strength, 1f);
        }

        private bool UpdateEyeIntensity(float dt)
        {
            var phase = Context.Awareness.Phase;
            float strength = phase == DetectionPhase.Alerted ? 3.6f :
                phase == DetectionPhase.Suspicious ? 1.55f : phase == DetectionPhase.Lost ? .95f : .55f;
            float next = Mathf.MoveTowards(_eyeIntensity, strength, dt * (strength > _eyeIntensity ? 10f : 4.5f));
            if (Mathf.Approximately(_eyeIntensity, next)) return false;
            _eyeIntensity = next;
            return true;
        }
        private void SetDamageLight(float amount)
        {
            if (deathFadeRenderers == null || (damageFlash <= 0f && amount > 0)) return;
            if (PowerCut) amount = 0;
            _flashUntil = amount > 0 ? Time.time + .062f : 0f;
            _damageBlock ??= new MaterialPropertyBlock();
            _faultSlots ??= new Material[deathFadeRenderers.Length][];
            for (int r = 0; r < deathFadeRenderers.Length; r++)
            {
                Renderer part = deathFadeRenderers[r];
                if (!part || part is ParticleSystemRenderer) continue;
                Material[] slots = _faultSlots[r] ??= part.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material mat = slots[i];
                    if (!mat) continue;
                    bool eye = IsEyeMaterial(mat) && mat.HasProperty(Glow) && mat.IsKeywordEnabled("_EMISSION");
                    if (PowerCut)
                    {
                        bool lamp = eye || mat.IsKeywordEnabled("_EMISSION");
                        bool blink = eye && _shutdown.SensorsOn;
                        _damageBlock.Clear();
                        if (mat.HasProperty(Glow))
                            _damageBlock.SetColor(Glow, blink ? EyeSignal(1.35f) : Color.black);
                        if (mat.HasProperty(Tint))
                        {
                            Color c = mat.GetColor(Tint);
                            Color dim = c * (lamp ? (blink ? 1f : .012f) : .59f);
                            dim.a = c.a;
                            _damageBlock.SetColor(Tint, dim);
                        }
                        part.SetPropertyBlock(_damageBlock, i);
                        continue;
                    }
                    if (amount == 0)
                    {
                        if (eye)
                        {
                            _damageBlock.Clear();
                            _damageBlock.SetColor(Glow, EyeSignal());
                            part.SetPropertyBlock(_damageBlock, i);
                        }
                        else part.SetPropertyBlock(null, i);
                        continue;
                    }
                    _damageBlock.Clear();
                    // Preserve panel contrast under a point light. Let the sensor and impact sparks carry the highlight.
                    Color warm = new Color(1f, .25f, .05f, 0f) * (amount * damageFlash * .30f);
                    if (mat.HasProperty(Glow))
                        _damageBlock.SetColor(Glow, amount < 0 ? Color.black :
                            eye ? EyeSignal(amount * damageFlash * 2.25f) : mat.GetColor(Glow) + warm);
                    if (amount > 0 && !eye && mat.HasProperty(Tint))
                        _damageBlock.SetColor(Tint, mat.GetColor(Tint) + warm);
                    part.SetPropertyBlock(_damageBlock, i);
                }
            }
        }

        protected virtual void LateUpdate()
        {
            if (_isInitialized && !IsDead && !IsGameplaySuspended)
                _presence.Pose(motionWeight);
        }

        private void Update()
        {
            if (_isInitialized == false || IsDead)
                return;

            _presence.Restore();
            UpdateStun();
            if (!_isGameplaySuspended && !PowerCut) UpdateDamageFeedback();
            else if (_flashUntil > 0f && Time.time >= _flashUntil) SetDamageLight(0);

            var chef = this as ChefEnemy;
            chef?.RestoreDriveRequest();
            if (!IsGameplaySuspended)
            {
                StateMachine.Tick(Time.deltaTime);
                chef?.AlignTracksToPath(Time.deltaTime);
            }

            if (!IsGameplaySuspended)
            {
                _presence.UpdatePhase();
                if (UpdateEyeIntensity(Time.deltaTime) && _flashUntil == 0) SetDamageLight(0);
            }
            _animatorPresenter.Tick(_context);
        }

        private void OnDestroy()
        {
            if (gameObject.scene.isLoaded == false || _isInitialized == false)
                return;

            _context.AIService.Unregister(this);
            _damageableRegistry.Unregister(this);
        }

        private void EnsureDamageCollider(NavMeshAgent agent)
        {
            if (TryGetComponent(out _damageCollider))
                return;

            CapsuleCollider collider = gameObject.AddComponent<CapsuleCollider>();
            collider.isTrigger = true;
            collider.height = Mathf.Max(agent.height, 1f);
            collider.radius = Mathf.Max(agent.radius, 0.3f);
            collider.center = new Vector3(0f, agent.baseOffset, 0f);
            _damageCollider = collider;
        }

        private static void ConfigureAgent(NavMeshAgent agent, EnemyPreset preset)
        {
            agent.speed = preset.PatrolSpeed;
            agent.angularSpeed = preset.AgentAngularSpeed;
            agent.acceleration = preset.AgentAcceleration;
            agent.stoppingDistance = 0.5f;
            agent.autoBraking = true;
            agent.updateRotation = false;
        }
    }
}
