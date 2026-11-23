using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;
using DG333.Core;
using DG333.Events;

namespace DG333.Presentation
{
    /// <summary>
    /// สะพานเชื่อม Cinemachine 3.x Target Group กับ GameEvents (พอร์ตจาก lab_01)
    /// เพิ่มผู้เล่นเมื่อปรากฏบน Client, เอาออกเมื่อตาย/ออกจากห้อง และเพิ่มกลับเมื่อเริ่มรอบใหม่
    /// ทุกเครื่องเห็นมุมกล้องไอโซเมตริกที่ครอบคลุมผู้เล่นทุกคนเหมือนต้นฉบับ
    /// </summary>
    [RequireComponent(typeof(CinemachineTargetGroup))]
    public class CinemachineMultiTargetAdapter : MonoBehaviour
    {
        [SerializeField] private CinemachineTargetGroup _targetGroup;
        [SerializeField] private float _defaultWeight = 1.0f;
        [SerializeField] private float _defaultRadius = 1.5f;

        private readonly Dictionary<int, Transform> _known = new Dictionary<int, Transform>();

        private void Awake()
        {
            if (_targetGroup == null) _targetGroup = GetComponent<CinemachineTargetGroup>();
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned += HandlePlayerDespawned;
            GameEvents.OnPlayerDied += HandlePlayerDied;
            GameEvents.OnMatchStateChanged += HandleMatchStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned -= HandlePlayerDespawned;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnMatchStateChanged -= HandleMatchStateChanged;
        }

        private void HandlePlayerSpawned(int playerIndex, GameObject player)
        {
            _known[playerIndex] = player.transform;
            AddToGroup(player.transform);
        }

        private void HandlePlayerDespawned(int playerIndex)
        {
            if (_known.TryGetValue(playerIndex, out var t) && t != null) RemoveFromGroup(t);
            _known.Remove(playerIndex);
        }

        private void HandlePlayerDied(int victimIndex, int killerIndex)
        {
            if (_known.TryGetValue(victimIndex, out var t) && t != null) RemoveFromGroup(t);
        }

        private void HandleMatchStateChanged(string state)
        {
            // เริ่มรอบใหม่ (Countdown) แล้วนำผู้เล่นที่ตายรอบก่อนกลับเข้ากลุ่มกล้อง
            if (state != "Countdown") return;
            foreach (var t in _known.Values)
            {
                if (t != null) AddToGroup(t);
            }
        }

        private void AddToGroup(Transform t)
        {
            if (_targetGroup == null || _targetGroup.FindMember(t) >= 0) return;
            _targetGroup.AddMember(t, _defaultWeight, _defaultRadius);
        }

        private void RemoveFromGroup(Transform t)
        {
            if (_targetGroup != null) _targetGroup.RemoveMember(t);
        }
    }
}
