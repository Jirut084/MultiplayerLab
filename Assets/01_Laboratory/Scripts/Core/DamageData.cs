using System;
using UnityEngine;

namespace Laboratory.Core
{
    public enum DamageType { Physical, Magic, TrueDamage }

    /// <summary>
    /// Standardized payload for transmitting combat damage and knockback across IDamageable entities.
    /// </summary>
    [Serializable]
    public struct DamageData
    {
        public float Amount;
        public int AttackerId;
        public Vector3 HitPoint;
        public Vector3 HitNormal;
        public DamageType Type;
        public float KnockbackForce;

        public DamageData(
            float amount,
            int attackerId,
            Vector3 hitPoint = default,
            Vector3 hitNormal = default,
            DamageType type = DamageType.Physical,
            float knockbackForce = 0f)
        {
            Amount = amount;
            AttackerId = attackerId;
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            Type = type;
            KnockbackForce = knockbackForce;
        }
    }
}
