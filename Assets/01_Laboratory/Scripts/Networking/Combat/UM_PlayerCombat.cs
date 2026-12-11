using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// ระบบโจมตีระยะประชิดแบบออนไลน์ (Lab 04 RPC)
    /// - Owner ส่ง "เจตนา" ด้วย [Command]: Primary (J) = Cleave, Third (L) = AoE (K = ยิงกระสุน อยู่ที่ UM_PlayerProjectileSpawner จาก Lab 03)
    /// - Server ใช้ MeleeCombat (กติกาเดียวกับ Lab 1) ตัดสิน Cooldown / เป้าหมาย / ดาเมจ
    /// - [ClientRpc] กระจายการใช้สกิลให้ทุกเครื่องเล่น VFX · [TargetRpc] ตอบกลับเฉพาะผู้โจมตี (ตีโดน / ถูกปฏิเสธ)
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_PlayerCombat : NetworkBehaviour
    {
        // สถานะ Cooldown/Combo อยู่บน Server เท่านั้น
        private readonly MeleeCombat _combat = new MeleeCombat();

        private UM_PlayerNetworkController _player;
        private UM_Health _health; // Lab 05

        private void Awake()
        {
            _player = GetComponent<UM_PlayerNetworkController>();
            _health = GetComponent<UM_Health>(); // Lab 05

            // Lab 09: กติกาว่าใครตีใครได้เป็นของ Server (Co-op: ผู้เล่นตีกันเองไม่ได้)
            _combat.CanDamageFilter = UM_GameStateManager.CanDamage;
        }

        // ---- เรียกจาก Owner (UM_PlayerNetworkController.ProcessInput) ----

        public void RequestPrimary()
        {
            if (isLocalPlayer) CmdPrimaryAttack();
        }

        public void RequestThird()
        {
            if (isLocalPlayer) CmdThirdAttack();
        }

        /// <summary>Lab 07: เริ่มรอบใหม่ — ล้าง Combo/Cooldown บน Server</summary>
        [Server]
        public void ServerResetCombat()
        {
            _combat.Reset();
        }

        // ---- Server ----

        [Command]
        private void CmdPrimaryAttack()
        {
            if (!CanAct()) return; // Lab 05

            // Server ตัดสิน: ผ่าน Cooldown ไหม และโดนใครบ้าง (MeleeCombat เรียก UM_HitReceiver.ApplyDamage ให้เป้าหมาย)
            if (!_combat.TryCleave(transform, _player.PlayerIndex, Time.time, out Vector3 pos, out Quaternion rot, out int hitCount, out int damage))
            {
                TargetActionRejected("Cleave is on cooldown");
                return;
            }

            RpcAbilityCast(MeleeCombat.CleaveAbilityId, pos, rot);
            if (hitCount > 0) TargetHitConfirmation(hitCount, damage);
        }

        [Command]
        private void CmdThirdAttack()
        {
            if (!CanAct()) return; // Lab 05

            if (!_combat.TryAoe(transform, _player.PlayerIndex, Time.time, out Vector3 pos, out Quaternion rot, out int hitCount, out int damage))
            {
                TargetActionRejected("AoE is on cooldown");
                return;
            }

            RpcAbilityCast(MeleeCombat.AoeAbilityId, pos, rot);
            if (hitCount > 0) TargetHitConfirmation(hitCount, damage);
        }

        /// <summary>Lab 05: คนตายโจมตีไม่ได้ — Server ตรวจจากสถานะที่ซิงก์ ไม่เชื่อว่า Client จะหยุดส่งเอง</summary>
        [Server]
        private bool CanAct()
        {
            if (_health != null && _health.IsDead)
            {
                TargetActionRejected("You are dead");
                return false;
            }

            // Lab 07: โจมตีได้เฉพาะช่วงแข่ง (หรือช่วงรอผู้เล่นเพื่อซ้อม) — ช่วง Countdown/RoundOver ถูกปฏิเสธ
            if (!UM_GameStateManager.CombatAllowed)
            {
                TargetActionRejected("Match is not running");
                return false;
            }

            // Lab 09: เพิ่งถูกจับได้ว่าโกงตำแหน่ง → พักการโจมตีชั่วคราว
            var validator = UM_ServerValidator.Instance;
            if (validator != null && validator.IsActionLocked(connectionToClient.connectionId))
            {
                TargetActionRejected("Action locked: movement violation");
                return false;
            }
            return true;
        }

        // ---- RPC: Server -> Client ----

        [ClientRpc]
        private void RpcAbilityCast(int abilityId, Vector3 position, Quaternion rotation)
        {
            // ส่งแค่ ID + ตำแหน่ง แต่ละเครื่องเลือก VFX เอง (VFXCueManager)
            GameEvents.OnAbilityCast?.Invoke(_player.PlayerIndex, position, rotation, abilityId);
        }

        /// <summary>แจ้งเฉพาะผู้โจมตีว่าตีโดน (เรียกจาก Server — UM_NetworkProjectile ก็ใช้)</summary>
        [TargetRpc]
        public void TargetHitConfirmation(int hitCount, int damage)
        {
            Debug.Log($"<color=yellow>[TargetRpc] Hit confirmed! {hitCount} target(s), {damage} damage each.</color>");
            GameEvents.OnLocalHitConfirmed?.Invoke(hitCount, damage);
        }

        /// <summary>แจ้งเฉพาะผู้กดว่า Server ปฏิเสธคำขอ (เรียกจาก Server — UM_PlayerProjectileSpawner ก็ใช้)</summary>
        [TargetRpc]
        public void TargetActionRejected(string reason)
        {
            Debug.Log($"<color=orange>[TargetRpc] Rejected by Server: {reason}</color>");
            GameEvents.OnLocalActionRejected?.Invoke(reason);
        }
    }
}
