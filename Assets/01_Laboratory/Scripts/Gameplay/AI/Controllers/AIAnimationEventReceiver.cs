using UnityEngine;

namespace DG333.AI
{
    /// <summary>
    /// รับ Animation Event ของคลิป Starter Assets (OnFootstep / OnLand) บนบอท
    /// คลิปเหล่านี้ยิง Event ไปหา ThirdPersonController ซึ่งบอทไม่มี (ถูกถอดออกเพราะเป็นชุดควบคุมผู้เล่น)
    /// จึงต้องมีผู้รับ ไม่เช่นนั้น Unity จะเตือน "has no receiver" ทุกก้าว
    /// ที่นี่เป็น Hook ว่าง — ใส่เสียงฝีเท้าของบอทภายหลังได้โดยไม่ต้องแก้ Animation
    /// </summary>
    public class AIAnimationEventReceiver : MonoBehaviour
    {
        private void OnFootstep(AnimationEvent animationEvent)
        {
            // ตั้งใจให้ว่าง (เสียงฝีเท้าบอท)
        }

        private void OnLand(AnimationEvent animationEvent)
        {
            // ตั้งใจให้ว่าง
        }
    }
}
