using UnityEngine;
using Mirror;

namespace DG333.Networking
{
    /// <summary>
    /// ระบบยิงกระสุนของผู้เล่น (Lab 03 Projectile Spawning)
    /// - Owner ขอยิงผ่าน Secondary Action ของ EntityInputPayload (ปุ่ม K / F / LB)
    /// - ส่งคำสั่ง [Command] ไปยัง Server เพื่อสร้างวัตถุ
    /// - Server ทำการ Instantiate และ NetworkServer.Spawn() กระจายไปยังทุก Client
    /// - Lab 04: Server ตรวจ Cooldown เองอีกชั้น (ของ Client เป็นแค่ UX) และตอบ [TargetRpc] เมื่อปฏิเสธ
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_PlayerProjectileSpawner : NetworkBehaviour
    {
        [Header("Projectile Settings")]
        [Tooltip("Prefab ของกระสุนที่ต้องมี NetworkIdentity และลงทะเบียนใน NetworkManager.spawnPrefabs")]
        [SerializeField] private GameObject _projectilePrefab;

        [Tooltip("ความเร็วในการพุ่งของกระสุน")]
        [SerializeField] private float _throwSpeed = 16f;

        [Tooltip("ระยะห่างการยิงขั้นต่ำ (วินาที)")]
        [SerializeField] private float _cooldown = 0.35f;

        [Tooltip("ระยะทางสูงสุดที่กระสุนพุ่งไปได้ (ระยะสั้น เช่น 8.5 เมตร)")]
        [SerializeField] private float _maxDistance = 8.5f;

        [Tooltip("ตำแหน่ง Spawn สัมพัทธ์กับตัวละคร (ด้านหน้าและระดับอก/มือ)")]
        [SerializeField] private Vector3 _spawnOffset = new Vector3(0f, 1.2f, 0.8f);

        // Lab 04: Server ยอมให้ยิงเร็วกว่า _cooldown เล็กน้อย เผื่อ Network Jitter (คำขอ 2 อันอาจมาถึงชิดกันกว่าตอนกด)
        private const float ServerCooldownTolerance = 0.8f;

        private float _nextFireTime;          // Client (Owner)
        private float _serverNextFireTime;    // Server (Lab 04)
        private UM_PlayerNetworkController _player;
        private UM_PlayerCombat _combat;      // Lab 04: ใช้ส่ง TargetActionRejected
        private UM_Health _health;            // Lab 05

        private void Awake()
        {
            _player = GetComponent<UM_PlayerNetworkController>();
            _combat = GetComponent<UM_PlayerCombat>();
            _health = GetComponent<UM_Health>();
        }

        /// <summary>
        /// เรียกจาก UM_PlayerNetworkController.ProcessInput เมื่อ Owner กด Secondary Action (K / F / LB)
        /// Input ถูกอ่านโดย LocalPlayerInputDriver แล้วส่งผ่าน EntityInputPayload ไม่อ่านปุ่มเองในคลาสนี้
        /// </summary>
        public void RequestFireBullet()
        {
            if (!isLocalPlayer || Time.time < _nextFireTime) return;
            _nextFireTime = Time.time + _cooldown;

            // คำนวณจุดเกิดและทิศทางการยิงจากด้านหน้าตัวละคร
            Vector3 spawnPosition = transform.position + transform.rotation * _spawnOffset;
            CmdSpawnProjectile(spawnPosition, transform.forward);
        }

        [Command]
        private void CmdSpawnProjectile(Vector3 spawnPosition, Vector3 direction)
        {
            if (_projectilePrefab == null)
            {
                Debug.LogWarning("[UM_PlayerProjectileSpawner] Projectile Prefab is not assigned!");
                return;
            }

            // Lab 05: คนตายยิงไม่ได้ (Server ตรวจจากสถานะที่ซิงก์)
            if (_health != null && _health.IsDead)
            {
                if (_combat != null) _combat.TargetActionRejected("You are dead");
                return;
            }

            // Lab 07: ยิงได้เฉพาะช่วงแข่ง (หรือช่วงรอผู้เล่นเพื่อซ้อม)
            if (!UM_GameStateManager.CombatAllowed)
            {
                if (_combat != null) _combat.TargetActionRejected("Match is not running");
                return;
            }

            // Lab 09: เพิ่งถูกจับได้ว่าโกงตำแหน่ง → พักการยิงชั่วคราว
            var validator = UM_ServerValidator.Instance;
            if (validator != null && validator.IsActionLocked(connectionToClient.connectionId))
            {
                if (_combat != null) _combat.TargetActionRejected("Action locked: movement violation");
                return;
            }

            // Lab 04: Server ตรวจ Cooldown เอง — Client ที่แก้ค่า _cooldown ให้ต่ำลงจะถูกปฏิเสธ
            if (Time.time < _serverNextFireTime)
            {
                if (_combat != null) _combat.TargetActionRejected("Fire is on cooldown");
                return;
            }
            _serverNextFireTime = Time.time + _cooldown * ServerCooldownTolerance;

            // ไม่เชื่อตำแหน่ง/ทิศที่ Client ส่งมา: Server คำนวณจาก Transform ของตัวละครเอง
            spawnPosition = transform.position + transform.rotation * _spawnOffset;
            direction = transform.forward;

            // 1. Server เป็นผู้ Instantiate Prefab ของกระสุน
            GameObject bulletInstance = Instantiate(_projectilePrefab, spawnPosition, Quaternion.LookRotation(direction));

            // 2. ตั้งค่าทิศทาง ความเร็ว และระยะยิงสั้น (Server Authoritative)
            var proj = bulletInstance.GetComponent<UM_NetworkProjectile>();
            if (proj != null)
            {
                int ownerId = _player != null ? _player.PlayerIndex : -1;
                proj.Initialize(direction, _throwSpeed, ownerId, _maxDistance);
            }

            // 3. Spawning: Mirror กระจายการมีอยู่ของวัตถุนี้ไปยังทุก Client ในเกม
            NetworkServer.Spawn(bulletInstance);
        }
    }
}
