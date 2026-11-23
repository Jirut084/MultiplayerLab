using System;
using UnityEngine;

namespace DG333.Core
{
    public enum DamageType
    {
        Physical,
        Magic,
        TrueDamage
    }

    [Serializable]
    public struct DamageData
    {
        public int AttackerId;          // playerIndex ของผู้สร้างความเสียหาย (-1 = บอท/สภาพแวดล้อม)
        public int Amount;              // ปริมาณความเสียหาย
        public Vector3 HitPoint;        // จุดกระทบ
        public Vector3 HitNormal;       // เวกเตอร์สะท้อน
        public DamageType Type;         // ประเภทความเสียหาย

        public DamageData(int attackerId, int amount, Vector3 hitPoint, Vector3 hitNormal, DamageType type = DamageType.Physical)
        {
            AttackerId = attackerId;
            Amount = amount;
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            Type = type;
        }
    }

    public interface IDamageable
    {
        /// <summary>ลำดับผู้เล่น 0..3 (บอท = -1) ใช้กันการโจมตีตัวเอง</summary>
        int PlayerIndex { get; }
        int CurrentHealth { get; }
        int MaxHealth { get; }
        bool IsDead { get; }
        void ApplyDamage(in DamageData data);
    }
}
