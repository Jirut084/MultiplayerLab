namespace DG333.Core
{
    /// <summary>
    /// Centralized game configuration constants and layer/tag names.
    /// ค่าคงที่เกมเพลย์และเน็ตเวิร์กที่ใช้ร่วมกันทุกระบบ
    /// </summary>
    public static class GameConstants
    {
        public const string TAG_PLAYER = "Player";
        public const string TAG_PROJECTILE = "Projectile";
        public const string TAG_ENEMY = "Enemy";

        /// <summary>IDamageable.PlayerIndex ของวัตถุที่ต้องป้องกัน (ฐาน) — บอท = -1, ผู้เล่น = 0..3</summary>
        public const int ObjectivePlayerIndex = -2;

        public const string SCENE_LOBBY = "04-UM-Lobby";
        public const string SCENE_GAMEPLAY = "03-UM-BaseDefense";

        public const int DEFAULT_PORT = 7777;
        public const int MAX_PLAYERS = 4;
        public const int ROUND_DURATION_SECONDS = 90;
        public const int SCORE_TO_WIN = 5;

        // Session Property Keys
        public const string KEY_PLAYER_NAME = "PlayerName";
        public const string KEY_PLAYER_TEAM = "PlayerTeam";
        public const string KEY_PLAYER_READY = "PlayerReady";
        public const string KEY_PLAYER_SCORE = "PlayerScore";
        public const string KEY_MATCH_STATE = "MatchState";

        // ---- ค่าเกมเพลย์จาก lab_01-local-multiplayer (คงค่าเดิมทุกตัว) ----

        // Health / Combat
        public const int DefaultMaxHealth = 100;
        public const float DefaultCleaveAngle = 120f;
        public const float DefaultCleaveRadius = 2.5f;
        public const float AttackCooldown = 0.35f;
        public const float ComboResetTime = 1.2f;
        public const float AoeRadius = 4.0f;
        public const int AoeDamage = 25;
        public const float AoeCooldown = 2.0f;

        // Stamina & Sprint
        public const float DefaultMaxStamina = 100f;
        public const float StaminaDrainRate = 25f;          // ต่อวินาทีขณะวิ่งเร็ว
        public const float StaminaRegenRate = 15f;          // ต่อวินาที
        public const float StaminaRegenDelay = 1.0f;        // หน่วงก่อนเริ่มฟื้น
        public const float StaminaRecoveryThreshold = 20f;  // ต้องมีถึงค่านี้จึงวิ่งได้อีกหลังหมดแรง

        // Match Rules (Last-survivor rounds)
        public const int RoundsToWin = 2;
        public const float RoundResetDelay = 3.0f;
        public const float MatchSummaryDelay = 1.0f;
        public const int MinPlayersToStart = 2;

        // Camera
        public const float CameraIsometricPitch = 38f;
        public const float CameraIsometricYaw = 45f;
    }
}
