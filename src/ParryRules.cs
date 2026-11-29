using System;

namespace CupheadHallownest
{
    internal enum ParryOutcome { Pending, Hit, Miss }

    [Flags]
    internal enum ParryInput { None = 0, Jump = 1, Shoot = 2, Dash = 4 }

    internal struct ParryAttempt
    {
        private float until;
        internal bool Active { get; private set; }
        internal bool Locked { get; private set; }
        internal bool SugarArmed { get; private set; }
        private bool sugarSpent;

        internal bool Open(float now, bool sugarEquipped = false)
        {
            if (Active || SugarArmed || Locked) return false;
            until = sugarEquipped ? float.PositiveInfinity : now + ParryRules.WindowSeconds;
            Active = true;
            return true;
        }

        internal bool ObserveSugarBoundary(bool equipped, bool leftGround, bool endedDash)
        {
            if (!equipped)
            {
                if (SugarArmed || (Active && float.IsPositiveInfinity(until))) Interrupt();
                return false;
            }
            // ForceParry runs at takeoff and dash completion. A miss locks the
            // manual input, but only a successful Parry sets hardExitParry.
            if (sugarSpent || !(leftGround || endedDash)) return false;
            Active = false;
            SugarArmed = true;
            return true;
        }

        internal void Reset() { this = default; }
        internal void Interrupt()
        {
            if (!Active && !SugarArmed) return;
            Active = SugarArmed = false;
            Locked = true;
        }

        internal ParryOutcome Poll(float now, bool contact, bool sugarEquipped = false, bool progressionPogo = false)
        {
            if (Active && now >= until)
            {
                Active = SugarArmed = false;
                Locked = true;
                return ParryOutcome.Miss;
            }
            if ((!Active && !SugarArmed) || !contact) return ParryOutcome.Pending;
            if (!progressionPogo && (SugarArmed || sugarEquipped)) sugarSpent = true;
            Active = SugarArmed = false;
            Locked = false;
            return ParryOutcome.Hit;
        }
    }

    internal struct ParryHitStop
    {
        private double ends;
        private ParryInput inputs;
        internal bool Active { get; private set; }

        internal void Begin(double now, bool whetstone)
        {
            Active = true;
            ends = now + (whetstone ? ParryRules.WhetstoneHitStopSeconds : ParryRules.HitStopSeconds);
            inputs = ParryInput.None;
        }

        internal void Capture(double now, ParryInput pressed)
        {
            if (Active && now < ends && ends - now <= ParryRules.InputBufferSeconds)
                inputs |= pressed;
        }

        internal bool TryFinish(double now, out ParryInput commands)
        {
            commands = ParryInput.None;
            if (!Active || now < ends) return false;
            commands = inputs;
            Cancel();
            return true;
        }

        internal void Cancel() { this = default; }
    }

    internal struct ParryTimeScope
    {
        private float previous;
        internal bool Active { get; private set; }

        internal void Acquire(float timeFactor)
        {
            previous = timeFactor;
            Active = true;
        }

        internal bool TryRelease(float currentFactor, out float restoredFactor)
        {
            restoredFactor = previous;
            bool restore = Active && currentFactor == 0f;
            Active = false;
            return restore;
        }
    }

    internal struct WhetstoneUse
    {
        private bool used;

        internal bool CanStrike(bool equipped, bool enemy) => equipped && enemy && !used;
        internal void SpendOnParry() { used = true; }

        internal void Reset() { used = false; }
    }

    internal struct HeartRingParries
    {
        internal int Count { get; private set; }
        internal int BonusHealth => Count >= 6 ? 3 : Count >= 3 ? 2 : Count > 0 ? 1 : 0;

        internal ParryReward Decide(bool equipped, float multiplier = 1f)
        {
            if (!equipped || Count >= 6) return new ParryReward(false, ParryRules.MeterPerContact * multiplier);
            Count++;
            return new ParryReward(ParryRules.HeartRingHeals(Count), 0);
        }

        internal void Reset() { Count = 0; }
    }

    internal readonly struct ParryReward
    {
        internal readonly bool Heal;
        internal bool SuppressNormalSpark => Heal;
        internal readonly float Meter;

        internal ParryReward(bool heal, float meter)
        {
            Heal = heal;
            Meter = meter;
        }
    }

    internal static class ParryRules
    {
        internal const float WindowSeconds = 0.20f;
        internal const double HitStopSeconds = 0.185;
        internal const double WhetstoneHitStopSeconds = 0.13875;
        internal const double InputBufferSeconds = 0.134;
        internal const int MeterPerContact = SuperMeter.CardCost;

        internal static bool HeartRingHeals(int acceptedHits) => acceptedHits == 1 || acceptedHits == 3 || acceptedHits == 6;

        internal static float BounceVelocity(float scale) => CupheadMotor.ParrySpeed(scale);

        internal static bool ShouldStart(bool pressed, bool target, bool nativeJump, bool doubleJump) =>
            pressed && !nativeJump && (!doubleJump || target);

        internal static string AirPose(bool cinematic, bool parry, bool crystal, bool dash, bool grounded,
                                      bool wallSlide, bool falling)
        {
            if (parry && !grounded) return "parry";
            if (crystal) return "dash_air";
            if (dash) return grounded ? "dash_ground" : "dash_air";
            if (!grounded && wallSlide) return "jump";
            if (!grounded && (falling || cinematic)) return "jump_descend";
            return null;
        }
    }
}
