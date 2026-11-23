using System.Collections;
using UnityEngine;
using DG333.Core;
using DG333.Events;

namespace DG333.Entities
{
    /// <summary>
    /// Presentation ของตัวละคร: ย้อมสีตามลำดับผู้เล่น (P1 ฟ้า, P2 แดง, P3 เขียว, P4 เหลือง) และกะพริบเมื่อโดนโจมตี
    /// พอร์ตจาก EntityVisuals ของ lab_01 — ใช้ MaterialPropertyBlock ไม่สร้าง Material ซ้ำ
    /// ไม่ขึ้นกับ Mirror: ฟัง GameEvents.OnPlayerDamaged และถูกเรียก Initialize() จาก Player Entity / Network Adapter
    /// </summary>
    public class PlayerVisuals : MonoBehaviour
    {
        [SerializeField] private Color[] _playerColors =
        {
            new Color(0.2f, 0.6f, 1.0f),   // P1: Blue
            new Color(1.0f, 0.25f, 0.25f), // P2: Red
            new Color(0.2f, 0.9f, 0.4f),   // P3: Green
            new Color(1.0f, 0.85f, 0.2f)   // P4: Yellow
        };
        [SerializeField] private float _flashDuration = 0.12f;
        [SerializeField] private Color _hitFlashColor = Color.white;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");

        private Renderer[] _renderers;
        private MaterialPropertyBlock _propBlock;
        private int _playerIndex = -1;
        private Color _assignedColor = Color.white;
        private Coroutine _flash;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _propBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
        }

        public void Initialize(int playerIndex)
        {
            _playerIndex = playerIndex;
            _assignedColor = _playerColors[Mathf.Clamp(playerIndex, 0, _playerColors.Length - 1)];
            ApplyColor(_assignedColor);
        }

        private void HandlePlayerDamaged(int targetIndex, int amount, Vector3 hitPoint)
        {
            if (targetIndex != _playerIndex || !gameObject.activeInHierarchy) return;
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            ApplyColor(_hitFlashColor);
            yield return new WaitForSeconds(_flashDuration);
            ApplyColor(_assignedColor);
            _flash = null;
        }

        private void ApplyColor(Color color)
        {
            foreach (Renderer r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorProp, color);
                _propBlock.SetColor(ColorProp, color);
                r.SetPropertyBlock(_propBlock);
            }
        }
    }
}
