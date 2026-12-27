using UnityEngine;
using UnityEngine.SceneManagement;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Detection;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Core;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Presentation
{
    // One instance per bot. Does not drive navigation, sight, hitboxes or UI.
    internal sealed class EnemyPresence
    {
        private readonly EnemyBase _bot;
        private readonly EnemyType _type;
        private readonly Transform _body, _head, _leftModule, _rightModule, _leftThruster, _rightThruster, _vent;
        private readonly HitImpactService _impacts;
        private readonly Transform _guardEye;
        private CharacterController _guardTarget;
        private float _guardAimPitch, _guardAimVelocity, _guardThrust, _guardSteering;
        private float _guardMomentum, _guardBrake, _guardRecovery, _guardRecoveryVelocity;
        private Vector3 _guardLastVelocity;
        private readonly RaycastHit[] _floorHits = new RaycastHit[12];
        private readonly float _seed;
        private Quaternion _bodyPose, _headPose, _leftPose, _rightPose, _leftThrusterPose, _rightThrusterPose;
        private bool _posedModules;
        private Vector3 _bodyPosition;
        private bool _posed;
        private float _scan, _bank, _speed, _lastYaw;
        private float _lift, _liftVelocity, _groundCorrection, _nextFloorSample, _acceleration;
        private Quaternion _chefRotation;
        private bool _chefRolling;
        private float _nextSteam, _steamEnd, _nextSteamCell;
        private DetectionPhase _phase;

        internal EnemyPresence(EnemyBase bot, EnemyType type, HitImpactService impacts)
        {
            _bot = bot;
            _type = type;
            _impacts = impacts;
            _seed = Mathf.Repeat(bot.GetInstanceID() * .173f, 6.28f);
            _nextSteam = Time.time + .7f + _seed * .23f;
            _lastYaw = bot.transform.eulerAngles.y;
            foreach (Transform t in bot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Body" && t.parent && t.parent.name == "Root") _body = t;
                if (t.name == "Head" && t.parent && t.parent.name == "Body") _head = t;
                if (!t.parent || t.parent.name != "Body") continue;
                if (type == EnemyType.Guard)
                {
                    if (t.name == "EyeCore") _guardEye = t;
                    if (t.name == "Weapon_L") _leftModule = t;
                    if (t.name == "Weapon_R") _rightModule = t;
                    if (t.name == "Thruster_L") _leftThruster = t;
                    if (t.name == "Thruster_R") _rightThruster = t;
                }
                else if (type == EnemyType.Chef && t.name == "BackArmor") _vent = t;
            }
        }

        internal void Restore()
        {
            if (!_posed) return;
            _posed = false;
            _body.localPosition = _bodyPosition;
            _body.localRotation = _bodyPose;
            if (_head) _head.localRotation = _headPose;
            if (_posedModules)
            {
                _posedModules = false;
                if (_leftModule) _leftModule.localRotation = _leftPose;
                if (_rightModule) _rightModule.localRotation = _rightPose;
                if (_leftThruster) _leftThruster.localRotation = _leftThrusterPose;
                if (_rightThruster) _rightThruster.localRotation = _rightThrusterPose;
            }
        }

        internal bool UpdatePhase()
        {
            DetectionPhase phase = _bot.Context.Awareness.Phase;
            if (phase == _phase) return false;
            _phase = phase;
            return true;
        }

        private bool Near() => _bot.Context.Player &&
            (_bot.Context.Player.position - _bot.transform.position).sqrMagnitude < 900f;

        private Vector3 _kick, _kickVelocity;

        internal void Impulse(Vector3 point, Vector3 direction, float strength, bool sensor)
        {
            if (!_body || !Near()) return;
            var root = _bot.transform;
            Vector3 local = root.InverseTransformDirection(direction.normalized);
            Vector3 lever = root.InverseTransformDirection(point - _body.position);
            float inertia = _type == EnemyType.Chef ? .63f : _type == EnemyType.Teacher ? 1f : .81f;
            float yaw = Mathf.Clamp(Vector3.Cross(lever, local).y * 2.4f, -1.2f, 1.2f);
            Vector3 torque = new Vector3(local.z, yaw, -local.x);
            _kickVelocity = Vector3.ClampMagnitude(_kickVelocity + torque *
                (strength * inertia * (sensor ? 185f : 125f)), 320f);
        }

        internal void Pose(float amount)
        {
            PoseLocomotion(amount);
            if (!_posed || (_kick.sqrMagnitude + _kickVelocity.sqrMagnitude) < .00001f) return;
            float dt = Time.deltaTime;
            const float rate = 19f;
            float decay = Mathf.Exp(-rate * dt);
            Vector3 d = (_kickVelocity + rate * _kick) * dt;
            _kick = (_kick + d) * decay;
            _kickVelocity = (_kickVelocity - rate * d) * decay;
            var root = _bot.transform;
            _body.rotation = Quaternion.AngleAxis(_kick.y, root.up) *
                             Quaternion.AngleAxis(_kick.x, root.right) *
                             Quaternion.AngleAxis(_kick.z, root.forward) * _body.rotation;
        }

        private void PoseLocomotion(float amount)
        {
            float dt = Time.deltaTime;
            if (!_body || dt <= 0 || amount <= 0 || !Near()) return;
            if (_type != EnemyType.Teacher)
            {
                PoseChassis(dt, amount);
                return;
            }
            var context = _bot.Context;
            var root = _bot.transform;
            float yaw = root.eulerAngles.y;
            float turn = Mathf.Clamp(Mathf.DeltaAngle(_lastYaw, yaw) / (180f * dt), -1f, 1f);
            _lastYaw = yaw;
            float t = Time.time + _seed;
            bool flying = _type == EnemyType.Guard || _type == EnemyType.SawDrone;
            bool saw = _type == EnemyType.SawDrone;
            bool searching = _phase == DetectionPhase.Lost || context.IsSearchingLastKnown;
            float scan = searching ? 26f * Mathf.Sin(t * 3.2f) : 0f;
            if (_phase == DetectionPhase.Calm)
                scan = Mathf.Sin(t * 1.65f) * Mathf.SmoothStep(0f,1f,Mathf.Sin(t * .75f)) * 14f;
            else if (_phase == DetectionPhase.Suspicious && context.HasInvestigateTarget)
            {
                Vector3 local = root.InverseTransformDirection(context.InvestigatePosition - root.position);
                scan = Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-28f,28f);
            }
            float blend = 1f - Mathf.Exp(-(saw ? 11f : 6f) * dt);
            _scan = Mathf.Lerp(_scan, scan, blend);
            _bank = Mathf.Lerp(_bank, turn, blend);
            _speed = Mathf.Lerp(_speed, Mathf.Clamp01(context.Agent.velocity.magnitude / 5f), blend);
            _bodyPose = _body.localRotation;
            _bodyPosition = _body.localPosition;
            if (_head) _headPose = _head.localRotation;
            _posed = true;
            float lift = flying ? Mathf.Sin(t * (saw ? 4.2f : 1.95f)) * (saw ? .026f : .042f) : 0f;
            _body.position += Vector3.up * (lift * amount);
            float roll = -_bank * (saw ? 12f : flying ? 5f : 1.7f);
            float pitch = flying ? _speed * (saw ? 7f : 3f) : 0f;
            _body.rotation = Quaternion.AngleAxis(roll * amount,root.forward) *
                Quaternion.AngleAxis(pitch * amount,root.right) * _body.rotation;
            Transform sensor = _head ? _head : _body;
            sensor.rotation = Quaternion.AngleAxis((_scan - _bank * 3f) * amount,Vector3.up) * sensor.rotation;
        }

        private void PoseChassis(float dt, float amount)
        {
            var context = _bot.Context;
            var root = _bot.transform;
            float t = Time.time + _seed;
            float yaw = root.eulerAngles.y;
            float turn = Mathf.Clamp(Mathf.DeltaAngle(_lastYaw, yaw) / (180f * dt), -1f, 1f);
            _lastYaw = yaw;
            float oldSpeed = _speed;
            bool drone = _type == EnemyType.SawDrone;
            bool chef = _type == EnemyType.Chef;
            bool attacking = _bot.AnimatorPresenter.IsPlayingAttack();
            float pace = Mathf.Clamp01(context.Agent.velocity.magnitude / 4.5f);
            float response = drone ? 10f : chef ? 6f : 3.8f;
            float blend = 1f - Mathf.Exp(-response * dt);
            _speed = Mathf.Lerp(_speed, pace, blend);
            _bank = Mathf.Lerp(_bank, turn, blend);
            _acceleration = Mathf.Lerp(_acceleration, Mathf.Clamp((_speed - oldSpeed) / dt, -1f, 1f), blend);
            _bodyPose = _body.localRotation;
            _bodyPosition = _body.localPosition;
            if (_head) _headPose = _head.localRotation;
            _posed = true;

            if (chef)
            {
                // Keep track rotation in the animation. Filter only the chassis while rolling.
                bool rolling = !attacking && _speed > .03f;
                if (rolling && _chefRolling)
                {
                    _chefRotation = Quaternion.Slerp(_chefRotation, _bodyPose, 1f - Mathf.Exp(-5f * dt));
                    _body.localRotation = Quaternion.Slerp(_bodyPose, _chefRotation, Mathf.SmoothStep(0f, 1f, _speed * 6f));
                }
                else _chefRotation = _bodyPose;
                _chefRolling = rolling;
                BodyMotion(0f, -_bank * 1.1f, _acceleration * 1.35f, amount * (attacking ? .25f : 1f));
                ScanHead(t, dt, amount, attacking);
                if (!attacking) VentSteam();
            }
            else if (drone)
            {
                float buzz = Mathf.PerlinNoise(t * 3.8f, 1.9f) * 2f - 1f;
                float correction = Mathf.Sin(t * 7.2f) * (.034f + .025f * Mathf.Abs(_bank));
                float motion = attacking ? .42f : 1f;
                BodyMotion((correction + buzz * .047f) * motion,
                    (-_bank * 19f + buzz * 3.4f) * motion,
                    (3.4f * _speed + _acceleration * 7f + Mathf.Sin(t * 6.1f) * 2f) * motion, amount);
            }
            else
            {
                var guard = (GuardEnemy)_bot;
                bool tracking = guard.StateMachine.CurrentStateId == EnemyStateId.Infiltration &&
                                !context.IsSearchingLastKnown && !context.IsAlarmResponder;
                PoseGuard(dt, amount, t, tracking, attacking, turn);
            }
        }

        private void BodyMotion(float lift, float roll, float pitch, float weight)
        {
            var root = _bot.transform;
            _body.position += Vector3.up * (lift * weight);
            _body.rotation = Quaternion.AngleAxis(roll * weight, root.forward) *
                             Quaternion.AngleAxis(pitch * weight, root.right) * _body.rotation;
        }

        private void ScanHead(float t, float dt, float amount, bool attacking)
        {
            if (!_head || attacking) return;
            var context = _bot.Context;
            float goal = 0f;
            if (_phase == DetectionPhase.Suspicious && context.HasInvestigateTarget)
            {
                Vector3 local = _bot.transform.InverseTransformDirection(context.InvestigatePosition - _bot.transform.position);
                goal = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -24f, 24f);
            }
            else if (_phase == DetectionPhase.Lost || context.IsSearchingLastKnown) goal = Mathf.Sin(t * 2.4f) * 19f;
            else if (_phase == DetectionPhase.Calm) goal = Mathf.Sin(t * 1.6f) * 8f * (1f - .5f * _speed);
            _scan = Mathf.Lerp(_scan, goal, 1f - Mathf.Exp(-5f * dt));
            _head.rotation = Quaternion.AngleAxis(_scan * amount, Vector3.up) * _head.rotation;
        }

        private void UpdateGuardFloor()
        {
            if (Time.time < _nextFloorSample) return;
            _nextFloorSample = Time.time + .10f;
            Vector3 at = _bot.transform.position;
            float current = SampleFloor(at, at.y);
            float ahead = SampleFloor(at + _bot.transform.forward * .65f, current);
            _groundCorrection = Mathf.Clamp(Mathf.Lerp(current, ahead, .55f * _speed) - at.y, -.16f, .22f);
        }

        private float SampleFloor(Vector3 at, float fallback)
        {
            int count = _bot.gameObject.scene.GetPhysicsScene().Raycast(at + Vector3.up * .32f, Vector3.down,
                _floorHits, .70f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float height = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = _floorHits[i];
                if (!hit.collider || hit.normal.y < .65f || hit.rigidbody ||
                    hit.collider.transform.IsChildOf(_bot.transform) ||
                    hit.collider.transform.IsChildOf(_bot.Context.Player) ||
                    hit.collider.GetComponentInParent<EnemyBase>()) continue;
                height = Mathf.Max(height, hit.point.y);
            }
            return float.IsNegativeInfinity(height) ? fallback : height;
        }

        private void PoseGuard(float dt, float amount, float t, bool tracking, bool attacking, float turn)
        {
            var root = _bot.transform;
            var context = _bot.Context;
            var agent = context.Agent;
            Vector3 velocity = agent.velocity;
            Vector3 demand = agent.isOnNavMesh && !agent.isStopped ? agent.desiredVelocity : Vector3.zero;
            float thrust = Mathf.Clamp(Vector3.Dot(demand - velocity, root.forward) / 2.5f, -1f, 1f);
            float slope = Mathf.Clamp(Vector3.Dot(velocity - _guardLastVelocity, root.forward) / (dt * 9f), -1f, 1f);
            _guardLastVelocity = velocity;
            _guardThrust = Mathf.Lerp(_guardThrust, thrust, 1f - Mathf.Exp(-13f * dt));
            _guardSteering = Mathf.Lerp(_guardSteering, turn, 1f - Mathf.Exp(-11f * dt));
            _guardMomentum = Mathf.Lerp(_guardMomentum, Mathf.Clamp(.68f * slope + .32f * thrust, -1f, 1f),
                1f - Mathf.Exp(-4.4f * dt));
            // The pods react first; on braking the heavier shell and the side mounts catch up.
            _guardBrake = Mathf.Lerp(_guardBrake, Mathf.Max(0f, -thrust), 1f - Mathf.Exp(-6f * dt));
            _guardRecovery = Mathf.SmoothDamp(_guardRecovery, _guardBrake * 5.8f,
                ref _guardRecoveryVelocity, .21f, 44f, dt);

            float aim = 0f;
            if (tracking && _guardEye && context.Player)
            {
                if (!_guardTarget || _guardTarget.transform != context.Player)
                    _guardTarget = context.Player.GetComponent<CharacterController>();
                Vector3 target = _guardTarget ? _guardTarget.bounds.center : context.Player.position + Vector3.up;
                Vector3 delta = target - _guardEye.position;
                float flat = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
                aim = Mathf.Clamp(-Mathf.Atan2(delta.y, Mathf.Max(.12f, flat)) * Mathf.Rad2Deg * .84f, -24f, 20f);
            }
            _guardAimPitch = Mathf.SmoothDampAngle(_guardAimPitch, aim, ref _guardAimVelocity, .19f, 95f, dt);
            UpdateGuardFloor();
            float motionScale = attacking ? .38f : 1f;
            float lift = _groundCorrection + Mathf.Sin(t * 1.66f) * .047f -
                         _guardBrake * .085f + _guardMomentum * .049f;
            _lift = Mathf.SmoothDamp(_lift, lift, ref _liftVelocity, .25f, .78f, dt);
            float roll = (-_bank * 9f + Mathf.Sin(t * 1.66f + .65f) * .95f) * motionScale;
            float pitch = (2.5f * _speed + _guardMomentum * 7.5f - _guardRecovery) * motionScale;
            BodyMotion(_lift, roll, pitch + _guardAimPitch, amount);
            PoseGuardModules(t, amount, !tracking && !attacking);
        }

        private void PoseGuardModules(float t, float amount, bool moveWeapons)
        {
            _posedModules = true;
            float pitch = Mathf.Sin(t * 1.75f) * 2.1f + _guardMomentum * 3.8f + _guardRecovery * .85f;
            float swivel = Mathf.Sin(t * 1.21f + .5f) * 2.8f + (_guardSteering - _bank) * 4.5f;
            if (moveWeapons)
            {
                SetJoint(_leftModule, ref _leftPose, new Vector3(pitch, swivel - 2f, -_bank * 4.2f), amount);
                SetJoint(_rightModule, ref _rightPose, new Vector3(pitch * .73f, swivel + 2f, _bank * 4.2f), amount);
            }
            else
            {
                if (_leftModule) _leftPose = _leftModule.localRotation;
                if (_rightModule) _rightPose = _rightModule.localRotation;
            }
            float drive = _guardThrust * 14f + _speed * 3f - _guardBrake * 3.2f;
            float side = _guardSteering * 10f;
            SetJoint(_leftThruster, ref _leftThrusterPose,
                new Vector3(drive + side, -side * .54f, side * .43f), amount);
            SetJoint(_rightThruster, ref _rightThrusterPose,
                new Vector3(drive - side, -side * .54f, -side * .43f), amount);
        }

        private void SetJoint(Transform joint, ref Quaternion authored, Vector3 angles, float amount)
        {
            if (!joint) return;
            authored = joint.localRotation;
            var root = _bot.transform;
            joint.rotation = Quaternion.AngleAxis(angles.y * amount, root.up) *
                             Quaternion.AngleAxis(angles.x * amount, root.right) *
                             Quaternion.AngleAxis(angles.z * amount, root.forward) * joint.rotation;
        }

        private void VentSteam()
        {
            if (!_vent || _impacts == null) return;
            float now = Time.time;
            if (now >= _nextSteam)
            {
                _steamEnd = now + .28f;
                _nextSteamCell = now;
                _nextSteam = now + Mathf.Lerp(4.5f, 2.1f, _speed) + .55f * Mathf.PerlinNoise(now, _seed);
            }
            if (now >= _steamEnd || now < _nextSteamCell) return;
            _nextSteamCell = now + .066f;
            var root = _bot.transform;
            Vector3 port = _vent.position - root.forward * .185f + root.up * .19f;
            _impacts.PlaySteam(_bot.Context.Config.DeathSmokePrefab, port - root.right * .13f, -root.forward);
            _impacts.PlaySteam(_bot.Context.Config.DeathSmokePrefab, port + root.right * .13f, -root.forward);
        }
    }
}
