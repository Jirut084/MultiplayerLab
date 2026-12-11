using System.Collections.Generic;
using UnityEngine;
using Mirror;
using DG333.Core;

namespace DG333.Networking
{
    /// <summary>
    /// Adapter เครือข่ายของ AI (ฝั่ง Mirror ของ IAIStateSync) — แทน AINetworkHandler (PUN) ของ PUNAI
    /// - Server: เปิด "สมอง" และ Sensor (ปิดไว้ใน Prefab) แล้วรับสถานะจากสมองผ่าน SyncVisualState
    /// - Client: ไม่รันสมองเลย (ภาระ AI = 0) แสดงสีตามสถานะที่ได้รับผ่าน [SyncVar] hook
    /// สมองไม่รู้จักคลาสนี้ — รู้จักแค่ IAIStateSync
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_AINetworkHandler : NetworkBehaviour, IAIStateSync
    {
        [Header("Server-Only Components")]
        [Tooltip("สมองของ AI (เช่น AIBrain_FSM) — ปิดไว้ใน Prefab; ผู้ควบคุมการเปิด/ปิดคือ UM_NetworkAIAgent (Combat Layer)")]
        [SerializeField] private MonoBehaviour[] _brains;
        [Tooltip("Sensor ที่ต้องรันเฉพาะ Server (เช่น AITargetSelector) — ปิดไว้ใน Prefab")]
        [SerializeField] private MonoBehaviour[] _serverSensors;

        [Header("Visual")]
        [SerializeField] private Renderer[] _renderers;
        [SerializeField] private Color _idleColor = new Color(0.55f, 0.55f, 0.55f);
        [SerializeField] private Color _walkColor = new Color(0.2f, 0.85f, 0.3f);
        [SerializeField] private Color _runColor = new Color(0.95f, 0.2f, 0.2f);
        [SerializeField] private Color _attackColor = new Color(1f, 0.85f, 0.1f);
        [SerializeField] private Color _deadColor = new Color(0.15f, 0.15f, 0.15f);

        [SyncVar(hook = nameof(OnStateChanged))]
        private AIAnimState _state = AIAnimState.Idle;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock _block;

        public bool IsOwnerOrServer => isServer;
        public AIAnimState State => _state;

        private void Awake()
        {
            if (_renderers == null || _renderers.Length == 0)
            {
                var allRenderers = GetComponentsInChildren<Renderer>(true);
                var list = new List<Renderer>();
                foreach (var r in allRenderers)
                {
                    // ไม่รวม Renderer ของแถบเลือด (AIHealthBar) เพื่อไม่ให้สีสถานะของบอททับแถบเลือด
                    if (r != null && r.GetComponentInParent<DG333.AI.AIHealthBar>() == null)
                    {
                        list.Add(r);
                    }
                }
                _renderers = list.ToArray();
            }
        }

        // ---- IAIStateSync ----

        public void SyncVisualState(AIAnimState newState)
        {
            if (!isServer || _state == newState) return;
            if (_state == AIAnimState.Dead) return; // ตายแล้วเปลี่ยนสถานะไม่ได้

            _state = newState;
            ApplyColor(newState); // Host/Server เห็นทันที (Client ได้ผ่าน hook)
        }

        // ---- ควบคุมสมอง (เรียกโดย UM_NetworkAIAgent) ----

        [Server]
        public void ServerSetBrainsEnabled(bool enabledState)
        {
            if (_brains == null) return;
            foreach (var brain in _brains)
            {
                if (brain != null && brain.enabled != enabledState) brain.enabled = enabledState;
            }
        }

        [Server]
        public void ServerSetSensorsEnabled(bool enabledState)
        {
            if (_serverSensors == null) return;
            foreach (var sensor in _serverSensors)
            {
                if (sensor != null && sensor.enabled != enabledState) sensor.enabled = enabledState;
            }
        }

        // ---- Lifecycle ----

        public override void OnStartServer()
        {
            base.OnStartServer();
            ServerSetSensorsEnabled(true);
            ServerSetBrainsEnabled(true);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyColor(_state);
        }

        private void OnStateChanged(AIAnimState oldState, AIAnimState newState)
        {
            ApplyColor(newState);
        }

        private void ApplyColor(AIAnimState state)
        {
            if (_renderers == null) return;

            Color color;
            switch (state)
            {
                case AIAnimState.Walk: color = _walkColor; break;
                case AIAnimState.Run: color = _runColor; break;
                case AIAnimState.Attack: color = _attackColor; break;
                case AIAnimState.Dead: color = _deadColor; break;
                default: color = _idleColor; break;
            }

            // ใช้ PropertyBlock เพื่อไม่สร้าง Material Instance ต่อบอทแต่ละตัว
            if (_block == null) _block = new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                _block.SetColor(ColorId, color);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
