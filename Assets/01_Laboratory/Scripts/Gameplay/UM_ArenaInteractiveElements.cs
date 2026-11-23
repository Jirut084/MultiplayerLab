using System.Collections.Generic;
using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;
using DG333.Entities;
using DG333.Networking;

namespace DG333.Gameplay
{
    /// <summary>
    /// ระบบ Interactive Elements ในสนามประลอง (ใช้ Assets จาก Hovl Studio Magic Effects Pack):
    /// 1. Center Healing Sanctuary (4, 0, 12) — วงเวทฟื้นฟูเลือดเมื่อยืนในพื้นที่
    /// 2. Crystal Power-Up Shrines (-1, 0, 7) และ (9, 0, 17) — คริสตัลเก็บเลือดฉับพลัน (+35 HP) เกิดใหม่ทุก 8 วินาที
    /// 3. Elemental Hazard Zones (-1, 0, 17) และ (9, 0, 7) — วงเวทน้ำแข็ง/ระเบิดที่ปะทุทุก 4 วินาที ทำดาเมจผู้ที่ยืนทับ
    /// 4. Spawn Teleport & Victory Aura VFX — เอฟเฟกต์ตอนเกิดและตอนชนะรอบ
    /// </summary>
    public class UM_ArenaInteractiveElements : MonoBehaviour
    {
        [Header("Zone VFX Prefabs (Hovl Studio)")]
        [SerializeField] private GameObject _healingCirclePrefab;
        [SerializeField] private GameObject _healingBurstPrefab;
        [SerializeField] private GameObject _greenCrystalPrefab;
        [SerializeField] private GameObject _blueCrystalPrefab;
        [SerializeField] private GameObject _lightningAuraPrefab;
        [SerializeField] private GameObject _hazardCirclePrefab;
        [SerializeField] private GameObject _hazardEruptionPrefab;
        [SerializeField] private GameObject _teleportVfxPrefab;
        [SerializeField] private GameObject _victoryAuraPrefab;

        [Header("Arena Element Settings")]
        [SerializeField] private Vector3 _sanctuaryCenter = new Vector3(4f, 0.05f, 12f);
        [SerializeField] private float _sanctuaryRadius = 2.2f;
        [SerializeField] private int _sanctuaryHealAmount = 12;
        [SerializeField] private float _sanctuaryTickInterval = 1.5f;

        [SerializeField] private int _crystalHealAmount = 35;
        [SerializeField] private float _crystalPickupRadius = 1.5f;
        [SerializeField] private float _crystalRespawnSeconds = 8.0f;

        [SerializeField] private float _hazardRadius = 2.1f;
        [SerializeField] private int _hazardDamage = 15;
        [SerializeField] private float _hazardInterval = 4.0f;

        private sealed class CrystalNode
        {
            public Vector3 Position;
            public GameObject Visual;
            public GameObject AuraPrefab;
            public bool IsActive = true;
            public float RespawnAt;
        }

        private readonly List<CrystalNode> _crystals = new List<CrystalNode>();
        private readonly Vector3[] _hazardPositions =
        {
            new Vector3(-1f, 0.05f, 17f),
            new Vector3(9f, 0.05f, 7f)
        };

        private readonly Dictionary<int, GameObject> _players = new Dictionary<int, GameObject>();
        private readonly Collider[] _overlapBuffer = new Collider[16];

        private float _nextSanctuaryTick;
        private float _nextHazardTick;
        private Transform _runtimeRoot;

        private void OnEnable()
        {
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned += HandlePlayerDespawned;
            GameEvents.OnRoundWon += HandlePlayerVictory;
            GameEvents.OnMatchWon += HandlePlayerVictory;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned -= HandlePlayerDespawned;
            GameEvents.OnRoundWon -= HandlePlayerVictory;
            GameEvents.OnMatchWon -= HandlePlayerVictory;
        }

        private void Start()
        {
            var rootGo = new GameObject("Arena_InteractiveZones_Runtime");
            _runtimeRoot = rootGo.transform;

            // 1. Center Healing Sanctuary
            if (_healingCirclePrefab != null)
            {
                Instantiate(_healingCirclePrefab, _sanctuaryCenter, Quaternion.identity, _runtimeRoot);
            }

            // 2. Collectible Crystal Shrines
            CreateCrystalNode(new Vector3(-1f, 0.1f, 7f), _greenCrystalPrefab, _healingBurstPrefab);
            CreateCrystalNode(new Vector3(9f, 0.1f, 17f), _blueCrystalPrefab, _lightningAuraPrefab);

            // 3. Elemental Hazard Circles
            if (_hazardCirclePrefab != null)
            {
                foreach (var pos in _hazardPositions)
                {
                    Instantiate(_hazardCirclePrefab, pos, Quaternion.identity, _runtimeRoot);
                }
            }

            _nextSanctuaryTick = Time.time + _sanctuaryTickInterval;
            _nextHazardTick = Time.time + _hazardInterval;
        }

        private void CreateCrystalNode(Vector3 pos, GameObject crystalPrefab, GameObject auraPrefab)
        {
            if (crystalPrefab == null) return;
            var visual = Instantiate(crystalPrefab, pos, Quaternion.identity, _runtimeRoot);
            _crystals.Add(new CrystalNode
            {
                Position = pos,
                Visual = visual,
                AuraPrefab = auraPrefab != null ? auraPrefab : _healingBurstPrefab,
                IsActive = true
            });
        }

