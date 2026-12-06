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
        private float _heightVelocity;
        private bool _jumpRequested;
        private float _stamina;
        private float _staminaRecoveryTimer;
        private float _freeSprintUntil;
        private bool _isCrouching;
        private bool _sprintHeld;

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

            ApplyCharacterHeight(config.StandingHeight);
            SnapToGround();
        }

        public float Stamina => _stamina;
        public float MaxStamina => _config.MaxStamina;
        public bool IsCrouching => _isCrouching;
        public bool IsSprinting { get; private set; }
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

        public void ToggleCrouch()
        {
            _isCrouching = !_isCrouching;
        }

        public void Tick(float deltaTime)
        {
            UpdateCharacterHeight(deltaTime);
            IsSprinting = CanSprint();
            UpdateStamina(deltaTime);

            float speed = _config.Speed;

            if (_isCrouching)
                speed *= _config.CrouchSpeedMultiplier;
            else if (IsSprinting)
                speed *= _config.SprintSpeedMultiplier;

            Vector3 planarMove = GetPlanarMoveDirection();
            PlanarMoveDirection = planarMove;
            Vector3 motion = planarMove * speed;

            bool wasGrounded = _characterController.isGrounded;
            if (wasGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;

            _verticalVelocity += _config.Gravity * deltaTime;
            float verticalBeforeMove = _verticalVelocity;
            motion.y = _verticalVelocity;

            _characterController.Move(motion * deltaTime);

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

        private void UpdateCharacterHeight(float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            float targetHeight = _isCrouching ? _config.CrouchHeight : _config.StandingHeight;
            if (Mathf.Abs(_characterController.height - targetHeight) <= 0.001f)
            {
                _heightVelocity = 0f;
                if (_characterController.height != targetHeight)
                    ApplyCharacterHeight(targetHeight);
                return;
            }

            float height = Mathf.SmoothDamp(
                _characterController.height,
                targetHeight,
                ref _heightVelocity,
                Mathf.Max(0.01f, _config.CrouchHeightSmoothTime),
                Mathf.Infinity,
                deltaTime);
            ApplyCharacterHeight(height);
        }

        private void ApplyCharacterHeight(float height)
        {
            float bottomY = GetBottomY();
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
                _config.GroundSnapDistance * 2f);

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
