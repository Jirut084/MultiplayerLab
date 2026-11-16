using System.Collections.Generic;
using UnityEngine;
using Laboratory.Core;

namespace Laboratory.InputDrivers
{
    public enum AIDifficulty
    {
        Chill = 0,
        Challenger = 1,
        Champion = 2
    }

    /// <summary>
    /// AI-controlled input driver that feeds EntityInputPayload into IControllable entities.
    /// Supports camera-relative isometric steering, strafing, obstacle avoidance, orb collection,
    /// 3-hit melee combos, ranged magic bolts, AoE bursts, and defensive/evasive dashes.
    /// </summary>
    public class AIInputDriver : MonoBehaviour
    {
        [Header("AI Configuration")]
        [SerializeField] private AIDifficulty difficulty = AIDifficulty.Challenger;
        [SerializeField] private float meleeEngageRange = 2.4f;
        [SerializeField] private float aoeTriggerRange = 3.5f;
        [SerializeField] private float projectileMinRange = 4.5f;
        [SerializeField] private float projectileMaxRange = 15.0f;
        [SerializeField] private float sprintTriggerDistance = 5.2f;

        private IControllable _controllable;
        private IDamageable _selfDamageable;
        private Transform _targetEnemy;
        private IDamageable _targetDamageable;
        private Camera _cachedCamera;

        private uint _tickCounter;
        private float _nextDecisionTime;
        private float _nextPrimaryTime;
        private float _nextProjectileTime;
        private float _nextAoeTime;
        private float _nextDashTime;
        private float _strafeSign = 1f;
        private float _strafeFlipTime;

        private Vector2 _currentMoveDir;
        private bool _wantsSprint;

        private readonly List<IPickupTarget> _pickupCache = new List<IPickupTarget>();
        private float _nextPickupScanTime;
        private IPickupTarget _desiredPickup;

        public AIDifficulty Difficulty
        {
            get => difficulty;
            set => difficulty = value;
        }

        private void Awake()
        {
            _controllable = GetComponent<IControllable>();
            _selfDamageable = GetComponent<IDamageable>();
        }

        private void Update()
        {
            if (_controllable == null) return;
            if (_selfDamageable != null && !_selfDamageable.IsAlive) return;

            FindBestEnemy();
            ScanPickupsIfNeeded();
            MakeMovementDecision();

            EntityInputPayload payload = ConstructAIPayload();
            _controllable.ProcessInput(in payload);
        }

        private void FindBestEnemy()
        {
            if (_targetEnemy != null && _targetEnemy.gameObject.activeInHierarchy &&
                _targetDamageable != null && _targetDamageable.IsAlive)
            {
                return;
            }

            _targetEnemy = null;
            _targetDamageable = null;

            float nearestDistSq = float.MaxValue;
            var allMono = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var mb in allMono)
            {
                if (mb == null || mb.gameObject == gameObject) continue;
                if (mb is IDamageable dmg && dmg.IsAlive)
                {
                    if (_selfDamageable != null && dmg.PlayerId == _selfDamageable.PlayerId) continue;

                    float distSq = (mb.transform.position - transform.position).sqrMagnitude;
                    if (distSq < nearestDistSq)
                    {
                        nearestDistSq = distSq;
                        _targetEnemy = mb.transform;
                        _targetDamageable = dmg;
                    }
                }
            }
        }

        private void ScanPickupsIfNeeded()
        {
            if (Time.time < _nextPickupScanTime) return;
            _nextPickupScanTime = Time.time + 0.4f;

            _pickupCache.Clear();
            _desiredPickup = null;

            var allMono = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var mb in allMono)
            {
                if (mb is IPickupTarget pickup && pickup.IsAvailable)
                {
                    _pickupCache.Add(pickup);
                }
            }

            if (_pickupCache.Count == 0) return;

