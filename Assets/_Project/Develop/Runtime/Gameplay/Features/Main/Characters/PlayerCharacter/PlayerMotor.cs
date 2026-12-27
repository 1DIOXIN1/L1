using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter
{
    public sealed class PlayerMotor
    {
        private readonly CharacterController _characterController;
        private readonly Transform _transform;
        private readonly Transform _viewTransform;
        private readonly PlayerConfig _config;

        private Vector3 _moveInput;
        private float _verticalVelocity;
        private bool _jumpRequested;
        private float _stamina;
        private float _staminaRecoveryTimer;
        private float _freeSprintUntil;
        private bool _isCrouching;
        private bool _sprintHeld;
        private readonly float _standingRadius;
        private float _slideTime;
        private Vector3 _slideDirection;

        public PlayerMotor(
            CharacterController characterController,
            Transform transform,
            Transform viewTransform,
            PlayerConfig config)
        {
            _characterController = characterController;
            _transform = transform;
            _viewTransform = viewTransform;
            _config = config;
            _stamina = config.MaxStamina;
            _standingRadius = characterController.radius;

            ApplyCharacterHeight(config.StandingHeight);
            SnapToGround();
        }

        public bool HasStimulant => Time.time < _freeSprintUntil;
        public float Stamina => _stamina;
        public float MaxStamina => _config.MaxStamina;
        public bool IsSliding => _slideTime > 0f;
        public bool IsCrouching => _isCrouching;
        public bool IsSprinting { get; private set; }
        public float PlanarSpeed { get; private set; }
        public bool IsMovingHorizontally { get; private set; }
        public bool IsGrounded => _characterController != null && _characterController.isGrounded;
        public uint JumpSequence { get; private set; }
        public float JumpAirTime { get; private set; }
        public bool JustLanded { get; private set; }
        public float LandingStrength { get; private set; }
        public float StrafeInput => _moveInput.x;
        public Vector3 PlanarMoveDirection { get; private set; }

        public void SetMoveInput(Vector3 move)
        {
            _moveInput = Vector3.ClampMagnitude(move, 1f);
        }

        public void SetSprintHeld(bool held)
        {
            _sprintHeld = held;
        }

        public bool TryPreventStaminaDrain(float duration)
        {
            if (Time.time < _freeSprintUntil || duration <= 0f)
                return false;

            _freeSprintUntil = Time.time + duration;
            return true;
        }

        public void Jump()
        {
            if (_characterController.isGrounded == false || _isCrouching)
                return;

            _jumpRequested = true;
            _verticalVelocity = Mathf.Sqrt(_config.JumpHeight * -2f * _config.Gravity);
            JumpAirTime = 2f * _verticalVelocity / -_config.Gravity;
        }

        public void ToggleCrouch(bool sprintHeld)
        {
            if (_slideTime > 0f || (_isCrouching && !CanStand()))
                return;

            _sprintHeld = sprintHeld;

            if (CanSprint() && IsGrounded)
            {
                _slideDirection = GetPlanarMoveDirection().normalized;
                _slideTime = _config.SlideDuration;
            }

            _isCrouching = !_isCrouching;
            ApplyCharacterHeight(_isCrouching ? _config.CrouchHeight : _config.StandingHeight);
        }

        public void Tick(float deltaTime)
        {
            IsSprinting = CanSprint();
            UpdateStamina(deltaTime);

            float speed = _config.Speed;

            if (_isCrouching)
                speed *= _config.CrouchSpeedMultiplier;
            else if (IsSprinting)
                speed *= _config.SprintSpeedMultiplier;

            Vector3 planarMove = GetPlanarMoveDirection();

            if (_slideTime > 0f)
            {
                planarMove = _slideDirection;
                speed = Mathf.Lerp(speed, _config.Speed * _config.SlideSpeedMultiplier, _slideTime / _config.SlideDuration);
                _slideTime = Mathf.Max(0f, _slideTime - deltaTime);
            }

            PlanarMoveDirection = planarMove;
            Vector3 motion = planarMove * speed;

            bool wasGrounded = _characterController.isGrounded;
            if (wasGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;

            _verticalVelocity += _config.Gravity * deltaTime;
            float verticalBeforeMove = _verticalVelocity;
            motion.y = _verticalVelocity;

            Vector3 beforeMove = _transform.position;
            CollisionFlags contacts = _characterController.Move(motion * deltaTime);

            float forwardTravel = Vector3.Dot(_transform.position - beforeMove, _slideDirection);

            if ((contacts & CollisionFlags.Sides) != 0 && forwardTravel < speed * deltaTime * 0.2f)
                _slideTime = 0f;

            bool grounded = _characterController.isGrounded;
            if (_jumpRequested)
            {
                if (!grounded && verticalBeforeMove > 0f)
                    JumpSequence++;

                _jumpRequested = false;
            }

            JustLanded = grounded && wasGrounded == false && verticalBeforeMove < -1.5f;
            LandingStrength = JustLanded
                ? Mathf.InverseLerp(-1.5f, -12f, verticalBeforeMove)
                : 0f;

            Vector3 planarVelocity = _characterController.velocity;
            planarVelocity.y = 0f;
            PlanarSpeed = planarVelocity.magnitude;
            IsMovingHorizontally = planarVelocity.sqrMagnitude > 0.05f ||
                                   (_moveInput.sqrMagnitude > 0.01f && grounded);
        }

        private bool CanSprint()
        {
            return _sprintHeld && _isCrouching == false && _moveInput != Vector3.zero
                   && (_stamina > 0f || Time.time < _freeSprintUntil);
        }

        private void UpdateStamina(float deltaTime)
        {
            if (IsSprinting)
            {
                if (Time.time >= _freeSprintUntil)
                    _stamina = Mathf.Max(0f, _stamina - _config.SprintStaminaSpendPerSecond * deltaTime);

                _staminaRecoveryTimer = _config.StaminaRecoveryDelay;
                return;
            }

            if (_staminaRecoveryTimer > 0f)
            {
                _staminaRecoveryTimer -= deltaTime;
                return;
            }

            _stamina = Mathf.Min(_config.MaxStamina, _stamina + _config.StaminaRecoveryPerSecond * deltaTime);
        }

        private bool CanStand()
        {
            float radius = _standingRadius;
            Vector3 center = _transform.TransformPoint(_characterController.center);
            Vector3 feet = center - Vector3.up * (_characterController.height * 0.5f);
            Vector3 start = feet + Vector3.up * (radius + _characterController.skinWidth);
            Vector3 end = feet + Vector3.up * (_config.StandingHeight - radius);
            Collider[] overhead = Physics.OverlapCapsule(start, end, radius - 0.01f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            foreach (Collider obstacle in overhead)
            {
                if (!obstacle.transform.IsChildOf(_transform))
                    return false;
            }

            return true;
        }

        private void ApplyCharacterHeight(float height)
        {
            float bottomY = GetBottomY();
            _characterController.radius = Mathf.Min(_standingRadius, height * 0.5f);
            _characterController.height = height;
            _characterController.center = new Vector3(
                _characterController.center.x,
                0f,
                _characterController.center.z);
            SetBottomY(bottomY);
        }

        private float GetBottomY()
        {
            return _transform.position.y
                   + _characterController.center.y
                   - _characterController.height * 0.5f;
        }

        private void SetBottomY(float bottomY)
        {
            float positionY = bottomY
                              - _characterController.center.y
                              + _characterController.height * 0.5f;
            _transform.position = new Vector3(_transform.position.x, positionY, _transform.position.z);
        }

        private void SnapToGround()
        {
            RaycastHit[] hits = Physics.RaycastAll(
                _transform.position + Vector3.up * _config.GroundSnapDistance,
                Vector3.down,
                _config.GroundSnapDistance * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.root == _transform)
                    continue;

                SetBottomY(hit.point.y);
                return;
            }
        }

        private Vector3 GetPlanarMoveDirection()
        {
            if (_moveInput.sqrMagnitude < 0.0001f)
                return Vector3.zero;

            Vector3 forward = _transform.forward;
            Vector3 right = _transform.right;

            if (_viewTransform != null)
            {
                Vector3 viewForward = _viewTransform.forward;
                viewForward.y = 0f;
                if (viewForward.sqrMagnitude > 0.001f)
                {
                    forward = viewForward.normalized;
                    right = Vector3.Cross(Vector3.up, forward).normalized;
                }
            }

            return forward * _moveInput.z + right * _moveInput.x;
        }
    }
}
