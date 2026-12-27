using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Utilities.InputManagement;
using Cinemachine;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter
{
    public sealed class PlayerCamera : MonoBehaviour
    {
        [SerializeField] private Transform lookPivot;
        [SerializeField] private Transform gameplayVirtualCamera;
        [SerializeField] private CinemachineVirtualCamera gameplayVirtualCameraComponent;
        [SerializeField] private Camera lookCamera;
        [SerializeField] private CinemachineBrain lookBrain;

        [Header("First person motion")]
        [SerializeField, Range(0, 1)] private float motionIntensity = 1f;
        [SerializeField, Range(0, .03f)] private float walkBob = .009f;
        [SerializeField, Range(0, .04f)] private float sprintBob = .016f;
        [SerializeField, Range(0, .01f)] private float idleBreath = .0025f;
        [SerializeField, Range(0, 3)] private float strafeRoll = 1.15f;
        [SerializeField, Range(0, .1f)] private float landingDip = .055f;
        [SerializeField, Range(0, .05f)] private float stopDrift = .019f;
        [SerializeField, Range(0, 10)] private float sprintFov = 4f;
        [SerializeField, Range(0, 3)] private float handLagDegrees = 1.1f;
        [SerializeField, Range(0, .01f)] private float handBreath = .003f;

        private PlayerFirstPersonWeapons _hands;
        private Vector3 _baseOffset, _motionOffset;
        private Vector2 _turnLag, _lastAngles;
        private bool _tracked;
        private float _stride, _breathing, _gait, _run, _side, _focus, _rest;
        private float _impact, _impactVelocity, _brake, _brakeVelocity, _lastRun;

        private Player _player;
        private IInputService _input;
        private PlayerConfig _config;
        private PlayerCameraController _controller;
        private PlayerWeaponVisualFollow _weaponVisualFollow;
        private Vector3 _offsetVelocity;
        private float _currentFov;
        private float _lean;
        private float _leanVelocity;
        private float _slidePose;
        private Vector3 _standingPivot;
        private Vector3 _shakePosition;
        private Vector3 _shakeEuler;

        // Pitch/yaw and rear travel share the same critically damped impulse.
        private Vector3 _fireOffset, _fireVelocity;
        private float _fireRate = 22f;

        public Transform LookPivot => lookPivot;
        public Transform GameplayVirtualCamera => gameplayVirtualCamera;
        public CinemachineVirtualCamera GameplayVirtualCameraComponent => gameplayVirtualCameraComponent;
        public Camera LookCamera => lookCamera;
        public CinemachineBrain LookBrain => lookBrain;
        public Player Player => _player;
        public bool IsAiming { get; private set; }

        public void Initialize(Player player, IInputService input, PlayerConfig config)
        {
            _player = player;
            _hands = player.GetComponent<PlayerFirstPersonWeapons>();
            _input = input;
            _config = config;
            _standingPivot = lookPivot.localPosition;
            _controller = new PlayerCameraController(player.transform, lookPivot, config);
            _currentFov = config.CameraDefaultFov;
            _shakePosition = Vector3.zero;
            _shakeEuler = Vector3.zero;
            ConfigureForGameplay();
        }

        public void SyncFromTransforms()
        {
            _controller?.SyncFromBody();
        }

        public void SetWeaponVisualFollow(PlayerWeaponVisualFollow weaponVisualFollow)
        {
            _weaponVisualFollow = weaponVisualFollow;
        }

        public void AddStationImpulse(float intensity)
        {
            _shakeEuler += new Vector3(.38f, 0, -.22f) * Mathf.Clamp01(intensity);
            _shakePosition += Vector3.down * (.018f * Mathf.Clamp01(intensity));
        }

        public void AddFireShake()
        {
            if (_player?.Combat?.Weapons.CurrentWeapon is not Weapon.Weapon weapon) return;
            Vector2 impulse = weapon.LastKick;
            _fireRate = 1f / weapon.PeakTime;
            // Velocity giving the desired peak at t = 1 / rate, independent of frame time.
            _fireVelocity += new Vector3(impulse.x, impulse.y, weapon.Travel) * (2.718282f * _fireRate);
            float strength = Mathf.Min(1.3f, impulse.x) * (IsAiming ? _config.CameraAimFireShakeMultiplier : 1f);
            _shakeEuler.z += Mathf.Clamp(-impulse.y * .78f + Random.Range(-.14f, .14f) * strength, -.49f, .49f);
            _shakePosition += new Vector3(impulse.y * -.2f, .16f, -.31f) *
                              (_config.CameraFireShakePosition * strength);
        }

        private void StepKick(float dt)
        {
            float decay = Mathf.Exp(-_fireRate * dt);
            Vector3 step = (_fireVelocity + _fireOffset * _fireRate) * dt;
            _fireOffset = (_fireOffset + step) * decay;
            _fireVelocity = (_fireVelocity - step * _fireRate) * decay;
        }

        public void ConfigureForGameplay()
        {
            _fireOffset = _fireVelocity = Vector3.zero;
            if (lookBrain != null)
                lookBrain.enabled = false;

            if (lookCamera != null)
            {
                lookCamera.enabled = true;
                lookCamera.nearClipPlane = Mathf.Min(lookCamera.nearClipPlane, .038f);
                lookCamera.transform.SetParent(lookPivot, false);
                lookCamera.transform.localPosition = _baseOffset = _config.CameraDefaultOffset;
                _tracked = false;
                lookCamera.transform.localRotation = Quaternion.identity;
                lookCamera.fieldOfView = _currentFov > 0f ? _currentFov : 60f;
            }

            if (gameplayVirtualCameraComponent != null)
                gameplayVirtualCameraComponent.enabled = false;

            if (gameplayVirtualCamera != null)
                gameplayVirtualCamera.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_controller == null || _player == null || _player.IsControlLocked)
                return;

            IsAiming = !_player.UsingSupply && _input.IsAimHeld;
            _controller.Tick(
                _input.LookDelta,
                IsAiming,
                !_player.UsingSupply && _input.IsShootHeld,
                _player.PlanarMoveDirection,
                Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (_controller == null || _player == null || _player.IsControlLocked)
                return;

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;
            _controller.Apply();
            UpdatePosture(deltaTime);
            StepKick(deltaTime);
            UpdateMotion(deltaTime);
            UpdateCameraRig(deltaTime);
            _weaponVisualFollow?.Tick(deltaTime);
        }

        private void UpdatePosture(float deltaTime)
        {
            Vector3 pivot = _standingPivot;

            if (_player.IsCrouching)
                pivot.y -= (_config.StandingHeight - _config.CrouchHeight) * 0.5f;

            _slidePose = Mathf.MoveTowards(_slidePose, _player.IsSliding ? 1f : 0f, deltaTime * _config.SlidePoseSpeed);
            pivot.y -= _config.SlideCameraDip * _slidePose;

            float target = _input.LeanInput * _config.LeanDistance;
            _lean = Mathf.SmoothDamp(_lean, target, ref _leanVelocity, _config.LeanSmoothTime, Mathf.Infinity, deltaTime);
            Vector3 cameraOffset = IsAiming ? _config.CameraAimOffset : _config.CameraDefaultOffset;
            Vector3 origin = transform.TransformPoint(pivot) + lookPivot.rotation * cameraOffset;
            Vector3 direction = transform.right * Mathf.Sign(_lean);

            if (Mathf.Abs(_lean) > 0f && Physics.SphereCast(origin, 0.16f, direction, out RaycastHit hit,
                    Mathf.Abs(_lean), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                _lean = Mathf.Sign(_lean) * Mathf.Max(0f, hit.distance - 0.02f);

            lookPivot.localPosition = pivot + Vector3.right * _lean;
            lookPivot.localRotation *= Quaternion.Euler(0f, 0f, -_config.LeanAngle * _lean / _config.LeanDistance - _config.SlideCameraRoll * _slidePose);
        }

        private void UpdateMotion(float dt)
        {
            Vector3 velocity = _player.CharacterController.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude / Mathf.Max(.1f, _config.Speed);
            bool walking = _player.IsGrounded && !_player.IsSliding;
            float pace = walking ? Mathf.Clamp01(speed) : 0f;
            float run = _player.IsSprinting && !IsAiming ? pace : 0f;
            float smooth = 1f - Mathf.Exp(-10f * dt);
            _gait = Mathf.Lerp(_gait, pace, smooth);
            _run = Mathf.Lerp(_run, run, smooth);
            _side = Mathf.Lerp(_side, pace * _player.StrafeInput, smooth);
            _focus = Mathf.Lerp(_focus, IsAiming ? 1f : 0f, smooth);
            _rest = Mathf.Lerp(_rest, walking ? 1f - pace : 0f, smooth);
            _stride = (_stride + dt * _gait * Mathf.Lerp(5.6f, 8.3f, _run)) % (2f * Mathf.PI);
            _breathing = (_breathing + dt * 1.65f) % (2f * Mathf.PI);

            // Critically damped impulses peak shortly after contact.
            if (_tracked && _player.JustLanded)
                _impactVelocity = 41f * Mathf.Clamp01(_player.LandingStrength);
            if (_tracked && walking && _lastRun > .65f && pace < .2f)
                _brakeVelocity = 35f * _lastRun;
            _lastRun = run;
            _impact = Mathf.SmoothDamp(_impact, 0f, ref _impactVelocity, .13f, Mathf.Infinity, dt);
            _brake = Mathf.SmoothDamp(_brake, 0f, ref _brakeVelocity, .15f, Mathf.Infinity, dt);

            Vector2 angles = new Vector2(lookPivot.localEulerAngles.x, _player.transform.eulerAngles.y);
            Vector2 turn = _tracked ? new Vector2(Mathf.DeltaAngle(_lastAngles.x, angles.x),
                Mathf.DeltaAngle(_lastAngles.y, angles.y)) : Vector2.zero;
            _lastAngles = angles;
            _tracked = true;
            _turnLag = Vector2.Lerp(_turnLag, Vector2.ClampMagnitude(turn / (220f * dt), 1f),
                1f - Mathf.Exp(-15f * dt));

            float strength = motionIntensity * (1f - .85f * _focus);
            float breath = Mathf.Sin(_breathing) * _rest;
            float bob = _gait * Mathf.Lerp(walkBob, sprintBob, _run);
            _motionOffset = strength * new Vector3(.48f * bob * Mathf.Sin(_stride),
                breath * idleBreath - bob * Mathf.Cos(2f * _stride) - landingDip * _impact,
                stopDrift * _brake);
            if (_hands != null)
                _hands.ApplyViewMotion(-_turnLag * (handLagDegrees * strength), breath * handBreath * strength, _fireOffset);
        }


        private void UpdateCameraRig(float deltaTime)
        {
            if (lookCamera == null)
                return;

            float shakeT = 1f - Mathf.Exp(-Mathf.Max(0.01f, _config.CameraFireShakeReturnSpeed) * deltaTime);
            _shakePosition = Vector3.Lerp(_shakePosition, Vector3.zero, shakeT);
            _shakeEuler = Vector3.Lerp(_shakeEuler, Vector3.zero, shakeT);

            Vector3 targetOffset = IsAiming ? _config.CameraAimOffset : _config.CameraDefaultOffset;
            _baseOffset = Vector3.SmoothDamp(
                _baseOffset,
                targetOffset + _shakePosition,
                ref _offsetVelocity,
                _config.CameraOffsetSmoothTime);
            lookCamera.transform.localPosition = _baseOffset + _motionOffset;
            float roll = -strafeRoll * _side * motionIntensity * (1f - .85f * _focus);
            Vector3 kick = new Vector3(-_fireOffset.x, _fireOffset.y, roll);
            lookCamera.transform.localRotation = Quaternion.Euler(_shakeEuler + kick);

            float targetFov = IsAiming ? _config.CameraAimFov : _config.CameraDefaultFov;
            if (!IsAiming && !_player.IsSliding) targetFov += sprintFov * _run * motionIntensity;
            targetFov += _config.SlideFovBoost * _slidePose;
            _currentFov = Mathf.Lerp(_currentFov, targetFov, 1f - Mathf.Exp(-_config.CameraFovLerpSpeed * deltaTime));
            lookCamera.fieldOfView = _currentFov;
        }
    }
}
