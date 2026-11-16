using System.Collections.Generic;
using UnityEngine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Gameplay
{
    /// <summary>
    /// Periodically spawns Arena Power-Up Orbs (Heal, Fury, Surge) around strategic arena coordinates
    /// during active rounds, and clears them cleanly on round transitions.
    /// </summary>
    public class ArenaPickupSpawner : MonoBehaviour
    {
        [SerializeField] private float initialSpawnDelay = 5.5f;
        [SerializeField] private float spawnInterval = 9.5f;
        [SerializeField] private int maxActivePickups = 2;

        private readonly List<ArenaPickup> _activePickups = new List<ArenaPickup>();
        private readonly Vector3[] _spawnLocations =
        {
            new Vector3(4.27f, 0.9f, 12.0f),   // Center arena
            new Vector3(-3.2f, 0.9f, 12.0f),   // West flank
            new Vector3(11.6f, 0.9f, 12.0f),   // East flank
            new Vector3(4.27f, 0.9f, 7.5f),    // South mid
            new Vector3(4.27f, 0.9f, 16.5f)    // North mid
        };

        private bool _spawningEnabled;
        private float _nextSpawnTime;

        private void OnEnable()
        {
            GameEvents.OnMatchStateChanged += HandleMatchStateChanged;
            GameEvents.OnRoundStarted += HandleRoundStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnMatchStateChanged -= HandleMatchStateChanged;
            GameEvents.OnRoundStarted -= HandleRoundStarted;
        }

        private void HandleMatchStateChanged(int stateIndex)
        {
            MatchState state = (MatchState)stateIndex;
            if (state == MatchState.Playing)
            {
                _spawningEnabled = true;
                _nextSpawnTime = Time.time + initialSpawnDelay;
            }
            else
            {
                _spawningEnabled = false;
                if (state == MatchState.Countdown || state == MatchState.WaitingForPlayers)
                {
                    ClearAllPickups();
                }
            }
        }

        private void HandleRoundStarted(int roundNumber)
        {
            ClearAllPickups();
        }

        private void Update()
        {
            if (!_spawningEnabled) return;

            PruneDestroyed();
            if (_activePickups.Count >= maxActivePickups) return;

            if (Time.time >= _nextSpawnTime)
            {
                SpawnRandomPickup();
                _nextSpawnTime = Time.time + spawnInterval;
            }
        }

        private void PruneDestroyed()
        {
            for (int i = _activePickups.Count - 1; i >= 0; i--)
            {
                if (_activePickups[i] == null) _activePickups.RemoveAt(i);
            }
        }

        private void SpawnRandomPickup()
        {
            Vector3 chosenPos = _spawnLocations[Random.Range(0, _spawnLocations.Length)];

            // Avoid overlapping an existing pickup
            for (int attempt = 0; attempt < 5; attempt++)
            {
                bool occupied = false;
                foreach (var p in _activePickups)
                {
                    if (p != null && Vector3.Distance(p.transform.position, chosenPos) < 2.5f)
                    {
                        occupied = true;
                        break;
                    }
                }
                if (!occupied) break;
                chosenPos = _spawnLocations[Random.Range(0, _spawnLocations.Length)];
            }

            // Adjust Y to floor height beneath chosenPos
            if (Physics.Raycast(chosenPos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                chosenPos.y = hit.point.y + 0.9f;
            }

            ArenaPickupType type = (ArenaPickupType)Random.Range(0, 3);
            GameObject go = new GameObject($"ArenaPickup_{type}");
            ArenaPickup pickup = go.AddComponent<ArenaPickup>();
            pickup.Initialize(type, chosenPos);
            _activePickups.Add(pickup);
        }

        public void ClearAllPickups()
        {
            foreach (var p in _activePickups)
            {
                if (p != null) Destroy(p.gameObject);
            }
            _activePickups.Clear();
        }
    }
}
