using System.Collections.Generic;
using UnityEngine;
using DG333.Core;
using DG333.Events;

namespace DG333.Presentation
{
    /// <summary>
    /// Presentation: ฟัง GameEvents แล้วสร้าง VFX (ฟันดาบ, AoE, จุดกระทบ, ตาย) — พอร์ตจาก lab_01
    /// Event มาจาก ClientRpc ทุกเครื่อง จึงเห็นเอฟเฟกต์ตรงกันทั้งห้อง
    /// </summary>
    public class VFXCueManager : MonoBehaviour
    {
        [Header("Ability VFX Prefabs")]
        [SerializeField] private GameObject _cleaveSlashVfxPrefab; // Ability 0
        [SerializeField] private Vector3 _cleaveSlashOffset = new Vector3(0f, 1.0f, 0f);
        [SerializeField] private GameObject _aoeBurstVfxPrefab;    // Ability 1
        [SerializeField] private Vector3 _aoeBurstOffset = new Vector3(0f, 0.2f, 0f);

        [Header("Damage & Impact VFX Prefabs")]
        [SerializeField] private GameObject _hitImpactVfxPrefab;
        [SerializeField] private Vector3 _hitImpactOffset = new Vector3(0f, 1.0f, 0f);
        [SerializeField] private GameObject _defeatBurstVfxPrefab;
        [SerializeField] private Vector3 _defeatBurstOffset = new Vector3(0f, 1.0f, 0f);

        [Header("Network AI VFX")]
        [Tooltip("วงเตือนบนพื้นก่อนบอทโจมตี (Cylinder แบนเส้นผ่านศูนย์กลาง 1 หน่วย — ปรับขนาดตามรัศมี)")]
        [SerializeField] private GameObject _telegraphPrefab;

        [Header("Auto-Cleanup Lifetimes (Seconds)")]
        [SerializeField] private float _cleaveSlashLifetime = 0.6f;
        [SerializeField] private float _aoeBurstLifetime = 1.0f;
        [SerializeField] private float _hitImpactLifetime = 0.5f;
        [SerializeField] private float _defeatBurstLifetime = 1.2f;
        [SerializeField] private float _defaultVfxLifetime = 0.8f;

        private readonly Dictionary<int, Transform> _playerTransforms = new Dictionary<int, Transform>();

        private void OnEnable()
        {
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned += HandlePlayerDespawned;
            GameEvents.OnAbilityCast += HandleAbilityCast;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnPlayerDied += HandlePlayerDied;
            GameEvents.OnTelegraph += HandleTelegraph;
            GameEvents.OnEnemyDefeated += HandleEnemyDefeated;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned -= HandlePlayerDespawned;
            GameEvents.OnAbilityCast -= HandleAbilityCast;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnTelegraph -= HandleTelegraph;
            GameEvents.OnEnemyDefeated -= HandleEnemyDefeated;
        }

        private void HandlePlayerSpawned(int playerIndex, GameObject player)
        {
            _playerTransforms[playerIndex] = player.transform;
        }

        private void HandlePlayerDespawned(int playerIndex)
        {
            _playerTransforms.Remove(playerIndex);
        }

        private void HandleAbilityCast(int playerIndex, Vector3 position, Quaternion rotation, int abilityId)
        {
            // abilityId:
            // 0 (Cleave) = แสดง Cleave Slash สำหรับการโจมตีประชิด
            // 1 (AoE) = แสดง AoE Burst สำหรับสกิลประชิดรอบตัว
            // การยิงกระสุน (คลิกซ้าย / Projectile) ไม่ต้องแสดง Effect จาก VFXCueManager เพราะตัวกระสุนมีโมเดลและเอฟเฟกต์การชนในตัวเองอยู่แล้ว
            if (abilityId == MeleeCombat.CleaveAbilityId)
            {
                Spawn(_cleaveSlashVfxPrefab, position + _cleaveSlashOffset, rotation, _cleaveSlashLifetime);
            }
            else if (abilityId == MeleeCombat.AoeAbilityId)
            {
                Spawn(_aoeBurstVfxPrefab, position + _aoeBurstOffset, rotation, _aoeBurstLifetime);
            }
        }

        private void HandlePlayerDamaged(int playerIndex, int amount, Vector3 hitPoint)
        {
            Spawn(_hitImpactVfxPrefab, hitPoint + _hitImpactOffset, Quaternion.identity, _hitImpactLifetime);
        }

        private void HandlePlayerDied(int victimIndex, int killerIndex)
        {
            Vector3 pos = _playerTransforms.TryGetValue(victimIndex, out var t) && t != null ? t.position : transform.position;
            Spawn(_defeatBurstVfxPrefab, pos + _defeatBurstOffset, Quaternion.identity, _defeatBurstLifetime);
        }

        private void HandleTelegraph(Vector3 center, float radius, float duration)
        {
            if (_telegraphPrefab == null) return;

            GameObject ring = Instantiate(_telegraphPrefab, center + Vector3.up * 0.05f, Quaternion.identity);
            ring.transform.localScale = new Vector3(radius * 2f, ring.transform.localScale.y, radius * 2f);
            Destroy(ring, Mathf.Max(0.1f, duration));
        }

        private void HandleEnemyDefeated(Vector3 position)
        {
            Spawn(_defeatBurstVfxPrefab, position + _defeatBurstOffset, Quaternion.identity, _defeatBurstLifetime);
        }

        private void Spawn(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime)
        {
            if (prefab == null) return;
            GameObject instance = Instantiate(prefab, position, rotation);
            Destroy(instance, lifetime > 0f ? lifetime : _defaultVfxLifetime);
        }
    }
}
