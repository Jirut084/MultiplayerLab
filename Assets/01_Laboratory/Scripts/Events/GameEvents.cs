using System;
using UnityEngine;

namespace Laboratory.Events
{
    /// <summary>
    /// Event Channel / Message Broker for decoupled communication between Entities, Presentation, UI, Audio, and Game Loop.
    /// </summary>
    public static class GameEvents
    {
        // Player Lifecycle Events
        public static Action<int, Transform> OnPlayerSpawned;
        public static Action<int> OnPlayerDefeated;

        // Health & Damage Events
        public static Action<int, float, float> OnPlayerHealthChanged; // (playerId, currentHp, maxHp)
        public static Action<int, float, Vector3> OnPlayerDamaged;      // (playerId, damageAmount, hitPoint)
        public static Action<int, Vector3> OnPlayerDodged;              // (playerId, dodgePosition)

        // Stamina & Resource Events
        public static Action<int, float, float> OnPlayerStaminaChanged; // (playerId, currentStamina, maxStamina)

        // Action & Ability Events (abilityId: 0 = Cleave, 1 = AoE, 2 = Projectile, 3 = Dash)
        public static Action<int, Vector3, Quaternion, int> OnAbilityCast;
        public static Action<int, int, Vector3, Quaternion> OnCleaveComboCast; // (playerId, comboStep 0..2, pos, rot)
        public static Action<int, int, float, float> OnAbilityCooldownUpdated; // (playerId, abilityIndex 0..3, remaining, total)
        public static Action<Vector3, bool> OnProjectileImpact;                // (hitPoint, hitEntity)

        // Presentation & Feedback Events
        public static Action<Vector3, string, Color, bool> OnCombatCallout;    // (worldPos, text, color, isCritical)
        public static Action<int, int, Vector3> OnPickupCollected;             // (playerId, pickupType 0=Heal,1=Fury,2=Surge, pos)
        public static Action<int, float> OnBuffStateChanged;                   // (playerId, furyRemainingSeconds)

        // Match / Arena Flow Events
        public static Action<int> OnRoundWon;                                  // (winningPlayerId, -1 for draw)
        public static Action<int> OnMatchWon;                                  // (matchWinnerPlayerId)
        public static Action<int> OnRoundStarted;                              // (roundNumber)
        public static Action<string> OnCountdownTick;                          // ("3", "2", "1", "FIGHT!", or "")
        public static Action<int, int, int> OnScoresUpdated;                   // (p1Score, p2Score, roundNumber)
        public static Action<int> OnMatchStateChanged;                         // ((int)MatchState)

        /// <summary>
        /// Clears all static delegate subscriptions (useful on Scene unloading / reset).
        /// </summary>
        public static void ClearAllSubscriptions()
        {
            OnPlayerSpawned = null;
            OnPlayerDefeated = null;
            OnPlayerHealthChanged = null;
            OnPlayerDamaged = null;
            OnPlayerDodged = null;
            OnPlayerStaminaChanged = null;
            OnAbilityCast = null;
            OnCleaveComboCast = null;
            OnAbilityCooldownUpdated = null;
            OnProjectileImpact = null;
            OnCombatCallout = null;
            OnPickupCollected = null;
            OnBuffStateChanged = null;
            OnRoundWon = null;
            OnMatchWon = null;
            OnRoundStarted = null;
            OnCountdownTick = null;
            OnScoresUpdated = null;
            OnMatchStateChanged = null;
        }
    }
}
