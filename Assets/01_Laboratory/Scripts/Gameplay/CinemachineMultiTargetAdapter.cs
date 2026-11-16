using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;
using Laboratory.Entities;
using Laboratory.Events;

namespace Laboratory.Gameplay
{
    /// <summary>
    /// Multi-Target Bridge for Cinemachine 3.x:
    /// - Dynamically manages player transforms in CinemachineTargetGroup
    /// - Restores targets cleanly at the start of every round
    /// - Smoothly scales isometric FollowOffset based on fighter spread so players never run off-screen
    /// </summary>
    [RequireComponent(typeof(CinemachineTargetGroup))]
    public class CinemachineMultiTargetAdapter : MonoBehaviour
    {
        [Header("Cinemachine Target Settings")]
        [SerializeField] private CinemachineTargetGroup targetGroup;
        [SerializeField] private float defaultWeight = 1.0f;
        [SerializeField] private float defaultRadius = 1.5f;

        [Header("Dynamic Isometric Framing")]
        [SerializeField] private Vector3 baseFollowOffset = new Vector3(-15f, 15f, -15f);
        [SerializeField] private float minZoomMultiplier = 0.88f;
        [SerializeField] private float maxZoomMultiplier = 1.48f;
        [SerializeField] private float zoomSmoothSpeed = 3.5f;

        private readonly Dictionary<int, Transform> _playerTransforms = new Dictionary<int, Transform>();
        private CinemachineFollow _followComponent;
        private float _currentZoom = 1.0f;

        private void Awake()
        {
            if (targetGroup == null) targetGroup = GetComponent<CinemachineTargetGroup>();
            var vcam = FindFirstObjectByType<CinemachineCamera>();
            if (vcam != null)
            {
                _followComponent = vcam.GetComponent<CinemachineFollow>();
                if (_followComponent != null && _followComponent.FollowOffset.sqrMagnitude > 1f)
                {
                    baseFollowOffset = _followComponent.FollowOffset;
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnPlayerDefeated += HandlePlayerDefeated;
            GameEvents.OnRoundStarted += HandleRoundStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnPlayerDefeated -= HandlePlayerDefeated;
            GameEvents.OnRoundStarted -= HandleRoundStarted;
        }

        private void Start()
        {
            FindExistingPlayers();
        }

        private void LateUpdate()
        {
            UpdateDynamicIsometricZoom();
        }

        private void UpdateDynamicIsometricZoom()
        {
            if (_followComponent == null) return;

            float maxDistance = 0f;
            var activeList = new List<Transform>();
            foreach (var kvp in _playerTransforms)
            {
                if (kvp.Value != null && kvp.Value.gameObject.activeInHierarchy)
                {
                    activeList.Add(kvp.Value);
                }
            }

            if (activeList.Count >= 2)
            {
                for (int i = 0; i < activeList.Count; i++)
                {
                    for (int j = i + 1; j < activeList.Count; j++)
                    {
                        float d = Vector3.Distance(activeList[i].position, activeList[j].position);
                        if (d > maxDistance) maxDistance = d;
                    }
                }
            }

            float targetZoom = activeList.Count >= 2
                ? Mathf.Lerp(minZoomMultiplier, maxZoomMultiplier, Mathf.InverseLerp(4.5f, 22f, maxDistance))
                : 0.92f;

            _currentZoom = Mathf.Lerp(_currentZoom, targetZoom, 1f - Mathf.Exp(-zoomSmoothSpeed * Time.unscaledDeltaTime));
            _followComponent.FollowOffset = baseFollowOffset * _currentZoom;
        }

        private void HandlePlayerSpawned(int playerId, Transform playerTransform)
        {
            if (playerTransform == null || targetGroup == null) return;

            _playerTransforms[playerId] = playerTransform;

            if (targetGroup.FindMember(playerTransform) < 0)
            {
                targetGroup.AddMember(playerTransform, defaultWeight, defaultRadius);
            }
        }

        private void HandlePlayerDefeated(int playerId)
        {
            if (targetGroup == null) return;

            if (_playerTransforms.TryGetValue(playerId, out var playerTransform))
            {
                if (playerTransform != null)
                {
                    targetGroup.RemoveMember(playerTransform);
                }
                _playerTransforms.Remove(playerId);
            }
        }

        private void HandleRoundStarted(int roundNumber)
        {
            FindExistingPlayers();
        }

        public void FindExistingPlayers()
        {
            if (targetGroup == null) return;

            foreach (var player in FindObjectsByType<PlayerEntity>(FindObjectsSortMode.None))
            {
                if (player != null && player.gameObject.activeInHierarchy && player.IsAlive)
                {
                    HandlePlayerSpawned(player.PlayerId, player.transform);
                }
            }
        }
    }
}
