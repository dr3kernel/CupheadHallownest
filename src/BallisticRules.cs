using System;

namespace CupheadHallownest
{
    internal static class BallisticRules
    {
        internal static float PeashooterCadence => WeaponProfiles.At(0).Cadence;
        internal const float PeashooterRadius = WeaponProfiles.PeashooterRadius;
        internal static float PeashooterRange => WeaponProfiles.At(0).Basic.Range(1f);
        internal static int PeashooterDamage => WeaponProfiles.At(0).Basic.HostDamage;
        internal const float RoundaboutReturnMultiplier = WeaponProfiles.RoundaboutReturnMultiplier;
        internal const float CrackshotSplitPixels = WeaponProfiles.CrackshotSplitPixels;
        internal const float CrackshotCometPixelsPerSecond = WeaponProfiles.CrackshotCometSpeed;
        internal const int CrackshotCometDamage = WeaponProfiles.CrackshotCometHostDamage;

        internal static float PeashooterExSpeedPixels => WeaponProfiles.At(0).EX.SpeedPixels;
        internal const float PeashooterExPulseDistancePixels = WeaponProfiles.PeashooterExPulseDistancePixels;
        internal const int PeashooterExMaxDamage = WeaponProfiles.PeashooterExMaxDamage;
        internal static float SpreadCadence => WeaponProfiles.At(1).Cadence;
        internal static float SpreadExSpeedPixels => WeaponProfiles.At(1).EX.SpeedPixels;
        internal static float ChaserExSpeedPixels => WeaponProfiles.At(2).EX.SpeedPixels;
        internal const float ChaserExOrbitPixels = WeaponProfiles.ChaserOrbitPixels;
        internal const float ChaserExOrbitEnterSeconds = WeaponProfiles.ChaserOrbitEnterSeconds;
        internal const float ChargeExRadiusPixels = WeaponProfiles.ChargeExRadiusPixels;
        internal const float ChargeExExtent = WeaponProfiles.ChargeExExtent;
        internal static float CrackshotCadence => WeaponProfiles.At(6).Cadence;
        internal const float TurretCadenceSeconds = WeaponProfiles.TurretCadenceSeconds;
        internal const int TurretShots = WeaponProfiles.TurretShots;
        internal const int TurretParryDamage = WeaponProfiles.TurretParryDamage;
        internal const float TurretProjectileSpeedPixels = WeaponProfiles.TurretProjectileSpeed;
        internal const float ConvergeExHeightPixels = WeaponProfiles.ConvergeExHeightPixels;
        internal const float ConvergeExDuration = WeaponProfiles.ConvergeExDuration;
        internal static int ConvergeExDamage => WeaponProfiles.At(7).EX.HostDamage;
        internal const float BeamDuration = 1.25f;
        internal const float BeamInterval = 0.25f;
        internal const int BeamPulseCount = 5;
        internal const float InvincibilityDuration = 4.85f;
        internal const float InvincibilityFxDuration = 4.55f;
        internal const float GhostInterval = 0.22f;

        internal static float OrbitAngle(float initialAngle, float age, float speed, float range) =>
            initialAngle + age * speed / range * (float)(2 * Math.PI);

        internal static float OrbitDistance(float minimumDistance, float scale, float age)
        {
            // Ease from the host collider's clearance to the scaled orbit radius.
            float progress = Math.Max(0f, Math.Min(1f, age / ChaserExOrbitEnterSeconds));
            return minimumDistance + Math.Max(0f, ChaserExOrbitPixels * scale - minimumDistance) * progress;
        }

        internal static float MeterForWeaponDamage(int before, int after) =>
            Math.Max(0, before - Math.Max(0, after)) * (0.0625f * 2f);

        internal static float GhostSpeed(float age, float scale) =>
            (700f + (1250f - 700f) * Math.Max(0f, Math.Min(1f, age))) * scale;

        internal static int DiscountWeaponDamage(int damage, int percent, int carry, out int remainder)
        {
            int scaled = damage * percent + carry;
            remainder = scaled % 100;
            return Math.Max(1, scaled / 100);
        }

        internal static int GhostPulseDamage(int index) => 5 + (index + 1) / 10 - index / 10;
        internal static int TurretShotDamage(int index) => index % 2 == 0 ? 4 : 3;
        internal static int BeamPulseDamage(int index) => index % 2 == 0 ? 15 : 14;

        internal static bool SuperPulseDue(bool executing, int pulses, int limit, float elapsed, float interval) =>
            executing && pulses < limit && elapsed >= pulses * interval;

        internal static bool LobberFuseElapsed(bool ex, string weapon, float age) =>
            ex && weapon == "Lobber" && age >= WeaponProfiles.LobberExFuseSeconds;

        internal static float LobberAcceleration(float scale, bool ex = false) =>
            -(ex ? WeaponProfiles.LobberExGravity : WeaponProfiles.LobberGravity) * scale;

        // Twist-Up has no recovered acceleration in the supplied evidence.
        internal static float TwistUpAcceleration(float scale, float ramp) => 28f * 50f * scale * (ramp > 0f ? ramp : 1f);

