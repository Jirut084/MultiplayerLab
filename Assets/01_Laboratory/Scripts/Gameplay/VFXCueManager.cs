using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Gameplay
{
    /// <summary>
    /// Presentation Layer component that listens to decoupled GameEvents and instantiates
    /// visual effects for combo slashes, AoE shockwave rings, projectile impacts, dashes, dodges, and pickups.
    /// </summary>
    public class VFXCueManager : MonoBehaviour
    {
        [Header("Ability VFX Prefabs")]
        [SerializeField] private GameObject cleaveSlashVfxPrefab;       // Ability 0: Cleave Slash
        [SerializeField] private GameObject cleaveFinisherVfxPrefab;    // Combo Step 3 Finisher Slash (optional)
        [SerializeField] private Vector3 cleaveSlashOffset = new Vector3(0f, 1.0f, 0f);
        [SerializeField] private GameObject aoeBurstVfxPrefab;          // Ability 1: AoE Burst
        [SerializeField] private Vector3 aoeBurstOffset = Vector3.zero;

        [Header("Damage & Impact VFX Prefabs")]
        [SerializeField] private GameObject hitImpactVfxPrefab;
        [SerializeField] private Vector3 hitImpactOffset = new Vector3(0f, 1.0f, 0f);
        [SerializeField] private GameObject defeatBurstVfxPrefab;
        [SerializeField] private Vector3 defeatBurstOffset = new Vector3(0f, 1.0f, 0f);

        [Header("VFX Auto-Cleanup Lifetimes (Seconds)")]
        [SerializeField] private float cleaveSlashLifetime = 0.6f;
        [SerializeField] private float aoeBurstLifetime = 1.0f;
        [SerializeField] private float hitImpactLifetime = 0.5f;
        [SerializeField] private float defeatBurstLifetime = 1.2f;
        [SerializeField] private float defaultVfxLifetime = 0.8f;

        private readonly Dictionary<int, Transform> _playerTransforms = new Dictionary<int, Transform>();
        private int _lastCleaveHandledFrame = -1;
        private Material _ringMat;

        private void Awake()
        {
            Shader ringShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _ringMat = new Material(ringShader);
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnCleaveComboCast += HandleCleaveComboCast;
            GameEvents.OnAbilityCast += HandleAbilityCast;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnPlayerDodged += HandlePlayerDodged;
            GameEvents.OnPlayerDefeated += HandlePlayerDefeated;
            GameEvents.OnProjectileImpact += HandleProjectileImpact;
            GameEvents.OnPickupCollected += HandlePickupCollected;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnCleaveComboCast -= HandleCleaveComboCast;
            GameEvents.OnAbilityCast -= HandleAbilityCast;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnPlayerDodged -= HandlePlayerDodged;
            GameEvents.OnPlayerDefeated -= HandlePlayerDefeated;
            GameEvents.OnProjectileImpact -= HandleProjectileImpact;
            GameEvents.OnPickupCollected -= HandlePickupCollected;
        }

        private void OnDestroy()
        {
            if (_ringMat != null) Destroy(_ringMat);
        }

        private void HandlePlayerSpawned(int playerId, Transform playerTransform)
        {
            _playerTransforms[playerId] = playerTransform;
        }

        private void HandleCleaveComboCast(int playerId, int comboStep, Vector3 castPosition, Quaternion castRotation)
        {
            _lastCleaveHandledFrame = Time.frameCount;

            GameObject prefab = (comboStep == 2 && cleaveFinisherVfxPrefab != null)
                ? cleaveFinisherVfxPrefab
                : cleaveSlashVfxPrefab;

            if (prefab != null)
            {
                GameObject instance = SpawnAndScheduleDestroy(prefab, castPosition + cleaveSlashOffset, castRotation, cleaveSlashLifetime);
                if (comboStep == 2 && instance != null)
                {
                    instance.transform.localScale *= 1.35f;
                }
            }

            if (comboStep == 2)
            {
                StartCoroutine(SpawnShockwaveRingRoutine(castPosition + Vector3.up * 0.1f, 3.0f, 0.22f, ArenaPalette.GoldAccent));
            }
        }

        private void HandleAbilityCast(int playerId, Vector3 castPosition, Quaternion castRotation, int abilityId)
        {
            if (abilityId == 0)
            {
                if (_lastCleaveHandledFrame == Time.frameCount) return;
                if (cleaveSlashVfxPrefab != null)
                {
                    SpawnAndScheduleDestroy(cleaveSlashVfxPrefab, castPosition + cleaveSlashOffset, castRotation, cleaveSlashLifetime);
                }
                return;
            }

            if (abilityId == 1)
            {
                if (aoeBurstVfxPrefab != null)
                {
                    SpawnAndScheduleDestroy(aoeBurstVfxPrefab, castPosition + aoeBurstOffset, castRotation, aoeBurstLifetime);
                }
                StartCoroutine(SpawnShockwaveRingRoutine(castPosition + Vector3.up * 0.08f, 4.2f, 0.28f, ArenaPalette.GetPlayerColor(playerId)));
                return;
            }

            if (abilityId == 2)
            {
                // Projectile muzzle pulse
                StartCoroutine(SpawnShockwaveRingRoutine(castPosition, 0.7f, 0.16f, ArenaPalette.ArcaneCyan));
                return;
            }

            if (abilityId == 3)
            {
                // Dash wind ring
                StartCoroutine(SpawnShockwaveRingRoutine(castPosition, 1.35f, 0.22f, ArenaPalette.ArcaneCyan));
            }
        }

        private void HandlePlayerDamaged(int playerId, float damageAmount, Vector3 hitPoint)
        {
            if (hitImpactVfxPrefab != null)
            {
                GameObject fx = SpawnAndScheduleDestroy(hitImpactVfxPrefab, hitPoint + hitImpactOffset * 0.25f, Quaternion.identity, hitImpactLifetime);
                if (fx != null && damageAmount >= 24f) fx.transform.localScale *= 1.35f;
            }
        }

        private void HandlePlayerDodged(int playerId, Vector3 position)
        {
            StartCoroutine(SpawnShockwaveRingRoutine(position + Vector3.up * 0.12f, 1.9f, 0.25f, ArenaPalette.ArcaneCyan));
        }

        private void HandlePlayerDefeated(int playerId)
        {
            if (defeatBurstVfxPrefab != null)
            {
                Vector3 spawnPos = _playerTransforms.TryGetValue(playerId, out var t) && t != null ? t.position : transform.position;
                SpawnAndScheduleDestroy(defeatBurstVfxPrefab, spawnPos + defeatBurstOffset, Quaternion.identity, defeatBurstLifetime);
            }
        }

        private void HandleProjectileImpact(Vector3 position, bool hitEntity)
        {
            if (!hitEntity && hitImpactVfxPrefab != null)
            {
                GameObject fx = SpawnAndScheduleDestroy(hitImpactVfxPrefab, position, Quaternion.identity, 0.4f);
                if (fx != null) fx.transform.localScale *= 0.65f;
            }
        }

        private void HandlePickupCollected(int playerId, int pickupType, Vector3 position)
        {
            Color color = pickupType switch
            {
                0 => ArenaPalette.EmeraldHeal,
                1 => ArenaPalette.GoldAccent,
                _ => ArenaPalette.ArcaneCyan
            };
            StartCoroutine(SpawnShockwaveRingRoutine(position + Vector3.up * 0.12f, 2.2f, 0.30f, color));
        }

        private GameObject SpawnAndScheduleDestroy(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime = -1f)
        {
            GameObject instance = Instantiate(prefab, position, rotation);
            float duration = lifetime > 0f ? lifetime : defaultVfxLifetime;
            StartCoroutine(StopParticlesThenDestroy(instance, duration));
            return instance;
        }

        private static IEnumerator StopParticlesThenDestroy(GameObject instance, float totalDuration)
        {
            float emitTime = Mathf.Max(0.15f, totalDuration * 0.6f);
            yield return new WaitForSeconds(emitTime);
            if (instance != null)
            {
                foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
            yield return new WaitForSeconds(Mathf.Max(0.1f, totalDuration - emitTime));
            if (instance != null) Destroy(instance);
        }

        private IEnumerator SpawnShockwaveRingRoutine(Vector3 center, float maxRadius, float duration, Color color)
        {
            var go = new GameObject("VFX_ShockwaveRing");
            go.transform.position = center;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.sharedMaterial = _ringMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            const int segments = 32;
            lr.positionCount = segments;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Ease.OutCubic(Mathf.Clamp01(elapsed / duration));
                float radius = Mathf.Lerp(0.35f, maxRadius, t);
                float width = Mathf.Lerp(0.22f, 0.02f, t);
                Color c = new Color(color.r, color.g, color.b, 1f - t);

                lr.startWidth = width;
                lr.endWidth = width;
                lr.startColor = c;
                lr.endColor = c;

                for (int i = 0; i < segments; i++)
                {
                    float a = (i / (float)segments) * Mathf.PI * 2f;
                    lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }

                yield return null;
            }

            Destroy(go);
        }
    }
}
