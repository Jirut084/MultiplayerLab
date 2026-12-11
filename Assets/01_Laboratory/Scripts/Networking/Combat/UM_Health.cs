using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// พลังชีวิตแบบ Server-Authoritative (Lab 05 State Synchronization)
    /// - HP เป็น "สถานะ" ที่ค้างอยู่: เก็บใน [SyncVar] ทุกเครื่องรวมผู้เล่นที่เข้าทีหลังจึงเห็นค่าปัจจุบัน
    /// - Server เท่านั้นที่ลด HP (UM_HitReceiver ส่งดาเมจมาให้) · การตาย (IsDead) คำนวณจาก HP จึงเป็นสถานะเช่นกัน
    /// - เหตุการณ์ "ตาย" (Defeat VFX) ยังส่งด้วย [ClientRpc] เพราะเกิดครั้งเดียว
    /// - Lab 07: Server รีเซ็ต HP ตอนเริ่มรอบใหม่ (ServerResetHealth) และฟื้นเลือดจากไอเทมในโลก (ServerHeal)
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_Health : NetworkBehaviour
    {
        [Header("Health Config")]
        [SerializeField] private int _maxHealth = GameConstants.DefaultMaxHealth;

        [SyncVar(hook = nameof(OnHealthChanged))]
        private int _currentHealth = GameConstants.DefaultMaxHealth;

        private UM_PlayerNetworkController _player;

        public int CurrentHealth => _currentHealth;
        public int MaxHealth => _maxHealth;
        public bool IsDead => _currentHealth <= 0;

        private void Awake()
        {
            _player = GetComponent<UM_PlayerNetworkController>();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _currentHealth = _maxHealth;
        }

        /// <summary>Server: ลด HP (เรียกจาก UM_HitReceiver.ApplyDamage)</summary>
        [Server]
        public void ServerTakeDamage(int amount, int attackerIndex)
        {
            if (IsDead || amount <= 0) return;

            _currentHealth = Mathf.Max(0, _currentHealth - amount);

            if (IsDead)
            {
                // เหตุการณ์ตาย: เกิดครั้งเดียว จึงใช้ RPC (ส่วนสถานะ "ตายอยู่" มาจาก _currentHealth แล้ว)
                RpcOnDefeated(attackerIndex);
            }
        }

        /// <summary>Lab 07: เริ่มรอบใหม่ — คืน HP เต็ม (ผู้ที่ตายแล้วกลับมามีชีวิต เพราะ IsDead คำนวณจาก HP)</summary>
        [Server]
        public void ServerResetHealth()
        {
            _currentHealth = _maxHealth;
        }

        /// <summary>Lab 07: ฟื้นเลือด (เช่น จากไอเทมในโลก) — ไม่ฟื้นผู้ที่ตายแล้วและไม่เกิน MaxHealth</summary>
        [Server]
        public void ServerHeal(int amount)
        {
            if (IsDead || amount <= 0) return;
            _currentHealth = Mathf.Min(_maxHealth, _currentHealth + amount);
        }

        /// <summary>แจ้ง HUD ด้วยค่าปัจจุบัน (เรียกตอน Player ปรากฏบน Client — Hook ไม่ทำงานกับค่าเริ่มต้น)</summary>
        public void PublishHealth()
        {
            GameEvents.OnPlayerHealthChanged?.Invoke(PlayerIdx(), _currentHealth, _maxHealth);
        }

        private void OnHealthChanged(int oldValue, int newValue)
        {
            // ทำงานบนทุก Client (รวม Host) ทุกครั้งที่ Server เปลี่ยนค่า
            GameEvents.OnPlayerHealthChanged?.Invoke(PlayerIdx(), newValue, _maxHealth);
        }

        [ClientRpc]
        private void RpcOnDefeated(int killerIndex)
        {
            // VFXCueManager เล่น Defeat VFX เมื่อได้ OnPlayerDied
            GameEvents.OnPlayerDied?.Invoke(PlayerIdx(), killerIndex);
        }

        private int PlayerIdx() => _player != null ? _player.PlayerIndex : -1;
    }
}
