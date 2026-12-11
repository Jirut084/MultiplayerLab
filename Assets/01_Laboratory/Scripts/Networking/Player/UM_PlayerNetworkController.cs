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

namespace DG333.Networking
{
    /// <summary>
    /// ตัวประสานงาน Network ของตัวละครผู้เล่น (Adapter ระหว่างระบบเล่นของ lab_01 กับ Mirror)
    /// - Server กำหนด playerIndex (0..3) ผ่าน [SyncVar] ใช้เป็นสี, จุดเกิด
    /// - Owner เท่านั้นที่เปิด ThirdPersonController / PlayerInput / LocalPlayerInputDriver
    ///   (Remote Proxy ปิดไว้ เพื่อไม่ให้ PlayerInput หลายตัวแย่งอุปกรณ์กัน)
    /// - การเคลื่อนที่เป็น Client-Authoritative ผ่าน NetworkTransform
    /// - Lab 03: Secondary Action (K) ส่งต่อให้ UM_PlayerProjectileSpawner ขอยิงกระสุนผ่าน [Command]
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

        public int PlayerIndex => _playerIndex;

        private void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            _starterInputs = GetComponent<StarterAssetsInputs>();
            _playerInput = GetComponent<PlayerInput>();
            _inputDriver = GetComponent<LocalPlayerInputDriver>();
            _visuals = GetComponent<PlayerVisuals>();
            _spawner = GetComponent<UM_PlayerProjectileSpawner>(); // Lab 03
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
        }

        public override void OnStopClient()
        {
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

            GameEvents.OnSystemNotification?.Invoke($"You are Player {_playerIndex + 1}");
        }

        /// <summary>IControllable: รับ Payload จาก LocalPlayerInputDriver (Owner เท่านั้น)</summary>
        public void ProcessInput(in EntityInputPayload payload)
        {
            if (!isLocalPlayer || _starterInputs == null) return;
            _starterInputs.SprintInput(payload.SprintAction);

            // Lab 03: ไม่ยิงขณะเมาส์อยู่บนปุ่ม UI (เช่นกด DISCONNECT)
            if (IsPointerOverUi()) return;

            // Secondary Action (K) = ยิงกระสุน: Owner ขอ -> Server สร้าง (Primary/Third แบบออนไลน์เป็นเนื้อหา Lab ถัดไป)
            if (payload.SecondaryAction && _spawner != null) _spawner.RequestFireBullet();
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
