using System;

namespace CupheadHallownest
{
    internal static class BallisticRules
    {
        internal const float PeashooterCadence = 0.11f;
        internal const float PeashooterRadius = 0.35f;
        internal const float PeashooterExtent = 1.25f;
        internal const float PeashooterRange = 30f;
        internal const int PeashooterDamage = 4;
        internal const float RoundaboutReturnMultiplier = 1.6f;
        internal const float CrackshotSplitPixels = 350f;
        internal const float CrackshotCometPixelsPerSecond = 1600f;
        internal const int CrackshotCometDamage = 3;

        // Reuse the port's existing EX budgets and Crackshot cadence for the new behaviors.
        internal const float ChargeExRadius = 0.75f;
        internal const float ChargeExExtent = 1.40f;
        internal const float CrackshotCadence = 0.28f;
        internal const int TurretShots = 6;

        internal static float OrbitAngle(float initialAngle, float age, float speed, float range) =>
            initialAngle + age * speed / range * (float)(2 * Math.PI);

        internal static int TurretDamageRemaining(int budget, int shotsRemaining) =>
            budget * shotsRemaining / TurretShots;

        internal static bool SuperPulseDue(bool executing, int pulses, int limit, float elapsed, float interval) =>
            executing && pulses < limit && elapsed >= pulses * interval;

        // Preserve the acceleration implicit in the old 50 Hz coefficients.
        internal static float LobberAcceleration(float scale) => -38f * 50f * scale;
        internal static float TwistUpAcceleration(float scale, float ramp) => 28f * 50f * scale * (ramp > 0f ? ramp : 1f);

        internal static float Displacement(float velocity, float acceleration, float dt) =>
            (velocity + 0.5f * acceleration * dt) * dt;

        internal static float TimeToStage(float speed, float travelled, float threshold, float dt) =>
            speed > 0f ? Math.Min(dt, Math.Max(0f, threshold - travelled) / speed) : dt;

        internal static bool IsFlatStartContact(float shotY, float hitDistance, float surfaceDx, float surfaceDy, float radius) =>
            Math.Abs(shotY) < 0.025f && hitDistance <= 0.005f && Math.Abs(surfaceDx) <= 0.002f &&
            surfaceDy > 0f && surfaceDy >= radius - 0.075f && surfaceDy <= radius + 0.005f;

        internal static float StandingShotY(int index)
        {
            switch (index & 3)
            {
                case 0: return -0.07f;
                case 2: return 0.03f;
                default: return -0.02f;
            }
        }
    }
}
