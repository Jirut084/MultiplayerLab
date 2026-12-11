using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Mirror;
using DG333.Core;

namespace DG333.Networking
{
    /// <summary>
    /// ตัวแทนผู้เล่นในห้องพักคอย (Lab 10) — สร้างโดย NetworkRoomManager และอยู่ข้ามฉาก (DontDestroyOnLoad)
    /// - Ready: readyToBegin ของ Mirror (CmdChangeReadyState) · Host พร้อมเสมอ
    /// - ชื่อ: [SyncVar] ที่ Server ตรวจก่อนรับ ("Player Property")
    /// - โหมดที่ Host เลือก: [SyncVar] บน Room Player ของ Host ("Room Property")
    /// </summary>
    public class UM_RoomPlayer : NetworkRoomPlayer
    {
        /// <summary>Room Player ทุกตัวที่เครื่องนี้เห็น (ใช้แสดงช่องในห้อง)</summary>
        public static readonly List<UM_RoomPlayer> RoomPlayers = new List<UM_RoomPlayer>();

        public static UM_RoomPlayer Local { get; private set; }

        /// <summary>Host คือผู้เล่นคนแรกในห้องเสมอ (index 0)</summary>
        public static UM_RoomPlayer HostPlayer => RoomPlayers.Find(p => p != null && p.index == 0);

        private const int MaxNameLength = 16;
        private static readonly Regex RichTextTag = new Regex("<[^>]*>");

        [SyncVar]
        private string _playerName = "";

        [SyncVar]
        private LobbyGameMode _selectedMode = LobbyGameMode.PvPArena;

        public string PlayerName => string.IsNullOrEmpty(_playerName) ? $"Player {index + 1}" : _playerName;
        public LobbyGameMode SelectedMode => _selectedMode;

        // ---------------- Client ----------------

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!RoomPlayers.Contains(this)) RoomPlayers.Add(this);
        }

        public override void OnStopClient()
        {
            RoomPlayers.Remove(this);
            if (Local == this) Local = null;
            base.OnStopClient();
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();
            Local = this;
            CmdSetPlayerName(CustomRoomManager.LocalPlayerName);
            if (isServer) CmdChangeReadyState(true);   // Host พร้อมเสมอ — ผู้กด Start คือ Host
        }

        /// <summary>กลับเข้าห้องหลังจบแมตช์ — Mirror ล้าง Ready ของทุกคน Host จึงต้องพร้อมใหม่</summary>
        public override void OnClientEnterRoom()
        {
            base.OnClientEnterRoom();
            if (isLocalPlayer && isServer) CmdChangeReadyState(true);
        }

        // ---------------- Server ----------------

        /// <summary>ตั้งชื่อ — Server ตัด Rich Text / ช่องว่าง และจำกัดความยาว (หลักเดียวกับแชต Lab 06)</summary>
        [Command]
        public void CmdSetPlayerName(string playerName)
        {
            string clean = RichTextTag.Replace(playerName ?? "", "").Trim();
            if (clean.Length > MaxNameLength) clean = clean.Substring(0, MaxNameLength);
            _playerName = clean;
        }

        /// <summary>Host เลือกโหมด (Host คือ Server จึงเขียน SyncVar ได้ตรง ๆ ไม่ต้องใช้ Command)</summary>
        [Server]
        public void ServerSetMode(LobbyGameMode mode)
        {
            _selectedMode = mode;
        }
    }
}
