using System;
using UnityEngine;
using UnityEngine.UI;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.UI
{
    /// <summary>
    /// Presentation View displaying smooth animated HP bars with damage-trail catch-up,
    /// stamina bars, Best-of-3 round pips, Fury buff badges, and real-time 4-ability cooldown indicators.
    /// </summary>
    public class PlayerHUDView : MonoBehaviour
    {
        [Serializable]
        public struct PlayerHUDSlot
        {
            public GameObject rootContainer;
            public Slider healthSlider;
            public Image healthFillImage;
            public Slider staminaSlider;
            public Image staminaFillImage;
            public Text playerNameText;
        }

        private class SlotExtras
        {
            public Image CardBackground;
            public Image DamageTrailFill;
            public Text HealthNumericText;
            public Text BuffBadgeText;
            public Image[] RoundPips;
            public Image[] CooldownFills; // 0: Cleave, 1: AoE, 2: Bolt, 3: Dash
            public Text[] CooldownLabels;
            public float TargetHpNormalized = 1f;
            public float CurrentHpDisplay = 1f;
            public float TrailHpDisplay = 1f;
            public float TargetStaminaNormalized = 1f;
            public float CurrentStaminaDisplay = 1f;
            public float CurrentHpValue = 100f;
            public float MaxHpValue = 100f;
        }

        [Header("Player HUD Slots")]
        [SerializeField] private PlayerHUDSlot[] playerSlots;

        [Header("Health Bar Colors")]
        [SerializeField] private Color healthyColor = new Color(0.2f, 0.85f, 0.42f);
        [SerializeField] private Color criticalColor = new Color(0.95f, 0.22f, 0.28f);

        [Header("Stamina Bar Colors")]
        [SerializeField] private Color staminaFullColor = new Color(1.0f, 0.85f, 0.15f);
        [SerializeField] private Color staminaExhaustedColor = new Color(0.55f, 0.35f, 0.08f);

        private SlotExtras[] _extras;
        private Font _font;
        private bool _isP2Bot;
        private int _roundsToWin = 2;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnhanceSlots();
        }

        private void EnhanceSlots()
        {
            if (playerSlots == null) return;
            _extras = new SlotExtras[playerSlots.Length];

            for (int i = 0; i < playerSlots.Length; i++)
            {
                _extras[i] = BuildSlotExtras(i, playerSlots[i]);
            }
        }

        private SlotExtras BuildSlotExtras(int playerIndex, PlayerHUDSlot slot)
        {
            var extra = new SlotExtras();
            if (slot.rootContainer == null) return extra;

            RectTransform rootRect = slot.rootContainer.GetComponent<RectTransform>();
            if (rootRect != null)
            {
                rootRect.sizeDelta = new Vector2(360f, 114f);
            }

            // Styled glass card backing
            var bgGo = new GameObject("CardBackdrop", typeof(RectTransform));
            bgGo.transform.SetParent(slot.rootContainer.transform, false);
            bgGo.transform.SetAsFirstSibling();
            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = new Vector2(-12f, -10f);
            bgRect.offsetMax = new Vector2(12f, 10f);
            extra.CardBackground = bgGo.AddComponent<Image>();
            extra.CardBackground.color = ArenaPalette.PanelSurface;
            extra.CardBackground.raycastTarget = false;

            var outline = bgGo.AddComponent<Outline>();
            Color teamColor = ArenaPalette.GetPlayerColor(playerIndex);
            outline.effectColor = new Color(teamColor.r, teamColor.g, teamColor.b, 0.72f);
            outline.effectDistance = new Vector2(2f, -2f);

            // Style Player Name Label
            if (slot.playerNameText != null)
            {
                slot.playerNameText.color = Color.Lerp(teamColor, Color.white, 0.45f);
                slot.playerNameText.fontSize = 19;
            }

            // Best-of-3 Round Pips (top-right inside slot header)
            extra.RoundPips = new Image[_roundsToWin];
            float pipStartX = -10f;
            for (int p = 0; p < _roundsToWin; p++)
            {
                var pipGo = new GameObject($"RoundPip_{p}", typeof(RectTransform));
                pipGo.transform.SetParent(slot.rootContainer.transform, false);
                var pipRect = pipGo.GetComponent<RectTransform>();
                pipRect.anchorMin = new Vector2(1f, 1f);
                pipRect.anchorMax = new Vector2(1f, 1f);
                pipRect.pivot = new Vector2(1f, 1f);
                pipRect.anchoredPosition = new Vector2(pipStartX - p * 22f, -2f);
                pipRect.sizeDelta = new Vector2(16f, 16f);

                var pipImg = pipGo.AddComponent<Image>();
                pipImg.color = new Color(0.22f, 0.27f, 0.38f, 0.9f);
                pipImg.raycastTarget = false;

                var pipOutline = pipGo.AddComponent<Outline>();
                pipOutline.effectColor = ArenaPalette.GoldAccent;
                pipOutline.effectDistance = new Vector2(1f, -1f);
                extra.RoundPips[p] = pipImg;
            }

            // Fury Buff Badge
            var buffGo = new GameObject("BuffBadge", typeof(RectTransform));
            buffGo.transform.SetParent(slot.rootContainer.transform, false);
            var buffRect = buffGo.GetComponent<RectTransform>();
            buffRect.anchorMin = new Vector2(0.5f, 1f);
            buffRect.anchorMax = new Vector2(0.5f, 1f);
            buffRect.pivot = new Vector2(0.5f, 1f);
            buffRect.anchoredPosition = new Vector2(10f, -1f);
            buffRect.sizeDelta = new Vector2(120f, 20f);
            extra.BuffBadgeText = buffGo.AddComponent<Text>();
            extra.BuffBadgeText.font = _font;
            extra.BuffBadgeText.fontSize = 14;
            extra.BuffBadgeText.fontStyle = FontStyle.Bold;
            extra.BuffBadgeText.alignment = TextAnchor.MiddleCenter;
            extra.BuffBadgeText.color = ArenaPalette.GoldAccent;
            extra.BuffBadgeText.raycastTarget = false;
            extra.BuffBadgeText.gameObject.SetActive(false);

            // Trailing Damage Bar + Numeric HP inside HealthBar
            if (slot.healthSlider != null)
            {
                Transform hTrans = slot.healthSlider.transform;

                var trailGo = new GameObject("DamageTrail", typeof(RectTransform));
                trailGo.transform.SetParent(hTrans, false);
                if (slot.healthFillImage != null)
                {
                    trailGo.transform.SetSiblingIndex(slot.healthFillImage.transform.GetSiblingIndex());
                }
                var trailRect = trailGo.GetComponent<RectTransform>();
                trailRect.anchorMin = Vector2.zero;
                trailRect.anchorMax = Vector2.one;
                trailRect.offsetMin = Vector2.zero;
                trailRect.offsetMax = Vector2.zero;
                extra.DamageTrailFill = trailGo.AddComponent<Image>();
                extra.DamageTrailFill.color = ArenaPalette.DamageTrail;
                extra.DamageTrailFill.raycastTarget = false;

                var hpTextGo = new GameObject("NumericHP", typeof(RectTransform));
                hpTextGo.transform.SetParent(hTrans, false);
                var hpTextRect = hpTextGo.GetComponent<RectTransform>();
                hpTextRect.anchorMin = Vector2.zero;
                hpTextRect.anchorMax = Vector2.one;
                hpTextRect.sizeDelta = Vector2.zero;
                extra.HealthNumericText = hpTextGo.AddComponent<Text>();
                extra.HealthNumericText.font = _font;
                extra.HealthNumericText.fontSize = 14;
                extra.HealthNumericText.fontStyle = FontStyle.Bold;
                extra.HealthNumericText.alignment = TextAnchor.MiddleCenter;
                extra.HealthNumericText.color = Color.white;
                extra.HealthNumericText.text = "100 / 100";
                extra.HealthNumericText.raycastTarget = false;
                var hpShadow = hpTextGo.AddComponent<Outline>();
                hpShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                hpShadow.effectDistance = new Vector2(1.2f, -1.2f);
            }

            // 4-Slot Ability Cooldown Strip at bottom of HUD slot
            extra.CooldownFills = new Image[4];
            extra.CooldownLabels = new Text[4];
            int[] order = { 0, 2, 1, 3 }; // Cleave, Bolt, AoE, Dash
            string[] p1Names = { "LMB/J", "E/K", "RMB/L", "Q" };
            string[] p2Names = { ",/N1", "./N2", "//N3", "RCtrl" };

            float slotWidth = 82f;
            float gap = 8f;
            for (int k = 0; k < order.Length; k++)
            {
                int abilityIdx = order[k];
                var chipGo = new GameObject($"AbilityChip_{abilityIdx}", typeof(RectTransform));
                chipGo.transform.SetParent(slot.rootContainer.transform, false);
                var chipRect = chipGo.GetComponent<RectTransform>();
                chipRect.anchorMin = new Vector2(0f, 1f);
                chipRect.anchorMax = new Vector2(0f, 1f);
                chipRect.pivot = new Vector2(0f, 1f);
                chipRect.anchoredPosition = new Vector2(k * (slotWidth + gap), -74f);
                chipRect.sizeDelta = new Vector2(slotWidth, 30f);

                var chipBg = chipGo.AddComponent<Image>();
                chipBg.color = ArenaPalette.PanelSurfaceSolid;
                chipBg.raycastTarget = false;

                var chipOutline = chipGo.AddComponent<Outline>();
                chipOutline.effectColor = ArenaPalette.PanelBorder;
                chipOutline.effectDistance = new Vector2(1f, -1f);

                // Cooldown wipe overlay
                var cdGo = new GameObject("CooldownOverlay", typeof(RectTransform));
                cdGo.transform.SetParent(chipGo.transform, false);
                var cdRect = cdGo.GetComponent<RectTransform>();
                cdRect.anchorMin = Vector2.zero;
                cdRect.anchorMax = new Vector2(0f, 1f);
                cdRect.offsetMin = Vector2.zero;
                cdRect.offsetMax = Vector2.zero;
                var cdImg = cdGo.AddComponent<Image>();
                cdImg.color = new Color(teamColor.r, teamColor.g, teamColor.b, 0.35f);
                cdImg.raycastTarget = false;
                extra.CooldownFills[abilityIdx] = cdImg;

                var lblGo = new GameObject("Label", typeof(RectTransform));
                lblGo.transform.SetParent(chipGo.transform, false);
                var lblRect = lblGo.GetComponent<RectTransform>();
                lblRect.anchorMin = Vector2.zero;
                lblRect.anchorMax = Vector2.one;
                lblRect.sizeDelta = Vector2.zero;
                var lbl = lblGo.AddComponent<Text>();
                lbl.font = _font;
                lbl.fontSize = 12;
                lbl.fontStyle = FontStyle.Bold;
                lbl.alignment = TextAnchor.MiddleCenter;
                lbl.color = ArenaPalette.TextPrimary;
                lbl.raycastTarget = false;
                string keyTag = playerIndex == 0 ? p1Names[k] : p2Names[k];
                string abilityShort = abilityIdx switch
                {
                    0 => "SLASH",
                    2 => "BOLT",
                    1 => "AOE",
                    _ => "DASH"
                };
                lbl.text = $"{abilityShort}\n{keyTag}";
                extra.CooldownLabels[abilityIdx] = lbl;
            }

            return extra;
        }

        public void SetModeContext(bool p2IsBot, int roundsToWin)
        {
            _isP2Bot = p2IsBot;
            _roundsToWin = Mathf.Max(1, roundsToWin);
            RefreshPlayerLabel(1);
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerHealthChanged += HandlePlayerHealthChanged;
            GameEvents.OnPlayerStaminaChanged += HandlePlayerStaminaChanged;
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnAbilityCooldownUpdated += HandleAbilityCooldownUpdated;
            GameEvents.OnScoresUpdated += HandleScoresUpdated;
            GameEvents.OnBuffStateChanged += HandleBuffStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerHealthChanged -= HandlePlayerHealthChanged;
            GameEvents.OnPlayerStaminaChanged -= HandlePlayerStaminaChanged;
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnAbilityCooldownUpdated -= HandleAbilityCooldownUpdated;
            GameEvents.OnScoresUpdated -= HandleScoresUpdated;
            GameEvents.OnBuffStateChanged -= HandleBuffStateChanged;
        }

        private void Update()
        {
            if (playerSlots == null || _extras == null) return;

            for (int i = 0; i < playerSlots.Length; i++)
            {
                var slot = playerSlots[i];
                var extra = _extras[i];
                if (extra == null) continue;

                extra.CurrentHpDisplay = Mathf.Lerp(extra.CurrentHpDisplay, extra.TargetHpNormalized, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                if (extra.TargetHpNormalized < extra.TrailHpDisplay)
                {
                    extra.TrailHpDisplay = Mathf.Lerp(extra.TrailHpDisplay, extra.TargetHpNormalized, 1f - Mathf.Exp(-3.5f * Time.unscaledDeltaTime));
                }
                else
                {
                    extra.TrailHpDisplay = extra.CurrentHpDisplay;
                }

                if (slot.healthSlider != null) slot.healthSlider.value = extra.CurrentHpDisplay;
                if (slot.healthFillImage != null)
                {
                    slot.healthFillImage.color = Color.Lerp(criticalColor, healthyColor, extra.TargetHpNormalized);
                }
                if (extra.DamageTrailFill != null)
                {
                    extra.DamageTrailFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(extra.TrailHpDisplay), 1f);
                }

                extra.CurrentStaminaDisplay = Mathf.Lerp(extra.CurrentStaminaDisplay, extra.TargetStaminaNormalized, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
                if (slot.staminaSlider != null) slot.staminaSlider.value = extra.CurrentStaminaDisplay;
                if (slot.staminaFillImage != null)
                {
                    slot.staminaFillImage.color = Color.Lerp(staminaExhaustedColor, staminaFullColor, extra.CurrentStaminaDisplay);
                }
            }
        }

        private void HandlePlayerSpawned(int playerId, Transform playerTransform)
        {
            if (playerSlots == null || playerId < 0 || playerId >= playerSlots.Length) return;

            if (playerSlots[playerId].rootContainer != null)
            {
                playerSlots[playerId].rootContainer.SetActive(true);
            }
            RefreshPlayerLabel(playerId);
        }

        private void RefreshPlayerLabel(int playerId)
        {
            if (playerSlots == null || playerId < 0 || playerId >= playerSlots.Length) return;
            var text = playerSlots[playerId].playerNameText;
            if (text != null)
            {
                if (playerId == 0) text.text = "P1 · BLUE";
                else if (playerId == 1) text.text = _isP2Bot ? "P2 · AI BOT" : "P2 · RED";
                else text.text = $"P{playerId + 1}";
            }

            if (playerId == 1 && _extras != null && _extras.Length > 1 && _extras[1]?.CooldownLabels != null)
            {
                int[] order = { 0, 2, 1, 3 };
                string[] p2Keys = { ",/N1", "./N2", "//N3", "RCtrl" };
                for (int k = 0; k < order.Length; k++)
                {
                    int idx = order[k];
                    var lbl = _extras[1].CooldownLabels[idx];
                    if (lbl == null) continue;
                    string abilityShort = idx switch
                    {
                        0 => "SLASH",
                        2 => "BOLT",
                        1 => "AOE",
                        _ => "DASH"
                    };
                    lbl.text = $"{abilityShort}\n{(_isP2Bot ? "AUTO" : p2Keys[k])}";
                }
            }
        }

        private void HandlePlayerHealthChanged(int playerId, float currentHp, float maxHp)
        {
            if (playerSlots == null || _extras == null || playerId < 0 || playerId >= playerSlots.Length) return;

            var extra = _extras[playerId];
            float normalizedHp = maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
            extra.TargetHpNormalized = normalizedHp;
            extra.CurrentHpValue = currentHp;
            extra.MaxHpValue = maxHp;

            if (extra.HealthNumericText != null)
            {
                extra.HealthNumericText.text = $"{Mathf.CeilToInt(currentHp)} / {Mathf.RoundToInt(maxHp)}";
            }
        }

        private void HandlePlayerStaminaChanged(int playerId, float currentStamina, float maxStamina)
        {
            if (playerSlots == null || _extras == null || playerId < 0 || playerId >= playerSlots.Length) return;

            _extras[playerId].TargetStaminaNormalized = maxStamina > 0f ? Mathf.Clamp01(currentStamina / maxStamina) : 0f;
        }

        private void HandleAbilityCooldownUpdated(int playerId, int abilityIndex, float remaining, float total)
        {
            if (_extras == null || playerId < 0 || playerId >= _extras.Length) return;
            var extra = _extras[playerId];
            if (extra.CooldownFills == null || abilityIndex < 0 || abilityIndex >= extra.CooldownFills.Length) return;

            Image fill = extra.CooldownFills[abilityIndex];
            Text lbl = extra.CooldownLabels[abilityIndex];
            if (fill == null) return;

            float ratio = (total > 0f && remaining > 0.01f) ? Mathf.Clamp01(remaining / total) : 0f;
            fill.rectTransform.anchorMax = new Vector2(ratio, 1f);

            if (lbl != null)
            {
                lbl.color = ratio > 0f ? ArenaPalette.TextMuted : ArenaPalette.TextPrimary;
            }
        }

        private void HandleScoresUpdated(int p1Score, int p2Score, int roundNumber)
        {
            UpdatePips(0, p1Score);
            UpdatePips(1, p2Score);
        }

        private void UpdatePips(int playerId, int score)
        {
            if (_extras == null || playerId < 0 || playerId >= _extras.Length) return;
            var pips = _extras[playerId].RoundPips;
            if (pips == null) return;

            for (int i = 0; i < pips.Length; i++)
            {
                if (pips[i] == null) continue;
                pips[i].color = i < score
                    ? ArenaPalette.GoldAccent
                    : new Color(0.22f, 0.27f, 0.38f, 0.9f);
            }
        }

        private void HandleBuffStateChanged(int playerId, float remaining)
        {
            if (_extras == null || playerId < 0 || playerId >= _extras.Length) return;
            var badge = _extras[playerId].BuffBadgeText;
            if (badge == null) return;

            if (remaining > 0.05f)
            {
                badge.gameObject.SetActive(true);
                badge.text = $"FURY {remaining:0.0}s";
            }
            else
            {
                badge.gameObject.SetActive(false);
            }
        }
    }
}
