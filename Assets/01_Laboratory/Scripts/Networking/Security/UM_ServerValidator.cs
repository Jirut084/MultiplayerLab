using System.Collections.Generic;
using UnityEngine;

namespace DG333.Networking
{
    /// <summary>
    /// ตรวจสิ่งที่ Client เป็นเจ้าของบน Server (Lab 09) — ตัวละครเป็น Client Authority ตั้งแต่ Lab 02 จึงต้องตรวจตำแหน่งที่ส่งมา
    /// - M1 ตำแหน่ง: วาร์ปเกินระยะ / เร็วเกินขีดจำกัด → ไม่ยอมรับ แล้วคืน "ตำแหน่งล่าสุดที่ผ่านการตรวจ" ให้ UM_PlayerNetworkController ดึงกลับ
    /// - M2 การกระทำ: ผู้ที่เพิ่งถูกจับได้ถูกพักการโจมตีช่วงสั้น ๆ · ระยะเก็บไอเทมวัดจากตำแหน่งที่ Server ยืนยันแล้ว
    /// ไม่ใช่ NetworkBehaviour: ทำงานบน Server อย่างเดียวและไม่มีอะไรต้องซิงก์ (วางบน GameManager)
    /// </summary>
    public class UM_ServerValidator : MonoBehaviour
    {
        public static UM_ServerValidator Instance { get; private set; }

        [Header("Movement Rules")]
        [Tooltip("ระยะที่ขยับได้ระหว่างการตรวจสองครั้ง (เมตร) — เกินนี้นับเป็นวาร์ป")]
        [SerializeField] private float _teleportDistanceThreshold = 10.0f;
        [Tooltip("ความเร็วสูงสุดที่ยอมรับ (m/s) — วิ่งปกติ ≈ 5.3 m/s")]
        [SerializeField] private float _maxAllowedSpeed = 12.0f;

        // ตำแหน่งล่าสุดที่ผ่านการตรวจ ต่อ connectionId
        private readonly Dictionary<int, Vector3> _lastValidPositions = new Dictionary<int, Vector3>();

        [Header("Penalty (M2)")]
        [Tooltip("วินาทีที่ห้ามโจมตี/ยิงหลังถูกจับได้ว่าโกงตำแหน่ง")]
        [SerializeField] private float _actionLockDuration = 1.5f;
        private readonly Dictionary<int, float> _lockedUntil = new Dictionary<int, float>();

        private void Awake()
        {
            // ตัวซ้ำทำลายเฉพาะ Component ไม่ทำลาย GameManager
            if (Instance == null) Instance = this;
            else Destroy(this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------- M1: Movement ----------------

        /// <summary>
        /// ตรวจตำแหน่งใหม่เทียบกับตำแหน่งล่าสุดที่ผ่านการตรวจ — คืน false ถ้าผิดกติกา พร้อมตำแหน่งที่ควรดึงกลับ
        /// </summary>
        public bool ValidateMovement(int connectionId, Vector3 currentPosition, float deltaTime, out Vector3 lastValidPosition)
        {
            if (!_lastValidPositions.TryGetValue(connectionId, out lastValidPosition))
            {
                _lastValidPositions[connectionId] = currentPosition;
                lastValidPosition = currentPosition;
                return true;
            }

            float distance = Vector3.Distance(lastValidPosition, currentPosition);

            // 1. วาร์ป
            if (distance > _teleportDistanceThreshold)
            {
                Flag(connectionId, $"teleported {distance:F1} m");
                return false;
            }

            // 2. Speedhack
            float speed = distance / Mathf.Max(0.001f, deltaTime);
            if (speed > _maxAllowedSpeed)
            {
                Flag(connectionId, $"exceeded max speed ({speed:F1} m/s)");
                return false;
            }

            _lastValidPositions[connectionId] = currentPosition;
            return true;
        }

        /// <summary>Server ย้ายผู้เล่นเอง (เริ่มรอบใหม่ / ดึงกลับ) — ตั้งตำแหน่งอ้างอิงใหม่ ไม่ให้นับเป็นการวาร์ป</summary>
        public void ResetTracking(int connectionId, Vector3 position)
        {
            _lastValidPositions[connectionId] = position;
        }

        public void ClearPlayer(int connectionId)
        {
            _lastValidPositions.Remove(connectionId);
            _lockedUntil.Remove(connectionId);
        }

        private void Flag(int connectionId, string reason)
        {
            Debug.LogWarning($"<color=red>[Security] Connection {connectionId} {reason} — position rejected</color>");
            _lockedUntil[connectionId] = Time.time + _actionLockDuration;   // M2
        }

        // ---------------- M2: Actions ----------------

        /// <summary>true ระหว่างช่วงพักการกระทำหลังถูกจับได้ว่าโกงตำแหน่ง</summary>
        public bool IsActionLocked(int connectionId)
        {
            return _lockedUntil.TryGetValue(connectionId, out float until) && Time.time < until;
        }

        /// <summary>ระยะปฏิสัมพันธ์วัดจากตำแหน่งที่ Server ยืนยันแล้ว — ไม่ใช่ตำแหน่งที่ Client เพิ่งส่งมา</summary>
        public bool ValidateInteraction(int connectionId, Vector3 entityPosition, float maxDistance)
        {
            if (!_lastValidPositions.TryGetValue(connectionId, out Vector3 verified)) return true;

            float distance = Vector3.Distance(verified, entityPosition);
            if (distance <= maxDistance) return true;

            Debug.LogWarning($"<color=red>[Security] Connection {connectionId} interacted from {distance:F1} m (max {maxDistance:F1} m) — rejected</color>");
            return false;
        }
    }
}
