using System;
using System.Collections.Generic;
using UnityEngine;
using DG333.Networking;

namespace DG333.Core
{
    public enum MatchState
    {
        WaitingForPlayers,
        Countdown,
        InMatch,
        RoundOver,
        MatchSummary
    }

    /// <summary>
    /// ช่องทาง "อ่าน" สถานะแมตช์ — View ใช้แสดงผลโดยไม่รู้ว่าข้อมูลมาจาก Mirror หรือระบบ Offline
    /// (ISP: แยกจากคำสั่ง เพื่อให้ View ที่แค่แสดงผลไม่ต้องรู้จักคำสั่ง)
    /// </summary>
    public interface IMatchStateSource
    {
        /// <summary>มีเซสชันที่ใช้งานอยู่หรือไม่ (เช่น เชื่อมต่อ Host/Client แล้ว)</summary>
        bool IsOnline { get; }
        MatchState State { get; }
        float CountdownRemaining { get; }
        int RoundsToWin { get; }
        /// <summary>จำนวนรอบที่ชนะ ต่อ playerIndex</summary>
        IReadOnlyDictionary<int, int> RoundWinsByPlayer { get; }
    }

    /// <summary>คำสั่งควบคุมแมตช์จาก UI — ผู้ implement ตัดสินเองว่าใครมีสิทธิ์ (เช่น เฉพาะ Host)</summary>
    public interface IMatchCommands
    {
        bool CanRestart { get; }
        void RequestRestart();
    }
}
