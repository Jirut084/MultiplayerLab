namespace Laboratory.Core
{
    /// <summary>
    /// Centralized game configuration constants and layer/tag names.
    /// </summary>
    public static class GameConstants
    {
        // Player Identification
        public const int Player1Id = 0;
        public const int Player2Id = 1;

        // Combat Constants
        public const float DefaultMaxHealth = 100f;
        public const float DefaultMoveSpeed = 5.0f;
        public const float DefaultSprintSpeed = 8.0f;
        public const float DefaultCleaveAngle = 125f;
        public const float DefaultCleaveRadius = 2.65f;

        // Dash & i-Frame Constants
        public const float DefaultDashSpeed = 19f;
        public const float DefaultDashDuration = 0.18f;
        public const float DefaultDashCooldown = 1.15f;
        public const float DefaultDashIFrameDuration = 0.28f;

        // Stamina & Sprint Constants
        public const float DefaultMaxStamina = 100f;
        public const float StaminaDrainRate = 22f;           // Stamina drained per second while sprinting
        public const float StaminaRegenRate = 20f;           // Stamina regenerated per second
        public const float StaminaRegenDelay = 0.85f;        // Delay in seconds before stamina begins regenerating
        public const float StaminaRecoveryThreshold = 20f;   // Stamina required to resume sprinting after exhaustion (20%)

        // Pickup / Buff Constants
        public const float FuryDamageMultiplier = 1.35f;
        public const float FurySpeedMultiplier = 1.2f;
        public const float FuryDuration = 7.0f;
        public const float HealOrbAmount = 30f;

        // Arena Playable Bounds (aligned with Environment_Prefab floor)
        public const float ArenaCenterX = 4.27f;
        public const float ArenaCenterZ = 13.48f;
        public const float ArenaMinX = -8.5f;
        public const float ArenaMaxX = 17.0f;
        public const float ArenaMinZ = 1.5f;
        public const float ArenaMaxZ = 25.5f;

        // Camera Constants
        public const float CameraIsometricPitch = 38f;
        public const float CameraIsometricYaw = 45f;
    }
}
