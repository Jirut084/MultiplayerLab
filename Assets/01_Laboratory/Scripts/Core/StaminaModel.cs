using System;

namespace DG333.Core
{
    /// <summary>
    /// โมเดล Stamina แบบ Plain C# (ไม่มี Mirror / Unity Time) พอร์ตจาก EntityStamina ของ lab_01
    /// ลดตอนวิ่งเร็ว, ฟื้นหลังหน่วงเวลา, และล็อกการวิ่งเมื่อหมดแรงจนกว่าจะฟื้นถึง Threshold
    /// </summary>
    public sealed class StaminaModel
    {
        private readonly float _max;
        private readonly float _drainRate;
        private readonly float _regenRate;
        private readonly float _regenDelay;
        private readonly float _recoveryThreshold;

        private float _lastDrainTime = -99f;

        public float Current { get; private set; }
        public float Max => _max;
        public bool IsExhausted { get; private set; }

        public StaminaModel(
            float max = GameConstants.DefaultMaxStamina,
            float drainRate = GameConstants.StaminaDrainRate,
            float regenRate = GameConstants.StaminaRegenRate,
            float regenDelay = GameConstants.StaminaRegenDelay,
            float recoveryThreshold = GameConstants.StaminaRecoveryThreshold)
        {
            _max = max;
            _drainRate = drainRate;
            _regenRate = regenRate;
            _regenDelay = regenDelay;
            _recoveryThreshold = recoveryThreshold;
            Current = max;
        }

        /// <summary>
        /// ประมวลผล 1 เฟรม คืนค่า true หากได้รับอนุญาตให้วิ่งเร็วในเฟรมนี้
        /// </summary>
        public bool Tick(bool sprintRequested, bool isMoving, float deltaTime, float now)
        {
            if (IsExhausted && Current >= _recoveryThreshold)
            {
                IsExhausted = false;
            }

            if (sprintRequested && isMoving && !IsExhausted && Current > 0f)
            {
                Current = Math.Max(0f, Current - _drainRate * deltaTime);
                _lastDrainTime = now;

                if (Current <= 0f)
                {
                    IsExhausted = true;
                    return false;
                }
                return true;
            }

            if (now >= _lastDrainTime + _regenDelay && Current < _max)
            {
                Current = Math.Min(_max, Current + _regenRate * deltaTime);
            }
            return false;
        }

        public void Reset()
        {
            Current = _max;
            IsExhausted = false;
            _lastDrainTime = -99f;
        }
    }
}
