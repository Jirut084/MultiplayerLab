using System.Collections.Generic;
using UnityEngine;

namespace DG333.Core
{
    /// <summary>
    /// กติกาการต่อสู้ระยะประชิดจาก lab_01 (ไม่พึ่ง Mirror): Primary = 3-Hit Cleave Combo (15/20/30), Third = AoE Burst 360° (Secondary = ยิงกระสุน แยกอยู่นอกคลาสนี้)
    /// ใช้ร่วมกันทั้งโหมด Online (Server เรียกจาก [Command]) และ Local (เรียกจาก Update) เพื่อให้กติกาเหมือนกันทุกประการ
    /// ผู้เรียกเป็นคนตัดสินว่า "ใคร / เมื่อไหร่" โจมตีได้ (เช่น ตรวจสถานะแมตช์) คลาสนี้ดูแลเฉพาะ Cooldown, Combo, และการหาเป้าหมาย
    /// </summary>
    public sealed class MeleeCombat
    {
        public const int CleaveAbilityId = 0;
        public const int AoeAbilityId = 1;

        private static readonly int[] ComboDamages = { 15, 20, 30 };

        private readonly float _cleaveRadius;
        private readonly float _cleaveAngle;
        private readonly float _attackCooldown;
        private readonly float _comboResetTime;
        private readonly float _aoeRadius;
        private readonly int _aoeDamage;
        private readonly float _aoeCooldown;

        private readonly Collider[] _buffer = new Collider[32];
        private readonly HashSet<IDamageable> _hitSet = new HashSet<IDamageable>();

        private int _comboStep;
        private float _lastAttackTime = -99f;
        private float _lastAoeTime = -99f;

        public MeleeCombat(
            float cleaveRadius = GameConstants.DefaultCleaveRadius,
            float cleaveAngle = GameConstants.DefaultCleaveAngle,
            float attackCooldown = GameConstants.AttackCooldown,
            float comboResetTime = GameConstants.ComboResetTime,
            float aoeRadius = GameConstants.AoeRadius,
            int aoeDamage = GameConstants.AoeDamage,
            float aoeCooldown = GameConstants.AoeCooldown)
        {
            _cleaveRadius = cleaveRadius;
            _cleaveAngle = cleaveAngle;
            _attackCooldown = attackCooldown;
            _comboResetTime = comboResetTime;
            _aoeRadius = aoeRadius;
            _aoeDamage = aoeDamage;
            _aoeCooldown = aoeCooldown;
        }

        /// <summary>ฟัน 3 จังหวะ: คืน true ถ้าฟันได้ (ผ่าน Cooldown) พร้อมตำแหน่ง/ทิศของเอฟเฟกต์</summary>
        public bool TryCleave(Transform self, int attackerIndex, float now, out Vector3 castPosition, out Quaternion castRotation)
        {
            castPosition = default;
            castRotation = default;
            if (now < _lastAttackTime + _attackCooldown) return false;

            if (now - _lastAttackTime > _comboResetTime) _comboStep = 0;
            _lastAttackTime = now;

            int damage = ComboDamages[_comboStep];
            _comboStep = (_comboStep + 1) % ComboDamages.Length;

            Vector3 origin = self.position;
            Vector3 forward = self.forward;
            _hitSet.Clear();

            int count = Physics.OverlapSphereNonAlloc(origin, _cleaveRadius, _buffer);
            for (int i = 0; i < count; i++)
            {
                Collider col = _buffer[i];
                if (!TryGetEnemy(col, self, attackerIndex, out IDamageable target)) continue;

                Vector3 toTarget = col.transform.position - origin;
                toTarget.y = 0f;
                if (Vector3.Angle(forward, toTarget) > _cleaveAngle * 0.5f) continue;

                _hitSet.Add(target);
                target.ApplyDamage(new DamageData(attackerIndex, damage, HitPointOn(col, origin), forward, DamageType.Physical));
            }

            castPosition = origin + forward * 1.2f;
            castRotation = self.rotation;
            return true;
        }

