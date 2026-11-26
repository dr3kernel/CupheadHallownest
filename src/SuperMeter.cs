using System;

namespace CupheadHallownest
{
    internal sealed class SuperMeter
    {
        internal const int CardCount = 5;
        internal const int CardCost = 20;
        internal const int Capacity = CardCount * CardCost;
        private const int InitialMeter = 2 * CardCost;

        private object profile;
        internal float Value { get; private set; }
        internal int Cards => (int)(Value / CardCost);
        internal bool IsBound => profile != null;

        internal void Bind(object currentProfile)
        {
            if (currentProfile == null || ReferenceEquals(currentProfile, profile)) return;
            profile = currentProfile;
            Value = InitialMeter;
        }

        internal void Clear()
        {
            profile = null;
            Value = 0f;
        }

        internal void Set(float value) => Value = float.IsNaN(value) ? 0f : Math.Max(0f, Math.Min(Capacity, value));

        internal void Add(float amount)
        {
            if (!float.IsNaN(amount) && !float.IsInfinity(amount)) Set(Value + amount);
        }

        internal bool Spend(int amount)
        {
            if (amount <= 0 || Value < amount) return false;
            Value -= amount;
            return true;
        }

        internal float CardFill(int index) => index < 0 || index >= CardCount
            ? 0f : Math.Max(0f, Math.Min(1f, (Value - index * CardCost) / CardCost));
    }

    internal static class CharmHealthRules
    {
        internal static int HealthBonus(int requestedBonus, bool nativeBlueConversion, bool shellBinding) =>
            nativeBlueConversion || shellBinding ? 0 : requestedBonus;

        internal static int ClampMasks(int current, int maximum) => Math.Min(current, maximum);

        internal static bool ProtectsContact(bool cupheadProtected, bool environmentalHazard) =>
            cupheadProtected && !environmentalHazard;
    }
}
