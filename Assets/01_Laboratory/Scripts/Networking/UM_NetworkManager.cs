using System;
using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    public class UM_NetworkManager : NetworkManager
    {
        public static UM_NetworkManager Instance => singleton as UM_NetworkManager;

        public event Action OnClientConnectedToServer;
        public event Action OnClientDisconnectedFromServer;

        public override void Awake()
        {
            base.Awake();
            Application.targetFrameRate = 60;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            Debug.Log("<color=green>[UM_NetworkManager] Mirror Server Started.</color>");
            GameEvents.OnSystemNotification?.Invoke("Server Started.");
        }

        public override void OnClientConnect()
        {
            base.OnClientConnect();
            Debug.Log("<color=green>[UM_NetworkManager] Client connected to server successfully.</color>");
            OnClientConnectedToServer?.Invoke();
            GameEvents.OnSystemNotification?.Invoke("Connected to Server.");
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            Debug.Log("<color=red>[UM_NetworkManager] Client disconnected from server.</color>");
            OnClientDisconnectedFromServer?.Invoke();
            GameEvents.OnSystemNotification?.Invoke("Disconnected.");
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

        public override void OnServerAddPlayer(NetworkConnectionToClient conn)
        {
            int index = FindFreePlayerIndex();
            if (index < 0)
            {
                Debug.LogWarning("[UM_NetworkManager] Arena is full. Rejecting connection " + conn.connectionId);
                conn.Disconnect();
                return;
            }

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
    }
}
