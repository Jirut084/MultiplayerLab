using DG333.Events;
using System;
using UnityEngine;
using UnityEngine.UI;
using DG333.Core;

namespace DG333.Presentation
{
    /// <summary>
    /// HUD แถบเลือด/Stamina ของผู้เล่นทุกคน (ช่องละ playerIndex) — พอร์ตจาก PlayerHUDView ของ lab_01
    /// ฟัง GameEvents เท่านั้น จึงทำงานเหมือนกันบนทุกเครื่อง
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

        [SerializeField] private PlayerHUDSlot[] _playerSlots;

        [Header("Health Bar Colors")]
        [SerializeField] private Color _healthyColor = new Color(0.2f, 0.8f, 0.3f);
        [SerializeField] private Color _criticalColor = new Color(0.9f, 0.2f, 0.2f);

        [Header("Stamina Bar Colors")]
        [SerializeField] private Color _staminaFullColor = new Color(1.0f, 0.85f, 0.1f);
        [SerializeField] private Color _staminaExhaustedColor = new Color(0.5f, 0.35f, 0.05f);

        private void Awake()
        {
            // ซ่อนทุกช่องจนกว่าผู้เล่นจะปรากฏ
            if (_playerSlots == null) return;
            foreach (var slot in _playerSlots)
            {
                if (slot.rootContainer != null) slot.rootContainer.SetActive(false);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned += HandlePlayerDespawned;
            GameEvents.OnPlayerHealthChanged += HandleHealthChanged;
            GameEvents.OnPlayerStaminaChanged += HandleStaminaChanged;
            GameEvents.OnMatchStateChanged += HandleMatchStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned -= HandlePlayerDespawned;
            GameEvents.OnPlayerHealthChanged -= HandleHealthChanged;
            GameEvents.OnPlayerStaminaChanged -= HandleStaminaChanged;
            GameEvents.OnMatchStateChanged -= HandleMatchStateChanged;
        }

        private void HandleMatchStateChanged(string state)
        {
            if (state != "Offline" || _playerSlots == null) return;
            foreach (var slot in _playerSlots)
            {
                if (slot.rootContainer != null) slot.rootContainer.SetActive(false);
            }
        }

        private bool TryGetSlot(int playerIndex, out PlayerHUDSlot slot)
        {
            slot = default;
            if (_playerSlots == null || playerIndex < 0 || playerIndex >= _playerSlots.Length) return false;
            slot = _playerSlots[playerIndex];
            return true;
        }

        private void HandlePlayerSpawned(int playerIndex, GameObject player)
        {
            if (!TryGetSlot(playerIndex, out var slot)) return;
            if (slot.rootContainer != null) slot.rootContainer.SetActive(true);
            if (slot.playerNameText != null) slot.playerNameText.text = "P" + (playerIndex + 1);
        }

        private void HandlePlayerDespawned(int playerIndex)
        {
            if (TryGetSlot(playerIndex, out var slot) && slot.rootContainer != null)
            {
                slot.rootContainer.SetActive(false);
            }
        }

        private void HandleHealthChanged(int playerIndex, int currentHp, int maxHp)
        {
            if (!TryGetSlot(playerIndex, out var slot)) return;
            float normalized = maxHp > 0 ? Mathf.Clamp01((float)currentHp / maxHp) : 0f;
            if (slot.healthSlider != null) slot.healthSlider.value = normalized;
            if (slot.healthFillImage != null) slot.healthFillImage.color = Color.Lerp(_criticalColor, _healthyColor, normalized);
        }

        private void HandleStaminaChanged(int playerIndex, float current, float max)
        {
            if (!TryGetSlot(playerIndex, out var slot)) return;
            float normalized = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (slot.staminaSlider != null) slot.staminaSlider.value = normalized;
            if (slot.staminaFillImage != null) slot.staminaFillImage.color = Color.Lerp(_staminaExhaustedColor, _staminaFullColor, normalized);
        }
    }
}
