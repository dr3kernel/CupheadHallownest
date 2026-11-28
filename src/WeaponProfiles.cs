using System;

namespace CupheadHallownest
{
    public enum WeaponDamageProfile { HallownestBalanced, OriginalCuphead }

    internal struct OriginalDamageCarry
    {
        private int remainder;
        internal int Preview(int milliDamage, int percent, out int delta)
        {
            int scaled = milliDamage * percent;
            int damage = (remainder + scaled) / 100000;
            delta = scaled - damage * 100000;
            return damage;
        }
        internal void Commit(int delta) { remainder += delta; }
    }

    internal readonly struct ShotProfile
    {
        internal readonly float OriginalDamage;
        internal readonly int HostDamage;
        internal readonly float SpeedPixels;
        internal readonly int Count;
        private readonly float distance;
        private readonly bool pixels;

        internal ShotProfile(float originalDamage, int hostDamage, float speedPixels, float distance,
                             int count = 1, bool pixels = false)
        {
            OriginalDamage = originalDamage;
            HostDamage = hostDamage;
            SpeedPixels = speedPixels;
            Count = count;
            this.distance = distance;
            this.pixels = pixels;
        }

        internal float Range(float scale) => pixels ? distance * scale : distance;
    }

    internal readonly struct WeaponProfile
    {
        internal readonly float Cadence;
        internal readonly ShotProfile Basic, EX;

        internal WeaponProfile(float cadence, ShotProfile basic, ShotProfile ex)
        {
            Cadence = cadence;
            Basic = basic;
            EX = ex;
        }
    }

    internal static class WeaponProfiles
    {
        internal const float ProjectileSourcePpu = 1f;
        internal static int ToMilliDamage(float damage) => (int)Math.Round(damage * 1000f);
        // Cuphead 1.3.4 references: parameter JSON, projectile asset map and the AGY handoff.
        internal const float SpreadExRangePixels = 100f;
        internal const float ChaserFlightSeconds = 2.5f;
        internal const float ChaserHomingEaseSeconds = 0.40f;
        internal const float ChaserHomingDegreesPerSecond = 500f;
        internal const float ChaserSpeedVariationPixels = 100f;
        internal const float ChaserOrbitPixels = 100f;
        internal const float ChaserOrbitEnterSeconds = 0.75f;
        internal const float ChaserCadenceSeconds = .15f;
        // The handoff supplies the ramp duration. Keep the effective cadence until its endpoint is verified.
        internal const float ChaserLockedCadenceSeconds = ChaserCadenceSeconds;
        internal const float ChaserLockedAccelerationSeconds = 0.50f;
        internal const int LobberGroundBounces = 2;
        internal const float LobberBounceRatio = 1.3f;
        internal const float LobberGravity = 3600f;
        internal const float LobberExGravity = 2750f;
        internal const float LobberExFuseSeconds = 2f;
        internal const float RoundaboutReturnMultiplier = 1.6f;
        internal const int RoundaboutExPulseDamage = 5;
        internal const int RoundaboutExMaxDamage = 35;
        internal const float RoundaboutExFreezeSeconds = .10f;
        internal const float RoundaboutExPulseSeconds = 0.20f;
        internal const float RoundaboutExForwardPixels = 400f;
        internal const float RoundaboutExLateralPixels = 110f;
        internal const float RoundaboutReturnOriginalDamage = 12.75f;
        internal const int PeashooterExMaxDamage = 25;
        internal const float PeashooterExPulseDistancePixels = 80f;
        internal const int PeashooterExPulseLimit = 3;
        internal const float PeashooterExFreezeSeconds = .05f;
        internal const float ChargeFullSeconds = 1f;
        internal const float CrackshotSplitPixels = 290f;
        internal const float CrackshotCometSpeed = 2500f;
        internal const float CrackshotCometOriginalDamage = 6.70f;
        internal const float CrackshotCometMaxAngle = 170f;
        internal const float TurretLaunchPixels = 100f;
        internal const float TurretDeploySeconds = .5f;
        internal const float TurretSecondParrySeconds = .15f;
        internal const int TurretShots = 5;
        internal const int TurretBodyDamage = 12;
        internal const int TurretParryDamage = 14;
        internal const float TurretProjectileSpeed = 2000f;
        internal const float TurretHoverWidthPixels = 37f;
        internal const float TurretHoverHeightPixels = 35f;
        internal const float TurretHoverSpeed = 0.9f;
        internal const float ChargeExRadiusPixels = 119.67706f;
        internal const float ChargeExColliderOffsetPixels = -14.04756f;
        internal const float ChargeExOffsetPixels = 125f;
        internal const float ConvergeFanDegrees = 25f;
        internal const float ConvergeLockedFanDegrees = 4f;
        internal const float ConvergeClosingSeconds = 1.1f;
        internal const float ConvergeOpeningSeconds = 1.8f;
        internal const float ConvergeExLengthPixels = 2000f;
        internal const float ConvergeExOffsetPixels = 100f;
        internal const float ConvergeExCenterPixels = 925f;
        internal const float ConvergeExHeightPixels = 80f;
        internal const float ConvergeExDuration = 0.30f;
        internal const int CyclonePulseDamage = 8;
        internal const int CycloneMaxDamage = 37;
        internal const float CyclonePulseSeconds = 0.30f;
        internal const float CycloneEaseSeconds = 1.8f;
        internal const float CycloneFreezeSeconds = .1f;
        internal const float CycloneAngularStart = 375f, CycloneAngularEnd = 185f;
        internal const float CycloneRadialStart = 195f, CycloneRadialEnd = 365f;
        internal const float TwistVerticalSpeedPixels = 3240f;