        internal static float Displacement(float velocity, float acceleration, float dt) =>
            (velocity + 0.5f * acceleration * dt) * dt;

        internal static float SliceAtApex(float velocityY, float acceleration, float dt)
        {
            if (velocityY * acceleration >= 0f) return dt;
            float apex = -velocityY / acceleration;
            return apex > .000001f && apex < dt ? apex : dt;
        }

        internal static float SweepContactTime(float initialSpeed, float acceleration, float distance, float dt)
        {
            if (distance <= 0f) return 0f;
            float discriminant = initialSpeed * initialSpeed + 2f * acceleration * distance;
            if (discriminant < 0f) return dt;
            float denominator = initialSpeed + (float)Math.Sqrt(discriminant);
            return denominator > 0f ? Math.Min(dt, 2f * distance / denominator) : dt;
        }

        internal static float HomingStep(float age, float dt, float turnRate, float easeSeconds)
        {
            if (easeSeconds <= 0f || age >= easeSeconds) return dt * turnRate;
            float end = age + dt;
            float easeEnd = Math.Min(easeSeconds, end);
            float easeArea = (easeEnd - age) * (age + easeEnd) / (2f * easeSeconds);
            return turnRate * (easeArea + end - easeEnd);
        }

        internal static float TimeToStage(float speed, float travelled, float threshold, float dt) =>
            speed > 0f ? Math.Min(dt, Math.Max(0f, threshold - travelled) / speed) : dt;

        internal static bool IsLowFlatCandidate(float dx, float clearance, float radius) =>
            Math.Abs(dx) <= 0.002f && clearance > 0f && clearance < radius - 0.075f;

        internal static bool IsFlatStartContact(float shotY, float hitDistance, float surfaceDx, float surfaceDy, float radius) =>
            Math.Abs(shotY) < 0.025f && hitDistance <= 0.005f && Math.Abs(surfaceDx) <= 0.002f &&
            surfaceDy > 0f && surfaceDy >= radius - 0.075f && surfaceDy <= radius + 0.005f;

    }

    // Distance-based recurring hits apply only to enemy bodies. Keep data with the pooled projectile.
    internal sealed class PeashooterExPulses
    {
        private struct Contact
        {
            internal int Id;
            internal int Pulses;
            internal float NextDistance;
        }

        private readonly Contact[] contacts = new Contact[WeaponProfiles.PeashooterExTargetLimit];
        private int count;

        internal void Clear() { count = 0; }

        internal bool TryTake(int id, float distance, float minimumSpacing, out int damage, out bool first)
        {
            damage = 0;
            first = false;
            for (int i = 0; i < count; i++)
            {
                if (contacts[i].Id != id) continue;
                int pulses = contacts[i].Pulses;
                if (pulses >= 3 || distance < contacts[i].NextDistance) return false;
                damage = pulses == 2 ? BallisticRules.PeashooterExMaxDamage - 16 : 8;
                contacts[i].Pulses++;
                contacts[i].NextDistance = distance + minimumSpacing;
                return true;
            }

            if (count == contacts.Length) return false;
            contacts[count++] = new Contact { Id = id, Pulses = 1, NextDistance = distance + minimumSpacing };
            damage = 8;
            first = true;
            return true;
        }
    }


    // Timed EX damage budget shared by Cyclone and Jumbo Rebound. Keep the
    // existing name and method signature used by the native combat adapter.
    internal sealed class CycloneHits
    {
        private struct Target
        {
            internal int Id;
            internal int Damage;
            internal float NextHit;
        }

        private Target[] targets = new Target[4];
        private int count;
        private int pulseDamage = WeaponProfiles.CyclonePulseDamage;
        private int maxDamage = WeaponProfiles.CycloneMaxDamage;
        private float interval = WeaponProfiles.CyclonePulseSeconds;

        internal void Clear() { count = 0; }

        internal void Reset(bool roundabout)
        {
            Clear();
            pulseDamage = roundabout ? WeaponProfiles.RoundaboutExPulseDamage : WeaponProfiles.CyclonePulseDamage;
            maxDamage = roundabout ? WeaponProfiles.RoundaboutExMaxDamage : WeaponProfiles.CycloneMaxDamage;
            interval = roundabout ? WeaponProfiles.RoundaboutExPulseSeconds : WeaponProfiles.CyclonePulseSeconds;
        }

        internal bool TryTake(int id, float time, out int damage)
        {
            for (int i = 0; i < count; i++)
            {
                if (targets[i].Id != id) continue;
                if (time < targets[i].NextHit || targets[i].Damage >= maxDamage)
                {
                    damage = 0;
                    return false;
                }
                damage = Math.Min(pulseDamage, maxDamage - targets[i].Damage);
                targets[i].Damage += damage;
                targets[i].NextHit = time + interval;
                return true;
            }

            if (count == targets.Length) Array.Resize(ref targets, targets.Length * 2);
            damage = Math.Min(pulseDamage, maxDamage);
            targets[count++] = new Target { Id = id, Damage = damage, NextHit = time + interval };
            return true;
        }
    }

}
