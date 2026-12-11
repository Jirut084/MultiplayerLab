using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;
using DG333.Events;

namespace DG333.InputDrivers
{
    /// <summary>
    /// "โกงจำลอง" สำหรับทดสอบ Lab 09 (ทำงานเฉพาะใน Editor / Development Build และเฉพาะตัวละครของเครื่องนี้)
    ///   F1 = ความเร็ว ×3 (เปิด/ปิด) — กด Shift วิ่งเพื่อให้เร็วเกินขีดจำกัดของ Server
    ///   F2 = วาร์ปไปข้างหน้า 15 เมตร
    /// ตัวละครเป็น Client Authority — สิ่งที่ทำที่นี่คือสิ่งที่ Client ที่แก้โค้ดทำได้จริง · ไม่รู้จัก Mirror
    /// </summary>
    public class DevCheatInput : MonoBehaviour
    {
        [SerializeField] private float _speedMultiplier = 3f;
        [SerializeField] private float _warpDistance = 15f;

        private ThirdPersonController _controller;
        private CharacterController _characterController;
        private PlayerInput _playerInput;
        private float _baseMoveSpeed;
        private float _baseSprintSpeed;
        private bool _speedCheat;

        private void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            _characterController = GetComponent<CharacterController>();
            _playerInput = GetComponent<PlayerInput>();
            if (_controller != null)
            {
                _baseMoveSpeed = _controller.MoveSpeed;
                _baseSprintSpeed = _controller.SprintSpeed;
            }
        }

#if UNITY_EDITOR || DEBUG
        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            // เฉพาะตัวละครที่เครื่องนี้ควบคุม (PlayerInput เปิดเฉพาะ Local Player ตั้งแต่ Lab 02)
            if (_playerInput == null || !_playerInput.enabled || Keyboard.current == null) return;

            if (Keyboard.current.f1Key.wasPressedThisFrame) ToggleSpeed();
            if (Keyboard.current.f2Key.wasPressedThisFrame) Warp();
        }
#endif

        private void ToggleSpeed()
        {
            if (_controller == null) return;
            _speedCheat = !_speedCheat;
            float m = _speedCheat ? _speedMultiplier : 1f;
            _controller.MoveSpeed = _baseMoveSpeed * m;
            _controller.SprintSpeed = _baseSprintSpeed * m;
            GameEvents.OnSystemNotification?.Invoke(_speedCheat ? $"[Cheat] Speed x{_speedMultiplier:0} ON" : "[Cheat] Speed OFF");
        }

        private void Warp()
        {
            if (_characterController != null) _characterController.enabled = false;
            transform.position += transform.forward * _warpDistance;
            Physics.SyncTransforms();
            if (_characterController != null) _characterController.enabled = true;
            GameEvents.OnSystemNotification?.Invoke($"[Cheat] Warp {_warpDistance:0} m");
        }
    }
}
