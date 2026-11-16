using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.UI
{
    /// <summary>
    /// Pooled floating world-to-screen combat text for damage numbers, crits, dodges, heals, and buff callouts.
    /// </summary>
    public class FloatingCombatTextManager : MonoBehaviour
    {
        private class TextEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Text Label;
            public Outline Outline;
            public Vector3 WorldStart;
            public Vector2 ScreenJitter;
            public float Elapsed;
            public float Duration;
            public bool IsCritical;
            public Color BaseColor;
            public bool Active;
        }

        private readonly List<TextEntry> _pool = new List<TextEntry>();
        private RectTransform _container;
        private Camera _cachedCamera;
        private Font _font;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureContainer();
            WarmPool(16);
        }

        private void EnsureContainer()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Transform existing = canvas.transform.Find("FloatingCombatTextLayer");
            if (existing != null)
            {
                _container = existing as RectTransform;
                return;
            }

            var go = new GameObject("FloatingCombatTextLayer", typeof(RectTransform));
            _container = go.GetComponent<RectTransform>();
            _container.SetParent(canvas.transform, false);
            _container.anchorMin = Vector2.zero;
            _container.anchorMax = Vector2.one;
            _container.sizeDelta = Vector2.zero;
            _container.SetAsFirstSibling();
        }

        private void WarmPool(int count)
        {
            if (_container == null) return;
            for (int i = 0; i < count; i++)
            {
                _pool.Add(CreateEntry());
            }
        }

        private TextEntry CreateEntry()
        {
            var go = new GameObject("CombatText", typeof(RectTransform));
            go.transform.SetParent(_container, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(260f, 60f);

            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.03f, 0.04f, 0.08f, 0.95f);
            outline.effectDistance = new Vector2(1.8f, -1.8f);

            go.SetActive(false);
            return new TextEntry
            {
                Root = go,
                Rect = rect,
                Label = text,
                Outline = outline
            };
        }

        private void OnEnable()
        {
            GameEvents.OnCombatCallout += HandleCombatCallout;
        }

        private void OnDisable()
        {
            GameEvents.OnCombatCallout -= HandleCombatCallout;
        }

        private void HandleCombatCallout(Vector3 worldPos, string text, Color color, bool isCritical)
        {
            if (_container == null) EnsureContainer();
            if (_container == null) return;

            TextEntry entry = GetFreeEntry();
            entry.WorldStart = worldPos;
            entry.ScreenJitter = new Vector2(Random.Range(-24f, 24f), Random.Range(-8f, 12f));
            entry.Elapsed = 0f;
            entry.Duration = isCritical ? 0.92f : 0.72f;
            entry.IsCritical = isCritical;
            entry.BaseColor = color;
            entry.Active = true;

            entry.Label.text = text;
            entry.Label.fontSize = isCritical ? 30 : 23;
            entry.Label.color = color;
            entry.Rect.localScale = Vector3.one * 0.5f;
            entry.Root.SetActive(true);
            UpdateEntryVisual(entry);
        }

        private TextEntry GetFreeEntry()
        {
            foreach (var e in _pool)
            {
                if (!e.Active) return e;
            }
            var created = CreateEntry();
            _pool.Add(created);
            return created;
        }

        private void Update()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                var entry = _pool[i];
                if (!entry.Active) continue;

                entry.Elapsed += Time.unscaledDeltaTime;
                if (entry.Elapsed >= entry.Duration)
                {
                    entry.Active = false;
                    entry.Root.SetActive(false);
                    continue;
                }

                UpdateEntryVisual(entry);
            }
        }

        private void UpdateEntryVisual(TextEntry entry)
        {
            if (_cachedCamera == null) _cachedCamera = Camera.main;
            if (_cachedCamera == null) return;

            Vector3 screenPos = _cachedCamera.WorldToScreenPoint(entry.WorldStart);
            if (screenPos.z < 0f)
            {
                entry.Root.SetActive(false);
                return;
            }

            float t = Mathf.Clamp01(entry.Elapsed / entry.Duration);
            float rise = Ease.OutCubic(t) * (entry.IsCritical ? 82f : 58f);
            entry.Rect.position = new Vector3(screenPos.x + entry.ScreenJitter.x, screenPos.y + entry.ScreenJitter.y + rise, 0f);

            float scale = t < 0.22f
                ? Mathf.Lerp(0.55f, entry.IsCritical ? 1.28f : 1.12f, Ease.OutBack(t / 0.22f))
                : Mathf.Lerp(entry.IsCritical ? 1.28f : 1.12f, 0.95f, (t - 0.22f) / 0.78f);
            entry.Rect.localScale = Vector3.one * scale;

            float alpha = t < 0.65f ? 1f : 1f - ((t - 0.65f) / 0.35f);
            Color c = entry.BaseColor;
            c.a = Mathf.Clamp01(alpha);
            entry.Label.color = c;
        }
    }
}
