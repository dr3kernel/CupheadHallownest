using System;
using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Architectural separation of all scale domains in CupheadHallownest.
    /// Completely decouples character visual rendering from physics motion and projectile colliders,
    /// preventing cross-system pollution.
    /// </summary>
    public static class ScaleSystem
    {
        // 1. VISUAL SCALE (Cuphead character sprite rendering in world units)
        // Authentic Cuphead height in world units = ~1.50 units (matches the Knight's height 1.48 units).
        // Authentic Sprite mesh tight vertex span in Cuphead atlas = ~128.423 pixels.
        // BaseVisualScale = 1.50f / 128.423f = 0.01168014f
        public const float BaseVisualScale = 0.01168014f;

        // 2. MOTION SCALE (Physics velocity conversion from Cuphead px/s to HK world units/s)
        // Standard Cuphead 55 pixels per world unit: 1/55 = ~0.01818182f
        public const float StandardMotionScale = 1f / 55f;

        // 3. PROJECTILE VISUAL SCALE (World unit dimensions of weapon bullets)
        // Authored to match Cuphead's relative weapon-to-character proportions (Peashot ~32% height, Charge ~56% height)
        public const float ProjectileVisualMultiplier = 1.0f;

        // 4. HITBOX PHYSICS SCALE (Colliders and circle cast radii)
        public const float HitboxScale = 1.0f;

        // 5. EFFECT SCALE (Super Arts beams, ghosts, particles, smoke bursts)
        public const float EffectScale = 1.0f;
    }
}
