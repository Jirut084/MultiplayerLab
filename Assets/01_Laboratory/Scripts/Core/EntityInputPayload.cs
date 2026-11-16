using System;
using UnityEngine;

namespace Laboratory.Core
{
    /// <summary>
    /// Command Contract: Data structure transferring player input intent from Input Drivers to Controllable Entities.
    /// Pure data contract without hardware or network dependencies.
    /// </summary>
    [Serializable]
    public struct EntityInputPayload
    {
        public uint Tick;                // Frame/Tick sequence counter
        public Vector2 MoveDirection;    // Camera-relative movement vector on XZ plane
        public Vector2 AimDirection;     // Aim direction vector (Gamepad Stick / Mouse Plane)
        public Vector3 AimWorldPosition; // Target world position (Mouse Ground-Plane Raycast hit)
        public bool UseAimRotation;      // True when pointer aim should snap character facing on attack
        public bool PrimaryAction;       // Primary attack trigger (3-Hit Melee Cleave Combo)
        public bool SecondaryAction;     // Projectile attack trigger
        public bool ThirdAction;         // AoE burst trigger
        public bool SprintAction;        // Sprint action consuming Stamina
        public bool JumpAction;          // Jump button held
        public bool DashAction;          // Dash / Dodge Roll trigger (grants brief i-Frames)
    }
}
