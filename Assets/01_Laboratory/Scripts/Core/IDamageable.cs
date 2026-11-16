namespace Laboratory.Core
{
    /// <summary>
    /// Contract for entities capable of receiving damage and reporting life/owner status.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>
        /// Gets the player or team ID of this entity.
        /// </summary>
        int PlayerId { get; }

        /// <summary>
        /// Gets whether the entity is currently alive.
        /// </summary>
        bool IsAlive { get; }

        /// <summary>
        /// Applies damage according to the given DamageData.
        /// </summary>
        /// <param name="damageData">Parameters describing the damage event.</param>
        void TakeDamage(DamageData damageData);
    }
}
