using Laboratory.Core;
using Laboratory.Events;
using UnityEngine;

namespace Laboratory.Entities
{
    public class MagicProjectile : MonoBehaviour
    {
        private const float HitRadius = 0.26f;
        private Transform _owner;
        private int _playerId;
        private float _damage;
        private float _speed;
        private float _knockbackForce;

        public void Initialize(Transform owner, int playerId, float damage, float speed, float lifetime, float knockbackForce = 5.5f)
        {
            _owner = owner;
            _playerId = playerId;
            _damage = damage;
            _speed = speed;
            _knockbackForce = knockbackForce;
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

            foreach (Collider collider in Physics.OverlapSphere(position, HitRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (ShouldIgnore(collider)) continue;
                Vector3 point = collider.ClosestPoint(position);
                float distanceToHit = (point - position).sqrMagnitude;
                if (distanceToHit >= closestDistance) continue;
                closest = collider;
                closestDistance = distanceToHit;
                hitPoint = point;
            }

            if (closest == null)
            {
                foreach (RaycastHit hit in Physics.SphereCastAll(position, HitRadius, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (ShouldIgnore(hit.collider) || hit.distance >= closestDistance) continue;
                    closest = hit.collider;
                    closestDistance = hit.distance;
                    hitPoint = hit.point;
                }
            }

            if (closest != null)
            {
                var target = closest.GetComponentInParent<IDamageable>();
                if (target != null && target.PlayerId != _playerId)
                {
                    if (!target.IsAlive)
                    {
                        transform.position = position + direction * distance;
                        return;
                    }

                    target.TakeDamage(new DamageData(_damage, _playerId, hitPoint, direction, DamageType.Magic, _knockbackForce));
                    GameEvents.OnProjectileImpact?.Invoke(hitPoint, true);
                    Destroy(gameObject);
                    return;
                }

                // Hit solid world obstacle / wall
                GameEvents.OnProjectileImpact?.Invoke(hitPoint, false);
                Destroy(gameObject);
                return;
            }

            transform.position = position + direction * distance;
        }

        private bool ShouldIgnore(Collider collider)
        {
            return collider.transform.IsChildOf(transform) ||
                   (_owner != null && collider.transform.IsChildOf(_owner));
        }
    }
}
