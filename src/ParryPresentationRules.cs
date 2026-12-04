using System;
using System.Globalization;

namespace CupheadHallownest
{
    internal enum ParryGeometryProfile { OriginWithProgression, Compatibility, Original }
    internal enum ParryTargetKind { None, Marked, MarkedProjectile, Turret, Whetstone, NativeHealth, NativeShroom, NativeHazard, OffensiveRoll }
    internal enum ParryAuraVariant { Disabled, A, B, Composite }

    internal static class ParryGeometry
    {
        internal const float RadiusPixels = 70f;
        internal const float CenterPixels = 50f;

        internal static bool UsesVisualSpace(ParryGeometryProfile profile, ParryTargetKind target)
        {
            return target != ParryTargetKind.OffensiveRoll &&
                (profile == ParryGeometryProfile.Original || !IsProgressionPogo(target));
        }

        internal static bool IsProgressionPogo(ParryTargetKind target) =>
            target == ParryTargetKind.NativeHealth || target == ParryTargetKind.NativeHazard ||
            target == ParryTargetKind.NativeShroom;

        internal const int OffensiveRollDamage = 8;
        internal const float OffensiveRollRadius = 1.60f;

        internal static ParryTargetKind WithOffensiveRoll(ParryTargetKind kind, bool manual, bool eligible)
        {
            return manual && eligible && (kind == ParryTargetKind.None || kind == ParryTargetKind.NativeHealth)
                ? ParryTargetKind.OffensiveRoll : kind;
        }

        internal static int ContactPriority(ParryTargetKind kind, bool hostileRoll = false) =>
            IsProgressionPogo(kind) ? 0 :
            kind == ParryTargetKind.OffensiveRoll ? (hostileRoll ? 2 : 1) : 3;

        internal static float RewardMultiplier(ParryTargetKind target) =>
            target == ParryTargetKind.MarkedProjectile ? 1f : target == ParryTargetKind.Turret ? .1f : 0f;

        internal static ParryTargetKind Classify(bool marked, bool projectile, bool mushroom, bool spike, bool enemy,
                                                  bool invincible, bool axeEligible, bool downwardPogo)
        {
            if (marked && !invincible) return projectile ? ParryTargetKind.MarkedProjectile : ParryTargetKind.Marked;
            if (enemy && axeEligible) return ParryTargetKind.Whetstone;
            if (!downwardPogo) return ParryTargetKind.None;
            if (mushroom) return ParryTargetKind.NativeShroom;
            if (spike) return ParryTargetKind.NativeHazard;
            return enemy ? ParryTargetKind.NativeHealth : ParryTargetKind.None;
        }

        internal static float Radius(float worldUnitsPerPixel) => RadiusPixels * worldUnitsPerPixel;
        internal static float CenterHeight(float worldUnitsPerPixel) => CenterPixels * worldUnitsPerPixel;
        internal static float LegacyRadius(float configured) =>
            float.IsNaN(configured) ? 1.60f : Math.Max(0.05f, Math.Min(5f, configured));
    }

    internal static class ParryArt
    {
        internal const int FramesPerSecond = 24;
        internal const int PoseFrames = 8;
        internal const int ActionFramesPerSecond = 30;
        internal const int SlapFrames = 9;
        internal const int AxeFrames = 5;
        internal const int AuraFrames = 2;
        internal const string PosePrefix = "cuphead_parry_";
        internal const string WhetstonePosePrefix = "ch_charm_parry_attack_";
        internal const string PinkPrefix = "cuphead_parry_pink_";
        internal const string SlapPrefix = "cuphead_slap_spark_";
        internal const string AxePrefix = "ch_charm_parry_attack_spark_";
        internal const string AuraA = "Cuphead-ParryEffectA_";
        internal const string AuraB = "Cuphead-ParryEffectB_";

        internal static string FrameName(string prefix, int index) =>
            prefix + (index + 1).ToString("0000", CultureInfo.InvariantCulture);

        internal static float Duration(int frames) => frames / (float)FramesPerSecond;
        internal static float ActionDuration(int frames) => frames / (float)ActionFramesPerSecond;

        internal static bool CanComposeAura(ParryAuraVariant variant, int layerAFrames, int layerBFrames, int slots) =>
            variant != ParryAuraVariant.Disabled && layerAFrames == AuraFrames && layerBFrames == AuraFrames && slots >= 2;

        internal static bool CompatiblePair(float baseWidth, float baseHeight, float basePivotX, float basePivotY,
                                            float basePpu, float pinkWidth, float pinkHeight, float pinkPivotX,
                                            float pinkPivotY, float pinkPpu)
        {
            // Packed variants must describe the same source canvas. Allow small import rounding only.
            return Math.Abs(baseWidth - pinkWidth) <= 0.5f && Math.Abs(baseHeight - pinkHeight) <= 0.5f &&
                   Math.Abs(basePivotX - pinkPivotX) <= 0.5f && Math.Abs(basePivotY - pinkPivotY) <= 0.5f &&
                   basePpu > 0f && pinkPpu > 0f && Math.Abs(basePpu - pinkPpu) < 0.0001f;
        }

        internal static bool CompatibleImportedPair(float baseWidth, float baseHeight, float basePivotX, float basePivotY,
                                                    float basePpu, float pinkWidth, float pinkHeight, float pinkPivotX,
                                                    float pinkPivotY, float pinkPpu)
        {
            // Standalone PNG imports have independent crop sizes and retain the normalized sprite pivots.
            return baseWidth > 0f && baseHeight > 0f && pinkWidth > 0f && pinkHeight > 0f &&
                   Math.Abs(basePivotX / baseWidth - pinkPivotX / pinkWidth) < 0.0001f &&
                   Math.Abs(basePivotY / baseHeight - pinkPivotY / pinkHeight) < 0.0001f &&
                   basePpu > 0f && pinkPpu > 0f && Math.Abs(basePpu - pinkPpu) < 0.0001f;
        }

        internal static bool RendererFlipX(bool facingRight, bool parentMirrored) => facingRight == parentMirrored;
    }

    internal sealed class ParryFrameLatch
    {
        internal int FrozenIndex { get; private set; } = -1;
        internal bool Frozen => FrozenIndex >= 0;
        internal bool FacingRight { get; private set; }

        internal void Hold(int index, bool facingRight)
        {
            if (Frozen) return;
            FrozenIndex = index;
            FacingRight = facingRight;
        }

        internal T Select<T>(T normal, T[] pink, T[] parry) where T : class =>
            Frozen ? pink[FrozenIndex] ?? parry[FrozenIndex] : normal;

        internal void Release() { FrozenIndex = -1; }
    }
}
