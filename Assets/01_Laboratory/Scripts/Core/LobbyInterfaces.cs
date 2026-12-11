using System;
using System.Collections.Generic;

namespace DG333.Core
{
    /// <summary>โหมดเกมที่ Host เลือกในห้อง (Lab 10) — PvP Arena (Lab 07–08) หรือ Co-op Base Defense (Lab 09)</summary>
    public enum LobbyGameMode : byte
    {
        PvPArena = 0,
        CoopBaseDefense = 1
    }

    /// <summary>ข้อมูลหนึ่งช่องในห้อง สำหรับแสดงผล (ไม่ผูก Mirror)</summary>
    public struct LobbySlot
    {
        public int Index;
        public string Name;
        public bool IsReady;
        public bool IsHost;
        public bool IsLocal;
    }

    /// <summary>
    /// สัญญาระหว่าง UI ห้อง (LobbyView) กับระบบเครือข่าย — UI ไม่รู้จัก Mirror (Lab 10)
    /// Mirror: CustomRoomManager · Steam Lobby (Week 12) implement ชุดเดียวกันได้โดยไม่แก้ UI
    /// </summary>
    public interface ILobbyService
    {
        bool InRoom { get; }
        bool IsHost { get; }
        int MinPlayers { get; }
        int MaxPlayers { get; }
        IReadOnlyList<LobbySlot> Slots { get; }
        LobbyGameMode SelectedMode { get; }
        bool CanStartMatch { get; }

        void SetLocalPlayerName(string playerName);
        void ToggleReady();
        void SelectMode(LobbyGameMode mode);
        void StartMatch();
    }

    /// <summary>สั่งเปลี่ยนฉากของทั้งห้อง (ใช้โดยปุ่ม Return to Lobby ใน MatchResultView)</summary>
    public interface INetworkSceneManager
    {
        bool CanReturnToLobby { get; }
        void ReturnToLobby();
    }

    /// <summary>เหตุการณ์เชื่อมต่อของ NetworkManager — ให้ UM_ConnectionProvider (Lab 02) ใช้ได้ทั้งแบบปกติและแบบห้อง</summary>
    public interface IConnectionEvents
    {
        event Action OnClientConnectedToServer;
        event Action OnClientDisconnectedFromServer;
    }
}
