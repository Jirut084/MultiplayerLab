namespace DG333.Core
{
    /// <summary>สถานะภาพของ AI ที่ส่งให้ทุกเครื่อง (สี/แอนิเมชัน) — Run = ไล่ล่า, Walk = ลาดตระเวน</summary>
    public enum AIAnimState : byte
    {
        Idle,
        Walk,
        Run,
        Attack,
        Dead
    }

    /// <summary>
    /// จุดเชื่อมระหว่าง "สมอง" AI กับชั้นเครือข่าย — สมองไม่รู้จัก Mirror/PUN รู้แค่สองอย่างนี้
    /// Online (Mirror): UM_AINetworkHandler · Local: ตัวที่ IsOwnerOrServer = true เสมอ
    /// </summary>
    public interface IAIStateSync
    {
        /// <summary>true เมื่อเครื่องนี้เป็นผู้มีอำนาจตัดสินใจของ AI (Server/Host)</summary>
        bool IsOwnerOrServer { get; }

        /// <summary>แจ้งสถานะภาพใหม่ (เรียกได้ทุกเฟรม — ผู้ implement ต้องส่งเฉพาะตอนค่าเปลี่ยน)</summary>
        void SyncVisualState(AIAnimState newState);
    }
}
