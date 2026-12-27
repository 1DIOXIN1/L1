using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Detection;
using UnityEngine;
using UnityEngine.AI;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Core
{
    public sealed class DetectingEnemyState : IEnemyState
    {
        private const float InvestigateStoppingDistance = 1.25f;

        private Vector3? _requestedTarget;

        public EnemyStateId Id => EnemyStateId.Detecting;

        public void Enter(EnemyContext context)
        {
            _requestedTarget = null;
            context.Agent.isStopped = false;
            context.Agent.speed = context.Preset.ChaseSpeed;
            context.Agent.stoppingDistance = InvestigateStoppingDistance;
        }

        public void Exit(EnemyContext context)
        {
            context.HasInvestigateTarget = false;
            context.InvestigatingGlass = false;

            if (context.Agent.hasPath)
                context.Agent.ResetPath();
        }

        public void Tick(EnemyContext context, float deltaTime)
        {
            bool canSee = context.Enemy.CanSeePlayer();

            if (canSee && context.Player != null)
                SetInvestigateTarget(context, context.Player.position);

            context.Awareness.TickSight(canSee, deltaTime);

            if (context.Awareness.Phase == DetectionPhase.Alerted)
            {
                context.Enemy.EnterCombatAsSpotter();
                return;
            }

            if (context.Awareness.Phase == DetectionPhase.Calm && !context.InvestigatingGlass)
            {
                context.Enemy.StateMachine.ChangeState(EnemyStateId.Patrol);
                return;
            }

            if (canSee)
            {
                _requestedTarget = null;
                context.Enemy.StopAgent();
                context.Enemy.LookAtPlayer(deltaTime);
                return;
            }

            TickInvestigate(context, deltaTime);
        }

        private void TickInvestigate(EnemyContext context, float deltaTime)
        {
            if (context.HasInvestigateTarget == false)
            {
                context.Enemy.StopAgent();
                return;
            }

            NavMeshAgent agent = context.Agent;
            agent.isStopped = false;
            agent.speed = context.Preset.ChaseSpeed;
            agent.stoppingDistance = InvestigateStoppingDistance;

            if (!_requestedTarget.HasValue || (_requestedTarget.Value - context.InvestigatePosition).sqrMagnitude > 0.1f)
            {
                _requestedTarget = context.InvestigatePosition;

                // Turn immediately, including when a point falls inside stopping distance.
                var toward = context.InvestigatePosition - context.Enemy.transform.position;
                toward.y = 0f;
                if (toward.sqrMagnitude > .05f) context.Enemy.RotateTowards(toward, deltaTime);
                if (!NavMesh.SamplePosition(context.InvestigatePosition, out NavMeshHit hit, 2f, agent.areaMask)
                    || !agent.SetDestination(hit.position))
                {
                    context.HasInvestigateTarget = false;
                    context.InvestigatingGlass = false;
                }

                return;
            }

            Vector3 toTarget = context.InvestigatePosition - context.Enemy.transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.05f)
                context.Enemy.RotateTowards(toTarget, deltaTime);

            if (agent.pathPending)
                return;

            if (agent.remainingDistance > agent.stoppingDistance + 0.35f)
                return;
            if (toTarget.sqrMagnitude > .05f &&
                Vector3.Dot(context.Enemy.transform.forward, toTarget.normalized) < .85f)
                return;

            context.HasInvestigateTarget = false;
            context.InvestigatingGlass = false;
            _requestedTarget = null;
            context.Enemy.StopAgent();
        }

        private static void SetInvestigateTarget(EnemyContext context, Vector3 position)
        {
            context.InvestigatingGlass = false;
            context.InvestigatePosition = position;
            context.HasInvestigateTarget = true;
        }
    }
}
