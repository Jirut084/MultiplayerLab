using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Entities
{
    public enum PlayerInputSource
    {
        DirectStarterAssets,    // Driven directly by StarterAssetsInputs (Unity PlayerInput for single-player / basic labs)
        DecoupledDriver         // Driven via IControllable (LocalPlayerInputDriver / AIInputDriver for Local Multiplayer & Combat)
    }

    /// <summary>
    /// Root entity coordinator that binds ThirdPersonController, StarterAssetsInputs, Health, Stamina, Combat, and Visuals.
    /// Handles dash with i-Frames, attack lunge, knockback, pointer aim snap, Fury buffs, and clean KO/reset states.
    /// </summary>
    [RequireComponent(typeof(ThirdPersonController))]
    [RequireComponent(typeof(StarterAssetsInputs))]
    [RequireComponent(typeof(EntityHealth))]
    [RequireComponent(typeof(EntityStamina))]
    [RequireComponent(typeof(EntityCombat))]
    [RequireComponent(typeof(EntityVisuals))]
    public class PlayerEntity : MonoBehaviour, IControllable, IDamageable
    {
        [Header("Input Configuration")]
        [Tooltip("DirectStarterAssets = Direct Unity PlayerInput/StarterAssetsInputs.\nDecoupledDriver = Driven by LocalPlayerInputDriver/AIInputDriver.")]
        [SerializeField] private PlayerInputSource inputSource = PlayerInputSource.DecoupledDriver;

        [Header("Player Settings")]
        [SerializeField] private int playerId = GameConstants.Player1Id;

        [Header("Dash Settings")]
        [SerializeField] private float dashSpeed = GameConstants.DefaultDashSpeed;
        [SerializeField] private float dashDuration = GameConstants.DefaultDashDuration;
        [SerializeField] private float dashCooldown = GameConstants.DefaultDashCooldown;
        [SerializeField] private float dashIFrameDuration = GameConstants.DefaultDashIFrameDuration;

        private ThirdPersonController _thirdPersonController;
        private StarterAssetsInputs _starterInputs;
        private PlayerInput _playerInput;
        private CharacterController _characterController;
        private Animator _animator;
        private EntityHealth _health;
        private EntityStamina _stamina;
        private EntityCombat _combat;
        private EntityVisuals _visuals;

        private float _baseMoveSpeed;
        private float _baseSprintSpeed;
        private Vector3 _baseScale;

        private bool _combatInputLocked;
        private float _lastDashTime = -99f;
        private float _dashEndTime = -99f;
        private bool _dashCooling;
        private Vector3 _dashDirection;

        private Vector3 _impulseVelocity;
        private float _aimLockUntil = -99f;
        private Quaternion _lockedAimRotation;
        private float _furyEndTime = -99f;
        private bool _isFuryActive;

        private Camera _cachedCamera;
        private Coroutine _defeatCoroutine;
        private Coroutine _scalePopCoroutine;
        private bool _initialized;

        public PlayerInputSource InputSource
        {
            get => inputSource;
            set
            {
                if (inputSource == value) return;
                inputSource = value;
                if (_playerInput != null && isActiveAndEnabled) ConfigurePlayerInput();
            }
        }

        public int PlayerId => playerId;
        public bool IsAlive => _health != null && _health.IsAlive;
        public ThirdPersonController ThirdPersonController => _thirdPersonController;
        public StarterAssetsInputs StarterInputs => _starterInputs;
        public EntityHealth Health => _health;
        public EntityStamina Stamina => _stamina;
        public EntityCombat Combat => _combat;
        public EntityVisuals Visuals => _visuals;

        private void Awake()
        {
            _thirdPersonController = GetComponent<ThirdPersonController>();
            _starterInputs = GetComponent<StarterAssetsInputs>();
            _playerInput = GetComponent<PlayerInput>();
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponent<Animator>();
            _health = GetComponent<EntityHealth>();
            _stamina = GetComponent<EntityStamina>();
            _combat = GetComponent<EntityCombat>();
            _visuals = GetComponent<EntityVisuals>();

            _baseScale = transform.localScale;
            UpgradeSnappyMovementDefaults();
            if (inputSource == PlayerInputSource.DecoupledDriver) ConfigurePlayerInput();
        }

        private void UpgradeSnappyMovementDefaults()
        {
            if (_thirdPersonController == null) return;

            if (_thirdPersonController.MoveSpeed <= 2.1f)
            {
                _thirdPersonController.MoveSpeed = GameConstants.DefaultMoveSpeed;
            }
            if (_thirdPersonController.SprintSpeed <= 5.5f)
            {
                _thirdPersonController.SprintSpeed = GameConstants.DefaultSprintSpeed;
            }
            if (_thirdPersonController.RotationSmoothTime > 0.08f)
            {
                _thirdPersonController.RotationSmoothTime = 0.06f;
            }
            if (_thirdPersonController.SpeedChangeRate < 14f)
            {
                _thirdPersonController.SpeedChangeRate = 16f;
            }
            if (_thirdPersonController.JumpTimeout > 0.2f)
            {
                _thirdPersonController.JumpTimeout = 0.15f;
            }

            _baseMoveSpeed = _thirdPersonController.MoveSpeed;
            _baseSprintSpeed = _thirdPersonController.SprintSpeed;
        }

        private void OnEnable()
        {
            if (_combat != null) _combat.OnAttackLunge += HandleAttackLunge;
            GameEvents.OnPlayerDefeated += HandleAnyPlayerDefeated;
        }

        private void OnDisable()
        {
            if (_combat != null) _combat.OnAttackLunge -= HandleAttackLunge;
            GameEvents.OnPlayerDefeated -= HandleAnyPlayerDefeated;
        }

        private void Start()
        {
            if (inputSource == PlayerInputSource.DecoupledDriver) ConfigurePlayerInput();
            if (!_initialized) Initialize(playerId);
        }

        private void ConfigurePlayerInput()
        {
            if (_playerInput == null) return;

            if (inputSource == PlayerInputSource.DecoupledDriver)
            {
                _playerInput.enabled = false;
                ClearStarterInputs();
            }
            else
            {
                _playerInput.enabled = true;
            }
        }

        private void ClearStarterInputs()
        {
            if (_starterInputs == null) return;
            _starterInputs.MoveInput(Vector2.zero);
            _starterInputs.LookInput(Vector2.zero);
            _starterInputs.JumpInput(false);
            _starterInputs.SprintInput(false);
        }

        private void Update()
        {
            UpdateFuryBuff();
            UpdateDashCooldown();

            if (!IsAlive)
            {
                ClearStarterInputs();
                return;
            }

            ApplyMotionForces();

            if (inputSource == PlayerInputSource.DirectStarterAssets && _starterInputs != null && _stamina != null && !_combatInputLocked)
            {
                bool isMoving = _starterInputs.move.sqrMagnitude > 0.001f;
                bool canSprint = _stamina.ProcessStamina(_starterInputs.sprint, isMoving, Time.deltaTime);
                if (_starterInputs.sprint && !canSprint)
                {
                    _starterInputs.SprintInput(false);
                }
            }
        }

        private void LateUpdate()
        {
            if (IsAlive && Time.time < _aimLockUntil)
            {
                transform.rotation = _lockedAimRotation;
            }
        }

        private void UpdateFuryBuff()
        {
            if (!_isFuryActive) return;

            float remaining = _furyEndTime - Time.time;
            if (remaining <= 0f)
            {
                ClearFuryBuff();
            }
            else
            {
                GameEvents.OnBuffStateChanged?.Invoke(playerId, remaining);
            }
        }

        private void UpdateDashCooldown()
        {
            float remaining = Mathf.Max(0f, (_lastDashTime + dashCooldown) - Time.time);
            if (remaining > 0f)
            {
                _dashCooling = true;
                GameEvents.OnAbilityCooldownUpdated?.Invoke(playerId, 3, remaining, dashCooldown);
            }
            else if (_dashCooling)
            {
                _dashCooling = false;
                GameEvents.OnAbilityCooldownUpdated?.Invoke(playerId, 3, 0f, dashCooldown);
            }
        }

        private void ApplyMotionForces()
        {
            if (_characterController == null || !_characterController.enabled) return;

            Vector3 extraDisplacement = Vector3.zero;

            if (Time.time < _dashEndTime)
            {
                extraDisplacement += _dashDirection * (dashSpeed * Time.deltaTime);
            }

            if (_impulseVelocity.sqrMagnitude > 0.02f)
            {
                extraDisplacement += _impulseVelocity * Time.deltaTime;
                _impulseVelocity = Vector3.Lerp(_impulseVelocity, Vector3.zero, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
            else
            {
                _impulseVelocity = Vector3.zero;
            }

            if (extraDisplacement.sqrMagnitude > 0.000001f)
            {
                _characterController.Move(extraDisplacement);
            }
        }

        /// <summary>
        /// Initializes the player entity with a specific player ID (0 = P1, 1 = P2, etc.).
        /// </summary>
        public void Initialize(int id)
        {
            _initialized = true;
            playerId = id;
            _lastDashTime = -99f;
            _dashEndTime = -99f;
            _dashCooling = false;
            _impulseVelocity = Vector3.zero;
            _aimLockUntil = -99f;
            ClearFuryBuff();

            _health.Initialize(playerId);
            if (_stamina != null) _stamina.Initialize(playerId);
            _combat.Initialize(playerId);
            _visuals.Initialize(playerId);

            GameEvents.OnAbilityCooldownUpdated?.Invoke(playerId, 3, 0f, dashCooldown);
            GameEvents.OnPlayerSpawned?.Invoke(playerId, transform);
        }

        public void SetCombatInputLocked(bool locked)
        {
            _combatInputLocked = locked;
            if (locked) ClearStarterInputs();
        }

        /// <summary>
        /// Cleanly resets transform, CharacterController, Animator, Health, Stamina, Cooldowns, and Visuals for a new round.
        /// </summary>
        public void ResetForNewRound(Vector3 position, Quaternion rotation)
        {
            if (_defeatCoroutine != null)
            {
                StopCoroutine(_defeatCoroutine);
                _defeatCoroutine = null;
            }
            if (_scalePopCoroutine != null)
            {
                StopCoroutine(_scalePopCoroutine);
                _scalePopCoroutine = null;
            }

            _impulseVelocity = Vector3.zero;
            _lastDashTime = -99f;
            _dashEndTime = -99f;
            _dashCooling = false;
            _aimLockUntil = -99f;
            ClearFuryBuff();
            ClearStarterInputs();

            if (_characterController != null) _characterController.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = _baseScale;
            Physics.SyncTransforms();
            if (_characterController != null) _characterController.enabled = true;

            if (_thirdPersonController != null) _thirdPersonController.enabled = true;
            if (_animator != null)
            {
                _animator.speed = 1f;
                _animator.Rebind();
                _animator.Update(0f);
            }

            _health.ResetHealth();
            if (_stamina != null) _stamina.ResetStamina();
            if (_combat != null) _combat.ResetCooldowns();
            if (_visuals != null) _visuals.ResetVisuals();

            GameEvents.OnAbilityCooldownUpdated?.Invoke(playerId, 3, 0f, dashCooldown);
            GameEvents.OnPlayerSpawned?.Invoke(playerId, transform);
        }

        public void ApplyFuryBuff(float duration)
        {
            _isFuryActive = true;
            _furyEndTime = Time.time + duration;
            if (_thirdPersonController != null)
            {
                _thirdPersonController.MoveSpeed = _baseMoveSpeed * GameConstants.FurySpeedMultiplier;
                _thirdPersonController.SprintSpeed = _baseSprintSpeed * GameConstants.FurySpeedMultiplier;
            }
            if (_combat != null) _combat.SetDamageMultiplier(GameConstants.FuryDamageMultiplier);
            if (_visuals != null) _visuals.SetFuryVisual(true);
            GameEvents.OnBuffStateChanged?.Invoke(playerId, duration);
        }

        public void ClearFuryBuff()
        {
            _isFuryActive = false;
            _furyEndTime = -99f;
            if (_thirdPersonController != null && _baseMoveSpeed > 0f)
            {
                _thirdPersonController.MoveSpeed = _baseMoveSpeed;
                _thirdPersonController.SprintSpeed = _baseSprintSpeed;
            }
            if (_combat != null) _combat.SetDamageMultiplier(1f);
            if (_visuals != null) _visuals.SetFuryVisual(false);
            GameEvents.OnBuffStateChanged?.Invoke(playerId, 0f);
        }

        public void TriggerScalePop(float peakScale = 1.12f, float duration = 0.18f)
        {
            if (!gameObject.activeInHierarchy) return;
            if (_scalePopCoroutine != null) StopCoroutine(_scalePopCoroutine);
            _scalePopCoroutine = StartCoroutine(ScalePopRoutine(peakScale, duration));
        }

        private IEnumerator ScalePopRoutine(float peakScale, float duration)
        {
            float half = duration * 0.5f;
            yield return Ease.Tween(half, t =>
            {
                transform.localScale = Vector3.Lerp(_baseScale, _baseScale * peakScale, t);
            }, Ease.OutBack, false);
            yield return Ease.Tween(half, t =>
            {
                transform.localScale = Vector3.Lerp(_baseScale * peakScale, _baseScale, t);
            }, Ease.OutCubic, false);
            transform.localScale = _baseScale;
            _scalePopCoroutine = null;
        }

        /// <summary>
        /// Routes movement, jump, dash, combat, and stamina-checked sprint to the character components.
        /// </summary>
        public void ProcessInput(in EntityInputPayload payload)
        {
            if (!IsAlive || _combatInputLocked)
            {
                ClearStarterInputs();
                return;
            }

            if (inputSource != PlayerInputSource.DecoupledDriver) return;

            if (_starterInputs != null)
            {
                _starterInputs.MoveInput(payload.MoveDirection);
                _starterInputs.JumpInput(payload.JumpAction);
            }

            if (_stamina != null && _starterInputs != null)
            {
                bool isMoving = _starterInputs.move.sqrMagnitude > 0.001f;
                bool canSprint = _stamina.ProcessStamina(payload.SprintAction, isMoving, Time.deltaTime);
                _starterInputs.SprintInput(canSprint);
            }

            if (payload.DashAction && Time.time >= _lastDashTime + dashCooldown)
            {
                ExecuteDash(payload.MoveDirection);
            }

            bool anyAttack = payload.PrimaryAction || payload.SecondaryAction || payload.ThirdAction;
            if (anyAttack && payload.UseAimRotation && payload.AimDirection.sqrMagnitude > 0.001f)
            {
                Vector3 lookDir = new Vector3(payload.AimDirection.x, 0f, payload.AimDirection.y).normalized;
                _lockedAimRotation = Quaternion.LookRotation(lookDir, Vector3.up);
                _aimLockUntil = Time.time + 0.22f;
                transform.rotation = _lockedAimRotation;
            }

            if (_combat != null)
            {
                _combat.ProcessCombat(
                    payload.PrimaryAction,
                    payload.SecondaryAction,
                    payload.ThirdAction
                );
            }
        }

        private void ExecuteDash(Vector2 moveInput)
        {
            _lastDashTime = Time.time;
            _dashEndTime = Time.time + dashDuration;

            if (moveInput.sqrMagnitude > 0.02f)
            {
                if (_cachedCamera == null) _cachedCamera = Camera.main;
                float camYaw = _cachedCamera != null ? _cachedCamera.transform.eulerAngles.y : GameConstants.CameraIsometricYaw;
                Vector3 localDir = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
                _dashDirection = (Quaternion.Euler(0f, camYaw, 0f) * localDir).normalized;
            }
            else
            {
                _dashDirection = transform.forward;
                _dashDirection.y = 0f;
                if (_dashDirection.sqrMagnitude < 0.001f) _dashDirection = Vector3.forward;
                _dashDirection.Normalize();
            }

            _lockedAimRotation = Quaternion.LookRotation(_dashDirection, Vector3.up);
            _aimLockUntil = Time.time + dashDuration;
            transform.rotation = _lockedAimRotation;

            if (_health != null) _health.TriggerInvulnerability(dashIFrameDuration);
            if (_visuals != null) _visuals.TriggerDodgeFlash(dashIFrameDuration);

            GameEvents.OnAbilityCast?.Invoke(playerId, transform.position + Vector3.up * 0.4f, transform.rotation, 3);
        }

        private void HandleAttackLunge(float lungeSpeed)
        {
            if (!IsAlive) return;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.001f)
            {
                _impulseVelocity += forward.normalized * lungeSpeed;
            }
        }

        public void TakeDamage(DamageData damageData)
        {
            if (_health == null) return;

            bool damaged = _health.TryTakeDamage(damageData);
            if (damaged && damageData.KnockbackForce > 0.01f && IsAlive)
            {
                Vector3 pushDir = damageData.HitNormal;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f)
                {
                    pushDir = (transform.position - damageData.HitPoint);
                    pushDir.y = 0f;
                }
                if (pushDir.sqrMagnitude > 0.001f)
                {
                    _impulseVelocity += pushDir.normalized * damageData.KnockbackForce;
                }
            }
        }

        private void HandleAnyPlayerDefeated(int defeatedId)
        {
            if (defeatedId != playerId) return;

            ClearStarterInputs();
            _impulseVelocity = Vector3.zero;
            _dashEndTime = -99f;
            _aimLockUntil = -99f;

            if (_thirdPersonController != null) _thirdPersonController.enabled = false;
            if (_characterController != null) _characterController.enabled = false;
            if (_visuals != null) _visuals.SetDefeatedVisual(true);

            if (_defeatCoroutine != null) StopCoroutine(_defeatCoroutine);
            _defeatCoroutine = StartCoroutine(CollapseRoutine());
        }

        private IEnumerator CollapseRoutine()
        {
            if (_animator != null) _animator.speed = 0f;

            Quaternion startRot = transform.rotation;
            Quaternion endRot = startRot * Quaternion.Euler(84f, 0f, 10f);
            Vector3 startPos = transform.position;
            Vector3 endPos = new Vector3(startPos.x, Mathf.Max(0.18f, startPos.y + 0.18f), startPos.z);

            yield return Ease.Tween(0.32f, t =>
            {
                transform.rotation = Quaternion.Slerp(startRot, endRot, t);
                transform.position = Vector3.Lerp(startPos, endPos, t);
            }, Ease.OutCubic, false);

            _defeatCoroutine = null;
        }
    }
}
