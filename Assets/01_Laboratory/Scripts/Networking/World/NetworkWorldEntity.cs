using UnityEngine;
using Mirror;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// วัตถุปฏิสัมพันธ์ในโลกเกม (ไอเทมฟื้นเลือด) ที่ Server ตัดสินผลทั้งหมด (Lab 07 M3)
    /// - Server: ตรวจ Trigger (ฟิสิกส์บน Server), ฟื้นเลือดผู้เก็บ แล้วทำลายวัตถุ
    /// - Client: แสดงข้อความแจ้งเตือนจาก [ClientRpc] เท่านั้น (ไม่ตัดสินผลเอง)
    /// ต้องมี Collider แบบ Trigger และ Rigidbody (Kinematic) บน Prefab เดียวกัน
    /// - Lab 09: ตรวจระยะจากตำแหน่งที่ Server ยืนยันแล้ว (UM_ServerValidator) — วาร์ปมาเก็บไม่ได้
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class NetworkWorldEntity : NetworkBehaviour
    {
        [Header("Effect")]
        [SerializeField] private int _healAmount = 25;
        [Tooltip("Lab 09: ระยะสูงสุดจากตำแหน่งที่ Server ยืนยันล่าสุด (ตรวจทุก 0.5 วินาที จึงเผื่อระยะวิ่ง)")]
        [SerializeField] private float _maxInteractionDistance = 6f;

        // ใช้บน Server เท่านั้น กันผู้เล่น 2 คนเข้า Trigger ในเฟรมเดียวกัน
        private bool _consumed;

        [ServerCallback]
        private void OnTriggerEnter(Collider other)
        {
            if (_consumed) return;

            var player = other.GetComponentInParent<UM_PlayerNetworkController>();
            if (player == null) return;

            var health = player.GetComponent<UM_Health>();
            if (health == null || health.IsDead) return;

            // Lab 09: ตำแหน่งตอนชนมาจาก Client (Client Authority) — ตรวจกับตำแหน่งที่ Server ยืนยันแล้ว
            var validator = UM_ServerValidator.Instance;
            if (validator != null && player.connectionToClient != null &&
                !validator.ValidateInteraction(player.connectionToClient.connectionId, transform.position, _maxInteractionDistance)) return;

            _consumed = true;
            health.ServerHeal(_healAmount);
            RpcOnCollected(player.PlayerIndex, _healAmount);

            NetworkServer.Destroy(gameObject);
        }

        [ClientRpc]
        private void RpcOnCollected(int playerIndex, int healAmount)
        {
            GameEvents.OnSystemNotification?.Invoke($"Player {playerIndex + 1} picked up +{healAmount} HP");
        }
    }
}
