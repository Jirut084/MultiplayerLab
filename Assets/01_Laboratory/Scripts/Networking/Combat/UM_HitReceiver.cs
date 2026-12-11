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
    /// - ยังไม่มี HP: HP เป็น "สถานะ" ที่ต้องซิงก์ต่อเนื่อง จึงเพิ่มใน Lab 05 (State Synchronization)
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_HitReceiver : NetworkBehaviour, IDamageable
    {
        private UM_PlayerNetworkController _player;

        public int PlayerIndex => _player != null ? _player.PlayerIndex : -1;

        // IDamageable (Lab 1) ต้องการค่า HP — Lab 04 ยังไม่มี HP จึงคืนค่าคงที่ (Lab 05 ให้ UM_Health ตอบแทน)
        public int CurrentHealth => 0;
        public int MaxHealth => 0;
        public bool IsDead => false;

        private void Awake()
        {
            _player = GetComponent<UM_PlayerNetworkController>();
        }

        /// <summary>Server: ผู้เล่นคนนี้ถูกโจมตีโดน (ดาเมจคำนวณบน Server แล้ว)</summary>
        [Server]
        public void ApplyDamage(in DamageData data)
        {
            Debug.Log($"[Server] Player {PlayerIndex + 1} was hit by Player {data.AttackerId + 1} for {data.Amount} damage");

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
