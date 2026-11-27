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

        internal static bool LobberFuseElapsed(bool ex, string weapon, float timeOnGround) =>
            ex && weapon == "Lobber" && timeOnGround >= WeaponProfiles.LobberExFuseSeconds;

        internal static float ReboundOutDistance(float time, float duration, float length) =>
            length * (float)Math.Sin(Math.Min(1f, time / duration) * Math.PI / 2d);

        internal static float ReboundReturnDistance(float time, float duration, float speed)
        {
            float phase = Math.Min(1f, time / duration);
            float easeArea = duration * (phase - 2f / (float)Math.PI * (float)Math.Sin(phase * Math.PI / 2d));
            return speed * (easeArea + Math.Max(0f, time - duration));
        }

        internal static float LobberAcceleration(float scale, bool ex = false) =>
            -(ex ? WeaponProfiles.LobberExGravity : WeaponProfiles.LobberGravity) * scale;

        internal static float TwistUpAcceleration(float scale, float ramp) =>
            ramp > 0f ? WeaponProfiles.TwistVerticalSpeedPixels * scale / ramp : 0f;

        internal static float LinearRateIntegral(float start, float end, float duration, float time)
        {
            float phase = Math.Min(duration, time);
            return start * phase + (end - start) * phase * phase / (2f * duration) +
                   end * Math.Max(0f, time - duration);
        }

        internal static float NarrowConverge(float current, bool locked, float dt)
        {
            const float delta = WeaponProfiles.ConvergeFanDegrees - WeaponProfiles.ConvergeLockedFanDegrees;
            return locked ? Math.Max(WeaponProfiles.ConvergeLockedFanDegrees,
                                           current - delta * dt / WeaponProfiles.ConvergeClosingSeconds)
                          : Math.Min(WeaponProfiles.ConvergeFanDegrees,
                                           current + delta * dt / WeaponProfiles.ConvergeOpeningSeconds);
        }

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

        internal static float ChaserLockRatio(float currentRatio, bool locked, float dt, float accelerationTime = WeaponProfiles.ChaserLockedAccelerationSeconds)
        {
            if (!locked) return 0f;
            return accelerationTime > 0f ? Math.Min(1f, currentRatio + dt / accelerationTime) : 1f;
        }

        internal static float ChaserCadence(float lockRatio, float minCadence = WeaponProfiles.ChaserLockedCadenceSeconds, float maxCadence = WeaponProfiles.ChaserCadenceSeconds)
        {
            float t = 1f - Math.Max(0f, Math.Min(1f, lockRatio));
            return minCadence + (maxCadence - minCadence) * t;
        }

        internal static float TurretHoverOffsetX(float lifetime, float facingX, float motionScale)
        {
            float num = lifetime * WeaponProfiles.TurretHoverSpeed;
            float sign = facingX >= 0f ? 1f : -1f;
            return (float)Math.Cos(num + Math.PI * 0.5) * WeaponProfiles.TurretHoverWidthPixels * (-sign) * motionScale;
        }

        internal static float TurretHoverOffsetY(float lifetime, float motionScale)
        {
            float num = lifetime * WeaponProfiles.TurretHoverSpeed;
            return (float)Math.Sin(num * 2.0) * WeaponProfiles.TurretHoverHeightPixels * motionScale;
        }
    }

    // Distance-based recurring hits apply only to enemy bodies. Keep data with the pooled projectile.
    internal sealed class PeashooterExPulses
    {
        private struct Contact
        {
            internal int Id;
            internal float NextDistance;
        }

        private readonly Contact[] contacts = new Contact[WeaponProfiles.PeashooterExPulseLimit];
        private int count, spent;
        private int pending = -1;
        private int pendingDamage;
        private Contact reserved;
        internal int Remaining => BallisticRules.PeashooterExMaxDamage - spent;

        internal void Clear()
        {
            count = spent = 0;
            pending = -1;
        }

        internal bool TryReserve(int id, float distance, float minimumSpacing, out int damage, out bool first)
        {
            damage = 0;
            first = false;
            if (pending >= 0 || Remaining == 0) return false;
            int index = 0;
            while (index < count && contacts[index].Id != id) index++;
            if (index == contacts.Length) return false;

            var entry = index == count ? new Contact { Id = id } : contacts[index];
            first = index == count;
            if (!first && distance < entry.NextDistance) return false;
            // Preserve the three original pulses and total through the integer native API.
            damage = pendingDamage = spent == 16 ? Remaining : 8;
            entry.NextDistance = distance + minimumSpacing;
            pending = index;
            reserved = entry;
            return true;
        }

        internal void Complete(bool accepted)
        {
            if (pending < 0) return;
            if (accepted)
            {
                spent += pendingDamage;
                contacts[pending] = reserved;
                if (pending == count) count++;
            }
            pending = -1;
        }
    }

    // One purgeable ledger per pooled Cyclone projectile. Targets have cadence,
    // while the 37 total damage budget belongs globally to the projectile.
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
        private int pending = -1;
        private Target reserved;
        private int pendingDamage;
        internal int AcceptedDamage { get; private set; }
        internal int Remaining => WeaponProfiles.CycloneMaxDamage - AcceptedDamage;

        internal void Clear()
        {
            count = AcceptedDamage = 0;
            pending = -1;
        }

        internal bool TryReserve(int id, float time, out int damage)
        {
            damage = 0;
            if (pending >= 0 || AcceptedDamage >= WeaponProfiles.CycloneMaxDamage) return false;
            int index = 0;
            while (index < count && targets[index].Id != id) index++;

            var entry = index == count ? new Target { Id = id } : targets[index];
            if (time < entry.NextHit) return false;
            int remainingBudget = WeaponProfiles.CycloneMaxDamage - AcceptedDamage;
            damage = Math.Min(WeaponProfiles.CyclonePulseDamage, remainingBudget);
            if (damage <= 0) return false;
            pendingDamage = damage;
            entry.Damage += damage;
            entry.NextHit = time + WeaponProfiles.CyclonePulseSeconds;
            pending = index;
            reserved = entry;
            return true;
        }

        internal void Complete(bool accepted)
        {
            if (pending < 0) return;
            if (accepted)
            {
                if (count == targets.Length && pending == count) Array.Resize(ref targets, targets.Length * 2);
                AcceptedDamage += pendingDamage;
                targets[pending] = reserved;
                if (pending == count) count++;
            }
            pending = -1;
        }
    }

    // One purgeable ledger per pooled Jumbo Rebound. Each target has a cadence,
    // while the total budget belongs to the projectile.
    internal sealed class RoundaboutExHits
    {
        private struct Target
        {
            internal int Id;
            internal float NextHit;
        }

        private readonly Target[] targets = new Target[WeaponProfiles.RoundaboutExMaxDamage / WeaponProfiles.RoundaboutExPulseDamage];
        private int count;
        private int pendingIndex;
        private float pendingTime;
        private int pendingDamage;
        internal int Remaining { get; private set; }

        internal void Clear()
        {
            count = pendingDamage = 0;
            Remaining = WeaponProfiles.RoundaboutExMaxDamage;
        }

        internal bool TryReserve(int id, float time, out int damage)
        {
            damage = 0;
            if (pendingDamage != 0 || Remaining == 0) return false;
            int index = 0;
            while (index < count && targets[index].Id != id) index++;
            if (index < count && time < targets[index].NextHit) return false;
            if (index == count)
            {
                if (index == targets.Length) return false;
                targets[index] = new Target { Id = id };
            }
            pendingIndex = index;
            pendingTime = time;
            pendingDamage = damage = Math.Min(Remaining, WeaponProfiles.RoundaboutExPulseDamage);
            return true;
        }

        internal void Complete(bool accepted)
        {
            if (pendingDamage == 0) return;
            if (accepted)
            {
                if (pendingIndex == count) count++;
                targets[pendingIndex].NextHit = pendingTime + WeaponProfiles.RoundaboutExPulseSeconds;
                Remaining -= pendingDamage;
            }
            pendingDamage = 0;
        }
    }

}