        private void Update()
        {
            float now = Time.time;

            if (now >= _nextSanctuaryTick)
            {
                _nextSanctuaryTick = now + _sanctuaryTickInterval;
                TickHealingSanctuary();
            }

            TickCrystals(now);

            if (now >= _nextHazardTick)
            {
                _nextHazardTick = now + _hazardInterval;
                TriggerHazardEruption();
            }
        }

        private bool IsAuthoritativeSession()
        {
            if (NetworkClient.active && !NetworkServer.active) return false;
            return true;
        }

        private void TickHealingSanctuary()
        {
            int count = Physics.OverlapSphereNonAlloc(_sanctuaryCenter, _sanctuaryRadius, _overlapBuffer);
            for (int i = 0; i < count; i++)
            {
                var col = _overlapBuffer[i];
                if (col == null) continue;

                bool healed = false;
                if (IsAuthoritativeSession())
                {
                    if (col.TryGetComponent<UM_PlayerNetworkController>(out var netPlayer) && !netPlayer.IsDead)
                    {
                        healed = netPlayer.ServerHeal(_sanctuaryHealAmount);
                    }
                    else if (col.TryGetComponent<PlayerEntity>(out var localPlayer) && !localPlayer.IsDead)
                    {
                        healed = localPlayer.Heal(_sanctuaryHealAmount);
                        if (healed)
                        {
                            UM_OnlineMatchManager.SpawnFloatingText($"+{_sanctuaryHealAmount} HP",
                                localPlayer.transform.position + Vector3.up * 1.8f, new Color(0.25f, 1.0f, 0.45f));
                        }
                    }
                }

                if (healed && _healingBurstPrefab != null)
                {
                    SpawnTempVfx(_healingBurstPrefab, col.transform.position, 1.4f);
                }
            }
        }

        private void TickCrystals(float now)
        {
            foreach (var node in _crystals)
            {
                if (!node.IsActive)
                {
                    if (now >= node.RespawnAt)
                    {
                        node.IsActive = true;
                        if (node.Visual != null) node.Visual.SetActive(true);
                        if (_teleportVfxPrefab != null) SpawnTempVfx(_teleportVfxPrefab, node.Position, 1.5f);
                    }
                    continue;
                }

                int count = Physics.OverlapSphereNonAlloc(node.Position, _crystalPickupRadius, _overlapBuffer);
                for (int i = 0; i < count; i++)
                {
                    var col = _overlapBuffer[i];
                    if (col == null) continue;

                    bool pickedUp = false;
                    if (col.TryGetComponent<UM_PlayerNetworkController>(out var netPlayer) && !netPlayer.IsDead)
                    {
                        if (IsAuthoritativeSession())
                        {
                            netPlayer.ServerHeal(_crystalHealAmount);
                        }
                        pickedUp = true;
                    }
                    else if (col.TryGetComponent<PlayerEntity>(out var localPlayer) && !localPlayer.IsDead)
                    {
                        if (localPlayer.Heal(_crystalHealAmount))
                        {
                            UM_OnlineMatchManager.SpawnFloatingText($"+{_crystalHealAmount} HP",
                                localPlayer.transform.position + Vector3.up * 1.8f, new Color(0.25f, 1.0f, 0.45f));
                        }
                        pickedUp = true;
                    }

                    if (pickedUp)
                    {
                        node.IsActive = false;
                        node.RespawnAt = now + _crystalRespawnSeconds;
                        if (node.Visual != null) node.Visual.SetActive(false);
                        if (node.AuraPrefab != null) SpawnTempVfx(node.AuraPrefab, col.transform.position, 1.8f);
                        break;
                    }
                }
            }
        }

        private void TriggerHazardEruption()
        {
            foreach (var pos in _hazardPositions)
            {
                if (_hazardEruptionPrefab != null)
                {
                    SpawnTempVfx(_hazardEruptionPrefab, pos, 1.5f);
                }

                if (!IsAuthoritativeSession()) continue;

                int count = Physics.OverlapSphereNonAlloc(pos, _hazardRadius, _overlapBuffer);
                for (int i = 0; i < count; i++)
                {
                    var col = _overlapBuffer[i];
                    if (col == null) continue;

                    if (col.TryGetComponent<IDamageable>(out var target) && !target.IsDead)
                    {
                        Vector3 hitDir = (col.transform.position - pos).normalized;
                        var dmg = new DamageData(-1, _hazardDamage, col.transform.position + Vector3.up, hitDir, DamageType.Magic);
                        target.ApplyDamage(in dmg);
                    }
                }
            }
        }

        private void HandlePlayerSpawned(int playerIndex, GameObject player)
        {
            _players[playerIndex] = player;
            if (player != null && _teleportVfxPrefab != null)
            {
                SpawnTempVfx(_teleportVfxPrefab, player.transform.position, 1.5f);
            }
        }

        private void HandlePlayerDespawned(int playerIndex)
        {
            _players.Remove(playerIndex);
        }

        private void HandlePlayerVictory(int winnerIndex)
        {
            if (_players.TryGetValue(winnerIndex, out var go) && go != null && _victoryAuraPrefab != null)
            {
                SpawnTempVfx(_victoryAuraPrefab, go.transform.position, 2.5f);
            }
        }

        private static void SpawnTempVfx(GameObject prefab, Vector3 pos, float lifetime)
        {
            if (prefab == null) return;
            var instance = Instantiate(prefab, pos, Quaternion.identity);
            Destroy(instance, lifetime);
        }
    }
}
