using System;

namespace DG333.Core
{
    /// <summary>
    /// รหัสเหตุการณ์ของ Custom Message (Lab 06) — เทียบ Event Code (byte) ของ PUN RaiseEvent
    /// </summary>
    public enum NetworkEventCode : byte
    {
        ChatMessage = 1,
        PlayerPing = 2,
        GameAnnouncement = 3,
        KillNotification = 4
    }

    /// <summary>
    /// สัญญากลางของช่อง Broadcast (Lab 06) — ฝั่ง UI/Connector รู้จักแค่ interface นี้ ไม่รู้จัก Mirror
    /// </summary>
    public interface INetworkBroadcastService
    {
        /// <summary>(รหัสเหตุการณ์, เนื้อหา, playerIndex ของผู้ส่งที่ Server ตรวจแล้ว)</summary>
        event Action<NetworkEventCode, object, int> OnEventReceived;

        /// <summary>sendToOthersOnly = true: ทุกคนยกเว้นผู้ส่ง · false: ทุกคน</summary>
        void SendBroadcast(NetworkEventCode eventCode, object content, bool sendToOthersOnly);
    }
}
