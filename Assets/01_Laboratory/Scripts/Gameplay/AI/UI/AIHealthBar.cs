using UnityEngine;
using DG333.Core;

namespace DG333.AI
{
    /// <summary>
    /// แถบเลือดลอยเหนือหัวบอท (Billboard) — View ล้วน อ่านค่าจาก IDamageable ทุกเฟรม (บน Client ค่ามาจาก [SyncVar] ของ Network Agent)
    /// ไม่รู้จัก Mirror — ใช้ได้ทั้งบอทออนไลน์และออฟไลน์
    /// จึงไม่มีการส่งข้อมูลเครือข่ายเพิ่ม; ซ่อนเมื่อเลือดเต็ม (ไม่รก) และเมื่อตาย
    /// โครงสร้าง: Root(มี AIHealthBar) ▸ Background(Quad) + Fill(Quad, Pivot กลาง — สเกล X ตามอัตราส่วน)
    /// </summary>
    public class AIHealthBar : MonoBehaviour
    {
        [SerializeField] private Transform _fill;
        [SerializeField] private Renderer _fillRenderer;
        [SerializeField] private Renderer _backgroundRenderer;
        [SerializeField] private float _width = 1.0f;
        [SerializeField] private bool _hideWhenFull = true;
        [Header("Fill Materials (เปลี่ยนตามอัตราส่วนเลือด)")]
        [SerializeField] private Material _highMaterial;   // > 60%
        [SerializeField] private Material _midMaterial;    // 30–60%
        [SerializeField] private Material _lowMaterial;    // < 30%

        private IDamageable _target;
        private Camera _camera;
        private float _shownRatio = -1f;

        private void Awake()
        {
            ResolveTarget();
        }

        private void Start()
        {
            // ล้าง PropertyBlock เผื่อถูก Component อื่นตั้งค่าทับ (เช่น UM_AINetworkHandler)
            if (_fillRenderer != null) _fillRenderer.SetPropertyBlock(null);
            if (_backgroundRenderer != null) _backgroundRenderer.SetPropertyBlock(null);
        }

        private void ResolveTarget()
        {
            if (_target == null) _target = GetComponentInParent<IDamageable>();
        }

        private void LateUpdate()
        {
            if (_target == null)
            {
                ResolveTarget();
                if (_target == null) return;
            }

            UpdateHealthView(_target.CurrentHealth, _target.MaxHealth);

            // Billboard: หันหน้าเข้ากล้องเสมอ
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) _camera = FindAnyObjectByType<Camera>();
            if (_camera != null) transform.rotation = _camera.transform.rotation;
        }

        private void UpdateHealthView(int currentHealth, int maxHealth)
        {
            if (_target == null) return;

            int max = Mathf.Max(1, maxHealth);
            float ratio = Mathf.Clamp01((float)currentHealth / max);

            bool visible = !_target.IsDead && !(_hideWhenFull && ratio >= 0.999f);
            SetVisible(visible);
            if (!visible)
            {
                _shownRatio = -1f;
                return;
            }

            if (!Mathf.Approximately(ratio, _shownRatio))
            {
                _shownRatio = ratio;
                ApplyRatio(ratio);
            }
        }

        private void ApplyRatio(float ratio)
        {
            if (_fill != null)
            {
                Vector3 scale = _fill.localScale;
                scale.x = _width * ratio;
                _fill.localScale = scale;

                // ชิดซ้าย: ขยับตามที่หดลง
                Vector3 pos = _fill.localPosition;
                pos.x = -(1f - ratio) * _width * 0.5f;
                _fill.localPosition = pos;
            }

            if (_fillRenderer != null)
            {
                _fillRenderer.SetPropertyBlock(null);
                Material mat = ratio > 0.6f ? _highMaterial : (ratio > 0.3f ? _midMaterial : _lowMaterial);
                if (mat != null) _fillRenderer.sharedMaterial = mat;
            }

            if (_backgroundRenderer != null)
            {
                _backgroundRenderer.SetPropertyBlock(null);
            }
        }

        private void SetVisible(bool visible)
        {
            if (_fillRenderer != null && _fillRenderer.enabled != visible) _fillRenderer.enabled = visible;
            if (_backgroundRenderer != null && _backgroundRenderer.enabled != visible) _backgroundRenderer.enabled = visible;
        }
    }
}