            float bestScore = float.MaxValue;
            foreach (var pickup in _pickupCache)
            {
                float dist = Vector3.Distance(transform.position, pickup.Position);
                float weight = pickup.IsHealing ? 0.7f : 1.0f;
                float score = dist * weight;
                if (score < bestScore && dist < 11f)
                {
                    bestScore = score;
                    _desiredPickup = pickup;
                }
            }
        }

        private void MakeMovementDecision()
        {
            float decisionRate = difficulty switch
            {
                AIDifficulty.Chill => 0.35f,
                AIDifficulty.Challenger => 0.18f,
                _ => 0.10f
            };

            if (Time.time < _nextDecisionTime) return;
            _nextDecisionTime = Time.time + decisionRate;

            if (Time.time >= _strafeFlipTime)
            {
                _strafeSign = Random.value > 0.5f ? 1f : -1f;
                _strafeFlipTime = Time.time + Random.Range(1.1f, 2.2f);
            }

            Vector3 desiredWorldDir = Vector3.zero;
            _wantsSprint = false;

            if (_desiredPickup != null && _desiredPickup.IsAvailable)
            {
                float pickupDist = Vector3.Distance(transform.position, _desiredPickup.Position);
                float enemyDist = _targetEnemy != null ? Vector3.Distance(transform.position, _targetEnemy.position) : 99f;

                if (pickupDist < enemyDist * 0.9f || (_desiredPickup.IsHealing && pickupDist < 8f))
                {
                    Vector3 toOrb = _desiredPickup.Position - transform.position;
                    toOrb.y = 0f;
                    desiredWorldDir = toOrb.normalized;
                    _wantsSprint = pickupDist > 3.5f;
                }
            }

            if (desiredWorldDir == Vector3.zero && _targetEnemy != null)
            {
                Vector3 toTarget = _targetEnemy.position - transform.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;
                Vector3 forwardDir = dist > 0.01f ? toTarget / dist : transform.forward;
                Vector3 rightDir = new Vector3(forwardDir.z, 0f, -forwardDir.x);

                if (dist > meleeEngageRange * 1.1f)
                {
                    float strafeAmount = difficulty == AIDifficulty.Chill ? 0.15f : 0.38f;
                    desiredWorldDir = (forwardDir + rightDir * (_strafeSign * strafeAmount)).normalized;
                    _wantsSprint = dist > sprintTriggerDistance;
                }
                else if (dist < 1.25f)
                {
                    desiredWorldDir = (rightDir * _strafeSign - forwardDir * 0.35f).normalized;
                }
                else
                {
                    desiredWorldDir = (rightDir * _strafeSign * 0.7f + forwardDir * 0.35f).normalized;
                }
            }
            else if (desiredWorldDir == Vector3.zero)
            {
                Vector3 center = new Vector3(GameConstants.ArenaCenterX, 0f, GameConstants.ArenaCenterZ);
                Vector3 toCenter = center - transform.position;
                toCenter.y = 0f;
                desiredWorldDir = toCenter.sqrMagnitude > 4f ? toCenter.normalized : Vector3.zero;
            }

            desiredWorldDir = ApplyObstacleAndBoundsAvoidance(desiredWorldDir);
            _currentMoveDir = WorldToCameraMove(desiredWorldDir);
        }

        private Vector3 ApplyObstacleAndBoundsAvoidance(Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.01f) return dir;

            // Keep inside safe arena bounds
            Vector3 p = transform.position;
            if (p.x < GameConstants.ArenaMinX && dir.x < 0f) dir.x = 0.5f;
            if (p.x > GameConstants.ArenaMaxX && dir.x > 0f) dir.x = -0.5f;
            if (p.z < GameConstants.ArenaMinZ && dir.z < 0f) dir.z = 0.5f;
            if (p.z > GameConstants.ArenaMaxZ && dir.z > 0f) dir.z = -0.5f;

            // Short whisker raycast around obstacles
            Vector3 origin = transform.position + Vector3.up * 0.6f;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.gameObject != gameObject && (_targetEnemy == null || hit.collider.transform != _targetEnemy))
                {
                    Vector3 slide = Vector3.Cross(Vector3.up, dir).normalized * _strafeSign;
                    dir = (dir * 0.25f + slide * 0.9f).normalized;
                }
            }

            return dir.normalized;
        }

        private Vector2 WorldToCameraMove(Vector3 worldDir)
        {
            if (worldDir.sqrMagnitude < 0.001f) return Vector2.zero;

            if (_cachedCamera == null) _cachedCamera = Camera.main;
            float camYaw = _cachedCamera != null ? _cachedCamera.transform.eulerAngles.y : GameConstants.CameraIsometricYaw;

            // Undo ThirdPersonController's camera yaw addition so worldDir maps cleanly onto XZ movement
            Vector3 localMove = Quaternion.Euler(0f, -camYaw, 0f) * worldDir;
            return Vector2.ClampMagnitude(new Vector2(localMove.x, localMove.z), 1f);
        }

        private EntityInputPayload ConstructAIPayload()
        {
            var payload = new EntityInputPayload
            {
                Tick = _tickCounter++,
                MoveDirection = _currentMoveDir,
                SprintAction = _wantsSprint
            };

            if (_targetEnemy == null) return payload;

            Vector3 toTarget = _targetEnemy.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance < 0.01f) return payload;

            Vector3 dirToTarget = toTarget / distance;
            float aimJitter = difficulty switch
            {
                AIDifficulty.Chill => 14f,
                AIDifficulty.Challenger => 6f,
                _ => 1.5f
            };
            Vector3 aimedDir = Quaternion.Euler(0f, Random.Range(-aimJitter, aimJitter), 0f) * dirToTarget;

            payload.AimWorldPosition = transform.position + aimedDir * distance;
            payload.AimDirection = new Vector2(aimedDir.x, aimedDir.z);

            float attackPaceScale = difficulty switch
            {
                AIDifficulty.Chill => 1.65f,
                AIDifficulty.Challenger => 1.15f,
                _ => 0.85f
            };

            // 1. Primary 3-hit melee cleave when in close range
            if (distance <= meleeEngageRange && Time.time >= _nextPrimaryTime)
            {
                payload.PrimaryAction = true;
                payload.UseAimRotation = true;
                _nextPrimaryTime = Time.time + 0.36f * attackPaceScale;
            }
            // 2. Third AoE burst when enemy is inside blast radius
            else if (distance <= aoeTriggerRange && Time.time >= _nextAoeTime)
            {
                payload.ThirdAction = true;
                _nextAoeTime = Time.time + 2.4f * attackPaceScale;
            }
            // 3. Secondary ranged magic projectile at mid/far range
            else if (distance >= projectileMinRange && distance <= projectileMaxRange && Time.time >= _nextProjectileTime)
            {
                payload.SecondaryAction = true;
                payload.UseAimRotation = true;
                _nextProjectileTime = Time.time + 0.95f * attackPaceScale;
            }

            // 4. Tactical dash: close gap or evade when enemy is very close
            if (Time.time >= _nextDashTime)
            {
                bool shouldEvade = distance < 2.1f && difficulty != AIDifficulty.Chill && Random.value < 0.08f;
                bool shouldGapClose = distance > 7.0f && distance < 11.5f && difficulty == AIDifficulty.Champion && Random.value < 0.06f;
                if (shouldEvade || shouldGapClose)
                {
                    payload.DashAction = true;
                    _nextDashTime = Time.time + 2.1f * attackPaceScale;
                }
            }

            return payload;
        }

        public void BindControllable(IControllable target)
        {
            _controllable = target;
        }

        public void SetDifficulty(AIDifficulty newDifficulty)
        {
            difficulty = newDifficulty;
        }
    }
}
