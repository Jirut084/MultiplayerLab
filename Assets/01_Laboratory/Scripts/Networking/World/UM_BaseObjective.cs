using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// ฐานที่ต้องป้องกัน (Base Defense / Co-op) — Server Authority ทั้งหมด
    /// - รับความเสียหายจากบอทเท่านั้น: Collider อยู่บน Child (Hitbox) จึงไม่ถูก MeleeCombat ของผู้เล่นค้นเจอ
    ///   (MeleeCombat ค้น IDamageable จาก GameObject ของ Collider ที่ชน) ส่วนบอทค้นผ่าน GetComponentInParent
    /// - ฐานพัง = ทีมแพ้ (ตัดสินโดย UM_GameStateManager ผ่าน ICoopMatchHost)
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_BaseObjective : NetworkBehaviour, IDamageable
    {
        public static UM_BaseObjective Instance { get; private set; }

        [SerializeField] private int _maxHealth = 300;

        [SyncVar(hook = nameof(OnHealthChanged))]
        private int _currentHealth = 300;

        /// <summary>แจ้งเตือนเมื่อเลือดของฐานเปลี่ยน (currentHealth, maxHealth) ทั้งบน Host และ Client</summary>
        public event System.Action<int, int> OnHealthUpdated;

        public int PlayerIndex => GameConstants.ObjectivePlayerIndex;
        public int CurrentHealth => _currentHealth;
        public int MaxHealth => _maxHealth;
        public bool IsDead => _currentHealth <= 0;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _currentHealth = _maxHealth;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            GameEvents.OnObjectiveHealthChanged?.Invoke(_currentHealth, _maxHealth);
            OnHealthUpdated?.Invoke(_currentHealth, _maxHealth);
        }

        [Server]
        public void ApplyDamage(in DamageData data)
        {
            if (IsDead) return;

            // ป้องกันความเสียหายจากผู้เล่น: ฐานรับความเสียหายจาก AI/บอท เท่านั้น (data.AttackerId < 0)
            if (data.AttackerId >= 0) return;

            _currentHealth = Mathf.Max(0, _currentHealth - data.Amount);
            RpcOnDamaged(data.Amount, data.HitPoint);
            OnHealthUpdated?.Invoke(_currentHealth, _maxHealth);
        }

        [Server]
        public void ServerResetObjective()
        {
            _currentHealth = _maxHealth;
            OnHealthUpdated?.Invoke(_currentHealth, _maxHealth);
        }

        [ClientRpc]
        private void RpcOnDamaged(int amount, Vector3 hitPoint)
        {
            GameEvents.OnPlayerDamaged?.Invoke(GameConstants.ObjectivePlayerIndex, amount, hitPoint);
        }

        private void OnHealthChanged(int oldValue, int newValue)
        {
            GameEvents.OnObjectiveHealthChanged?.Invoke(newValue, _maxHealth);
            OnHealthUpdated?.Invoke(newValue, _maxHealth);
        }
    }
}
