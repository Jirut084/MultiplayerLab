using System.Collections.Generic;

namespace DG333.Core
{
    /// <summary>
    /// ตาราง Threat (Aggro) ต่อผู้เล่น: สะสมดาเมจที่แต่ละคนทำกับ AI และคืนคนที่ "คุกคามมากสุด" ที่ยังมีชีวิต
    /// เป็น C# ล้วน ไม่พึ่ง Unity/Mirror — ทดสอบหน่วยได้
    /// </summary>
    public sealed class ThreatTable
    {
        private readonly Dictionary<int, float> _threat = new Dictionary<int, float>();

        public int Count => _threat.Count;

        public void Add(int playerIndex, float amount)
        {
            if (playerIndex < 0 || amount <= 0f) return;
            _threat.TryGetValue(playerIndex, out float current);
            _threat[playerIndex] = current + amount;
        }

        public void Remove(int playerIndex) => _threat.Remove(playerIndex);

        public void Clear() => _threat.Clear();

        /// <summary>
        /// คืน playerIndex ที่มี Threat สูงสุดและผ่านเงื่อนไข isValid (เช่น ยังมีชีวิต/อยู่ในระยะ)
        /// คืน -1 ถ้าไม่มี
        /// </summary>
        public int GetTop(System.Func<int, bool> isValid)
        {
            int best = -1;
            float bestValue = 0f;
            foreach (var kvp in _threat)
            {
                if (isValid != null && !isValid(kvp.Key)) continue;
                if (best < 0 || kvp.Value > bestValue)
                {
                    best = kvp.Key;
                    bestValue = kvp.Value;
                }
            }
            return best;
        }
    }
}
