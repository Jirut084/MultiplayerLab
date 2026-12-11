using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// ฐานที่ต้องป้องกัน (Lab 09 Co-op Base Defense) — Server Authority ทั้งหมด
    /// - IDamageable ที่ PlayerIndex = -2 (GameConstants.ObjectivePlayerIndex): รับดาเมจจากบอทเท่านั้น
    /// - HP เป็น [SyncVar] (ผู้เข้าทีหลังเห็นค่าปัจจุบัน) และแจ้ง HUD ผ่าน GameEvents.OnObjectiveHealthChanged
    /// - ฐานพัง = ทีมแพ้ (ตัดสินโดย UM_GameStateManager ผ่าน ICoopMatchHost)
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_BaseObjective : NetworkBehaviour, IDamageable
    {
        public static UM_BaseObjective Instance { get; private set; }

        [SerializeField] private int _maxHealth = 300;

        [SyncVar(hook = nameof(OnHealthChanged))]
        private int _currentHealth = 300;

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
            // Hook ไม่ทำงานกับค่าเริ่มต้นตอน Spawn (Lab 05) — แจ้ง HUD เองหนึ่งครั้ง
            GameEvents.OnObjectiveHealthChanged?.Invoke(_currentHealth, _maxHealth);
        }

        [Server]
        public void ApplyDamage(in DamageData data)
        {
            if (IsDead) return;

            // ฐานรับดาเมจจากบอทเท่านั้น (AttackerId < 0) — กันไว้อีกชั้นนอกจาก UM_GameStateManager.CanDamage
            if (data.AttackerId >= 0) return;

            _currentHealth = Mathf.Max(0, _currentHealth - data.Amount);
            RpcOnDamaged(data.Amount, data.HitPoint);
        }

        /// <summary>เริ่มแมตช์ใหม่ — คืน HP เต็ม (เรียกจาก UM_GameStateManager.ResetPlayersForRound)</summary>
        [Server]
        public void ServerResetObjective()
        {
            _currentHealth = _maxHealth;
        }

        [ClientRpc]
        private void RpcOnDamaged(int amount, Vector3 hitPoint)
        {
            GameEvents.OnPlayerDamaged?.Invoke(GameConstants.ObjectivePlayerIndex, amount, hitPoint);
        }

        private void OnHealthChanged(int oldValue, int newValue)
        {
            GameEvents.OnObjectiveHealthChanged?.Invoke(newValue, _maxHealth);
        }
    }
}
