using UnityEngine;

namespace DG333.AI
{
    /// <summary>
    /// ขับ Animator ของบอทจากความเร็วจริงของ Transform — ไม่ต้อง Sync พารามิเตอร์เพิ่มเลย
    /// ทุกเครื่องเห็นท่าเดิน/วิ่งตรงกันเพราะตำแหน่งมาจาก NetworkTransform อยู่แล้ว (Server: มาจาก NavMeshAgent)
    /// พารามิเตอร์ตรงกับ Animator Controller ของ Starter Assets: Speed, MotionSpeed, Grounded
    /// </summary>
    public class AIAnimatorDriver : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");

        [SerializeField] private Animator _animator;
        [Tooltip("ความเร็วสูงสุดที่ Blend Tree รองรับ (Starter Assets ≈ 5.3)")]
        [SerializeField] private float _maxBlendSpeed = 5.3f;
        [Tooltip("ความนุ่มนวลของการเปลี่ยนท่า (วินาที)")]
        [SerializeField] private float _smoothTime = 0.12f;

        private Vector3 _lastPosition;
        private float _smoothedSpeed;
        private float _speedVelocity;

        private void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _smoothedSpeed = 0f;
        }

        private void Update()
        {
            if (_animator == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 delta = transform.position - _lastPosition;
            delta.y = 0f;
            _lastPosition = transform.position;

            float measured = Mathf.Min(delta.magnitude / dt, _maxBlendSpeed);
            _smoothedSpeed = Mathf.SmoothDamp(_smoothedSpeed, measured, ref _speedVelocity, _smoothTime);

            _animator.SetFloat(SpeedId, _smoothedSpeed);
            _animator.SetFloat(MotionSpeedId, 1f);
            _animator.SetBool(GroundedId, true);
        }
    }
}
