using UnityEngine;
using DG333.Core;
using DG333.Events;
using DG333.Presentation;

namespace DG333.Networking
{
    /// <summary>
    /// ตัวเชื่อม ChatUIManager (UI ล้วน) ↔ UM_ChatBroadcastService (Mirror) — โครงเดียวกับ PUN_ChatConnector ของ PUNAI
    /// - ขาออก: UI → SendChat (ผู้รับตาม Dropdown)
    /// - ขาเข้า: Server → UI (สีเขียว = ข้อความของตัวเอง)
    /// - ข้อความระบบ (GameEvents.OnSystemNotification เช่น เก็บไอเทม, เวฟใหม่) แสดงในกล่องแชตเป็นสีเหลือง
    /// - ออฟไลน์: แสดงข้อความของตัวเองในเครื่อง (Loopback) เหมือน PUN_ChatConnector
    /// </summary>
    public class UM_ChatConnector : MonoBehaviour
    {
        private const string SelfColor = "#00FF00";
        private const string OtherColor = "#FFFFFF";
        private const string SystemColor = "#FFD34D";
        private const string OfflineColor = "#FFFF00";

        [SerializeField] private UM_ChatBroadcastService _service;

        private ChatUIManager _ui;

        private void Start()
        {
            if (_service == null) _service = FindAnyObjectByType<UM_ChatBroadcastService>();
            _ui = ChatUIManager.Instance;

            if (_ui != null) _ui.OnRequestSendMessage += HandleUiSendRequest;
            if (_service != null) _service.OnEventReceived += HandleNetworkEvent;
            GameEvents.OnSystemNotification += HandleSystemNotification;
        }

        private void OnDestroy()
        {
            if (_ui != null) _ui.OnRequestSendMessage -= HandleUiSendRequest;
            if (_service != null) _service.OnEventReceived -= HandleNetworkEvent;
            GameEvents.OnSystemNotification -= HandleSystemNotification;
        }

        private void HandleUiSendRequest(string message, int targetIndex)
        {
            if (_service == null || !global::Mirror.NetworkClient.isConnected)
            {
                if (_ui != null) _ui.ReceiveMessage("Me(Offline)", message, OfflineColor);
                return;
            }

            _service.SendChat(message, (UMChatTarget)Mathf.Clamp(targetIndex, 0, 2));
        }

        private void HandleNetworkEvent(NetworkEventCode code, object content, int senderIndex)
        {
            if (_ui == null || code != NetworkEventCode.ChatMessage) return;

            bool isSelf = senderIndex >= 0 && senderIndex == UM_ChatBroadcastService.LocalPlayerIndex;
            string sender = _service != null && !string.IsNullOrEmpty(_service.LastSenderName) ? _service.LastSenderName : "Unknown";
            _ui.ReceiveMessage(sender, content != null ? content.ToString() : string.Empty, isSelf ? SelfColor : OtherColor);
        }

        private void HandleSystemNotification(string message)
        {
            if (_ui != null && !string.IsNullOrEmpty(message)) _ui.ReceiveMessage("System", message, SystemColor);
        }
    }
}
