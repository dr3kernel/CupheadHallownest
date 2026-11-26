using System;

namespace CupheadHallownest
{
    internal static class BallisticRules
    {
        internal const float PeashooterCadence = 0.11f;
        internal const float PeashooterRadius = 0.35f;
        internal const float PeashooterRange = 30f;
        internal const int PeashooterDamage = 4;
        internal const float RoundaboutReturnMultiplier = 1.6f;
        internal const float CrackshotSplitPixels = 290f;
        internal const float CrackshotCometPixelsPerSecond = 2500f;
        internal const int CrackshotCometDamage = 3;

        internal const float PeashooterExSpeedPixels = 1500f;
        internal const float PeashooterExPulseDistancePixels = 80f;
        internal const int PeashooterExMaxDamage = 25;
        internal const float SpreadCadence = 0.13f;
        internal const float SpreadExSpeedPixels = 500f;
        internal const float ChaserExSpeedPixels = 1500f;
        internal const float ChaserExOrbitPixels = 100f;
        internal const float ChaserExOrbitEnterSeconds = 0.75f;
        internal const float ChargeExRadiusPixels = 300f;
        internal const float ChargeExExtent = 1.40f;
        internal const float CrackshotCadence = 0.32f;
        internal const float TurretCadenceSeconds = 0.28f; // Existing port cadence.
        internal const int TurretShots = 5;
        internal const int TurretParryDamage = 14;
        internal const float TurretProjectileSpeedPixels = 2000f;
        internal const float ConvergeExHeightPixels = 86.5f;
        internal const float ConvergeExDuration = 0.30f;
        internal const int ConvergeExDamage = 21;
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

        private const float LobberExFuseSeconds = 2f;
        internal static bool LobberFuseElapsed(bool ex, string weapon, float age) =>
            ex && weapon == "Lobber" && age >= LobberExFuseSeconds;

        internal static float LobberAcceleration(float scale, bool ex = false) =>
            -(ex ? 2750f : 3600f) * scale;

        // Twist-Up has no recovered acceleration in the supplied evidence.
        internal static float TwistUpAcceleration(float scale, float ramp) => 28f * 50f * scale * (ramp > 0f ? ramp : 1f);

        internal static float Displacement(float velocity, float acceleration, float dt) =>
            (velocity + 0.5f * acceleration * dt) * dt;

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

        private readonly Contact[] contacts = new Contact[5];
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

        internal void Clear() { count = 0; }

        internal bool TryTake(int id, float time, out int damage)
        {
            for (int i = 0; i < count; i++)
            {
                if (targets[i].Id != id) continue;
                if (time < targets[i].NextHit || targets[i].Damage >= 37)
                {
                    damage = 0;
                    return false;
                }
                damage = Math.Min(8, 37 - targets[i].Damage);
                targets[i].Damage += damage;
                targets[i].NextHit = time + 0.30f;
                return true;
            }

            if (count == targets.Length) Array.Resize(ref targets, targets.Length * 2);
            damage = 8;
            targets[count++] = new Target { Id = id, Damage = damage, NextHit = time + 0.30f };
            return true;
        }
    }

}
