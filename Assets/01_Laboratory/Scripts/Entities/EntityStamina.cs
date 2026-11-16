using UnityEngine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Entities
{
    /// <summary>
    /// Manages player stamina resource for sprint mechanics.
    /// Handles drain while sprinting, regeneration after inactivity delay, and exhaustion lockouts.
    /// </summary>
    public class EntityStamina : MonoBehaviour
    {
        [Header("Stamina Settings")]
        [Tooltip("Maximum stamina pool capacity.")]
        [SerializeField] private float maxStamina = GameConstants.DefaultMaxStamina;

        [Tooltip("Stamina consumed per second while sprinting and moving.")]
        [SerializeField] private float drainRate = GameConstants.StaminaDrainRate;

        [Tooltip("Stamina recovered per second when not sprinting.")]
        [SerializeField] private float regenRate = GameConstants.StaminaRegenRate;

        [Tooltip("Delay in seconds before stamina regeneration begins after stopping sprint.")]
        [SerializeField] private float regenDelay = GameConstants.StaminaRegenDelay;

        [Tooltip("Minimum stamina required to recover from exhaustion before sprinting is allowed again.")]
        [SerializeField] private float recoveryThreshold = GameConstants.StaminaRecoveryThreshold;

        private int _playerId;
        private float _currentStamina;
        private float _lastDrainTime = -99f;
        private bool _isExhausted;

        public int PlayerId => _playerId;
        public float CurrentStamina => _currentStamina;
        public float MaxStamina => maxStamina;
        public bool IsExhausted => _isExhausted;
        public float StaminaNormalized => maxStamina > 0f ? Mathf.Clamp01(_currentStamina / maxStamina) : 0f;

        private void Awake()
        {
            _currentStamina = maxStamina;
            _isExhausted = false;
        }

        /// <summary>
        /// Initializes the stamina component with a specific player ID.
        /// </summary>
        public void Initialize(int playerId)
        {
            _playerId = playerId;
            _currentStamina = maxStamina;
            _isExhausted = false;
            _lastDrainTime = -99f;
            GameEvents.OnPlayerStaminaChanged?.Invoke(_playerId, _currentStamina, maxStamina);
        }

        /// <summary>
        /// Evaluates sprint requests, drains stamina if sprinting, or regenerates stamina if idle.
        /// Returns true if sprint is actively granted, false otherwise.
        /// </summary>
        public bool ProcessStamina(bool sprintRequested, bool isMoving, float deltaTime)
        {
            float prevStamina = _currentStamina;
            bool isSprinting = false;

            // Check recovery from exhaustion state
            if (_isExhausted)
            {
                if (_currentStamina >= recoveryThreshold)
                {
                    _isExhausted = false;
                }
            }

            // Sprinting condition: sprint input requested, character moving, not exhausted, and has stamina
            if (sprintRequested && isMoving && !_isExhausted && _currentStamina > 0f)
            {
                _currentStamina = Mathf.Max(0f, _currentStamina - drainRate * deltaTime);
                _lastDrainTime = Time.time;

                if (_currentStamina <= 0f)
                {
                    _isExhausted = true;
                    isSprinting = false;
                }
                else
                {
                    isSprinting = true;
                }
            }
            else
            {
                // Regenerate stamina after delay
                isSprinting = false;
                if (Time.time >= _lastDrainTime + regenDelay && _currentStamina < maxStamina)
                {
                    _currentStamina = Mathf.Min(maxStamina, _currentStamina + regenRate * deltaTime);
                }
            }

            // Dispatch event if stamina changed
            if (!Mathf.Approximately(prevStamina, _currentStamina))
            {
                GameEvents.OnPlayerStaminaChanged?.Invoke(_playerId, _currentStamina, maxStamina);
            }

            return isSprinting;
        }

        /// <summary>
        /// Resets stamina to maximum pool.
        /// </summary>
        public void ResetStamina()
        {
            _currentStamina = maxStamina;
            _isExhausted = false;
            _lastDrainTime = -99f;
            GameEvents.OnPlayerStaminaChanged?.Invoke(_playerId, _currentStamina, maxStamina);
        }
    }
}
