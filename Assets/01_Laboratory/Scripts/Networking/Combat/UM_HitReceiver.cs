using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// ตัวรับการโจมตีของผู้เล่น (Lab 04 RPC)
    /// - Server เป็นผู้ตัดสินว่า "โดน" (ถูกเรียกจาก MeleeCombat / UM_NetworkProjectile บน Server เท่านั้น)
    /// - การโดนโจมตีเป็นเหตุการณ์ที่เกิดครั้งเดียว จึงแจ้งด้วย RPC:
    ///   [ClientRpc] ให้ทุกเครื่องเล่น Hit VFX / กระพริบ · [TargetRpc] แจ้งเฉพาะเครื่องของผู้ที่โดน
    /// - Lab 05: ส่งดาเมจต่อให้ UM_Health (HP เป็นสถานะใน [SyncVar]) และอ่านค่า HP/การตายจาก UM_Health
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_HitReceiver : NetworkBehaviour, IDamageable
    {
        private UM_PlayerNetworkController _player;
        private UM_Health _health; // Lab 05

        public int PlayerIndex => _player != null ? _player.PlayerIndex : -1;

        // IDamageable (Lab 1): Lab 05 อ่านค่าจาก UM_Health (ถ้ายังไม่มี UM_Health จะทำงานแบบ Lab 04)
        public int CurrentHealth => _health != null ? _health.CurrentHealth : 0;
        public int MaxHealth => _health != null ? _health.MaxHealth : 0;
        public bool IsDead => _health != null && _health.IsDead;

        private void Awake()
        {
            _player = GetComponent<UM_PlayerNetworkController>();
            _health = GetComponent<UM_Health>(); // Lab 05
        }

        /// <summary>Server: ผู้เล่นคนนี้ถูกโจมตีโดน (ดาเมจคำนวณบน Server แล้ว)</summary>
        [Server]
        public void ApplyDamage(in DamageData data)
        {
            if (IsDead) return; // Lab 05: คนตายแล้วไม่รับดาเมจและไม่แจ้งเหตุการณ์ซ้ำ

            Debug.Log($"[Server] Player {PlayerIndex + 1} was hit by Player {data.AttackerId + 1} for {data.Amount} damage");

            // Lab 05: เปลี่ยนสถานะ (HP) บน Server — SyncVar ส่งค่าใหม่ให้ทุกเครื่องเอง
            if (_health != null) _health.ServerTakeDamage(data.Amount, data.AttackerId);

            // 1. [ClientRpc] ทุกเครื่องเห็นการโดนโจมตีพร้อมกัน
            RpcOnHit(data.Amount, data.HitPoint);

            // 2. [TargetRpc] แจ้งเฉพาะเครื่องของผู้ที่โดน (เจ้าของ Player object นี้)
            TargetOnHit(data.Amount, data.AttackerId);
        }

        [ClientRpc]
        private void RpcOnHit(int amount, Vector3 hitPoint)
        {
            // VFXCueManager (Hit VFX) และ PlayerVisuals (กระพริบ) ฟัง Event นี้อยู่แล้วตั้งแต่ Lab 1
            GameEvents.OnPlayerDamaged?.Invoke(PlayerIndex, amount, hitPoint);
        }

        [TargetRpc]
        private void TargetOnHit(int amount, int attackerIndex)
        {
            // ทำงานเฉพาะบน Client ของผู้ที่โดน (Private Feedback)
            Debug.Log($"<color=red>[TargetRpc] You were hit by Player {attackerIndex + 1} for {amount} damage!</color>");
            GameEvents.OnLocalPlayerDamaged?.Invoke(amount);
        }
    }
}
