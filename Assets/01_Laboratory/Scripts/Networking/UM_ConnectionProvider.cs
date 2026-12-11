using UnityEngine;
using Mirror;
using DG333.Core;

namespace DG333.Networking
{
    /// <summary>
    /// Adapter เชื่อมโยง Base_NetworkProvider ของ Core Architecture เข้ากับ Mirror NetworkManager
    /// รองรับทั้งโหมด Host, Dedicated Server, Client และ Virtual Players (MPM)
    /// </summary>
    public class UM_ConnectionProvider : Base_NetworkProvider, IConnectionControl
    {
        [Header("Connection Settings")]
        [SerializeField] private string _serverAddress = "localhost";
        [SerializeField] private ushort _serverPort = GameConstants.DEFAULT_PORT;

        private IConnectionEvents _manager;   // Lab 10: UM_NetworkManager หรือ CustomRoomManager

        public override string CurrentRoomName => NetworkManager.singleton != null && NetworkServer.active 
            ? "Mirror_HostRoom" 
            : "Mirror_ClientSession";

        private void Start()
        {
            _manager = NetworkManager.singleton as IConnectionEvents;
            if (_manager != null)
            {
                _manager.OnClientConnectedToServer += HandleClientConnected;
                _manager.OnClientDisconnectedFromServer += HandleClientDisconnected;
            }

            ApplyPortToTransport();

            // ตรวจสอบว่า Network เชื่อมต่ออยู่แล้วหรือไม่ (เช่น ตอนโหลดหรือเปลี่ยนข้ามฉากเข้าสู่ Arena)
            if (NetworkServer.active || NetworkClient.isConnected)
            {
                UpdateState(NetworkConnectionState.InRoom);
            }
            else
            {
                UpdateState(NetworkConnectionState.Offline);
            }
        }

        private void OnDestroy()
        {
            if (_manager != null)
            {
                _manager.OnClientConnectedToServer -= HandleClientConnected;
                _manager.OnClientDisconnectedFromServer -= HandleClientDisconnected;
            }
        }

        public override void Connect()
        {
            if (NetworkClient.isConnected || NetworkServer.active) return;

            ApplyPortToTransport();
            UpdateState(NetworkConnectionState.Connecting);
            if (NetworkManager.singleton != null)
            {
                NetworkManager.singleton.networkAddress = _serverAddress;
                NetworkManager.singleton.StartClient();
            }
        }

        public override void Disconnect()
        {
            if (NetworkManager.singleton == null) return;

            if (NetworkServer.active && NetworkClient.isConnected)
            {
                NetworkManager.singleton.StopHost();
            }
            else if (NetworkClient.isConnected)
            {
                NetworkManager.singleton.StopClient();
            }
            else if (NetworkServer.active)
            {
                NetworkManager.singleton.StopServer();
            }

            UpdateState(NetworkConnectionState.Offline);
        }

        public override void CreateRoom()
        {
            if (NetworkServer.active) return;

            ApplyPortToTransport();
            UpdateState(NetworkConnectionState.Connecting);
            if (NetworkManager.singleton != null)
            {
                NetworkManager.singleton.StartHost();
                UpdateState(NetworkConnectionState.InRoom);
                NotifyReadyToSpawn();
            }
        }

        public override void JoinLobby()
        {
            UpdateState(NetworkConnectionState.InLobby);
        }

        public override void JoinRandomRoom()
        {
            Connect();
        }

        public override void SpawnGameplayObjects()
        {
            Debug.Log("[UM_ConnectionProvider] Gameplay objects spawned via Mirror NetworkServer.");
        }

        public ushort ServerPort => _serverPort;

        // ---- IConnectionControl: ให้ UI สั่งเชื่อมต่อโดยไม่รู้จัก NetworkManager ----
        public event System.Action<NetworkConnectionState> StateChanged
        {
            add => OnStateChanged += value;
            remove => OnStateChanged -= value;
        }

        public void Host() => CreateRoom();

        public void Join(string address)
        {
            SetTargetAddress(address);
            Connect();
        }

        public void StartServerOnly()
        {
            if (NetworkManager.singleton == null || NetworkServer.active) return;

            ApplyPortToTransport();
            NetworkManager.singleton.StartServer();
            UpdateState(NetworkConnectionState.InRoom);
        }

        public void SetTargetAddress(string address)
        {
            _serverAddress = string.IsNullOrWhiteSpace(address) ? "localhost" : address.Trim();
        }

        public void SetTargetPort(ushort port)
        {
            _serverPort = port;
            ApplyPortToTransport();
        }

        private void ApplyPortToTransport()
        {
            if (Transport.active is PortTransport portTransport)
            {
                portTransport.Port = _serverPort;
            }
        }

        private void HandleClientConnected()
        {
            UpdateState(NetworkConnectionState.InRoom);
            NotifyReadyToSpawn();
        }

        private void HandleClientDisconnected()
        {
            UpdateState(NetworkConnectionState.Offline);
        }
    }
}