        // Hallownest calibration and defaults retained where original evidence is incomplete.
        internal const float SpreadConeDegrees = 60f;
        internal const float ChaserTurnRate = 8f;
        internal const float ChaserJitterDegrees = 5f;
        internal const int RoundaboutReturnHostDamage = 8;
        internal const float TurretCadenceSeconds = .28f;
        internal const float HomingScanRadius = 9f;
        internal const float LobberBounceLossPixels = 800f;
        internal const int CrackshotCometHostDamage = 3;
        internal const float LobberExplosionPixels = 140f;
        internal static readonly ShotProfile ChargeFull = new ShotProfile(46f, 28, 1300f, 30f);

        private static readonly float[] RoundaboutTurn = { 550f, 450f, 520f, 480f };
        private static readonly float[] RoundaboutLateral = { 100f, 50f, 80f, 70f };
        private static readonly float[] TwistUpHorizontal = { 630f, 819f, 945f };
        private static readonly float[] TwistUpRamp = { 1.08f, .81f, .945f };

        private static readonly WeaponProfile[] Profiles =
        {
            new WeaponProfile(.11f, new ShotProfile(4f, 4, 2250f, 30f), new ShotProfile(8.334f, PeashooterExMaxDamage, 1500f, 30f)),
            new WeaponProfile(.13f, new ShotProfile(1.24f, 2, 2250f, 375f, count: 5, pixels: true), new ShotProfile(4.3f, 4, 500f, SpreadExRangePixels, count: 8, pixels: true)),
            new WeaponProfile(ChaserCadenceSeconds, new ShotProfile(2.85f, 3, 1000f, 1000f * ChaserFlightSeconds, pixels: true), new ShotProfile(7f, 7, 1500f, 25f, count: 4)),
            new WeaponProfile(.25f, new ShotProfile(8.5f, 5, 1400f, 30f), new ShotProfile(RoundaboutExPulseDamage, RoundaboutExPulseDamage, 1000f, 30f)),
            new WeaponProfile(.33f, new ShotProfile(11.6f, 7, 1200f, 30f), new ShotProfile(28f, 28, 1600f, 0f)),
            new WeaponProfile(.25f, new ShotProfile(6f, 4, 1050f, 30f), new ShotProfile(26f, 26, 0f, ChargeExRadiusPixels, pixels: true)),
            new WeaponProfile(.32f, new ShotProfile(10.56f, 5, 1050f, 30f), new ShotProfile(TurretBodyDamage, TurretBodyDamage, TurretLaunchPixels / TurretDeploySeconds, 25f)),
            new WeaponProfile(.22f, new ShotProfile(2.67f, 2, 1800f, 2000f, count: 3, pixels: true), new ShotProfile(21f, 21, 0f, ConvergeExLengthPixels, pixels: true)),
            new WeaponProfile(.20f, new ShotProfile(2.33f, 2, 0f, 30f, count: 3), new ShotProfile(CyclonePulseDamage, CyclonePulseDamage, CycloneRadialStart, 25f))
        };

        internal static WeaponProfile At(int weapon) => Profiles[weapon];

        internal static int ChargeDamage(ShotProfile shot, bool original) =>
            original ? (int)shot.OriginalDamage : shot.HostDamage;
        internal static float RoundaboutTurnPixels(int shot) => RoundaboutTurn[shot & 3];
        internal static float RoundaboutLateralPixels(int shot) => RoundaboutLateral[shot & 3];
        internal static float SpreadSpeedRatio(int lane)
        {
            int outer = Math.Abs(lane - 2);
            return outer == 0 ? 1f : outer == 1 ? .5f : .75f;
        }
        internal static float TwistSpeed(int lane) => TwistUpHorizontal[lane];
        internal static float TwistRamp(int lane) => TwistUpRamp[lane];

        internal static float NextShot(float now, float scheduled, float cadence, float frame, bool continuous)
        {
            // Keep small frame quantization errors out of a held burst. Never bank a missed shot.
            float lag = now - scheduled;
            return (continuous && scheduled > 0f && lag >= 0f && lag <= Math.Min(frame, cadence) ? scheduled : now) + cadence;
        }
    }
}
