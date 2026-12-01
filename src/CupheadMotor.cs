using System;

namespace CupheadHallownest
{
    public enum VerticalMotionProfile
    {
        Native,
        Hybrid,
        Cuphead
    }

    internal static class CupheadMotor
    {
        internal const float RunPixelsPerSecond = 490f;
        internal const float DashPixelsPerSecond = 1100f;
        internal const float DashSeconds = 0.30f;
        internal const float GroundDashCooldownSeconds = 0.10f;
        internal const float VerticalLimitPixelsPerSecond = 1620f;
        internal const float JumpRatio = 0.755f;
        internal const float JumpMinimumHoldSeconds = 0.01f;
        internal const float JumpMaximumHoldSeconds = 0.16f;
        internal const float FallingTimeCoefficient = 7.3f;
        internal const float SourceReferenceHz = 60f;

        internal readonly struct RunSpeeds
        {
            internal readonly float Standard, Charmed, Combined, Walk;

            internal RunSpeeds(float standard, float charmed, float combined, float walk)
            {
                Standard = standard;
                Charmed = charmed;
                Combined = combined;
                Walk = walk;
            }

            internal RunSpeeds ForMove(float scale, bool locked) =>
                locked ? default : new RunSpeeds(RunSpeed(scale, false), Charmed, Combined, Walk);
        }

        internal static float RunSpeed(float scale, bool aimLocked) => aimLocked ? 0f : RunPixelsPerSecond * scale;
        internal static float JumpSpeed(float scale) => JumpRatio * VerticalLimitPixelsPerSecond * scale;
        internal static float ParrySpeed(float scale) => VerticalLimitPixelsPerSecond * scale;

        // PlayerInput.GetAxisInt() compares the normalized component after the dead zone.
        internal static float RunDirection(float horizontal, float vertical)
        {
            float magnitude = InputMagnitude(horizontal, vertical);
            return magnitude >= .375f && Math.Abs(horizontal) > .38268f * magnitude ? Math.Sign(horizontal) : 0f;
        }

        internal static bool Crouches(bool grounded, float horizontal, float vertical, bool locked)
        {
            float magnitude = InputMagnitude(horizontal, vertical);
            return grounded && !locked && magnitude >= .375f && vertical < -.705f * magnitude;
        }

        private static float InputMagnitude(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        // HandleDash writes a constant speed until DashComplete clears it.
        internal static float DashSpeed(float scale) => DashPixelsPerSecond * scale;
        // The host uses >, whereas the source ends at >=. Allow for float accumulation.
        internal const float NativeDashCutoff = DashSeconds - 0.00001f;

        internal static int JumpMinimumHoldSteps(float fixedSeconds) =>
            fixedSeconds > 0f && !float.IsInfinity(fixedSeconds)
                ? (int)Math.Ceiling(JumpMinimumHoldSeconds / fixedSeconds) : 0;

        internal static int JumpHoldSteps(float fixedSeconds)
        {
            if (!(fixedSeconds > 0f) || float.IsInfinity(fixedSeconds)) return 0;
            return Math.Max(0, (int)Math.Ceiling(JumpMaximumHoldSeconds / fixedSeconds) - 1);
        }

        // The rate is the reported derivative with FixedDelta expressed in seconds.
        // The host enables this profile only when requested for comparison.
        internal static float OriginGravity(float scale) =>
            VerticalLimitPixelsPerSecond * VerticalLimitPixelsPerSecond / (FallingTimeCoefficient * SourceReferenceHz) * scale;

        // S03 Natural Hybrid profile: preserves bed702f native Knight gravity, hold window,
        // variable jump cut, Parry, pogo, double jump, wall-jump and Dash, adjusting only
        // initial jump impulse by +4% (+6.3% peak height, zero artificial gravity slam).
        internal const float HybridJumpSpeedMultiplier = 1.04f;

        internal static float StepFreeAir(float verticalSpeed, float scale, float fixedSeconds)
        {
            return Math.Max(-VerticalLimitPixelsPerSecond * scale, verticalSpeed - OriginGravity(scale) * fixedSeconds);
        }
    }
}
