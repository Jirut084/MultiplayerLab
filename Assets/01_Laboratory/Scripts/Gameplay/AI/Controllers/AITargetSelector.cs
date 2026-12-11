// พอร์ตจาก PUNAI/AI Modules/UnityNav/AITargetSelector.cs
// ต่างจากต้นฉบับ: ตัดการพึ่ง Tag "Player" (PlayerArmature ของ UM ไม่มี Tag) → ใช้ IDamageable ที่ PlayerIndex >= 0
// และข้ามผู้เล่นที่ตายแล้ว (ทั้งเป้าที่สแกนเองและ Forced Target จากระบบ Aggro)
using System.Collections;
using UnityEngine;
using DG333.Core;

namespace DG333.AI
{
    public class AITargetSelector : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float detectionRadius = 20f;
        [SerializeField] private float scanInterval = 0.2f; // สแกนทุก 0.2 วินาที (5 ครั้งต่อวินาที)
        [SerializeField] private LayerMask scanLayers = ~0;

        [Header("Debug")]
        [SerializeField] private Transform currentTarget;
        private Transform forcedTarget;

        private readonly Collider[] _buffer = new Collider[32];

        private void OnEnable()
        {
            StartCoroutine(ScanRoutine());
        }

        private IEnumerator ScanRoutine()
        {
            var wait = new WaitForSeconds(scanInterval);

            while (true)
            {
                if (forcedTarget != null && !IsValidPlayer(forcedTarget))
                {
                    forcedTarget = null; // เป้าตาย/หายไป กลับไปสแกนใหม่
                }

                if (forcedTarget != null) currentTarget = forcedTarget;
                else FindClosestPlayer();

                yield return wait;
            }
        }

        /// <summary>Brain เรียก: ได้ค่าทันที ไม่กิน Performance เพิ่ม</summary>
        public Transform GetCurrentTarget()
        {
            if (currentTarget != null && !IsValidPlayer(currentTarget)) currentTarget = null;
            return currentTarget;
        }

        /// <summary>บังคับเป้าหมาย (เช่น จากระบบ Aggro/Threat Table)</summary>
        public void SetForcedTarget(Transform target)
        {
            forcedTarget = target;
            currentTarget = target;
        }

        public void ClearTarget()
        {
            forcedTarget = null;
            currentTarget = null;
        }

        private static bool IsValidPlayer(Transform t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            return t.TryGetComponent<IDamageable>(out var d) && d.PlayerIndex >= 0 && !d.IsDead;
        }

        private void FindClosestPlayer()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, detectionRadius, _buffer, scanLayers);
            Transform best = null;
            float bestSqr = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Transform candidate = _buffer[i].transform;
                if (!IsValidPlayer(candidate)) continue;

                float sqr = (candidate.position - transform.position).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = candidate;
                }
            }

            currentTarget = best;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);

            if (currentTarget != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, currentTarget.position);
            }
        }
    }
}
