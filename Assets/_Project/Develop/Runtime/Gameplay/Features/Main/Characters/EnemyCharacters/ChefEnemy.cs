using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.AttackBehaviors;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters
{
    public class ChefEnemy : EnemyBase, IEnemyAttackPresentation
    {
        [SerializeField] private ParticleSystem flameParticles;

        protected override EnemyType Type => EnemyType.Chef;

        public ParticleSystem FlameParticlesSource => flameParticles;

        private bool _driveBraked, _driveSpeedLimited;
        private float _driveRequestedSpeed;

        internal bool HasDrivePath
        {
            get
            {
                var agent = Context.Agent;
                return agent.isOnNavMesh && !agent.isStopped && (agent.hasPath || agent.pathPending);
            }
        }

        internal void RestoreDriveRequest()
        {
            var agent = Context.Agent;
            if (!agent.isOnNavMesh) return;
            if (_driveSpeedLimited)
            {
                agent.speed = _driveRequestedSpeed;
                _driveSpeedLimited = false;
            }
            if (_driveBraked)
            {
                if (!IsGameplaySuspended) agent.isStopped = false;
                _driveBraked = false;
            }
        }

        internal void AlignTracksToPath(float dt)
        {
            var agent = Context.Agent;
            if (dt <= 0f || IsGameplaySuspended || !agent.isOnNavMesh || agent.isStopped || !agent.hasPath) return;
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + .035f) return;
            Vector3 tangent = agent.steeringTarget - transform.position;
            tangent.y = 0f;
            Vector3 wanted = agent.desiredVelocity;
            wanted.y = 0f;
            if (tangent.sqrMagnitude < .018f) tangent = wanted;
            if (tangent.sqrMagnitude < .018f) return;
            Vector3 heading = tangent.normalized;
            if (wanted.sqrMagnitude > .018f && Vector3.Dot(wanted.normalized, heading) > .72f)
                heading = Vector3.Slerp(heading, wanted.normalized, .68f);

            Vector3 flatVelocity = agent.velocity;
            flatVelocity.y = 0f;
            bool turningInPlace = Vector3.Angle(transform.forward, heading) > 46f;
            if (!turningInPlace && flatVelocity.sqrMagnitude > .09f && Vector3.Dot(flatVelocity.normalized, heading) > .78f)
                heading = Vector3.Slerp(heading, flatVelocity.normalized, .62f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(heading, Vector3.up), (turningInPlace ? 255f : 315f) * dt);

            float angle = Vector3.Angle(transform.forward, heading);
            if (angle > 47f)
            {
                agent.isStopped = true;
                _driveBraked = true;
                return;
            }
            float speedScale = 1f - .77f * Mathf.InverseLerp(11f, 47f, angle);
            if (speedScale < .999f)
            {
                _driveRequestedSpeed = agent.speed;
                _driveSpeedLimited = true;
                agent.speed *= speedScale;
            }
        }

        protected override IEnemyAttackPresentation CreatePresentation() => this;

        public void NotifyAttackStarted() => AnimatorPresenter.PlayAttackStarted();

        public void NotifyAttackFired() => AnimatorPresenter.PlayAttackFired();

        public void NotifyAttackStopped() => AnimatorPresenter.PlayAttackStopped();
    }
}
