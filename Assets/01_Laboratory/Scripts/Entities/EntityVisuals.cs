using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Entities
{
    /// <summary>
    /// Handles entity presentation: team material tinting (P1 Blue, P2 Red), ground facing ring indicator,
    /// hit flash, dash i-frame flash, Fury buff glow, and defeat dimming.
    /// </summary>
    public class EntityVisuals : MonoBehaviour
    {
        [Header("Player Color Presets")]
        [SerializeField] private Color[] playerColors = new Color[]
        {
            new Color(0.2f, 0.6f, 1.0f),   // P1: Vibrant Blue
            new Color(1.0f, 0.25f, 0.25f), // P2: Crimson Red
            new Color(0.2f, 0.9f, 0.4f),   // P3: Emerald Green
            new Color(1.0f, 0.85f, 0.2f)   // P4: Golden Yellow
        };

        [Header("Flash Settings")]
        [SerializeField] private float flashDuration = 0.12f;
        [SerializeField] private Color hitFlashColor = Color.white;

        private readonly List<Renderer> _characterRenderers = new List<Renderer>();
        private MaterialPropertyBlock _propBlock;
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        private int _playerId;
        private Color _assignedColor;
        private Coroutine _flashCoroutine;
        private bool _isFuryActive;
        private bool _isDefeated;

        private GameObject _indicatorRoot;
        private LineRenderer _ringRenderer;
        private LineRenderer _chevronRenderer;
        private Material _indicatorMat;

        private void Awake()
        {
            _propBlock = new MaterialPropertyBlock();
            CacheCharacterRenderers();
            CreateGroundIndicator();
        }

        private void CacheCharacterRenderers()
        {
            _characterRenderers.Clear();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (_indicatorRoot != null && r.transform.IsChildOf(_indicatorRoot.transform)) continue;
                if (r is SkinnedMeshRenderer || r is MeshRenderer)
                {
                    _characterRenderers.Add(r);
                }
            }
        }

        private void CreateGroundIndicator()
        {
            if (_indicatorRoot != null) return;

            _indicatorRoot = new GameObject("TeamGroundIndicator");
            _indicatorRoot.transform.SetParent(transform, false);
            _indicatorRoot.transform.localPosition = new Vector3(0f, 0.04f, 0f);

            Shader lineShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _indicatorMat = new Material(lineShader);
            _indicatorMat.color = Color.white;

            // Ground circle
            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(_indicatorRoot.transform, false);
            _ringRenderer = ringGo.AddComponent<LineRenderer>();
            _ringRenderer.useWorldSpace = false;
            _ringRenderer.loop = true;
            _ringRenderer.sharedMaterial = _indicatorMat;
            _ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ringRenderer.receiveShadows = false;
            _ringRenderer.startWidth = 0.065f;
            _ringRenderer.endWidth = 0.065f;

            const int segments = 32;
            _ringRenderer.positionCount = segments;
            const float radius = 0.62f;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                _ringRenderer.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }

            // Forward facing chevron pointer (+Z local)
            var chevronGo = new GameObject("FacingArrow");
            chevronGo.transform.SetParent(_indicatorRoot.transform, false);
            _chevronRenderer = chevronGo.AddComponent<LineRenderer>();
            _chevronRenderer.useWorldSpace = false;
            _chevronRenderer.loop = false;
            _chevronRenderer.sharedMaterial = _indicatorMat;
            _chevronRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _chevronRenderer.receiveShadows = false;
            _chevronRenderer.startWidth = 0.08f;
            _chevronRenderer.endWidth = 0.08f;
            _chevronRenderer.positionCount = 3;
            _chevronRenderer.SetPosition(0, new Vector3(-0.24f, 0.01f, 0.66f));
            _chevronRenderer.SetPosition(1, new Vector3(0f, 0.01f, 0.96f));
            _chevronRenderer.SetPosition(2, new Vector3(0.24f, 0.01f, 0.66f));
        }

        public void Initialize(int playerId)
        {
            _playerId = playerId;
            int colorIndex = Mathf.Clamp(playerId, 0, playerColors.Length - 1);
            _assignedColor = playerColors[colorIndex];
            _isFuryActive = false;
            _isDefeated = false;

            if (_indicatorRoot != null) _indicatorRoot.SetActive(true);
            RefreshVisualState();
        }

        public void ResetVisuals()
        {
            if (_flashCoroutine != null)
            {
                StopCoroutine(_flashCoroutine);
                _flashCoroutine = null;
            }
            _isFuryActive = false;
            _isDefeated = false;
            if (_indicatorRoot != null) _indicatorRoot.SetActive(true);
            RefreshVisualState();
        }

        public void SetFuryVisual(bool active)
        {
            _isFuryActive = active;
            RefreshVisualState();
        }

        public void SetDefeatedVisual(bool defeated)
        {
            _isDefeated = defeated;
            if (_indicatorRoot != null) _indicatorRoot.SetActive(!defeated);
            RefreshVisualState();
        }

        public void TriggerDodgeFlash(float duration)
        {
            if (!gameObject.activeInHierarchy) return;
            if (_flashCoroutine != null) StopCoroutine(_flashCoroutine);
            _flashCoroutine = StartCoroutine(FlashColorRoutine(ArenaPalette.ArcaneCyan, duration, 1.4f));
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
        }

        private void HandlePlayerDamaged(int targetPlayerId, float damage, Vector3 hitPoint)
        {
            if (targetPlayerId == _playerId && gameObject.activeInHierarchy)
            {
                if (_flashCoroutine != null) StopCoroutine(_flashCoroutine);
                _flashCoroutine = StartCoroutine(FlashColorRoutine(hitFlashColor, flashDuration, 1.6f));
            }
        }

        private IEnumerator FlashColorRoutine(Color flashColor, float duration, float emissionBoost)
        {
            ApplyColor(flashColor, flashColor * emissionBoost);
            yield return new WaitForSeconds(duration);
            _flashCoroutine = null;
            RefreshVisualState();
        }

        private void RefreshVisualState()
        {
            Color bodyColor = _assignedColor;
            Color emission = Color.black;

            if (_isDefeated)
            {
                bodyColor = Color.Lerp(_assignedColor, new Color(0.18f, 0.18f, 0.22f), 0.72f);
            }
            else if (_isFuryActive)
            {
                bodyColor = Color.Lerp(_assignedColor, ArenaPalette.GoldAccent, 0.45f);
                emission = ArenaPalette.GoldAccent * 0.45f;
            }

            ApplyColor(bodyColor, emission);
            UpdateIndicatorColor(_isFuryActive ? ArenaPalette.GoldAccent : _assignedColor);
        }

        private void UpdateIndicatorColor(Color color)
        {
            Color ringColor = new Color(color.r, color.g, color.b, 0.9f);
            if (_ringRenderer != null)
            {
                _ringRenderer.startColor = ringColor;
                _ringRenderer.endColor = ringColor;
            }
            if (_chevronRenderer != null)
            {
                Color arrowColor = Color.Lerp(color, Color.white, 0.35f);
                _chevronRenderer.startColor = arrowColor;
                _chevronRenderer.endColor = arrowColor;
            }
            if (_indicatorMat != null)
            {
                _indicatorMat.color = ringColor;
            }
        }

        private void ApplyColor(Color color, Color emission)
        {
            if (_characterRenderers.Count == 0) CacheCharacterRenderers();

            foreach (Renderer rend in _characterRenderers)
            {
                if (rend == null) continue;
                rend.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorProp, color);
                _propBlock.SetColor(ColorProp, color);
                _propBlock.SetColor(EmissionColorProp, emission);
                rend.SetPropertyBlock(_propBlock);
            }
        }

        private void OnDestroy()
        {
            if (_indicatorMat != null) Destroy(_indicatorMat);
        }
    }
}
