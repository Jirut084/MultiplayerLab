using UnityEngine;
using UnityEngine.UI;
using DG333.Core;
using DG333.Networking; // SceneInterface.Resolve (ไม่ได้ใช้ Mirror)

namespace DG333.Presentation
{
    /// <summary>
    /// หน้าห้องพักคอย (Lab 10) — View ล้วน ไม่รู้จัก Mirror อ่านและสั่งผ่าน ILobbyService เท่านั้น
    /// ช่องผู้เล่น 4 ช่อง (ชื่อ / Ready / Host) · ช่องพิมพ์ชื่อ · ปุ่ม Ready · Host เลือกโหมดและกด Start
    /// </summary>
    public class LobbyView : MonoBehaviour
    {
        [Header("Service")]
        [Tooltip("Component ที่ implement ILobbyService (เช่น CustomRoomManager) — ว่างไว้เพื่อให้ค้นหาเองอัตโนมัติ")]
        [SerializeField] private MonoBehaviour _serviceSource;

        [Header("UI")]
        [SerializeField] private GameObject _lobbyPanel;
        [SerializeField] private Text[] _slotNames = new Text[4];
        [SerializeField] private Text[] _slotStates = new Text[4];
        [SerializeField] private Image[] _slotColors = new Image[4];
        [SerializeField] private InputField _nameInput;
        [SerializeField] private Dropdown _modeDropdown;
        [SerializeField] private Text _modeText;
        [SerializeField] private Button _readyButton;
        [SerializeField] private Text _readyButtonText;
        [SerializeField] private Button _startButton;
        [SerializeField] private Text _statusText;

        private static readonly Color[] SlotColors =
        {
            new Color(0.2f, 0.6f, 1.0f), new Color(1.0f, 0.3f, 0.3f), new Color(0.3f, 0.9f, 0.4f), new Color(1.0f, 0.85f, 0.2f)
        };
        private static readonly string[] ModeNames = { "PvP Arena", "Co-op Base Defense" };

        private ILobbyService _lobby;
        private bool _wasInRoom;

        private void Start()
        {
            if (_readyButton != null) _readyButton.onClick.AddListener(() => Service()?.ToggleReady());
            if (_startButton != null) _startButton.onClick.AddListener(() => Service()?.StartMatch());
            if (_nameInput != null) _nameInput.onEndEdit.AddListener(n => Service()?.SetLocalPlayerName(n));
            if (_modeDropdown != null)
            {
                _modeDropdown.ClearOptions();
                _modeDropdown.AddOptions(new System.Collections.Generic.List<string>(ModeNames));
                _modeDropdown.onValueChanged.AddListener(v => Service()?.SelectMode((LobbyGameMode)v));
            }
            if (_lobbyPanel != null) _lobbyPanel.SetActive(false);
        }

        // NetworkManager แบบห้องอยู่ใน DontDestroyOnLoad — หาใหม่ถ้าตัวเดิมถูกทำลาย
        private ILobbyService Service()
        {
            if (_lobby == null || (_lobby is Object o && o == null)) _lobby = SceneInterface.Resolve<ILobbyService>(_serviceSource);
            return _lobby;
        }

        private void Update()
        {
            var lobby = Service();
            bool inRoom = lobby != null && lobby.InRoom;
            if (_lobbyPanel != null && _lobbyPanel.activeSelf != inRoom) _lobbyPanel.SetActive(inRoom);
            if (inRoom && !_wasInRoom && _nameInput != null && !string.IsNullOrEmpty(_nameInput.text))
                lobby.SetLocalPlayerName(_nameInput.text);   // ส่งชื่อที่พิมพ์ไว้ก่อนเชื่อมต่อ
            _wasInRoom = inRoom;
            if (!inRoom) return;

            var slots = lobby.Slots;
            bool localReady = false;
            for (int i = 0; i < _slotNames.Length; i++)
            {
                bool used = i < slots.Count;
                var slot = used ? slots[i] : default;
                if (_slotNames[i] != null) _slotNames[i].text = used ? slot.Name + (slot.IsLocal ? "  (You)" : "") : "— waiting —";
                if (_slotStates[i] != null) _slotStates[i].text = !used ? "" : slot.IsHost ? "HOST" : slot.IsReady ? "READY" : "NOT READY";
                if (_slotColors[i] != null) _slotColors[i].color = used ? SlotColors[slot.Index % SlotColors.Length] : new Color(0.25f, 0.25f, 0.25f);
                if (used && slot.IsLocal) localReady = slot.IsReady;
            }

            int mode = (int)lobby.SelectedMode;
            if (_modeDropdown != null)
            {
                _modeDropdown.gameObject.SetActive(lobby.IsHost);
                if (_modeDropdown.value != mode) _modeDropdown.SetValueWithoutNotify(mode);
            }
            if (_modeText != null) _modeText.text = "Mode: " + ModeNames[Mathf.Clamp(mode, 0, ModeNames.Length - 1)];

            if (_readyButton != null) _readyButton.gameObject.SetActive(!lobby.IsHost);
            if (_readyButtonText != null) _readyButtonText.text = localReady ? "CANCEL READY" : "READY";
            if (_startButton != null)
            {
                _startButton.gameObject.SetActive(lobby.IsHost);
                _startButton.interactable = lobby.CanStartMatch;
            }
            if (_statusText != null)
            {
                _statusText.text = lobby.CanStartMatch ? "All players ready!"
                    : $"Players {slots.Count} / {lobby.MaxPlayers}  (need {lobby.MinPlayers}, everyone ready)";
            }
        }
    }
}
