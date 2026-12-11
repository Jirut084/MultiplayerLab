using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>ผู้รับข้อความแชต (ลำดับตรงกับ Dropdown ใน ChatUIManager: All / Host / Others)</summary>
    public enum UMChatTarget : byte
    {
        All = 0,
        Host = 1,
        Others = 2
    }

    /// <summary>
    /// โครงสร้างข้อมูล Custom Message สำหรับระบบแชตและข้อความบรอดคาสต์
    /// </summary>
    public struct UMChatNetworkMessage : NetworkMessage
    {
        public byte EventCode;
        public string Content;
        public int SenderId;      // playerIndex ที่ Server ตรวจสอบแล้ว (-1 = Server/ไม่ทราบ)
        public string SenderName;
        public byte Target;       // UMChatTarget
    }

    /// <summary>
    /// บริการส่งข้อมูล Broadcast และ In-game Chat ผ่าน Mirror Custom Network Messages (Lab 06)
    /// Server เป็นผู้กำหนดชื่อ/ลำดับผู้ส่ง (Client ปลอมแปลงไม่ได้) และเป็นผู้ตัดสินเส้นทางส่งตามผู้รับ
    /// M3: Server ตรวจข้อความเองก่อนส่งต่อ (อัตราการส่ง, Rich Text, ความยาว)
    /// </summary>
    public class UM_ChatBroadcastService : NetworkBehaviour, INetworkBroadcastService
    {
        private const int MaxMessageLength = 200;
        private const float MinChatInterval = 0.5f; // Lab 06 M3: ข้อความต่อ Connection ห่างกันอย่างน้อย (วินาที)
        private static readonly Regex RichTextTag = new Regex("<[^>]*>");

        // Server: เวลาที่แต่ละ Connection ส่งข้อความล่าสุด (ใช้จำกัดอัตรา)
        private readonly Dictionary<int, double> _lastChatTime = new Dictionary<int, double>();

        public event Action<NetworkEventCode, object, int> OnEventReceived;

        /// <summary>ชื่อผู้ส่งของข้อความล่าสุด (Connector อ่านทันทีหลัง OnEventReceived)</summary>
        public string LastSenderName { get; private set; }

        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.RegisterHandler<UMChatNetworkMessage>(HandleIncomingMessage);
        }

        public override void OnStopClient()
        {
            NetworkClient.UnregisterHandler<UMChatNetworkMessage>();
            base.OnStopClient();
        }

        /// <summary>INetworkBroadcastService: true = ทุกคนยกเว้นผู้ส่ง, false = ทุกคน</summary>
        public void SendBroadcast(NetworkEventCode eventCode, object content, bool sendToOthersOnly)
        {
            Send(eventCode, content != null ? content.ToString() : string.Empty,
                sendToOthersOnly ? UMChatTarget.Others : UMChatTarget.All);
        }

        /// <summary>ส่งแชตตามผู้รับ (ใช้โดย UM_ChatConnector)</summary>
        public void SendChat(string text, UMChatTarget target)
        {
            Send(NetworkEventCode.ChatMessage, text, target);
        }

        /// <summary>ผู้เล่นของเครื่องนี้ (playerIndex) — ใช้ไฮไลต์ข้อความของตัวเอง; -1 ถ้ายังไม่มีผู้เล่น</summary>
        public static int LocalPlayerIndex
        {
            get
            {
                var local = NetworkClient.localPlayer;
                if (local != null && local.TryGetComponent(out UM_PlayerNetworkController pc)) return pc.PlayerIndex;
                return -1;
            }
        }

        private void Send(NetworkEventCode eventCode, string text, UMChatTarget target)
        {
            if (!NetworkClient.isConnected || string.IsNullOrWhiteSpace(text)) return;
            if (text.Length > MaxMessageLength) text = text.Substring(0, MaxMessageLength);

            CmdBroadcastMessage(new UMChatNetworkMessage
            {
                EventCode = (byte)eventCode,
                Content = text,
                Target = (byte)target
            });
        }

        [Command(requiresAuthority = false)]
        private void CmdBroadcastMessage(UMChatNetworkMessage msg, NetworkConnectionToClient sender = null)
        {
            // Server กำหนดตัวตนผู้ส่งเอง ไม่เชื่อค่าจาก Client
            int index = -1;
            string senderName = "Server";
            if (sender != null && sender.identity != null && sender.identity.TryGetComponent(out UM_PlayerNetworkController pc))
            {
                index = pc.PlayerIndex;
                senderName = pc.DisplayName;   // Lab 10: ชื่อจากห้อง (ค่าเริ่มต้น "P1", "P2")
            }
            msg.SenderId = index;
            msg.SenderName = senderName;

            // Lab 06 M3: ตรวจซ้ำบน Server — Client ที่แก้โค้ดข้ามการตรวจฝั่งตัวเองได้
            if (!ServerAcceptMessage(ref msg, sender)) return;

            switch ((UMChatTarget)msg.Target)
            {
                case UMChatTarget.Others:
                    foreach (var conn in NetworkServer.connections.Values)
                    {
                        if (conn != sender) conn.Send(msg);
                    }
                    break;

                case UMChatTarget.Host:
                    // Host = Server ที่เป็น Client ด้วย; ถ้าเป็น Dedicated Server จะไม่มีผู้รับ
                    if (NetworkServer.localConnection != null) NetworkServer.localConnection.Send(msg);
                    // ให้ผู้ส่งเห็นข้อความของตัวเองด้วย
                    if (sender != null && sender != NetworkServer.localConnection) sender.Send(msg);
                    break;

                default:
                    NetworkServer.SendToAll(msg);
                    break;
            }
        }

        /// <summary>Lab 06 M3: จำกัดอัตราการส่ง ตัด Rich Text tag และตัดความยาว — คืน false ถ้าทิ้งข้อความ</summary>
        [Server]
        private bool ServerAcceptMessage(ref UMChatNetworkMessage msg, NetworkConnectionToClient sender)
        {
            // 1. จำกัดอัตรา: ไม่เกิน 1 ข้อความต่อ MinChatInterval ต่อ Connection แล้วแจ้งผู้ส่งคนเดียว
            if (sender != null)
            {
                double now = NetworkTime.time;
                if (_lastChatTime.TryGetValue(sender.connectionId, out double last) && now - last < MinChatInterval)
                {
                    sender.Send(ServerNotice("ส่งข้อความเร็วเกินไป — ข้อความถูกทิ้ง"));
                    return false;
                }
                _lastChatTime[sender.connectionId] = now;
            }

            // 2. ตัด Rich Text tag กันปลอมสี/ปลอมข้อความระบบ แล้วตัดความยาวซ้ำ (ไม่เชื่อการตัดฝั่ง Client)
            string text = RichTextTag.Replace(msg.Content ?? string.Empty, string.Empty).Trim();
            if (text.Length > MaxMessageLength) text = text.Substring(0, MaxMessageLength);
            if (text.Length == 0) return false;

            msg.Content = text;
            return true;
        }

        private static UMChatNetworkMessage ServerNotice(string text) => new UMChatNetworkMessage
        {
            EventCode = (byte)NetworkEventCode.ChatMessage,
            Content = text,
            SenderId = -1,
            SenderName = "Server",
            Target = (byte)UMChatTarget.All
        };

        private void HandleIncomingMessage(UMChatNetworkMessage msg)
        {
            // แสดงผลโดย UI/Connector ผ่าน OnEventReceived (ไม่ยิง GameEvents.OnSystemNotification เพื่อกันซ้ำกับ HUD)
            LastSenderName = msg.SenderName;
            OnEventReceived?.Invoke((NetworkEventCode)msg.EventCode, msg.Content, msg.SenderId);
        }
    }
}
