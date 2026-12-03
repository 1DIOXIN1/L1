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

        private ShockerStunEffect _shockerStunInstance;

        private EnemyContext _context;
        private EnemyAnimatorPresenter _animatorPresenter;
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

            InitializeHealth(preset);
            aiService.Register(this);
            _isInitialized = true;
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

            _context.Awareness.NotifyStimulus(stimulus.SuspicionAmount);
            _context.InvestigatePosition = stimulus.Position;
            _context.HasInvestigateTarget = true;

            if (StateMachine.CurrentStateId == EnemyStateId.Infiltration)
                return;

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

            if (StateMachine.CurrentStateId == EnemyStateId.Infiltration &&
                _context.IsSpotter &&
                _context.IsAlarmResponder == false)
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

            if (direction.sqrMagnitude > _context.Preset.ViewRadius * _context.Preset.ViewRadius)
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

        public void ApplyStun(float duration, bool fromShocker = false, Camera view = null)
        {
            if (!_isInitialized || IsDead || duration <= 0f)
                return;

            bool alreadyStunned = IsStunned;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + duration);

            if (fromShocker && shockerStunVfx != null && shockerStunPoints?.Length > 0)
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

            Vector3 target = _context.Player.position + Vector3.up * _context.Preset.AttackOriginHeight;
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
            Vector3 target = _context.Player.position + Vector3.up * _context.Preset.AttackOriginHeight;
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

            _isDeathSequenceRunning = true;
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
            float waitSeconds = stateInfo.IsName(EnemyAnimatorParameters.PowerOff) && stateInfo.length > 0.05f
                ? stateInfo.length * Mathf.Clamp01(1f - stateInfo.normalizedTime)
                : _context.Config.DeathAnimationFallbackSeconds;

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

        private void Update()
        {
            if (_isInitialized == false || IsDead)
                return;

            UpdateStun();

            if (!IsGameplaySuspended)
                StateMachine.Tick(Time.deltaTime);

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
