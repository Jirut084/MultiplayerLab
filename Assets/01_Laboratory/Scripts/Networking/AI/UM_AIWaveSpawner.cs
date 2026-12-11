using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// ตัวสร้างบอทเป็นเวฟ (Server Authority) — ทำงานเฉพาะช่วง InMatch
    /// จำนวนต่อเวฟ = Base + (เวฟ-1) × PerWave + (ผู้เล่น-1) × PerExtraPlayer เพื่อปรับความยากตามจำนวนผู้เล่น
    /// เลือก Prefab แบบสุ่มจากรายการ (Unstructured / FSM / BT / GOAP) จึงเปรียบเทียบสมองในสนามเดียวกันได้
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_AIWaveSpawner : NetworkBehaviour
    {
        public static UM_AIWaveSpawner Instance { get; private set; }

        [Header("Spawn")]
        [SerializeField] private GameObject[] _enemyPrefabs;
        [SerializeField] private Transform[] _spawnPoints;
        [SerializeField] private float _navMeshSnapDistance = 4f;

        [Header("Wave Rules")]
        [Tooltip("จำนวนเวฟทั้งหมด (0 = ไม่จำกัด)")]
        [SerializeField] private int _maxWaves = 0;
        [SerializeField] private int _baseCount = 2;
        [SerializeField] private int _countPerWave = 1;
        [SerializeField] private int _countPerExtraPlayer = 1;
        [SerializeField] private float _initialDelay = 3f;
        [SerializeField] private float _spawnStagger = 0.4f;
        [SerializeField] private float _intermission = 5f;

        private readonly List<GameObject> _alive = new List<GameObject>();
        private int _currentWave;
        private bool _allWavesCleared;

        public int CurrentWave => _currentWave;
        public int MaxWaves => _maxWaves;

        /// <summary>true เมื่อกำหนดจำนวนเวฟและกำจัดครบแล้ว (Lab 09 ใช้ตัดสินชัยชนะของโหมด Co-op)</summary>
        public bool AllWavesCleared => _allWavesCleared;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            StartCoroutine(Run());
        }

        public override void OnStopServer()
        {
            StopAllCoroutines();
            if (NetworkServer.active) ServerClearEnemies();
            base.OnStopServer();
        }

        // ---------------- Wave Loop ----------------

        [Server]
        private IEnumerator Run()
        {
            while (true)
            {
                while (!IsMatchActive()) yield return new WaitForSeconds(0.25f);

                ServerResetWaves();
                yield return new WaitForSeconds(_initialDelay);

                while (IsMatchActive())
                {
                    if (_maxWaves > 0 && _currentWave >= _maxWaves)
                    {
                        _allWavesCleared = true;
                        while (IsMatchActive()) yield return new WaitForSeconds(0.25f);
                        break;
                    }

                    _currentWave++;
                    RpcWaveStarted(_currentWave, _maxWaves);

                    int count = ComputeEnemyCount();
                    for (int i = 0; i < count && IsMatchActive(); i++)
                    {
                        ServerSpawnOne();
                        yield return new WaitForSeconds(_spawnStagger);
                    }

                    // รอจนกำจัดครบ หรือแมตช์/รอบจบ
                    while (IsMatchActive() && AliveEnemyCount() > 0) yield return new WaitForSeconds(0.25f);
                    if (!IsMatchActive()) break;

                    RpcAnnounce($"Wave {_currentWave} cleared!");

                    // เวฟสุดท้ายถูกกำจัดครบ → ชนะทันที (ไม่ต้องรอ Intermission)
                    if (_maxWaves > 0 && _currentWave >= _maxWaves)
                    {
                        _allWavesCleared = true;
                        while (IsMatchActive()) yield return new WaitForSeconds(0.25f);
                        break;
                    }

                    float wait = _intermission;
                    while (wait > 0f && IsMatchActive())
                    {
                        wait -= 0.25f;
                        yield return new WaitForSeconds(0.25f);
                    }
                }

                ServerClearEnemies();
            }
        }

        [Server]
        private int ComputeEnemyCount()
        {
            int players = Mathf.Max(1, UM_PlayerNetworkController.ServerPlayers.Count);
            return _baseCount + (_currentWave - 1) * _countPerWave + (players - 1) * _countPerExtraPlayer;
        }

        [Server]
        private void ServerSpawnOne()
        {
            if (_enemyPrefabs == null || _enemyPrefabs.Length == 0 || _spawnPoints == null || _spawnPoints.Length == 0) return;

            GameObject prefab = _enemyPrefabs[Random.Range(0, _enemyPrefabs.Length)];
            Transform point = _spawnPoints[Random.Range(0, _spawnPoints.Length)];
            if (prefab == null || point == null) return;

            Vector3 position = point.position;
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, _navMeshSnapDistance, NavMesh.AllAreas))
            {
                position = hit.position;
            }

            GameObject enemy = Instantiate(prefab, position, point.rotation);
            NetworkServer.Spawn(enemy);
            _alive.Add(enemy);
        }

        /// <summary>เริ่มนับเวฟใหม่ + ล้างบอท (เรียกตอนเริ่มรอบ/รีเซ็ตรอบ)</summary>
        [Server]
        public void ServerResetWaves()
        {
            ServerClearEnemies();
            _currentWave = 0;
            _allWavesCleared = false;
        }

        [Server]
        public void ServerClearEnemies()
        {
            foreach (var enemy in _alive)
            {
                if (enemy != null) NetworkServer.Destroy(enemy);
            }
            _alive.Clear();
        }

        private int AliveEnemyCount()
        {
            int count = 0;
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                var enemy = _alive[i];
                if (enemy == null) { _alive.RemoveAt(i); continue; }

                var agent = enemy.GetComponent<UM_NetworkAIAgent>();
                if (agent != null && agent.IsDead) continue; // ตายแล้วแต่ยังไม่ถูกลบ
                count++;
            }
            return count;
        }

        private static bool IsMatchActive()
        {
            var state = UM_GameStateManager.Instance;
            return state == null || state.CurrentMatchState == MatchState.InMatch;
        }

        // ---------------- Client ----------------

        [ClientRpc]
        private void RpcWaveStarted(int wave, int total)
        {
            GameEvents.OnWaveChanged?.Invoke(wave, total);
            GameEvents.OnSystemNotification?.Invoke(total > 0 ? $"Wave {wave} / {total}" : $"Wave {wave}");
        }

        [ClientRpc]
        private void RpcAnnounce(string message)
        {
            GameEvents.OnSystemNotification?.Invoke(message);
        }
    }
}
