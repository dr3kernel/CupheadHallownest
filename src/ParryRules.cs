namespace CupheadHallownest
{
    internal enum ParryOutcome { Pending, Hit, Miss }

    internal struct ParryAttempt
    {
        private float until;
        internal bool Active { get; private set; }

        internal void Open(float now)
        {
            until = now + ParryRules.WindowSeconds;
            Active = true;
        }

        internal void Cancel() { Active = false; }

        internal ParryOutcome Poll(float now, bool contact)
        {
            if (!Active) return ParryOutcome.Pending;
            if (now > until)
            {
                Cancel();
                return ParryOutcome.Miss;
            }
            if (!contact) return ParryOutcome.Pending;
            Cancel();
            return ParryOutcome.Hit;
        }
    }

    internal static class ParryRules
    {
        internal const float WindowSeconds = 0.20f;
        internal const float CooldownSeconds = 0.30f;
        internal const int MeterPerContact = 20;

        internal static float BounceVelocity(float scale) => 1620f * scale;

        internal static bool ShouldStart(bool pressed, bool sugar, bool target, bool nativeJump, bool doubleJump)
        {
            if (nativeJump) return false;
            return pressed ? !doubleJump || target : sugar && target;
        }

        internal static string AirPose(bool cinematic, bool parry, bool crystal, bool dash, bool grounded,
                                      bool wallSlide, bool falling)
        {
            if (parry && !grounded) return "parry";
            if (crystal) return "dash_air";
            if (dash) return grounded ? "dash_ground" : "dash_air";
            if (wallSlide || (!grounded && (falling || cinematic))) return "jump_descend";
            return null;
        }
    }
}
