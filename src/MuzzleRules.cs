using System;

namespace CupheadHallownest
{
    // The offsets in MUZZLE_REFERENCE_MAP are pixels relative to the feet in
    // right-facing artwork. SHOOTING_ANIMATION_EVENTS indexes frames from one.
    internal static class MuzzleRules
    {
        internal readonly struct Pose
        {
            internal readonly string Clip;
            internal readonly float X, Y;
            internal readonly bool Running;
            internal int EmissionIndex => 0;

            internal Pose(string clip, float x, float y, bool running = false)
            {
                Clip = clip;
                X = x;
                Y = y;
                Running = running;
            }
        }

        internal static void AimAxes(float x, float y, bool groundUnlocked, out int horizontal, out int vertical)
        {
            float magnitude = (float)Math.Sqrt(x * x + y * y);
            horizontal = 0;
            vertical = 0;
            if (magnitude < .375f) return;
            if (Math.Abs(x) > .38268f * magnitude) horizontal = Math.Sign(x);
            if (y > .5f * magnitude) vertical = 1;
            else if (y < (groundUnlocked ? -.705f : -.5f) * magnitude) vertical = -1;
        }

        internal static string DirectionSuffix(float x, float y) =>
            y > .3f ? (Math.Abs(x) > .3f ? "diagonal_up" : "up") :
            y < -.3f ? (Math.Abs(x) > .3f ? "diagonal_down" : "down") : "forward";

        internal static Pose Resolve(float x, float y, bool grounded, bool moving, bool crouching, bool locked)
        {
            if (crouching) return new Pose("duck_shooting_fire", 102f, 24f);
            switch (DirectionSuffix(x, y))
            {
                case "up": return new Pose("shoot_up_fire", grounded ? 27f : 0f, 158f);
                case "down": return new Pose("shoot_down_fire", grounded ? 28f : 0f, -11f);
                case "diagonal_up":
                    if (grounded && moving && !locked) return new Pose("run_shoot_diagonal_up", 73f, 107f, true);
                    return new Pose("shoot_diagonal_up_fire", 71f, 107f);
                case "diagonal_down": return new Pose("shoot_diagonal_down_fire", 71f, 20f);
                default:
                    if (grounded && moving && !locked) return new Pose("run_shoot_forward", 70f, 46f, true);
                    return new Pose("shoot_forward_fire", 78f, 64f);
            }
        }

        internal static bool FacesRight(float aimX, bool facingRight) =>
            Math.Abs(aimX) > 0.15f ? aimX > 0f : facingRight;

        internal static bool IsBenchPose(string nativeClip) =>
            !string.IsNullOrEmpty(nativeClip) &&
            (nativeClip.IndexOf("Bench", StringComparison.OrdinalIgnoreCase) >= 0 ||
             nativeClip.StartsWith("Sit", StringComparison.OrdinalIgnoreCase) ||
             nativeClip.EndsWith(" Sit", StringComparison.OrdinalIgnoreCase));

        internal static float ArtCoordinate(float feet, float offsetPixels, float pixelsPerUnit) =>
            feet + offsetPixels / pixelsPerUnit;

        internal static float Interpolation(float renderTime, float fixedTime, float interval) =>
            interval > 0f ? Math.Max(0f, Math.Min(1f, (renderTime - fixedTime) / interval)) : 1f;

        internal const float PeashooterWidthPixels = 42f;
        internal const float PeashooterExWidthPixels = 84f;
    }
}
