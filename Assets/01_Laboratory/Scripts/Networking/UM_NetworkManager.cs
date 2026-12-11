using System;
using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// ศูนย์กลางการบริหารจัดการเครือข่าย Mirror ประจำตัวเกมต้นแบบ (UM Prototype)
    /// รับผิดชอบการเริ่ม Host/Client/Server, การจัดการ Spawning เอนทิตี, และเปลี่ยน Scene
    /// </summary>
    public class UM_NetworkManager : NetworkManager, IConnectionEvents
    {
        public static UM_NetworkManager Instance => singleton as UM_NetworkManager;

        public event Action OnClientConnectedToServer;
        public event Action OnClientDisconnectedFromServer;

        public override void Awake()
        {
            base.Awake();
            // ตั้งค่า Frame Rate ให้ลื่นไหลและคงที่สำหรับ Network Simulation
            Application.targetFrameRate = 60;
        }

        #region Server Lifecycle Callbacks

        public override void OnStartServer()
        {
            base.OnStartServer();
            Debug.Log("<color=green>[UM_NetworkManager] Mirror Server Started.</color>");
            GameEvents.OnSystemNotification?.Invoke("Server Started.");
        }

        public override void OnServerAddPlayer(NetworkConnectionToClient conn)
        {
            // กำหนด playerIndex ว่างต่ำสุด (0..MAX_PLAYERS-1) — ใช้เป็นสี, ช่อง HUD และจุดเกิด
            int index = FindFreePlayerIndex();
            if (index < 0)
            {
                Debug.LogWarning("[UM_NetworkManager] Arena is full. Rejecting connection " + conn.connectionId);
                conn.Disconnect();
                return;
            }

            // จุดเกิดมาจาก NetworkStartPosition ในฉาก (Mirror เก็บไว้ใน NetworkManager.startPositions)
            Vector3 spawnPos = new Vector3(index * 3f, 1f, 0f);
            Quaternion spawnRot = Quaternion.identity;
            if (startPositions.Count > 0)
            {
                Transform start = startPositions.Find(t => t != null && t.name == $"SpawnPoint_P{index + 1}");
                if (start == null)
                {
                    start = startPositions[index % startPositions.Count];
                }
                if (start != null)
                {
                    spawnPos = start.position;
                    spawnRot = start.rotation;
                }
            }

            GameObject player = Instantiate(playerPrefab, spawnPos, spawnRot);
            Physics.SyncTransforms();
            player.GetComponent<UM_PlayerNetworkController>().ServerAssignIndex(index);
            NetworkServer.AddPlayerForConnection(conn, player);

            Debug.Log($"<color=cyan>[UM_NetworkManager] Player {index + 1} added: ConnId={conn.connectionId}</color>");
        }

        private static int FindFreePlayerIndex()
        {
            for (int i = 0; i < GameConstants.MAX_PLAYERS; i++)
            {
                bool used = false;
                foreach (var p in UM_PlayerNetworkController.ServerPlayers)
                {
                    if (p.PlayerIndex == i) { used = true; break; }
                }
                if (!used) return i;
            }
            return -1;
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            Debug.Log($"<color=yellow>[UM_NetworkManager] Client disconnected: ConnId={conn.connectionId}</color>");
            base.OnServerDisconnect(conn);
        }

        public override void OnServerSceneChanged(string sceneName)
        {
            base.OnServerSceneChanged(sceneName);
            Debug.Log($"<color=cyan>[UM_NetworkManager] Server Scene Changed to: {sceneName}</color>");
            // การสร้างวัตถุในโลก (ไอเทม/บอท) ย้ายไป ServerWorldSpawner ในฉาก — เริ่มจาก OnStartServer จึงทำงานทั้งกรณี Host ในฉากเดียวกันและกรณีเปลี่ยนฉาก
        }

        #endregion

        #region Client Lifecycle Callbacks

        public override void OnClientConnect()
        {
            base.OnClientConnect();
            Debug.Log("<color=green>[UM_NetworkManager] Client connected to server successfully.</color>");
            OnClientConnectedToServer?.Invoke();
            GameEvents.OnSystemNotification?.Invoke("Connected to Server.");
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            GameEvents.OnMatchStateChanged?.Invoke("Offline");
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            GameEvents.OnMatchStateChanged?.Invoke("Offline");
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            Debug.Log("<color=red>[UM_NetworkManager] Client disconnected from server.</color>");
            OnClientDisconnectedFromServer?.Invoke();
            GameEvents.OnSystemNotification?.Invoke("Disconnected.");
        }

        #endregion
    }
}
