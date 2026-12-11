using DG333.Events;
using UnityEngine;
using Mirror;
using DG333.Core;

namespace DG333.Networking
{
    /// <summary>
    /// วัตถุกระสุน/ลูกไฟที่ถูก Spawn ในเครือข่าย (Lab 03 Network Object Spawning)
    /// - Server เป็นผู้ควบคุมการเคลื่อนที่ การชน และการทำลายวัตถุ (Server-Authoritative)
    /// - ซิงค์ตำแหน่งไปยังทุกเครื่องผ่าน NetworkTransform
    /// - เมื่อชนเป้าหมายหรือหมดเวลา Server จะสั่ง NetworkServer.Destroy()
    /// - Lab 04: ชนสิ่งที่รับการโจมตีได้ (IDamageable) -> Server ส่งดาเมจ และยืนยันกับผู้ยิงด้วย [TargetRpc]
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_NetworkProjectile : NetworkBehaviour
    {
        [Header("Projectile Config")]
        [Tooltip("ความเร็วในการเคลื่อนที่ของกระสุน")]
        [SerializeField] private float _speed = 16f;

        [Tooltip("ระยะเวลาสูงสุดก่อนทำลายตัวเอง (วินาที)")]
        [SerializeField] private float _lifetime = 1.5f;

        [Tooltip("ระยะทางสูงสุดที่กระสุนจะพุ่งไปได้ (ระยะสั้น เช่น 8-10 เมตร) ก่อนทำลายตัวเอง")]
        [SerializeField] private float _maxDistance = 8.5f;

        [Tooltip("ดาเมจเมื่อชนผู้เล่นอื่น (Lab 04)")]
        [SerializeField] private int _damage = 25;

        [Tooltip("VFX เมื่อกระสุนระเบิด/ชน หรือหมดระยะ")]
        [SerializeField] private GameObject _impactVfxPrefab;

        private Vector3 _startPosition;
        private Vector3 _direction = Vector3.forward;
        private int _ownerPlayerIndex = -1;
        private float _currentLife;
        private bool _isExploded;

        [Server]
        public void Initialize(Vector3 direction, float speed, int ownerPlayerIndex, float maxDistance = 8.5f)
        {
            _direction = direction.normalized;
            _speed = speed;
            _ownerPlayerIndex = ownerPlayerIndex;
            _maxDistance = maxDistance;
            _currentLife = _lifetime;
            _startPosition = transform.position;
            _isExploded = false;
        }

        [Server]
        public void Initialize(Vector3 direction, float speed, int ownerPlayerIndex)
        {
            Initialize(direction, speed, ownerPlayerIndex, _maxDistance);
        }

        private void Update()
        {
            if (!isServer) return;

            // 1. เคลื่อนที่ไปข้างหน้าบน Server (Server-Authoritative Movement)
            transform.position += _direction * (_speed * Time.deltaTime);

            // 2. ตรวจสอบระยะทางที่พุ่งไปแล้ว (กลไกกระสุนระยะสั้น - Short Range Despawn)
            float distanceTraveled = Vector3.Distance(_startPosition, transform.position);
            if (distanceTraveled >= _maxDistance && !_isExploded)
            {
                ExplodeAndDestroy();
                return;
            }

            // 3. ตรวจสอบเวลาหมดอายุสำรอง
            _currentLife -= Time.deltaTime;
            if (_currentLife <= 0f && !_isExploded)
            {
                ExplodeAndDestroy();
            }
        }

        [ServerCallback]
        private void OnTriggerEnter(Collider other)
        {
            if (_isExploded) return;

            // ไม่ชนกับ Trigger อื่น
            if (other.isTrigger) return;

            // ไม่ชนกับผู้ยิงเอง
            var player = other.GetComponentInParent<UM_PlayerNetworkController>();
            if (player != null && player.PlayerIndex == _ownerPlayerIndex && _ownerPlayerIndex >= 0) return;

            // Lab 04: ชนสิ่งที่รับการโจมตีได้ -> Server ส่งดาเมจ แล้วยืนยันกับผู้ยิงคนเดียว
            var target = other.GetComponentInParent<IDamageable>();

            // Lab 09: เป้าที่กติกาไม่อนุญาต (เพื่อนร่วมทีมใน Co-op / ฐาน) — กระสุนทะลุผ่าน
            if (target != null && !UM_GameStateManager.CanDamage(_ownerPlayerIndex, target.PlayerIndex)) return;

            if (target != null)
            {
                target.ApplyDamage(new DamageData(_ownerPlayerIndex, _damage, transform.position, -_direction, DamageType.Magic));

                UM_PlayerCombat ownerCombat = FindOwnerCombat();
                if (ownerCombat != null) ownerCombat.TargetHitConfirmation(1, _damage);
            }

            ExplodeAndDestroy();
        }

        /// <summary>Server: หา UM_PlayerCombat ของผู้ยิงจาก playerIndex (ใช้ส่ง [TargetRpc] กลับไปหาผู้ยิง)</summary>
        [Server]
        private UM_PlayerCombat FindOwnerCombat()
        {
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                if (p != null && p.PlayerIndex == _ownerPlayerIndex) return p.GetComponent<UM_PlayerCombat>();
            }
            return null;
        }

        [Server]
        private void ExplodeAndDestroy()
        {
            if (_isExploded) return;
            _isExploded = true;

            Vector3 explodePosition = transform.position;

            // 1. ส่ง ClientRpc กระจายไปยัง Remote Clients
            RpcOnExplode(explodePosition);

            // 2. สำหรับ Host (isServer && NetworkClient.active):
            // NetworkServer.Destroy() ทำลาย GameObject บน Host ทันทีในเฟรมนี้
            // ทำให้ Local Client บนเครื่อง Host ไม่ได้รับ ClientRpc (เนื่องจาก NetworkIdentity ถูก Unregister ก่อน)
            // จึงเรียกแสดงเอฟเฟกต์บน Host โดยตรงทันทีก่อนสั่ง Destroy
            if (NetworkClient.active)
            {
                SpawnExplosionEffect(explodePosition);
            }

            NetworkServer.Destroy(gameObject);
        }

        [ClientRpc]
        private void RpcOnExplode(Vector3 position)
        {
            // หากเป็นเครื่อง Host (isServer) ได้แสดงเอฟเฟกต์ไปแล้วใน ExplodeAndDestroy เพื่อป้องกันการแสดงซ้ำ
            if (isServer) return;

            SpawnExplosionEffect(position);
        }

        private void SpawnExplosionEffect(Vector3 position)
        {
            // แสดงเอฟเฟกต์การระเบิด/แตกกระจาย
            if (_impactVfxPrefab != null)
            {
                var vfx = Instantiate(_impactVfxPrefab, position, Quaternion.identity);
                Destroy(vfx, 1.0f);
            }
            GameEvents.OnSystemNotification?.Invoke("Bullet Hit / Range Reached!");
        }
    }
}
