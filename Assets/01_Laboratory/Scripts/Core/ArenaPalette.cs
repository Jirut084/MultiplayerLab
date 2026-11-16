using System;
using System.Collections;
using UnityEngine;

namespace Laboratory.Core
{
    /// <summary>
    /// Centralized Art Bible palette and easing utility for the Isometric Arena Brawler.
    /// Single color source for entities, indicators, pickups, VFX accents, and UI.
    /// </summary>
    public static class ArenaPalette
    {
        // Team Identity
        public static readonly Color P1Blue = Hex("#3399FF");
        public static readonly Color P1BlueGlow = Hex("#66C2FF");
        public static readonly Color P2Red = Hex("#FF4040");
        public static readonly Color P2RedGlow = Hex("#FF7373");
        public static readonly Color P3Green = Hex("#33E666");
        public static readonly Color P4Gold = Hex("#FFD933");

        // UI Surfaces & Chrome
        public static readonly Color AbyssBackdrop = Hex("#0B101B");
        public static readonly Color PanelSurface = new Color(0.07f, 0.10f, 0.17f, 0.90f);
        public static readonly Color PanelSurfaceSolid = Hex("#12192B");
        public static readonly Color PanelBorder = Hex("#2E3D5C");
        public static readonly Color ScrimDark = new Color(0.04f, 0.06f, 0.11f, 0.78f);

        // Text
        public static readonly Color TextPrimary = Hex("#F2F6FF");
        public static readonly Color TextMuted = Hex("#9FB0D1");

        // Gameplay Accents
        public static readonly Color GoldAccent = Hex("#FFD633");
        public static readonly Color EmeraldHeal = Hex("#33D96B");
        public static readonly Color ArcaneCyan = Hex("#38E8FF");
        public static readonly Color CriticalRed = Hex("#FF384C");
        public static readonly Color DamageTrail = Hex("#FFF0C2");
        public static readonly Color StaminaFull = Hex("#FFD633");
        public static readonly Color StaminaExhausted = Hex("#8C5514");

        // Lighting
        public static readonly Color KeyLightWarm = Hex("#FFF2DC");
        public static readonly Color AmbientSkyCool = Hex("#5B78A6");
        public static readonly Color AmbientEquatorMid = Hex("#2B3548");
        public static readonly Color AmbientGroundWarm = Hex("#1C1714");

        public static Color GetPlayerColor(int playerId)
        {
            return playerId switch
            {
                0 => P1Blue,
                1 => P2Red,
                2 => P3Green,
                _ => P4Gold
            };
        }

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.white;
        }
    }

    public static class Ease
    {
        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease = null, bool unscaled = true)
        {
            if (duration <= 0f)
            {
                apply?.Invoke(1f);
                yield break;
            }

            ease ??= OutCubic;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                apply?.Invoke(ease(t));
                yield return null;
            }
            apply?.Invoke(1f);
        }
    }
}
