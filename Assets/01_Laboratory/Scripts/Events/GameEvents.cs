using System;
using UnityEngine;

namespace DG333.Events
{
    /// <summary>
    /// Event Channel สำหรับ Presentation (UI / VFX / Camera)
    /// กติกา: ยิง Event เหล่านี้จาก Client-side callback เท่านั้น (SyncVar hook / ClientRpc / TargetRpc)
    /// เพื่อให้ Host (Server + Client) ได้รับแต่ละ Event เพียงครั้งเดียว
    /// playerIndex = ลำดับผู้เล่น 0..3 ที่ Server กำหนด (ไม่ใช่ netId)
    /// </summary>
    public static class GameEvents
    {
        public static Action<int, GameObject> OnPlayerSpawned;          // (playerIndex, player)
        public static Action<int> OnPlayerDespawned;                    // (playerIndex)
        public static Action<int, int> OnPlayerDied;                    // (victimIndex, killerIndex)
        public static Action<int, int, int> OnPlayerHealthChanged;      // (playerIndex, currentHp, maxHp)
        public static Action<int, int, Vector3> OnPlayerDamaged;        // (playerIndex, amount, hitPoint)
        public static Action<int, float, float> OnPlayerStaminaChanged; // (playerIndex, current, max)
        public static Action<int, Vector3, Quaternion, int> OnAbilityCast; // (playerIndex, pos, rot, abilityId: 0 = Cleave, 1 = AoE)
        public static Action<int, int> OnScoreUpdated;                  // (playerIndex, roundsWon)
        public static Action<int> OnRoundWon;                           // (winnerIndex)
        public static Action<int> OnMatchWon;                           // (winnerIndex)
        public static Action<string> OnMatchStateChanged;
        public static Action<string> OnSystemNotification;

        // ---- Lab 04: [TargetRpc] เฉพาะเครื่องของผู้เล่นคนนั้น ----
        public static Action<int> OnLocalPlayerDamaged;                 // (amount) เราถูกโจมตี
        public static Action<int, int> OnLocalHitConfirmed;            // (hitCount, damage) เราตีโดน
        public static Action<string> OnLocalActionRejected;            // (reason) Server ปฏิเสธคำขอของเรา

        // ---- Network AI / PvE ----
        public static Action<Vector3, float, float> OnTelegraph;        // (center, radius, duration) วงเตือนก่อนบอทโจมตี
        public static Action<Vector3> OnEnemyDefeated;                  // (position) บอทตาย
        public static Action<int, int> OnObjectiveHealthChanged;        // (currentHp, maxHp) ฐานที่ต้องป้องกัน
        public static Action<int, int> OnWaveChanged;                   // (wave, totalWaves; 0 = ไม่จำกัด)
        public static Action<bool> OnCoopResult;                        // (victory) ผลโหมด Co-op

        // Enter Play Mode แบบไม่ Reload Domain จะเก็บ static delegate ค้างจากรอบก่อน จึงล้างก่อนโหลดฉากทุกครั้ง
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlayMode() => ClearAllSubscriptions();

        /// <summary>
        /// ล้าง Subscription ทั้งหมด (เรียกอัตโนมัติตอนเริ่ม Play Mode)
        /// </summary>
        public static void ClearAllSubscriptions()
        {
            OnPlayerSpawned = null;
            OnPlayerDespawned = null;
            OnPlayerDied = null;
            OnPlayerHealthChanged = null;
            OnPlayerDamaged = null;
            OnPlayerStaminaChanged = null;
            OnAbilityCast = null;
            OnScoreUpdated = null;
            OnRoundWon = null;
            OnMatchWon = null;
            OnMatchStateChanged = null;
            OnSystemNotification = null;
            OnLocalPlayerDamaged = null;
            OnLocalHitConfirmed = null;
            OnLocalActionRejected = null;
            OnTelegraph = null;
            OnEnemyDefeated = null;
            OnObjectiveHealthChanged = null;
            OnWaveChanged = null;
            OnCoopResult = null;
        }
    }
}
