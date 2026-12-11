using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;
using DG333.Core;

namespace DG333.Networking
{
    /// <summary>
    /// ตัวสร้างวัตถุในโลกเกมแบบ Server Authority (Lab 07 M3)
    /// Server เป็นผู้ Instantiate + NetworkServer.Spawn เท่านั้น แล้ว Mirror กระจายสำเนาไปยังทุก Client
    /// ใช้ซ้ำได้กับทุก Prefab ที่ลงทะเบียนใน NetworkManager.spawnPrefabs (ไอเทม, กล่องสมบัติ, บอท AI ใน Lab Network AI)
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class ServerWorldSpawner : NetworkBehaviour
    {
        [Header("Spawner Settings")]
        [SerializeField] private GameObject _entityPrefab;
        [SerializeField] private Transform[] _spawnPoints;
        [Tooltip("จำนวนที่สร้างทันทีเมื่อ Server เริ่ม")]
        [SerializeField] private int _initialCount = 0;
        [Tooltip("วินาทีระหว่างการสร้างแต่ละครั้ง (<= 0 = ไม่สร้างซ้ำ)")]
        [SerializeField] private float _spawnInterval = 10f;
        [Tooltip("จำนวนสูงสุดที่ยังมีชีวิตอยู่พร้อมกัน")]
        [SerializeField] private int _maxAlive = 4;
        [Tooltip("สร้างเฉพาะช่วงแข่งขันจริง (InMatch) — ถ้าไม่มี GameStateManager ในฉากจะสร้างตลอด")]
        [SerializeField] private bool _onlyDuringMatch = true;

        private readonly List<GameObject> _alive = new List<GameObject>();

        public int AliveCount
        {
            get
            {
                PruneDestroyed();
                return _alive.Count;
            }
        }

        public override void OnStartServer()
        {
            base.OnStartServer();

            for (int i = 0; i < _initialCount; i++) ServerSpawnOne();

            if (_spawnInterval > 0f) StartCoroutine(SpawnLoop());
        }

        public override void OnStopServer()
        {
            StopAllCoroutines();
            _alive.Clear();
            base.OnStopServer();
        }

        private IEnumerator SpawnLoop()
        {
            var wait = new WaitForSeconds(_spawnInterval);
            while (true)
            {
                yield return wait;
                if (IsSpawningAllowed()) ServerSpawnOne();
            }
        }

        private bool IsSpawningAllowed()
        {
            if (!_onlyDuringMatch) return true;

            var state = UM_GameStateManager.Instance;
            return state == null || state.CurrentMatchState == MatchState.InMatch;
        }

        /// <summary>สร้างวัตถุหนึ่งชิ้นที่จุดสุ่ม — คืน null ถ้าเต็มจำนวนหรือตั้งค่าไม่ครบ</summary>
        [Server]
        public GameObject ServerSpawnOne()
        {
            if (_entityPrefab == null || _spawnPoints == null || _spawnPoints.Length == 0) return null;

            PruneDestroyed();
            if (_alive.Count >= _maxAlive) return null;

            Transform point = _spawnPoints[Random.Range(0, _spawnPoints.Length)];
            if (point == null) return null;

            GameObject instance = Instantiate(_entityPrefab, point.position, point.rotation);
            NetworkServer.Spawn(instance);
            _alive.Add(instance);
            return instance;
        }

        /// <summary>ทำลายวัตถุที่เกิดจาก Spawner นี้ทั้งหมด (เรียกตอนรีเซ็ตรอบ)</summary>
        [Server]
        public void ServerClearAll()
        {
            foreach (var go in _alive)
            {
                if (go != null) NetworkServer.Destroy(go);
            }
            _alive.Clear();
        }

        // วัตถุที่ถูก NetworkServer.Destroy (เช่น ถูกเก็บแล้ว) จะกลายเป็น null ใน List
        private void PruneDestroyed()
        {
            _alive.RemoveAll(go => go == null);
        }
    }
}
