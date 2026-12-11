using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Mirror;
using DG333.AI;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// บอท AI ประจำสนามรบ — "Combat Layer" ที่อยู่เหนือสมองเดินทาง (Unstructured / FSM / BT / GOAP)
    ///
    /// หน้าที่ (Server Authority ทั้งหมด):
    ///  1) เลือด / รับความเสียหาย / ตาย  (IDamageable, PlayerIndex = -1)
    ///  2) Aggro: สะสม Threat ต่อผู้เล่นที่ทำดาเมจ แล้วบังคับเป้าหมายผ่าน AITargetSelector
    ///  3) โจมตีแบบสองจังหวะ: Windup (Telegraph วงเตือนบนพื้น) → Hit — ผู้เล่นหลบออกจากวงได้
    ///  4) หยุดสมองระหว่างโจมตี/นอกช่วง InMatch และเดินเข้าหาผู้เล่นใกล้สุดเมื่ออยู่นอกรัศมีตรวจจับ
    ///  5) Lab 09 Co-op: ไม่มีผู้เล่นให้ไล่ในรัศมี → เดินไปตีฐาน (UM_BaseObjective)
    ///
    /// สมองไม่ถูกแก้ไขเลย — Combat Layer แค่เปิด/ปิดสมองและสั่ง Stop ผ่าน UM_AINetworkHandler / AIActionController
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_NetworkAIAgent : NetworkBehaviour, IDamageable
    {
        [Header("Stats")]
        [SyncVar]
        [SerializeField] private int _maxHealth = 60;

        [Header("Attack (Windup → Hit)")]
        [SerializeField] private float _attackRange = 2.2f;
        [SerializeField] private float _attackRadius = 1.6f;
        [SerializeField] private int _attackDamage = 15;
        [SerializeField] private float _attackWindup = 0.7f;
        [SerializeField] private float _attackRecover = 0.4f;
        [SerializeField] private float _attackCooldown = 1.5f;

        [Header("Aggro")]
        [SerializeField] private bool _useThreatTable = true;
        [SerializeField] private float _leashRange = 30f;

        [Header("Hunt")]
        [Tooltip("ไม่มีเป้าหมายในรัศมีตรวจจับของสมอง → Combat Layer เดินเข้าหาผู้เล่นที่ใกล้สุดเอง (เปิดเมื่อเป็นศัตรูในเวฟ; ปิดเพื่อดูสมองลาดตระเวนล้วน ๆ)")]
        [SerializeField] private bool _huntWhenNoTarget = true;

        [Header("Stuck Watchdog")]
        [Tooltip("สมองที่นิ่งค้างเกินเวลานี้ (วินาที) ทั้งที่ยังมีผู้เล่นให้ไล่ → Combat Layer รับช่วงเดินเข้าหาผู้เล่นชั่วคราว")]
        [SerializeField] private float _stuckTimeout = 4f;
        [SerializeField] private float _takeoverDuration = 4f;

        [Header("Death")]
        [SerializeField] private float _destroyDelay = 1.5f;

        [SyncVar(hook = nameof(OnCurrentHealthChanged))]
        private int _currentHealth = 60;

        [SyncVar(hook = nameof(OnDeadChanged))]
        private bool _dead;

        /// <summary>แจ้งเตือนเมื่อเลือดเปลี่ยน (currentHealth, maxHealth) ทั้งบน Host และ Client</summary>
        public event System.Action<int, int> OnHealthUpdated;

        private NavMeshAgent _agent;
        private AIActionController _actions;
        private AITargetSelector _selector;
        private UM_AINetworkHandler _handler;
        private Collider[] _colliders;

        private readonly ThreatTable _threat = new ThreatTable();   // M2: ดาเมจสะสมต่อผู้เล่น
        private bool _hasForcedTarget;                               // M2
        private readonly HashSet<IDamageable> _hitSet = new HashSet<IDamageable>();   // M3
        private readonly Collider[] _overlap = new Collider[16];                       // M3

        private bool _isAttacking;
        private float _nextAttackTime;
        private float _stuckTimer;
        private float _takeoverUntil;

        // ---- IDamageable ----
        public int PlayerIndex => -1;
        public int CurrentHealth => _currentHealth;
        public int MaxHealth => _maxHealth;
        public bool IsDead => _dead || _currentHealth <= 0;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _actions = GetComponent<AIActionController>();
            _selector = GetComponent<AITargetSelector>();
            _handler = GetComponent<UM_AINetworkHandler>();
            _colliders = GetComponentsInChildren<Collider>();
        }

        // ---------------- Lifecycle ----------------

        public override void OnStartServer()
        {
            base.OnStartServer();
            _dead = false;
            _currentHealth = _maxHealth;
            OnHealthUpdated?.Invoke(_currentHealth, _maxHealth);
            StartCoroutine(CombatLoop());
        }

        public override void OnStopServer()
        {
            StopAllCoroutines();
            base.OnStopServer();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            // Client: ตำแหน่งมาจาก NetworkTransform — NavMeshAgent ต้องปิด (แต่ห้ามปิดบน Host)
            if (!isServer && _agent != null) _agent.enabled = false;

            OnHealthUpdated?.Invoke(_currentHealth, _maxHealth);
        }

        // ---------------- Combat Layer (Server) ----------------

        [Server]
        private IEnumerator CombatLoop()
        {
            var wait = new WaitForSeconds(0.1f);

            while (!IsDead)
            {
                yield return wait;
                if (IsDead) yield break;

                if (!IsMatchActive())
                {
                    // นอกช่วงแข่ง: หยุดนิ่ง ไม่โจมตี
                    SetBrains(false);
                    _actions.Stop();
                    _handler.SyncVisualState(AIAnimState.Idle);
                    continue;
                }

                UpdateAggro();

                if (_isAttacking) continue;

                UpdateStuckWatchdog();
                bool takeover = Time.time < _takeoverUntil;

                Transform playerTarget = _selector != null ? _selector.GetCurrentTarget() : null;
                Transform objective = GetObjectiveTransform();   // Lab 09

                if (playerTarget != null && !takeover)
                {
                    SetBrains(true); // สมองไล่ผู้เล่นตามปกติ
                    if (CanAttack() && FlatDistance(playerTarget.position) <= _attackRange)
                    {
                        yield return AttackRoutine(playerTarget.position);
                    }
                }
                else if (objective != null && !takeover)
                {
                    // Lab 09: ไม่มีผู้เล่นในรัศมี → Combat Layer คุมการเดินไปตีฐานเอง
                    SetBrains(false);
                    _actions.SetRunMode(false);
                    _actions.MoveTo(objective.position);
                    _handler.SyncVisualState(AIAnimState.Walk);

                    if (CanAttack() && FlatDistance(objective.position) <= _attackRange + 1.5f)
                    {
                        yield return AttackRoutine(objective.position);
                    }
                }
                else if (_huntWhenNoTarget && TryGetNearestAlivePlayer(out UM_PlayerNetworkController hunted))
                {
                    // อยู่นอกรัศมีตรวจจับของสมอง: เดินเข้าหาผู้เล่น จนเข้ารัศมีแล้วสมองจะรับช่วงไล่/หลบเอง
                    SetBrains(false);
                    _actions.SetRunMode(false);
                    _actions.MoveTo(hunted.transform.position);
                    _handler.SyncVisualState(AIAnimState.Walk);

                    if (CanAttack() && FlatDistance(hunted.transform.position) <= _attackRange)
                    {
                        yield return AttackRoutine(hunted.transform.position);
                    }
                }
                else
                {
                    SetBrains(true); // ลาดตระเวนตามสมอง
                }
            }
        }

        private bool CanAttack() => Time.time >= _nextAttackTime;

        /// <summary>
        /// สมองบางแบบอาจนิ่งค้าง (เช่น GOAP ที่ Action เดิมไม่จบและไม่มีตัวขัดจังหวะ) ทั้งที่ยังมีผู้เล่นให้ไล่
        /// เวฟจะไม่จบถ้าบอทไม่เข้าหาผู้เล่น จึงให้ Combat Layer รับช่วงเดินเข้าหาผู้เล่นชั่วคราว
        /// </summary>
        private void UpdateStuckWatchdog()
        {
            bool moving = _agent != null && _agent.enabled && _agent.velocity.sqrMagnitude > 0.04f;
            if (moving || !_huntWhenNoTarget || !TryGetNearestAlivePlayer(out _))
            {
                _stuckTimer = 0f;
                return;
            }

            _stuckTimer += 0.1f;
            if (_stuckTimer >= _stuckTimeout)
            {
                _stuckTimer = 0f;
                _takeoverUntil = Time.time + _takeoverDuration;
            }
        }

        [Server]
        private IEnumerator AttackRoutine(Vector3 center)
        {
            _isAttacking = true;
            SetBrains(false);
            _actions.Stop();
            _handler.SyncVisualState(AIAnimState.Attack);

            // หันหน้าไปทางจุดโจมตี
            Vector3 look = center - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);

            // จังหวะ 1: Telegraph — ทุกเครื่องเห็นวงเตือน ผู้เล่นมีเวลาหลบ
            RpcTelegraph(center, _attackRadius, _attackWindup);
            yield return new WaitForSeconds(_attackWindup);

            // จังหวะ 2: Hit — ตัดสินบน Server เฉพาะผู้ที่ยังอยู่ในวง
            if (!IsDead && IsMatchActive()) ApplyAttackArea(center);

            yield return new WaitForSeconds(_attackRecover);

            _nextAttackTime = Time.time + _attackCooldown;
            _isAttacking = false;
            if (!IsDead) _handler.SyncVisualState(AIAnimState.Idle);
        }

        [Server]
        private void ApplyAttackArea(Vector3 center)
        {
            _hitSet.Clear();
            int count = Physics.OverlapSphereNonAlloc(center, _attackRadius, _overlap);
            for (int i = 0; i < count; i++)
            {
                var target = _overlap[i].GetComponentInParent<IDamageable>();
                if (target == null || ReferenceEquals(target, this) || target.IsDead) continue;

                // โจมตีได้เฉพาะผู้เล่น (0..3) และฐาน (-2, Lab 09) — ไม่ตีบอทด้วยกันเอง (-1)
                if (target.PlayerIndex < 0 && target.PlayerIndex != GameConstants.ObjectivePlayerIndex) continue;
                if (!_hitSet.Add(target)) continue;

                Vector3 hitPoint = _overlap[i].bounds.ClosestPoint(transform.position + Vector3.up);
                target.ApplyDamage(new DamageData(-1, _attackDamage, hitPoint, Vector3.up));
            }
        }

        // ---------------- Aggro ----------------

        [Server]
        private void UpdateAggro()
        {
            if (!_useThreatTable || _selector == null) return;

            int top = _threat.GetTop(idx =>
            {
                var p = FindPlayer(idx);
                return IsAlive(p) && FlatDistance(p.transform.position) <= _leashRange;
            });

            if (top >= 0)
            {
                _selector.SetForcedTarget(FindPlayer(top).transform);
                _hasForcedTarget = true;
            }
            else if (_hasForcedTarget)
            {
                // ผู้ที่เป็นภัยสูงสุดตาย/หนีพ้นระยะ → ปล่อยให้ Selector สแกนหาใกล้สุดใหม่
                _selector.ClearTarget();
                _hasForcedTarget = false;
            }
        }

        private static UM_PlayerNetworkController FindPlayer(int playerIndex)
        {
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                if (p != null && p.PlayerIndex == playerIndex) return p;
            }
            return null;
        }

        private static bool IsAlive(UM_PlayerNetworkController player)
        {
            return player != null && player.TryGetComponent(out UM_Health health) && !health.IsDead;
        }

        private bool TryGetNearestAlivePlayer(out UM_PlayerNetworkController nearest)
        {
            nearest = null;
            float best = float.MaxValue;
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                if (!IsAlive(p)) continue;
                float d = FlatDistance(p.transform.position);
                if (d < best)
                {
                    best = d;
                    nearest = p;
                }
            }
            return nearest != null;
        }

        // ---------------- Damage / Death ----------------

        [Server]
        public void ApplyDamage(in DamageData data)
        {
            if (IsDead) return;

            _currentHealth = Mathf.Max(0, _currentHealth - data.Amount);
            _threat.Add(data.AttackerId, data.Amount);
            Debug.Log($"<color=orange>[AI] {name} took {data.Amount} from attacker {data.AttackerId} → HP {_currentHealth}/{_maxHealth}</color>");
            RpcOnDamaged(data.Amount, data.HitPoint);
            OnHealthUpdated?.Invoke(_currentHealth, _maxHealth);

            if (_currentHealth <= 0) Die();
        }

        [Server]
        private void Die()
        {
            _dead = true;
            StopAllCoroutines();
            Debug.Log($"<color=red>[AI] {name} defeated</color>");

            _handler.SyncVisualState(AIAnimState.Dead);
            // เรียกตรงเพราะ SetBrains() ข้ามเมื่อ IsDead — ต้องหยุดสมองก่อนปิด NavMeshAgent
            _handler.ServerSetBrainsEnabled(false);
            _handler.ServerSetSensorsEnabled(false);
            _actions.Stop();
            if (_agent != null) _agent.enabled = false;

            // ปิด Collider เพื่อไม่ให้ผู้เล่นตีซ้ำ/ถูกเลือกเป็นเป้าหมาย
            foreach (var c in _colliders) if (c != null) c.enabled = false;

            OnHealthUpdated?.Invoke(0, _maxHealth);
            RpcOnDefeated(transform.position);
            StartCoroutine(DestroyAfterDelay());
        }

        [Server]
        private IEnumerator DestroyAfterDelay()
        {
            yield return new WaitForSeconds(_destroyDelay);
            NetworkServer.Destroy(gameObject);
        }

        public void PublishHealth()
        {
            OnHealthUpdated?.Invoke(_currentHealth, _maxHealth);
        }

        private void OnCurrentHealthChanged(int oldVal, int newVal)
        {
            OnHealthUpdated?.Invoke(newVal, _maxHealth);
        }

        private void OnDeadChanged(bool oldDead, bool newDead)
        {
            if (newDead) OnHealthUpdated?.Invoke(0, _maxHealth);
        }

        [ClientRpc]
        private void RpcTelegraph(Vector3 center, float radius, float duration)
        {
            GameEvents.OnTelegraph?.Invoke(center, radius, duration);
        }

        [ClientRpc]
        private void RpcOnDamaged(int amount, Vector3 hitPoint)
        {
            GameEvents.OnPlayerDamaged?.Invoke(-1, amount, hitPoint);
        }

        [ClientRpc]
        private void RpcOnDefeated(Vector3 position)
        {
            GameEvents.OnEnemyDefeated?.Invoke(position);
        }

        // ---------------- Helpers ----------------

        private void SetBrains(bool enabledState)
        {
            if (_handler != null && !IsDead) _handler.ServerSetBrainsEnabled(enabledState);
        }

        private float FlatDistance(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private static bool IsMatchActive()
        {
            var state = UM_GameStateManager.Instance;
            return state == null || state.CurrentMatchState == MatchState.InMatch;
        }

        private static Transform GetObjectiveTransform()
        {
            var objective = UM_BaseObjective.Instance;
            return objective != null && !objective.IsDead ? objective.transform : null;
        }
    }
}
