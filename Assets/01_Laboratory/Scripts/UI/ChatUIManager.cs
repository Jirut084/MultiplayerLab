using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace DG333.Presentation
{
    /// <summary>
    /// UI แชต (ต้นฉบับ: PUNAI/ChatSystem/ChatUIManager.cs) — ไม่รู้จักเครือข่ายเลย
    /// สื่อสารผ่าน OnRequestSendMessage (ขาออก) และ ReceiveMessage (ขาเข้า) ให้ Connector ของแต่ละเฟรมเวิร์กมาต่อ
    /// ส่วนที่เพิ่มจากต้นฉบับ: IsTyping (ให้ระบบควบคุมตัวละครหยุดรับ Input), กด Enter เพื่อโฟกัส / Esc เพื่อออก,
    /// จำกัดจำนวนข้อความ, ข้อความระบบ
    /// </summary>
    public class ChatUIManager : MonoBehaviour
    {
        public static ChatUIManager Instance { get; private set; }

        /// <summary>true ขณะช่องพิมพ์ถูกโฟกัส — ผู้เล่นต้องไม่ขยับ/โจมตีด้วยปุ่มที่พิมพ์</summary>
        public static bool IsTyping { get; private set; }

        /// <summary>แจ้งเมื่อสถานะ IsTyping เปลี่ยน</summary>
        public static event Action<bool> OnTypingChanged;

        [Header("UI References")]
        [SerializeField] private TMP_Dropdown _targetDropdown;
        [SerializeField] private TMP_InputField _inputField;
        [SerializeField] private Button _sendButton;
        [SerializeField] private ScrollRect _scrollRect;

        [Header("Message Instances")]
        [SerializeField] private Transform _chatContent;     // Content ใน ScrollView ▸ Viewport
        [SerializeField] private GameObject _messagePrefab;  // Prefab ที่มี TextMeshProUGUI

        [Header("Behaviour")]
        [SerializeField] private int _maxMessages = 80;

        /// <summary>(ข้อความ, ดัชนีผู้รับใน Dropdown: 0 = All, 1 = Host, 2 = Others)</summary>
        public event Action<string, int> OnRequestSendMessage;

        private readonly Queue<GameObject> _messages = new Queue<GameObject>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (_sendButton != null) _sendButton.onClick.AddListener(OnSendClicked);
            if (_inputField != null)
            {
                _inputField.onSubmit.AddListener(OnInputSubmit);
                _inputField.onSelect.AddListener(OnFieldSelected);
                _inputField.onDeselect.AddListener(OnFieldDeselected);
            }
        }

        private void OnDisable()
        {
            if (_sendButton != null) _sendButton.onClick.RemoveListener(OnSendClicked);
            if (_inputField != null)
            {
                _inputField.onSubmit.RemoveListener(OnInputSubmit);
                _inputField.onSelect.RemoveListener(OnFieldSelected);
                _inputField.onDeselect.RemoveListener(OnFieldDeselected);
            }
            SetTyping(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || _inputField == null) return;

            if (!_inputField.isFocused && keyboard.enterKey.wasPressedThisFrame)
            {
                _inputField.ActivateInputField();
            }
            else if (_inputField.isFocused && keyboard.escapeKey.wasPressedThisFrame)
            {
                _inputField.DeactivateInputField();
            }
        }

        // --- Input Logic ---

        private void OnSendClicked()
        {
            SendMessageLogic();
            _inputField.ActivateInputField();
        }

        private void OnInputSubmit(string text)
        {
            if (!string.IsNullOrWhiteSpace(text)) SendMessageLogic();

            // กด Enter แล้วพิมพ์ต่อได้ทันที
            _inputField.ActivateInputField();
        }

        private void OnFieldSelected(string _) => SetTyping(true);

        private void OnFieldDeselected(string _) => SetTyping(false);

        private static void SetTyping(bool value)
        {
            if (IsTyping == value) return;
            IsTyping = value;
            OnTypingChanged?.Invoke(value);
        }

        private void SendMessageLogic()
        {
            string message = _inputField.text;
            if (string.IsNullOrWhiteSpace(message)) return;

            OnRequestSendMessage?.Invoke(message, _targetDropdown != null ? _targetDropdown.value : 0);
            _inputField.text = string.Empty;
        }

        // --- Display Logic ---

        public void ReceiveMessage(string senderName, string message, string colorHex = "white")
        {
            if (_messagePrefab == null || _chatContent == null) return;

            GameObject item = Instantiate(_messagePrefab, _chatContent);
            var tmp = item.GetComponent<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.text = $"<color={colorHex}><b>[{senderName}]:</b></color> {message}";
            }

            _messages.Enqueue(item);
            while (_messages.Count > _maxMessages)
            {
                var old = _messages.Dequeue();
                if (old != null) Destroy(old);
            }

            if (isActiveAndEnabled) StartCoroutine(AutoScrollDown());
        }

        private IEnumerator AutoScrollDown()
        {
            // รอให้ Layout (Content Size Fitter) คำนวณเสร็จก่อน
            yield return new WaitForEndOfFrame();
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 0f;
        }
    }
}
