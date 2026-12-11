using UnityEngine;
using UnityEngine.UI;
using DG333.Core;

namespace DG333.Networking
{
    /// <summary>
    /// หน้าต่างควบคุมการเชื่อมต่อ (Lab 02 Connection UI) — View ล้วน ไม่รู้จัก Mirror
    /// สั่งงานผ่าน IConnectionControl (UM_ConnectionProvider เป็นผู้ implement)
    /// </summary>
    public class UM_ConnectionUI : MonoBehaviour
    {
        [Header("Connection Control")]
        [Tooltip("Component ที่ implement IConnectionControl (เช่น UM_ConnectionProvider) — ว่างไว้เพื่อให้ค้นหาในฉากอัตโนมัติ")]
        [SerializeField] private MonoBehaviour _provider;

        [Header("UI Components")]
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private Button _btnHost;
        [SerializeField] private Button _btnClient;
        [SerializeField] private Button _btnServerOnly;
        [SerializeField] private Button _btnDisconnect;
        [SerializeField] private InputField _inputIpAddress;
        [SerializeField] private Text _textStatus;

        private IConnectionControl _connection;

        private void Start()
        {
            _connection = SceneInterface.Resolve<IConnectionControl>(_provider);

            if (_btnHost != null) _btnHost.onClick.AddListener(OnHostClicked);
            if (_btnClient != null) _btnClient.onClick.AddListener(OnClientClicked);
            if (_btnServerOnly != null) _btnServerOnly.onClick.AddListener(OnServerOnlyClicked);
            if (_btnDisconnect != null) _btnDisconnect.onClick.AddListener(OnDisconnectClicked);

            if (_connection != null)
            {
                _connection.StateChanged += UpdateStateUI;
                UpdateStateUI(_connection.CurrentState);
            }
        }

        private void OnDestroy()
        {
            if (_connection != null)
            {
                _connection.StateChanged -= UpdateStateUI;
            }
        }

        private void OnHostClicked()
        {
            _connection?.Host();
        }

        private void OnClientClicked()
        {
            if (_connection == null) return;

            string address = _inputIpAddress != null ? _inputIpAddress.text : string.Empty;
            _connection.Join(address);
        }

        private void OnServerOnlyClicked()
        {
            _connection?.StartServerOnly();
        }

        private void OnDisconnectClicked()
        {
            _connection?.Disconnect();
        }

        private void Update()
        {
            // Lab 10: Provider อาจถูกทำลายพร้อม NetworkManager ตัวซ้ำในฉากเกม — หาตัวที่ยังอยู่ (DontDestroyOnLoad) ใหม่
            if (_connection is Object dead && dead == null)
            {
                _connection = SceneInterface.Resolve<IConnectionControl>(null);
                if (_connection != null)
                {
                    _connection.StateChanged += UpdateStateUI;
                    UpdateStateUI(_connection.CurrentState);
                }
            }

            // ตรวจสอบสถานะการเชื่อมต่ออย่างสม่ำเสมอ เพื่อปิด UI ลงอัตโนมัติเมื่อเปลี่ยนสถานะหรือกำลังเล่นเกม
            CheckConnectionAndSceneState();
        }

        private void CheckConnectionAndSceneState()
        {
            bool isConnected = _connection != null && _connection.CurrentState == NetworkConnectionState.InRoom;

            // ตรวจสอบ fallback ผ่าน Mirror หากมี เพื่อความแน่นอน
            if (!isConnected && (Mirror.NetworkServer.active || Mirror.NetworkClient.isConnected))
            {
                isConnected = true;
            }

            // ซ่อน Connection Panel เมื่อเชื่อมต่อแล้วเท่านั้น (เมื่อยัง Offline ต้องเปิดไว้ให้ผู้เล่นกด Host / Join)
            bool shouldHidePanel = isConnected;

            if (_panelRoot != null && _panelRoot.activeSelf == shouldHidePanel)
            {
                _panelRoot.SetActive(!shouldHidePanel);
            }

            if (_btnDisconnect != null && _btnDisconnect.gameObject.activeSelf != isConnected)
            {
                _btnDisconnect.gameObject.SetActive(isConnected);
            }

            if (_textStatus != null)
            {
                if (_connection != null)
                {
                    _textStatus.text = $"Status: {_connection.CurrentState}";
                }
                else if (Mirror.NetworkServer.active && Mirror.NetworkClient.isConnected)
                {
                    _textStatus.text = "Status: Host";
                }
                else if (Mirror.NetworkClient.isConnected)
                {
                    _textStatus.text = "Status: Client";
                }
                else if (Mirror.NetworkServer.active)
                {
                    _textStatus.text = "Status: Server";
                }
                else
                {
                    _textStatus.text = "Status: Offline";
                }
            }
        }

        private void UpdateStateUI(NetworkConnectionState state)
        {
            if (_textStatus != null)
            {
                _textStatus.text = $"Status: {state}";
            }

            CheckConnectionAndSceneState();
        }
    }
}
