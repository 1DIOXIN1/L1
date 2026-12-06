using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using _Project.Develop.Runtime.Gameplay.Features.Main.Noise;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Utilities.InputManagement;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter
{
    public class Player : Character
    {
        [SerializeField] private Transform firePoint;
        [SerializeField] private Transform lookPivot;
        [SerializeField] private Transform viewTransform;
        [SerializeField] private Animator animator;
        [SerializeField] private CharacterController characterController;

        [Header("Movement Sounds")]
        [SerializeField] private AudioSource movementAudio;
        [SerializeField] private AudioClip[] footstepSounds;
        [SerializeField] private AudioClip[] jumpSounds;
        [SerializeField] private AudioClip[] landingSounds;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = .85f;
        [SerializeField, Range(0f, 1f)] private float jumpVolume = .85f;
        [SerializeField, Range(0f, 1f)] private float landingVolume = .8f;
        [SerializeField, Min(.1f)] private float walkStepDistance = 1.9f;
        [SerializeField, Min(.1f)] private float sprintStepDistance = 2.15f;
        [SerializeField, Min(.1f)] private float crouchStepDistance = 1.3f;

        private float _stepDistance;
        private int _lastFootstep = -1;
        private int _lastJump = -1;
        private int _lastLanding = -1;
        private IInputService _input;
        private PlayerMotor _motor;
        private PlayerCombatController _combat;
        private PlayerAudio _audio;
        private PlayerNoiseEmitter _noiseEmitter;
        private PlayerWeaponView _weaponView;
        private WeaponInventory _weaponInventory;
        private PlayerControlMode _controlMode = PlayerControlMode.Free;

        public override DamageAffiliation Affiliation => DamageAffiliation.Player;

        public Transform FirePoint => firePoint;
        public Transform LookPivot => lookPivot;
        public Transform ViewTransform => viewTransform != null ? viewTransform : lookPivot;
        public Animator Animator => animator;
        public CharacterController CharacterController => characterController;
        public PlayerCombatController Combat => _combat;
        public float Stamina => _motor?.Stamina ?? 0f;
        public float MaxStamina => _motor?.MaxStamina ?? 0f;
        public bool IsSliding => _motor != null && _motor.IsSliding;
        public bool IsCrouching => _motor != null && _motor.IsCrouching;
        public bool IsSprinting => _motor != null && _motor.IsSprinting;
        public bool IsGrounded => _motor != null && _motor.IsGrounded;
        public uint JumpSequence => _motor?.JumpSequence ?? 0;
        public float JumpAirTime => _motor?.JumpAirTime ?? 0f;
        public bool JustLanded => _motor != null && _motor.JustLanded;
        public float LandingStrength => _motor != null ? _motor.LandingStrength : 0f;
        public float StrafeInput => _motor != null ? _motor.StrafeInput : 0f;
        public Vector3 PlanarMoveDirection => _motor != null ? _motor.PlanarMoveDirection : Vector3.zero;
        public bool IsControlLocked => _controlMode == PlayerControlMode.Locked;
        public PlayerControlMode ControlMode => _controlMode;

        public void Initialize(
            IInputService input,
            PlayerMotor motor,
            PlayerCombatController combat,
            PlayerConfig playerConfig,
            int currentHealth,
            PlayerAudio audio,
            PlayerNoiseEmitter noiseEmitter = null)
        {
            _input = input;
            _motor = motor;
            _combat = combat;
            _noiseEmitter = noiseEmitter;
            _audio = audio;

            InitializeHealth(currentHealth, playerConfig.Health);

            _input.Jump += OnJump;
            _input.Move += OnMove;
            _input.Shoot += OnShoot;
            _input.Reload += OnReload;
            _input.ToggleStunGun += OnToggleStunGun;
            _input.UseGadget += OnUseGadget;
            _input.Crouch += OnCrouch;
        }

        public bool TryPreventStaminaDrain(float duration) =>
            !IsDead && CurrentHealth > 0 && _motor.TryPreventStaminaDrain(duration);

        public void SetWeaponView(PlayerWeaponView weaponView, WeaponInventory weaponInventory)
        {
            ClearWeaponView();

            _weaponView = weaponView;
            _weaponInventory = weaponInventory;

            _weaponInventory.WeaponChanged += OnWeaponViewChanged;
            OnWeaponViewChanged(_weaponInventory.CurrentWeapon);
        }

        public void SetControlMode(PlayerControlMode mode)
        {
            _controlMode = mode;

            if (mode == PlayerControlMode.Free)
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
            }
        }

        private void Update()
        {
            if (_motor == null || _controlMode == PlayerControlMode.Locked)
                return;

            float deltaTime = Time.deltaTime;

            Vector3 positionBeforeMove = transform.position;
            uint jumpBeforeMove = JumpSequence;
            _motor.SetSprintHeld(_input.IsSprintHeld);
            _motor.Tick(deltaTime);
            UpdateMovementAudio(positionBeforeMove, jumpBeforeMove);
            _noiseEmitter?.Tick(deltaTime);

            if (!IsDead)
                _audio.Tick(deltaTime);

            _combat.Tick(deltaTime, _input.IsShootHeld);
        }

        private void UpdateMovementAudio(Vector3 positionBeforeMove, uint jumpBeforeMove)
        {
            if (IsDead || CurrentHealth <= 0)
            {
                _stepDistance = 0f;
                return;
            }
            if (JumpSequence != jumpBeforeMove)
            {
                _stepDistance = 0f;
                PlayMovementSound(jumpSounds, jumpVolume, ref _lastJump);
                return;
            }
            if (JustLanded)
            {
                _stepDistance = 0f;
                PlayMovementSound(landingSounds, landingVolume * Mathf.Lerp(.55f, 1.3f, LandingStrength), ref _lastLanding);
                return;
            }
            Vector3 movement = transform.position - positionBeforeMove;
            movement.y = 0f;
            float distance = movement.magnitude;
            if (!IsGrounded || distance < .001f || distance > 3f)
            {
                _stepDistance = 0f;
                return;
            }
            _stepDistance += distance;
            float stride = IsCrouching ? crouchStepDistance : IsSprinting ? sprintStepDistance : walkStepDistance;
            if (_stepDistance < stride)
                return;
            _stepDistance %= stride;
            float volume = footstepVolume * (IsCrouching ? .45f : IsSprinting ? 1.12f : 1f);
            PlayMovementSound(footstepSounds, volume, ref _lastFootstep);
        }

        private void PlayMovementSound(AudioClip[] clips, float volume, ref int lastIndex)
        {
            if (movementAudio == null || clips == null || clips.Length == 0)
                return;
            int index = UnityEngine.Random.Range(0, clips.Length > 1 && lastIndex >= 0 ? clips.Length - 1 : clips.Length);
            if (clips.Length > 1 && lastIndex >= 0 && index >= lastIndex)
                index++;
            lastIndex = index;
            if (clips[index] != null)
                movementAudio.PlayOneShot(clips[index], Mathf.Clamp01(volume));
        }

        private void OnDestroy()
        {
            ClearWeaponView();

            if (_input == null)
                return;

            _input.Jump -= OnJump;
            _input.Move -= OnMove;
            _input.Shoot -= OnShoot;
            _input.Reload -= OnReload;
            _input.ToggleStunGun -= OnToggleStunGun;
            _input.UseGadget -= OnUseGadget;
            _input.Crouch -= OnCrouch;
        }

        private void OnWeaponViewChanged(IWeapon weapon)
        {
            _weaponView?.Show(weapon);
            _audio.SetWeapon(weapon);
        }

        private void ClearWeaponView()
        {
            if (_weaponInventory != null)
            {
                _weaponInventory.WeaponChanged -= OnWeaponViewChanged;
                _weaponInventory = null;
            }

            _audio?.SetWeapon(null);
            _weaponView?.Clear();
            _weaponView = null;
        }

        private void OnCrouch()
        {
            if (_controlMode == PlayerControlMode.Locked)
                return;

            _motor.ToggleCrouch(_input.IsSprintHeld);
        }

        private void OnJump()
        {
            if (_controlMode == PlayerControlMode.Locked)
                return;

            _motor.Jump();
        }

        private void OnShoot()
        {
            if (_controlMode == PlayerControlMode.Locked)
                return;

            _combat.OnShootPressed();
        }

        private void OnToggleStunGun()
        {
            if (!IsControlLocked && !IsDead)
                _combat.Weapons.ToggleStunGun();
        }

        private void OnReload()
        {
            if (_controlMode == PlayerControlMode.Locked)
                return;

            _combat.Reload();
        }

        private void OnUseGadget()
        {
            if (_controlMode == PlayerControlMode.Locked)
                return;

            _combat.UseGadget();
        }

        private void OnMove(Vector3 move)
        {
            if (_controlMode == PlayerControlMode.Locked)
                return;

            _motor.SetMoveInput(move);
        }
    }
}
