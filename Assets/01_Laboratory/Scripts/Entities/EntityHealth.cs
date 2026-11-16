using UnityEngine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Entities
{
    /// <summary>
    /// Manages player health, healing, invulnerability frames (i-Frames), damage processing, and defeat events.
    /// Implements IDamageable contract.
    /// </summary>
    public class EntityHealth : MonoBehaviour, IDamageable
    {
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = GameConstants.DefaultMaxHealth;

        private int _playerId;
        private float _currentHealth;
        private bool _isDead;
        private float _invulnerableUntil = -99f;
        private float _lastDodgeEventTime = -99f;

        public int PlayerId => _playerId;
        public bool IsAlive => !_isDead && _currentHealth > 0f;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsDead => _isDead;

        private void Awake()
        {
            _currentHealth = maxHealth;
        }

        public void Initialize(int playerId)
        {
            _playerId = playerId;
            _currentHealth = maxHealth;
            _isDead = false;
            _invulnerableUntil = -99f;
            GameEvents.OnPlayerHealthChanged?.Invoke(_playerId, _currentHealth, maxHealth);
        }

        public void TriggerInvulnerability(float duration)
        {
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + duration);
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return;

            float before = _currentHealth;
            _currentHealth = Mathf.Min(maxHealth, _currentHealth + amount);
            float healed = _currentHealth - before;

            GameEvents.OnPlayerHealthChanged?.Invoke(_playerId, _currentHealth, maxHealth);
            if (healed > 0.5f)
            {
                GameEvents.OnCombatCallout?.Invoke(
                    transform.position + Vector3.up * 2.0f,
                    $"+{Mathf.RoundToInt(healed)} HP",
                    ArenaPalette.EmeraldHeal,
                    false);
            }
        }

        public void TakeDamage(DamageData damageData)
        {
            TryTakeDamage(damageData);
        }

        public bool TryTakeDamage(DamageData damageData)
        {
            if (!IsAlive) return false;

            if (IsInvulnerable)
            {
                if (Time.time - _lastDodgeEventTime > 0.25f)
                {
                    _lastDodgeEventTime = Time.time;
                    GameEvents.OnPlayerDodged?.Invoke(_playerId, transform.position);
                    GameEvents.OnCombatCallout?.Invoke(
                        transform.position + Vector3.up * 2.0f,
                        "DODGE!",
                        ArenaPalette.ArcaneCyan,
                        true);
                }
                return false;
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - damageData.Amount);

            Vector3 hitPos = damageData.HitPoint != default ? damageData.HitPoint : transform.position + Vector3.up * 1.1f;
            GameEvents.OnPlayerDamaged?.Invoke(_playerId, damageData.Amount, hitPos);
            GameEvents.OnPlayerHealthChanged?.Invoke(_playerId, _currentHealth, maxHealth);

            bool isHeavy = damageData.Amount >= 24f;
            Color popupColor = isHeavy ? ArenaPalette.GoldAccent : ArenaPalette.TextPrimary;
            string suffix = isHeavy ? "!" : "";
            GameEvents.OnCombatCallout?.Invoke(
                hitPos + Vector3.up * 0.65f,
                $"-{Mathf.RoundToInt(damageData.Amount)}{suffix}",
                popupColor,
                isHeavy);

            if (_currentHealth <= 0f)
            {
                _isDead = true;
                GameEvents.OnPlayerDefeated?.Invoke(_playerId);
            }

            return true;
        }

        public void ResetHealth()
        {
            _currentHealth = maxHealth;
            _isDead = false;
            _invulnerableUntil = -99f;
            GameEvents.OnPlayerHealthChanged?.Invoke(_playerId, _currentHealth, maxHealth);
        }
    }
}
