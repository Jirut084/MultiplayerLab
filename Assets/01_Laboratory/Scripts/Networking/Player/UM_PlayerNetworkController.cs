using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Mirror;
using StarterAssets;
using UnityEngine.InputSystem;
using DG333.Core;
using DG333.Events;
using DG333.InputDrivers;
using DG333.Entities;
using DG333.Presentation;

namespace DG333.Networking
{
    /// <summary>
    /// ตัวประสานงาน Network ของตัวละครผู้เล่น (Adapter ระหว่างระบบเล่นของ lab_01 กับ Mirror)
    /// - Server กำหนด playerIndex (0..3) ผ่าน [SyncVar] ใช้เป็นสี, จุดเกิด
    /// - Owner เท่านั้นที่เปิด ThirdPersonController / PlayerInput / LocalPlayerInputDriver
    ///   (Remote Proxy ปิดไว้ เพื่อไม่ให้ PlayerInput หลายตัวแย่งอุปกรณ์กัน)
    /// - การเคลื่อนที่เป็น Client-Authoritative ผ่าน NetworkTransform
    /// - Lab 03: Secondary Action (K) ส่งต่อให้ UM_PlayerProjectileSpawner ขอยิงกระสุนผ่าน [Command]
    /// - Lab 04: Primary (J) / Third (L) ส่งต่อให้ UM_PlayerCombat ขอโจมตีระยะประชิดผ่าน [Command]
    /// - Lab 05: วิ่งเร็วตาม Stamina (UM_PlayerStamina) และหยุดรับ Input เมื่อตาย (UM_Health.IsDead)
    /// - Lab 06: หยุดรับ Input ขณะพิมพ์แชต (ChatUIManager.OnTypingChanged)
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_PlayerNetworkController : NetworkBehaviour, IControllable
    {
        /// <summary>รายชื่อผู้เล่นบน Server</summary>
        public static readonly List<UM_PlayerNetworkController> ServerPlayers = new List<UM_PlayerNetworkController>();

        [SyncVar]
        private int _playerIndex = -1;

        private ThirdPersonController _controller;
        private StarterAssetsInputs _starterInputs;
        private PlayerInput _playerInput;
        private LocalPlayerInputDriver _inputDriver;
        private PlayerVisuals _visuals;
        private UM_PlayerProjectileSpawner _spawner; // Lab 03
        private UM_PlayerCombat _combat;             // Lab 04
        private UM_PlayerStamina _stamina;           // Lab 05
        private UM_Health _health;                   // Lab 05
        private bool _typingBlocked;                 // Lab 06

        public int PlayerIndex => _playerIndex;

        private void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            _starterInputs = GetComponent<StarterAssetsInputs>();
            _playerInput = GetComponent<PlayerInput>();
            _inputDriver = GetComponent<LocalPlayerInputDriver>();
            _visuals = GetComponent<PlayerVisuals>();
            _spawner = GetComponent<UM_PlayerProjectileSpawner>(); // Lab 03
            _combat = GetComponent<UM_PlayerCombat>();             // Lab 04
            _stamina = GetComponent<UM_PlayerStamina>();           // Lab 05
            _health = GetComponent<UM_Health>();                   // Lab 05
        }

        // ---------------- Server ----------------

        public override void OnStartServer()
        {
            base.OnStartServer();
            ServerPlayers.Add(this);
        }

        public override void OnStopServer()
        {
            ServerPlayers.Remove(this);
            base.OnStopServer();
        }

        [Server]
        public void ServerAssignIndex(int index)
        {
            _playerIndex = index;
        }

        // ---------------- Client ----------------

        public override void OnStartClient()
        {
            base.OnStartClient();

            Physics.SyncTransforms();

            name = $"Player_{_playerIndex + 1}";
            if (_visuals != null) _visuals.Initialize(_playerIndex);

            GameEvents.OnPlayerSpawned?.Invoke(_playerIndex, gameObject);

            // Lab 05: Hook ไม่ทำงานกับค่าเริ่มต้นตอน Spawn จึงแจ้ง HUD ด้วยค่าปัจจุบันเอง (สำคัญกับผู้เล่นที่เข้าทีหลัง)
            if (_health != null) _health.PublishHealth();
            if (_stamina != null) _stamina.PublishStamina();
        }

        public override void OnStopClient()
        {
            ChatUIManager.OnTypingChanged -= HandleTypingChanged; // Lab 06
            GameEvents.OnPlayerDespawned?.Invoke(_playerIndex);
            base.OnStopClient();
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();

            // PlayerInput ต้องเปิดก่อน ThirdPersonController (Start() ของมันค้นหา PlayerInput)
            if (_starterInputs != null) _starterInputs.enabled = true;
            if (_playerInput != null) _playerInput.enabled = true;
            if (_controller != null) _controller.enabled = true;

            if (_inputDriver != null)
            {
                _inputDriver.Bind(this);
                _inputDriver.enabled = true;
            }

            ChatUIManager.OnTypingChanged += HandleTypingChanged; // Lab 06
            GameEvents.OnSystemNotification?.Invoke($"You are Player {_playerIndex + 1}");
        }

        /// <summary>Lab 06: เริ่ม/หยุดพิมพ์แชต — ปิด PlayerInput ชั่วคราวและเคลียร์ค่าการเคลื่อนที่ที่ค้าง</summary>
        private void HandleTypingChanged(bool typing)
        {
            _typingBlocked = typing;
            if (_starterInputs != null && typing)
            {
                _starterInputs.MoveInput(Vector2.zero);
                _starterInputs.SprintInput(false);
            }

            if (_playerInput != null && _playerInput.enabled)
            {
                if (typing) _playerInput.DeactivateInput();
                else _playerInput.ActivateInput();
            }
        }

        /// <summary>IControllable: รับ Payload จาก LocalPlayerInputDriver (Owner เท่านั้น)</summary>
        public void ProcessInput(in EntityInputPayload payload)
        {
            if (!isLocalPlayer || _starterInputs == null) return;

            // Lab 06: กำลังพิมพ์แชต (ปุ่ม J/K/L ในช่องแชตต้องไม่โจมตี)
            if (_typingBlocked) return;

            // Lab 05: ตายแล้วหยุดรับ Input — IsDead มาจาก HP ที่ซิงก์ (State)
            if (_health != null && _health.IsDead)
            {
                if (_controller != null && _controller.enabled)
                {
                    _starterInputs.MoveInput(Vector2.zero);
                    _controller.enabled = false;
                }
                _starterInputs.SprintInput(false);
                return;
            }

            // Lab 05: วิ่งเร็วได้เมื่อ Stamina พอ (Owner คำนวณเองแล้วรายงาน Server)
            bool isMoving = _starterInputs.move.sqrMagnitude > 0.001f;
            bool canSprint = _stamina != null
                ? _stamina.TickLocal(payload.SprintAction, isMoving, Time.deltaTime)
                : payload.SprintAction;
            _starterInputs.SprintInput(canSprint);

            // Lab 03: ไม่ยิงขณะเมาส์อยู่บนปุ่ม UI (เช่นกด DISCONNECT)
            if (IsPointerOverUi()) return;

            // Secondary Action (K) = ยิงกระสุน: Owner ขอ -> Server สร้าง (Lab 03)
            if (payload.SecondaryAction && _spawner != null) _spawner.RequestFireBullet();

            // Lab 04: Primary (J) = Cleave, Third (L) = AoE: Owner ขอ -> Server ตัดสิน
            if (_combat != null)
            {
                if (payload.PrimaryAction) _combat.RequestPrimary();
                if (payload.ThirdAction) _combat.RequestThird();
            }
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
