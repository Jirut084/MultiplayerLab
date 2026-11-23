using UnityEngine;
using DG333.Core;

namespace DG333.Entities
{
    /// <summary>
    /// กระสุนโหมด Local (ไม่มี Mirror) — พอร์ตจาก MagicProjectile ของ lab_01
    /// เคลื่อนที่เองในเครื่องเดียว ตรวจชนด้วย Overlap/SphereCast แล้วเรียก IDamageable.ApplyDamage
    /// เทียบกับ UM_NetworkProjectile (Online) ที่ Server เป็นผู้สร้าง เคลื่อนที่ และทำลาย
    /// </summary>
    public class LocalProjectile : MonoBehaviour
    {
        private const float HitRadius = 0.2f;

        [SerializeField] private GameObject _impactVfxPrefab;

        private Transform _owner;
        private int _ownerIndex;
        private int _damage;
        private float _speed;

        public void Initialize(Transform owner, int ownerIndex, int damage, float speed, float lifetime)
        {
            _owner = owner;
            _ownerIndex = ownerIndex;
            _damage = damage;
            _speed = speed;
            Destroy(gameObject, lifetime);
        }

        private void FixedUpdate()
        {
            Vector3 position = transform.position;
            Vector3 direction = transform.forward;
            float distance = _speed * Time.fixedDeltaTime;

            Collider closest = null;
            Vector3 hitPoint = position;
            float closestDistance = float.PositiveInfinity;

            foreach (Collider col in Physics.OverlapSphere(position, HitRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (ShouldIgnore(col)) continue;
                Vector3 point = col.ClosestPoint(position);
                float d = (point - position).sqrMagnitude;
                if (d >= closestDistance) continue;
                closest = col; closestDistance = d; hitPoint = point;
            }

            if (closest == null)
            {
                foreach (RaycastHit hit in Physics.SphereCastAll(position, HitRadius, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (ShouldIgnore(hit.collider) || hit.distance >= closestDistance) continue;
                    closest = hit.collider; closestDistance = hit.distance; hitPoint = hit.point;
                }
            }

            if (closest != null)
            {
                var target = closest.GetComponentInParent<IDamageable>();
                if (target != null && target.PlayerIndex != _ownerIndex)
                {
                    var data = new DamageData(_ownerIndex, _damage, hitPoint, -direction, DamageType.Magic);
                    target.ApplyDamage(in data);
                }

                if (_impactVfxPrefab != null) Destroy(Instantiate(_impactVfxPrefab, hitPoint, Quaternion.identity), 1.0f);
                Destroy(gameObject);
                return;
            }

            transform.position = position + direction * distance;
        }

        private bool ShouldIgnore(Collider col)
        {
            return col.transform.IsChildOf(transform) || (_owner != null && col.transform.IsChildOf(_owner));
        }
    }
}
