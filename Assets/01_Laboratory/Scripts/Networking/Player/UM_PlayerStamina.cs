using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// Stamina สำหรับการวิ่งเร็ว (Lab 05 State Synchronization)
    /// - Owner คำนวณเองทุกเฟรมด้วย StaminaModel (Lab 1) เพื่อให้การวิ่งตอบสนองทันที (Client-side prediction)
    /// - รายงานค่าให้ Server เป็นระยะด้วย [Command] แล้ว Server จำกัดค่าและเก็บใน [SyncVar] ให้ทุกเครื่องเห็นค่าปัจจุบัน
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_PlayerStamina : NetworkBehaviour
    {
        private const float ReportInterval = 0.1f;

        [SyncVar(hook = nameof(OnStaminaChanged))]
        private float _syncedStamina = GameConstants.DefaultMaxStamina;

        private readonly StaminaModel _model = new StaminaModel();
        private UM_PlayerNetworkController _player;
        private float _lastReportTime;
        private float _lastReportedValue = GameConstants.DefaultMaxStamina;
        private float _lastLocalPublished = -1f;

        public float MaxStamina => _model.Max;

        private void Awake()
        {
            _player = GetComponent<UM_PlayerNetworkController>();
        }

        // ---- Owner ----

        /// <summary>เรียกโดย Owner ทุกเฟรมจาก ProcessInput — คืน true ถ้าวิ่งเร็วได้</summary>
        public bool TickLocal(bool sprintRequested, bool isMoving, float deltaTime)
        {
            bool granted = _model.Tick(sprintRequested, isMoving, deltaTime, Time.time);

            // HUD ของเครื่องตัวเองใช้ค่าที่คำนวณเองทันที (ไม่ต้องรอ Server)
            if (!Mathf.Approximately(_model.Current, _lastLocalPublished))
            {
                _lastLocalPublished = _model.Current;
                GameEvents.OnPlayerStaminaChanged?.Invoke(PlayerIdx(), _model.Current, _model.Max);
            }

            // รายงาน Server ไม่เกินทุก 0.1 วินาที (หรือทันทีเมื่อหมด/เต็ม) เพื่อไม่ส่ง Command ทุกเฟรม
            bool changed = !Mathf.Approximately(_model.Current, _lastReportedValue);
            bool isCriticalPoint = _model.Current <= 0f || _model.Current >= _model.Max;
            if (changed && (Time.time - _lastReportTime >= ReportInterval || isCriticalPoint))
            {
                _lastReportTime = Time.time;
                _lastReportedValue = _model.Current;
                CmdReportStamina(_model.Current);
            }

            return granted;
        }

        // ---- Server ----

        [Command]
        private void CmdReportStamina(float value)
        {
            // Server ไม่เชื่อค่าจาก Client ทั้งหมด: จำกัดให้อยู่ในช่วง 0..Max ก่อนเก็บเป็น State
            _syncedStamina = Mathf.Clamp(value, 0f, _model.Max);
        }

        /// <summary>Lab 07: เริ่มรอบใหม่ — Server ตั้งค่าที่ซิงก์เต็ม แล้วสั่งให้เครื่องเจ้าของรีเซ็ตค่าที่ทำนายเอง</summary>
        [Server]
        public void ServerResetStamina()
        {
            _syncedStamina = _model.Max;
            RpcResetStamina();
        }

        [ClientRpc]
        private void RpcResetStamina()
        {
            // StaminaModel ของเครื่องเจ้าของเป็นค่าที่ทำนายเอง Server ตั้งให้ไม่ได้ จึงต้องสั่งรีเซ็ตผ่าน RPC
            _model.Reset();
            _lastReportedValue = _model.Max;
            _lastLocalPublished = _model.Max;
            PublishStamina();
        }

        // ---- Client ----

        /// <summary>แจ้ง HUD ด้วยค่าปัจจุบัน (เรียกตอน Player ปรากฏบน Client — Hook ไม่ทำงานกับค่าเริ่มต้น)</summary>
        public void PublishStamina()
        {
            float value = isLocalPlayer ? _model.Current : _syncedStamina;
            GameEvents.OnPlayerStaminaChanged?.Invoke(PlayerIdx(), value, _model.Max);
        }

        private void OnStaminaChanged(float oldValue, float newValue)
        {
            // เครื่องเจ้าของแสดงค่าที่คำนวณเองอยู่แล้ว (TickLocal) จึงข้าม เพื่อไม่ให้แถบกระตุกย้อนไปค่าที่ช้ากว่า
            if (isLocalPlayer) return;
            GameEvents.OnPlayerStaminaChanged?.Invoke(PlayerIdx(), newValue, _model.Max);
        }

        private int PlayerIdx() => _player != null ? _player.PlayerIndex : -1;
    }
}
