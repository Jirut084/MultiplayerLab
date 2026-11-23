using System;
using UnityEngine;

namespace DG333.Core
{
    /// <summary>
    /// Command Pattern Payload สำหรับส่งข้อมูลการควบคุมจาก Driver/Controller ไปยัง Entity
    /// ทำงานได้ทั้ง Local Hardware Input, AI Decision และ Client-to-Server Network Commands
    /// </summary>
    [Serializable]
    public struct EntityInputPayload
    {
        public uint Tick;               // Tick number สำหรับ Timestamp / Reconciliation
        public Vector2 MoveDirection;   // ทิศทางการเคลื่อนที่แกน (X, Y)
        public Vector2 AimDirection;    // ทิศทางการเล็งผ่าน Stick หรือ Mouse
        public Vector3 AimWorldPosition;// พิกัดเล็งบนระนาบ 3D World Space
        public bool PrimaryAction;      // โจมตีหลัก: Melee Cleave
        public bool SecondaryAction;    // โจมตีระยะไกล: ยิงกระสุน (Projectile)
        public bool ThirdAction;        // สกิล AoE Burst 360°
        public bool SprintAction;       // ปุ่มวิ่งเร็ว (ใช้ Stamina)
        public bool JumpAction;         // ปุ่มกระโดด
    }

    public interface IControllable
    {
        void ProcessInput(in EntityInputPayload payload);
    }
}