        /// <summary>ฟัน 3 จังหวะ พร้อมคืนจำนวนเป้าหมายที่โดนและดาเมจ (Lab 04: ใช้ส่ง [TargetRpc] ยืนยันการโจมตี)</summary>
        public bool TryCleave(Transform self, int attackerIndex, float now, out Vector3 castPosition, out Quaternion castRotation, out int hitCount, out int damage)
        {
            bool success = TryCleave(self, attackerIndex, now, out castPosition, out castRotation);
            hitCount = success ? _hitSet.Count : 0;
            int lastIdx = _comboStep == 0 ? ComboDamages.Length - 1 : _comboStep - 1;
            damage = success ? ComboDamages[lastIdx] : 0;
            return success;
        }

        /// <summary>AoE รอบตัว: คืน true ถ้าใช้ได้ (ผ่าน Cooldown)</summary>
        public bool TryAoe(Transform self, int attackerIndex, float now, out Vector3 castPosition, out Quaternion castRotation)
        {
            castPosition = default;
            castRotation = default;
            if (now < _lastAoeTime + _aoeCooldown) return false;
            _lastAoeTime = now;

            Vector3 origin = self.position;
            _hitSet.Clear();

            int count = Physics.OverlapSphereNonAlloc(origin, _aoeRadius, _buffer);
            for (int i = 0; i < count; i++)
            {
                Collider col = _buffer[i];
                if (!TryGetEnemy(col, self, attackerIndex, out IDamageable target)) continue;

                Vector3 knockbackDir = (col.transform.position - origin).normalized;
                _hitSet.Add(target);
                target.ApplyDamage(new DamageData(attackerIndex, _aoeDamage, HitPointOn(col, origin), knockbackDir, DamageType.Magic));
            }

            castPosition = origin;
            castRotation = Quaternion.identity;
            return true;
        }

        /// <summary>AoE รอบตัว พร้อมคืนจำนวนเป้าหมายที่โดนและดาเมจ (Lab 04: ใช้ส่ง [TargetRpc] ยืนยันการโจมตี)</summary>
        public bool TryAoe(Transform self, int attackerIndex, float now, out Vector3 castPosition, out Quaternion castRotation, out int hitCount, out int damage)
        {
            bool success = TryAoe(self, attackerIndex, now, out castPosition, out castRotation);
            hitCount = success ? _hitSet.Count : 0;
            damage = success ? _aoeDamage : 0;
            return success;
        }

        /// <summary>เริ่มรอบใหม่: ล้าง Combo และ Cooldown</summary>
        public void Reset()
        {
            _comboStep = 0;
            _lastAttackTime = -99f;
            _lastAoeTime = -99f;
        }

        /// <summary>ฟิลเตอร์เพิ่มเติมสำหรับตรวจสอบว่า attackerIndex สามารถทำดาเมจใส่ targetPlayerIndex ได้หรือไม่</summary>
        public System.Func<int, int, bool> CanDamageFilter { get; set; }

        /// <summary>กรองศัตรู: ไม่ใช่ตัวเอง ไม่ใช่ผู้เล่นคนเดียวกัน ยังมีชีวิต และยังไม่ถูกตีซ้ำใน Swing เดียวกัน</summary>
        private bool TryGetEnemy(Collider col, Transform self, int attackerIndex, out IDamageable target)
        {
            target = null;
            if (col.gameObject == self.gameObject) return false;
            if (!col.TryGetComponent(out target)) return false;
            if (target.IsDead) return false;
            if (target.PlayerIndex >= 0 && target.PlayerIndex == attackerIndex) return false;
            if (attackerIndex >= 0 && target.PlayerIndex == GameConstants.ObjectivePlayerIndex) return false;
            if (CanDamageFilter != null && !CanDamageFilter(attackerIndex, target.PlayerIndex)) return false;
            return !_hitSet.Contains(target);
        }

        private static Vector3 HitPointOn(Collider col, Vector3 origin)
        {
            return col.bounds.ClosestPoint(origin + Vector3.up);
        }
    }
}
