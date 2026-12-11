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
    /// - Lab 07: Server รีเซ็ตผู้เล่นตอนเริ่มรอบใหม่ (HP/Stamina/Combat + วาร์ปกลับจุดเกิดโดยไม่ดีดกลับ)
    /// - Lab 09: Server ตรวจตำแหน่งทุก 0.5 วินาทีด้วย UM_ServerValidator และดึงกลับเมื่อวาร์ป/เร็วเกิน
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_PlayerNetworkController : NetworkBehaviour, IControllable
    {
        /// <summary>รายชื่อผู้เล่นบน Server</summary>
        public static readonly List<UM_PlayerNetworkController> ServerPlayers = new List<UM_PlayerNetworkController>();

        [SyncVar]
        private int _playerIndex = -1;

        [SyncVar]
        private string _displayName = "";            // Lab 10: ชื่อจากห้อง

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
        private NetworkTransformBase _networkTransform;     // Lab 07
        private CharacterController _characterController;   // Lab 07

        // Lab 07: Reflection สำหรับแก้ baseline ของ Delta Compression ใน NetworkTransformReliable หลัง ServerTeleport
        private static readonly System.Reflection.FieldInfo LastSerializedPosField =
            typeof(NetworkTransformReliable).GetField("lastSerializedPosition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static readonly System.Reflection.FieldInfo LastDeserializedPosField =
            typeof(NetworkTransformReliable).GetField("lastDeserializedPosition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static readonly System.Reflection.FieldInfo LastField =
            typeof(NetworkTransformReliable).GetField("last", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public int PlayerIndex => _playerIndex;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? $"P{_playerIndex + 1}" : _displayName;   // Lab 10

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
            _networkTransform = GetComponent<NetworkTransformBase>();      // Lab 07
            _characterController = GetComponent<CharacterController>();    // Lab 07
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
            if (UM_ServerValidator.Instance != null && connectionToClient != null)
                UM_ServerValidator.Instance.ClearPlayer(connectionToClient.connectionId);   // Lab 09
            base.OnStopServer();
        }

        // ---------------- Lab 09: Movement Validation ----------------

        // ตรวจเป็นช่วง ๆ (ไม่ใช่ทุกเฟรม) เพื่อทนต่อ Jitter ของเครือข่าย
        private const float MovementCheckInterval = 0.5f;
        private float _movementCheckTimer;

        [ServerCallback]
        private void Update()
        {
            var validator = UM_ServerValidator.Instance;
            if (validator == null || connectionToClient == null) return;

            _movementCheckTimer += Time.deltaTime;
            if (_movementCheckTimer < MovementCheckInterval) return;

            float elapsed = _movementCheckTimer;
            _movementCheckTimer = 0f;

            int connectionId = connectionToClient.connectionId;
            if (!validator.ValidateMovement(connectionId, transform.position, elapsed, out Vector3 lastValid))
            {
                ServerCorrectPosition(lastValid);
            }
        }

        /// <summary>Lab 09: ไม่ยอมรับตำแหน่งที่โกง — ดึงกลับตำแหน่งล่าสุดที่ผ่านการตรวจ (ทางเดียวกับการวาร์ปตอนเริ่มรอบของ Lab 07)</summary>
        [Server]
        private void ServerCorrectPosition(Vector3 position)
        {
            Quaternion rotation = transform.rotation;
            TeleportCharacter(position, rotation);
            if (_networkTransform != null)
            {
                _networkTransform.ServerTeleport(position, rotation);
                FixReliableDelta(position, rotation);
            }

            // ตัวละครเป็น Client Authority — เครื่องเจ้าของต้องย้ายเอง ไม่เช่นนั้นจะส่งตำแหน่งที่โกงกลับมาอีก
            RpcCorrectPosition(position, rotation);
            UM_ServerValidator.Instance.ResetTracking(connectionToClient.connectionId, position);
        }

        [ClientRpc]
        private void RpcCorrectPosition(Vector3 position, Quaternion rotation)
        {
            TeleportCharacter(position, rotation);
            if (_networkTransform != null) FixReliableDelta(position, rotation);
            if (isLocalPlayer) GameEvents.OnSystemNotification?.Invoke("Position corrected by Server");
        }

        [Server]
        public void ServerAssignIndex(int index)
        {
            _playerIndex = index;
        }

        /// <summary>Lab 10: ชื่อที่ผู้เล่นตั้งในห้อง (เรียกจาก CustomRoomManager ตอนแปลง Room Player เป็น Game Player)</summary>
        [Server]
        public void ServerSetDisplayName(string displayName)
        {
            _displayName = displayName;
        }

        /// <summary>Lab 07: เริ่มรอบใหม่ — คืน HP/Stamina/Combat แล้ววาร์ปกลับจุดเกิด (เรียกจาก UM_GameStateManager)</summary>
        [Server]
        public void ServerResetForRound(Vector3 position, Quaternion rotation)
        {
            if (_health != null) _health.ServerResetHealth();
            if (_stamina != null) _stamina.ServerResetStamina();
            if (_combat != null) _combat.ServerResetCombat();

            // 1. ย้ายตำแหน่งบน Server โดยปิด CharacterController ก่อน
            TeleportCharacter(position, rotation);

            // 2. แจ้ง NetworkTransform ให้ Teleport (ไม่ Interpolate จากตำแหน่งเดิม) และแก้ baseline ของ Delta
            if (_networkTransform != null)
            {
                _networkTransform.ServerTeleport(position, rotation);
                FixReliableDelta(position, rotation);
            }

            // 3. ให้ทุกเครื่องย้ายตำแหน่งตรงกันทันที (ตัวละครเป็น Client Authority — เครื่องเจ้าของต้องย้ายเองด้วย)
            RpcRoundReset(position, rotation);

            // Lab 09: Server ย้ายเอง — ไม่นับเป็นการวาร์ป
            if (UM_ServerValidator.Instance != null && connectionToClient != null)
                UM_ServerValidator.Instance.ResetTracking(connectionToClient.connectionId, position);
        }

        [ClientRpc]
        private void RpcRoundReset(Vector3 position, Quaternion rotation)
        {
            TeleportCharacter(position, rotation);
            if (_networkTransform != null) FixReliableDelta(position, rotation);

            // Lab 05 ปิด ThirdPersonController ตอนตาย — รอบใหม่เปิดกลับบนเครื่องเจ้าของ
            if (isLocalPlayer && _controller != null) _controller.enabled = true;
        }

        /// <summary>
        /// ย้ายตัวละครอย่างปลอดภัย: ต้องปิด CharacterController ก่อนย้ายเสมอ
        /// ไม่เช่นนั้น Unity จะใช้ตำแหน่งเดิมที่แคชไว้ ทำให้ตัวละครดีดกลับ
        /// </summary>
        private void TeleportCharacter(Vector3 position, Quaternion rotation)
        {
            if (_characterController != null) _characterController.enabled = false;

            transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();

            if (_characterController != null) _characterController.enabled = true;

            // ล้าง Input ที่ค้างอยู่
            if (_starterInputs != null)
            {
                _starterInputs.MoveInput(Vector2.zero);
                _starterInputs.SprintInput(false);
            }
        }

        /// <summary>
        /// แก้บั๊กของ Mirror NetworkTransformReliable: หลัง Teleport ค่า baseline ของ Delta Compression ถูกรีเซ็ตเป็น (0,0,0)
        /// ทำให้คำนวณ Delta เทียบกับจุดกำเนิดโลกแทนตำแหน่งจริง — ตั้ง baseline ให้ตรงกับจุดเกิดใหม่ทันที
        /// </summary>
        private void FixReliableDelta(Vector3 destination, Quaternion rotation)
        {
            if (_networkTransform is NetworkTransformReliable ntr)
            {
                Compression.ScaleToLong(destination, ntr.positionPrecision, out Vector3Long quantized);
                LastSerializedPosField?.SetValue(ntr, quantized);
                LastDeserializedPosField?.SetValue(ntr, quantized);

                var snapshot = new TransformSnapshot(NetworkTime.localTime, 0, destination, rotation, transform.localScale);
                LastField?.SetValue(ntr, snapshot);
            }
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
