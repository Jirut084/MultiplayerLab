using System;
using System.Collections.Generic;
using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// NetworkManager แบบห้อง (Lab 10) — อยู่ทุกเครื่องและข้ามฉาก (DontDestroyOnLoad)
    /// M1 ห้อง: รายชื่อ / Ready (ILobbyService) · ไม่เริ่มเกมเองเมื่อทุกคนพร้อม
    /// M2 เริ่มแมตช์: Host เลือกโหมด → ServerChangeScene · แปลง Room Player เป็น Game Player พร้อม index และชื่อ
    /// M3 กลับห้อง (INetworkSceneManager) และแจ้งเมื่อมีผู้เล่นหลุด
    /// </summary>
    public class CustomRoomManager : NetworkRoomManager, IConnectionEvents, ILobbyService, INetworkSceneManager
    {
        [Header("Lab 10: Game Modes")]
        [Tooltip("ฉาก Co-op Base Defense (Lab 09) — โหมด PvP ใช้ช่อง Gameplay Scene ด้านบน")]
        [Scene] [SerializeField] private string _coopScene;

        /// <summary>ชื่อที่ผู้เล่นพิมพ์ในห้อง (เฉพาะเครื่องนี้) — Room Player ส่งให้ Server ตอนเข้าห้อง</summary>
        public static string LocalPlayerName { get; private set; } = "";

        // IConnectionEvents: ให้ UM_ConnectionProvider (Lab 02) รู้ว่าเชื่อมต่อ/หลุดแล้ว
        public event Action OnClientConnectedToServer;
        public event Action OnClientDisconnectedFromServer;

        private string _arenaScene;
        private readonly List<LobbySlot> _slots = new List<LobbySlot>();

        public override void Awake()
        {
            base.Awake();
            _arenaScene = GameplayScene;   // จำฉาก PvP ไว้ เพราะ StartMatch จะเปลี่ยน GameplayScene ตามโหมด
        }

        // ---------------- ILobbyService: ห้อง (M1) ----------------

        public bool InRoom => NetworkClient.isConnected && Utils.IsSceneActive(RoomScene);
        public bool IsHost => NetworkServer.active;
        public int MinPlayers => minPlayers;
        public int MaxPlayers => maxConnections;

        public IReadOnlyList<LobbySlot> Slots
        {
            get
            {
                _slots.Clear();
                foreach (var p in UM_RoomPlayer.RoomPlayers)
                {
                    if (p == null) continue;
                    _slots.Add(new LobbySlot
                    {
                        Index = p.index,
                        Name = p.PlayerName,
                        IsReady = p.readyToBegin,
                        IsHost = p.index == 0,
                        IsLocal = p.isLocalPlayer
                    });
                }
                _slots.Sort((a, b) => a.Index.CompareTo(b.Index));
                return _slots;
            }
        }

        public void SetLocalPlayerName(string playerName)
        {
            LocalPlayerName = playerName ?? "";
            if (UM_RoomPlayer.Local != null) UM_RoomPlayer.Local.CmdSetPlayerName(LocalPlayerName);
        }

        public void ToggleReady()
        {
            var local = UM_RoomPlayer.Local;
            if (local != null && !NetworkServer.active) local.CmdChangeReadyState(!local.readyToBegin);
        }

        // IConnectionEvents: แจ้ง UM_ConnectionProvider ให้ซ่อน/แสดงหน้า Host-Join
        public override void OnRoomClientConnect()
        {
            OnClientConnectedToServer?.Invoke();
        }

        public override void OnRoomClientDisconnect()
        {
            OnClientDisconnectedFromServer?.Invoke();
            GameEvents.OnSystemNotification?.Invoke("Disconnected from room");
        }

        /// <summary>ค่าเริ่มต้นของ Mirror เปลี่ยนฉากทันทีเมื่อทุกคนพร้อม — Lab 10 ให้ Host เป็นคนกด Start</summary>
        public override void OnRoomServerPlayersReady()
        {
            GameEvents.OnSystemNotification?.Invoke("All players ready — Host can start the match");
        }

        // ---------------- ILobbyService: เริ่มแมตช์ (M2) ----------------

        public LobbyGameMode SelectedMode
        {
            get
            {
                var host = UM_RoomPlayer.HostPlayer;
                return host != null ? host.SelectedMode : LobbyGameMode.PvPArena;
            }
        }

        public bool CanStartMatch => NetworkServer.active && InRoom && allPlayersReady;

        public void SelectMode(LobbyGameMode mode)
        {
            if (!NetworkServer.active) return;   // Host เท่านั้น (Host คือ Server)
            var host = UM_RoomPlayer.HostPlayer;
            if (host != null) host.ServerSetMode(mode);
        }

        public void StartMatch()
        {
            if (!CanStartMatch) return;
            GameplayScene = SelectedMode == LobbyGameMode.CoopBaseDefense && !string.IsNullOrEmpty(_coopScene) ? _coopScene : _arenaScene;
            ServerChangeScene(GameplayScene);   // ทุกเครื่องโหลดฉากเดียวกัน
        }

        /// <summary>Room Player → Game Player: เกิดที่จุดตามลำดับในห้อง และได้ index เดิม</summary>
        public override GameObject OnRoomServerCreateGamePlayer(NetworkConnectionToClient conn, GameObject roomPlayer)
        {
            var room = roomPlayer.GetComponent<UM_RoomPlayer>();
            int index = room != null ? room.index : 0;

            Transform start = FindStartPosition(index);
            GameObject gamePlayer = start != null
                ? Instantiate(playerPrefab, start.position, start.rotation)
                : Instantiate(playerPrefab);
            gamePlayer.GetComponent<UM_PlayerNetworkController>().ServerAssignIndex(index);
            return gamePlayer;
        }

        /// <summary>ส่งข้อมูลที่ติดตัวมาจากห้องให้ Game Player (เรียกหลังฉากเกมโหลดเสร็จบนเครื่องนั้น)</summary>
        public override bool OnRoomServerSceneLoadedForPlayer(NetworkConnectionToClient conn, GameObject roomPlayer, GameObject gamePlayer)
        {
            var room = roomPlayer.GetComponent<UM_RoomPlayer>();
            var player = gamePlayer.GetComponent<UM_PlayerNetworkController>();
            if (room != null && player != null) player.ServerSetDisplayName(room.PlayerName);
            return true;
        }

        private static Transform FindStartPosition(int index)
        {
            foreach (var t in startPositions)
            {
                if (t != null && t.name == $"SpawnPoint_P{index + 1}") return t;
            }
            return startPositions.Count > 0 ? startPositions[index % startPositions.Count] : null;
        }

        // ---------------- INetworkSceneManager: กลับห้อง (M3) ----------------

        public bool CanReturnToLobby => NetworkServer.active && !Utils.IsSceneActive(RoomScene);

        public void ReturnToLobby()
        {
            if (!CanReturnToLobby) return;
            ServerChangeScene(RoomScene);   // Mirror แปลง Game Player กลับเป็น Room Player และล้าง Ready
        }

        // ---------------- ผู้เล่นหลุด (M3) ----------------

        public override void OnRoomServerDisconnect(NetworkConnectionToClient conn)
        {
            GameEvents.OnSystemNotification?.Invoke("A player left the room");
        }

        public override void OnRoomStopClient()
        {
            GameEvents.OnMatchStateChanged?.Invoke("Offline");
        }
    }
}
