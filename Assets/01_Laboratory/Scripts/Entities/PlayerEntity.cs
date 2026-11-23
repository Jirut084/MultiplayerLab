using UnityEngine;
using StarterAssets;
using DG333.Core;
using DG333.Events;
using DG333.Presentation;

namespace DG333.Entities
{
    /// <summary>
    /// ตัวละครผู้เล่นโหมด Local (ไม่มี Mirror) — รวม Health / Stamina / Combat ของ lab_01 ไว้ในที่เดียว
    /// ใช้กติกากลางชุดเดียวกับ Online (StaminaModel, MeleeCombat) และยิง GameEvents เหมือนกัน
    /// จึงใช้ UI / VFX / กล้องชุดเดียวกันได้โดยไม่ต้องแก้
    /// </summary>
    [RequireComponent(typeof(ThirdPersonController))]
    [RequireComponent(typeof(StarterAssetsInputs))]
    [RequireComponent(typeof(CharacterController))]
    public class PlayerEntity : MonoBehaviour, IControllable, IDamageable
    {
        [SerializeField] private int _maxHealth = GameConstants.DefaultMaxHealth;

        [Header("Secondary Action (Projectile)")]
        [SerializeField] private GameObject _projectilePrefab;
        [SerializeField] private int _projectileDamage = 20;
        [SerializeField] private float _projectileSpeed = 16f;
        [SerializeField] private float _projectileLifetime = 1.5f;
        [SerializeField] private float _projectileCooldown = 0.35f;
        [SerializeField] private Vector3 _projectileSpawnOffset = new Vector3(0f, 1.2f, 0.8f);

        private readonly StaminaModel _stamina = new StaminaModel();
        private readonly MeleeCombat _combat = new MeleeCombat();

        private ThirdPersonController _controller;
        private StarterAssetsInputs _inputs;
        private CharacterController _characterController;
        private PlayerVisuals _visuals;

        private int _playerIndex = -1;
        private int _health;
        private float _lastPublishedStamina = -1f;
        private float _lastProjectileTime = -99f;

        public int PlayerIndex => _playerIndex;
        public int CurrentHealth => _health;
        public int MaxHealth => _maxHealth;
        public bool IsDead => _health <= 0;

        private void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            _inputs = GetComponent<StarterAssetsInputs>();
            _characterController = GetComponent<CharacterController>();
            _visuals = GetComponent<PlayerVisuals>();
            _health = _maxHealth;
        }

        /// <summary>กำหนดลำดับผู้เล่น (0..3) และแจ้งระบบ UI/กล้อง</summary>
        public void Initialize(int playerIndex)
        {
            _playerIndex = playerIndex;
            name = "Player_" + (playerIndex + 1);

            _health = _maxHealth;
            _stamina.Reset();
            _combat.Reset();
            _lastProjectileTime = -99f;
            if (_visuals != null) _visuals.Initialize(playerIndex);

            GameEvents.OnPlayerSpawned?.Invoke(_playerIndex, gameObject);
            GameEvents.OnPlayerHealthChanged?.Invoke(_playerIndex, _health, _maxHealth);
            PublishStamina();
        }

        public void ProcessInput(in EntityInputPayload payload)
        {
            if (IsDead)
            {
                if (_inputs != null)
                {
                    _inputs.MoveInput(Vector2.zero);
                    _inputs.SprintInput(false);
                    _inputs.JumpInput(false);
                }
                return;
            }

            if (_inputs != null)
            {
                _inputs.MoveInput(payload.MoveDirection);
                _inputs.JumpInput(payload.JumpAction);
            }

            bool isMoving = _inputs != null && _inputs.move.sqrMagnitude > 0.001f;
            bool canSprint = _stamina.Tick(payload.SprintAction, isMoving, Time.deltaTime, Time.time);
            if (_inputs != null) _inputs.SprintInput(canSprint);

            if (!Mathf.Approximately(_stamina.Current, _lastPublishedStamina)) PublishStamina();

            if (payload.PrimaryAction)
            {
                // Primary: Melee Cleave Combo และแสดง Cleave Slash Effect
                if (_combat.TryCleave(transform, _playerIndex, Time.time, out var pos, out var rot))
                {
                    GameEvents.OnAbilityCast?.Invoke(_playerIndex, pos, rot, MeleeCombat.CleaveAbilityId);
                }
            }

            if (payload.SecondaryAction)
            {
                // Secondary: ยิงกระสุน (Local Projectile)
                FireProjectile();
            }

            if (payload.ThirdAction)
            {
                // Third: AoE Burst 360° และแสดง AoE Burst Effect
                if (_combat.TryAoe(transform, _playerIndex, Time.time, out var pos, out var rot))
                {
                    GameEvents.OnAbilityCast?.Invoke(_playerIndex, pos, rot, MeleeCombat.AoeAbilityId);
                }
            }
        }

        private void FireProjectile()
        {
            if (_projectilePrefab == null || Time.time < _lastProjectileTime + _projectileCooldown) return;
            _lastProjectileTime = Time.time;

            Vector3 position = transform.position + transform.rotation * _projectileSpawnOffset;
            var bullet = Instantiate(_projectilePrefab, position, transform.rotation);
            if (bullet.TryGetComponent<LocalProjectile>(out var projectile))
            {
                projectile.Initialize(transform, _playerIndex, _projectileDamage, _projectileSpeed, _projectileLifetime);
            }
        }

        public void ApplyDamage(in DamageData data)
        {
            if (IsDead) return;

            _health = Mathf.Max(0, _health - data.Amount);
            GameEvents.OnPlayerDamaged?.Invoke(_playerIndex, data.Amount, data.HitPoint);
            GameEvents.OnPlayerHealthChanged?.Invoke(_playerIndex, _health, _maxHealth);

            if (_health <= 0)
            {
                GameEvents.OnPlayerDied?.Invoke(_playerIndex, data.AttackerId);
                if (_inputs != null)
                {
                    _inputs.MoveInput(Vector2.zero);
                    _inputs.SprintInput(false);
                    _inputs.JumpInput(false);
                }
                _controller.enabled = false;
            }
        }

        public bool Heal(int amount)
        {
            if (IsDead || amount <= 0 || _health >= _maxHealth) return false;
            int prev = _health;
            _health = Mathf.Min(_maxHealth, _health + amount);
            int healed = _health - prev;
            if (healed > 0)
            {
                GameEvents.OnPlayerHealthChanged?.Invoke(_playerIndex, _health, _maxHealth);
                return true;
            }
            return false;
        }

        /// <summary>เริ่มรอบใหม่: คืน HP/Stamina ล้าง Combo และวางที่จุดเกิด</summary>
        public void ResetForRound(Vector3 position, Quaternion rotation)
        {
            _health = _maxHealth;
            _stamina.Reset();
            _combat.Reset();
            _lastProjectileTime = -99f;

            if (_inputs != null)
            {
                _inputs.MoveInput(Vector2.zero);
                _inputs.SprintInput(false);
                _inputs.JumpInput(false);
            }

            // CharacterController เก็บตำแหน่งภายในของตัวเอง ต้องปิดก่อนย้าย Transform ตรง ๆ
            _characterController.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _characterController.enabled = true;

            _controller.enabled = true;

            GameEvents.OnPlayerHealthChanged?.Invoke(_playerIndex, _health, _maxHealth);
            PublishStamina();
        }

        private void PublishStamina()
        {
            _lastPublishedStamina = _stamina.Current;
            GameEvents.OnPlayerStaminaChanged?.Invoke(_playerIndex, _stamina.Current, _stamina.Max);
        }
    }
}
