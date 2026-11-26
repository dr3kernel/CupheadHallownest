using System;

namespace CupheadHallownest
{
    internal static class CupheadMotor
    {
        internal const float RunPixelsPerSecond = 490f;
        internal const float DashPixelsPerSecond = 1100f;
        internal const float DashSeconds = 0.30f;
        internal const float DashBrakeStartSeconds = 0.21f;
        internal const float VerticalLimitPixelsPerSecond = 1620f;
        internal const float JumpRatio = 0.755f;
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

        // These are normalized progress and world speed. Native dash retains
        // facing, bump handling, cooldowns and upgrade gates.
        internal static float DashSpeed(float elapsed, float scale)
        {
            float duration = DashSeconds - DashBrakeStartSeconds;
            float progress = Math.Max(0f, Math.Min(1f, (elapsed - DashBrakeStartSeconds) / duration));
            float remainingSpeed = 1f - (float)Math.Sin(progress * (Math.PI / 2d));
            return DashPixelsPerSecond * scale * remainingSpeed;
        }

        internal static int JumpHoldSteps(float fixedSeconds)
        {
            if (!(fixedSeconds > 0f) || float.IsInfinity(fixedSeconds)) return 0;
            return Math.Max(0, (int)Math.Ceiling(JumpMaximumHoldSeconds / fixedSeconds) - 1);
        }

        // The rate is the reported derivative with FixedDelta expressed in seconds.
        // The host enables this profile only when requested for comparison.
        internal static float OriginGravity(float scale) =>
            VerticalLimitPixelsPerSecond * VerticalLimitPixelsPerSecond / (FallingTimeCoefficient * SourceReferenceHz) * scale;

        internal static float StepFreeAir(float verticalSpeed, float scale, float fixedSeconds)
        {
            return Math.Max(-VerticalLimitPixelsPerSecond * scale, verticalSpeed - OriginGravity(scale) * fixedSeconds);
        }
    }
}
