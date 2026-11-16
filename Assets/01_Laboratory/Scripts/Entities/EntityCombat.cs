using System;
using System.Collections.Generic;
using UnityEngine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Entities
{
    /// <summary>
    /// Handles player offensive abilities including 3-hit cleave combo, ranged magic projectile, and 360-degree AoE burst.
    /// Uses spherical overlap, parent IDamageable resolution, and per-swing deduplication.
    /// </summary>
    public class EntityCombat : MonoBehaviour
    {
        [Header("Primary Action (3-Hit Cleave)")]
        [SerializeField] private float cleaveRadius = GameConstants.DefaultCleaveRadius;
        [SerializeField] private float cleaveAngle = GameConstants.DefaultCleaveAngle;
        [SerializeField] private float attackCooldown = 0.34f;
        [SerializeField] private float comboResetTime = 1.25f;

        [Header("Secondary Action (Projectile)")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private float projectileDamage = 18f;
        [SerializeField] private float projectileSpeed = 15f;
        [SerializeField] private float projectileLifetime = 2.6f;
        [SerializeField] private float projectileCooldown = 0.55f;

        [Header("Third Action (AoE Burst)")]
        [SerializeField] private float aoeRadius = 4.2f;
        [SerializeField] private float aoeDamage = 28f;
        [SerializeField] private float aoeCooldown = 2.0f;

        private int _playerId;
        private int _comboStep = 0;
        private float _lastAttackTime = -99f;
        private float _lastProjectileTime = -99f;
        private float _lastAoeTime = -99f;
        private float _damageMultiplier = 1f;
        private float _cooldownScale = 1f;

        private bool _cleaveCooling;
        private bool _projCooling;
        private bool _aoeCooling;

        private readonly float[] _comboDamages = { 15f, 20f, 32f };
        private readonly float[] _comboKnockbacks = { 4.2f, 5.8f, 11.5f };
        private readonly HashSet<int> _hitTargetIds = new HashSet<int>();

        public event Action<float> OnAttackLunge;

        public void Initialize(int playerId)
        {
            _playerId = playerId;
            _comboStep = 0;
            _damageMultiplier = 1f;
            _cooldownScale = 1f;
            ResetCooldowns();
        }

        public void SetDamageMultiplier(float multiplier)
        {
            _damageMultiplier = Mathf.Max(0.1f, multiplier);
        }

        public void SetCooldownScale(float scale)
        {
            _cooldownScale = Mathf.Clamp(scale, 0.25f, 2.0f);
        }

        public void ResetCooldowns()
        {
            _lastAttackTime = -99f;
            _lastProjectileTime = -99f;
            _lastAoeTime = -99f;
            _comboStep = 0;
            _cleaveCooling = false;
            _projCooling = false;
            _aoeCooling = false;

            GameEvents.OnAbilityCooldownUpdated?.Invoke(_playerId, 0, 0f, attackCooldown);
            GameEvents.OnAbilityCooldownUpdated?.Invoke(_playerId, 2, 0f, projectileCooldown);
            GameEvents.OnAbilityCooldownUpdated?.Invoke(_playerId, 1, 0f, aoeCooldown);
        }

        private void Update()
        {
            BroadcastCooldown(0, _lastAttackTime, attackCooldown * _cooldownScale, ref _cleaveCooling);
            BroadcastCooldown(2, _lastProjectileTime, projectileCooldown * _cooldownScale, ref _projCooling);
            BroadcastCooldown(1, _lastAoeTime, aoeCooldown * _cooldownScale, ref _aoeCooling);
        }

        private void BroadcastCooldown(int abilityIndex, float lastCastTime, float totalCooldown, ref bool wasCooling)
        {
            float remaining = Mathf.Max(0f, (lastCastTime + totalCooldown) - Time.time);
            if (remaining > 0f)
            {
                wasCooling = true;
                GameEvents.OnAbilityCooldownUpdated?.Invoke(_playerId, abilityIndex, remaining, totalCooldown);
            }
            else if (wasCooling)
            {
                wasCooling = false;
                GameEvents.OnAbilityCooldownUpdated?.Invoke(_playerId, abilityIndex, 0f, totalCooldown);
            }
        }

        public void ProcessCombat(bool primaryTriggered, bool secondaryTriggered, bool thirdTriggered)
        {
            if (Time.time - _lastAttackTime > comboResetTime)
            {
                _comboStep = 0;
            }

            if (primaryTriggered && Time.time >= _lastAttackTime + attackCooldown * _cooldownScale)
            {
                ExecutePrimaryCleave();
            }

            if (secondaryTriggered && Time.time >= _lastProjectileTime + projectileCooldown * _cooldownScale)
            {
                ExecuteProjectile();
            }

            if (thirdTriggered && Time.time >= _lastAoeTime + aoeCooldown * _cooldownScale)
            {
                ExecuteSecondaryAoE();
            }
        }

        private void ExecuteProjectile()
        {
            _lastProjectileTime = Time.time;

            Vector3 spawnPos = transform.position + Vector3.up * 1.0f + transform.forward * 0.85f;
            GameObject projectile = projectilePrefab != null
                ? Instantiate(projectilePrefab, spawnPos, transform.rotation)
                : CreateFallbackProjectile(spawnPos, transform.rotation);

            var projComp = projectile.GetComponent<MagicProjectile>();
            if (projComp == null) projComp = projectile.AddComponent<MagicProjectile>();

            projComp.Initialize(
                transform,
                _playerId,
                projectileDamage * _damageMultiplier,
                projectileSpeed,
                projectileLifetime,
                5.5f);

            GameEvents.OnAbilityCast?.Invoke(_playerId, spawnPos, transform.rotation, 2);
            OnAttackLunge?.Invoke(1.6f);
        }

        private static GameObject CreateFallbackProjectile(Vector3 pos, Quaternion rot)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Magic_Projectile_Fallback";
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * 0.36f;
            if (go.TryGetComponent<SphereCollider>(out var col)) col.isTrigger = true;
            if (go.TryGetComponent<Renderer>(out var rend))
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mat.color = ArenaPalette.ArcaneCyan;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", ArenaPalette.ArcaneCyan * 2.5f);
                rend.sharedMaterial = mat;
            }
            return go;
        }

        private void ExecutePrimaryCleave()
        {
            _lastAttackTime = Time.time;

            int step = _comboStep;
            float damageAmount = _comboDamages[step] * _damageMultiplier;
            float knockbackForce = _comboKnockbacks[step];
            float stepRadius = step == 2 ? cleaveRadius * 1.18f : cleaveRadius;
            float stepAngle = step == 2 ? 155f : cleaveAngle;

            _hitTargetIds.Clear();
            Collider[] hits = Physics.OverlapSphere(transform.position, stepRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();

            foreach (Collider col in hits)
            {
                if (col.transform.IsChildOf(transform)) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || target.PlayerId == _playerId || !target.IsAlive) continue;
                if (!_hitTargetIds.Add(target.PlayerId)) continue;

                Vector3 dirToTarget = col.transform.position - transform.position;
                dirToTarget.y = 0f;
                float angle = dirToTarget.sqrMagnitude < 0.04f ? 0f : Vector3.Angle(forward, dirToTarget.normalized);

                if (angle <= stepAngle * 0.5f)
                {
                    Vector3 hitPoint = col.ClosestPoint(transform.position + Vector3.up * 1.0f);
                    Vector3 pushDir = dirToTarget.sqrMagnitude > 0.01f ? dirToTarget.normalized : forward;
                    target.TakeDamage(new DamageData(damageAmount, _playerId, hitPoint, pushDir, DamageType.Physical, knockbackForce));
                }
            }

            Vector3 vfxPos = transform.position + forward * 1.25f;
            float rollAngle = step switch
            {
                0 => 18f,
                1 => -18f,
                _ => 0f
            };
            Quaternion slashRot = transform.rotation * Quaternion.Euler(0f, 0f, rollAngle);

            GameEvents.OnCleaveComboCast?.Invoke(_playerId, step, vfxPos, slashRot);
            GameEvents.OnAbilityCast?.Invoke(_playerId, vfxPos, slashRot, 0);
            OnAttackLunge?.Invoke(step == 2 ? 5.2f : 3.2f);

            _comboStep = (_comboStep + 1) % _comboDamages.Length;
        }

        private void ExecuteSecondaryAoE()
        {
            _lastAoeTime = Time.time;
            _hitTargetIds.Clear();

            Collider[] hits = Physics.OverlapSphere(transform.position, aoeRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider col in hits)
            {
                if (col.transform.IsChildOf(transform)) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || target.PlayerId == _playerId || !target.IsAlive) continue;
                if (!_hitTargetIds.Add(target.PlayerId)) continue;

                Vector3 hitPoint = col.ClosestPoint(transform.position + Vector3.up * 1.0f);
                Vector3 knockbackDir = col.transform.position - transform.position;
                knockbackDir.y = 0f;
                knockbackDir = knockbackDir.sqrMagnitude > 0.01f ? knockbackDir.normalized : transform.forward;

                target.TakeDamage(new DamageData(aoeDamage * _damageMultiplier, _playerId, hitPoint, knockbackDir, DamageType.Magic, 13.0f));
            }

            GameEvents.OnAbilityCast?.Invoke(_playerId, transform.position, Quaternion.identity, 1);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, cleaveRadius);

            Vector3 leftRay = Quaternion.Euler(0f, -cleaveAngle * 0.5f, 0f) * transform.forward * cleaveRadius;
            Vector3 rightRay = Quaternion.Euler(0f, cleaveAngle * 0.5f, 0f) * transform.forward * cleaveRadius;
            Gizmos.DrawRay(transform.position, leftRay);
            Gizmos.DrawRay(transform.position, rightRay);

            Gizmos.color = new Color(1f, 0.3f, 0.8f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, aoeRadius);
        }
    }
}
