using UnityEngine;

namespace Laboratory.Core
{
    /// <summary>
    /// Contract for world pickup objects so AI drivers and entities can query them without coupling to Gameplay classes.
    /// </summary>
    public interface IPickupTarget
    {
        Vector3 Position { get; }
        bool IsHealing { get; }
        bool IsAvailable { get; }
    }
}
