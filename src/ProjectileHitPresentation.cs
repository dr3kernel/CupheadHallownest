using System;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    // Scoped to synchronous contacts from Cuphead. The game's attack types, Soul,
    // native guard checks and damage/phase events stay on their usual paths.
    internal static class ProjectileHitPresentation
    {
        [ThreadStatic] internal static bool Active;
        [ThreadStatic] internal static HealthManager RapidReceiver;
    }

    [HarmonyPatch(typeof(HealthManager), "NonFatalHit")]
    internal static class ProjectileEvasionPatch
    {
        private static readonly AccessTools.FieldRef<HealthManager, float> Evasion =
            AccessTools.FieldRefAccess<HealthManager, float>("evasionByHitRemaining");

        private static void Prefix(HealthManager __instance, out float __state)
        {
            __state = ProjectileHitPresentation.RapidReceiver == __instance ? Evasion(__instance) : float.NaN;
        }

        private static void Postfix(HealthManager __instance, float __state)
        {
            // Preserve a pre-existing cooldown and any immunity installed by the game.
            // Only the standard recoil timer created by this accepted projectile is cleared.
            if (__state <= 0f && Evasion(__instance) == 0.2f) Evasion(__instance) = __state;
        }
    }

    [HarmonyPatch(typeof(HealthManager), "TakeDamage")]
    internal static class ProjectileHealthEffectPatch
    {
        private static readonly AccessTools.FieldRef<HealthManager, GameObject> StrikeNail =
            AccessTools.FieldRefAccess<HealthManager, GameObject>("strikeNailPrefab");

        private static void Prefix(HealthManager __instance, out GameObject __state)
        {
            __state = null;
            if (ProjectileHitPresentation.Active && StrikeNail != null)
            {
                __state = StrikeNail(__instance);
                StrikeNail(__instance) = null;
            }
        }

        private static void Postfix(HealthManager __instance, GameObject __state)
        {
            if (__state != null && StrikeNail != null)
            {
                StrikeNail(__instance) = __state;
            }
        }
    }

    [HarmonyPatch(typeof(Breakable), "Hit")]
    internal static class ProjectileBreakableEffectPatch
    {
        private static readonly AccessTools.FieldRef<Breakable, GameObject> StrikeEffect =
            AccessTools.FieldRefAccess<Breakable, GameObject>("strikeEffectPrefab");

        private static void Prefix(Breakable __instance, out GameObject __state)
        {
            __state = null;
            if (ProjectileHitPresentation.Active && StrikeEffect != null)
            {
                __state = StrikeEffect(__instance);
                StrikeEffect(__instance) = null;
            }
        }

        private static void Postfix(Breakable __instance, GameObject __state)
        {
            if (__state != null && StrikeEffect != null)
            {
                StrikeEffect(__instance) = __state;
            }
        }
    }

    [HarmonyPatch(typeof(BreakablePole), "Hit")]
    internal static class ProjectilePoleEffectPatch
    {
        private static readonly AccessTools.FieldRef<BreakablePole, GameObject> SlashImpact =
            AccessTools.FieldRefAccess<BreakablePole, GameObject>("slashImpactPrefab");

        private static void Prefix(BreakablePole __instance, out GameObject __state)
        {
            __state = null;
            if (ProjectileHitPresentation.Active && SlashImpact != null)
            {
                __state = SlashImpact(__instance);
                SlashImpact(__instance) = null;
            }
        }

        private static void Postfix(BreakablePole __instance, GameObject __state)
        {
            if (__state != null && SlashImpact != null)
            {
                SlashImpact(__instance) = __state;
            }
        }
    }

    [HarmonyPatch(typeof(BreakableObject), "OnTriggerEnter2D")]
    internal static class ProjectileBreakableObjectEffectPatch
    {
        private static readonly AccessTools.FieldRef<BreakableObject, GameObject> ObjectNailEffect =
            AccessTools.FieldRefAccess<BreakableObject, GameObject>("objectNailEffectPrefab");
        private static readonly AccessTools.FieldRef<BreakableObject, GameObject> MidpointNailEffect =
            AccessTools.FieldRefAccess<BreakableObject, GameObject>("midpointNailEffectPrefab");

        private static void Prefix(BreakableObject __instance, out (GameObject, GameObject) __state)
        {
            __state = (null, null);
            if (ProjectileHitPresentation.Active)
            {
                GameObject objEffect = ObjectNailEffect != null ? ObjectNailEffect(__instance) : null;
                GameObject midEffect = MidpointNailEffect != null ? MidpointNailEffect(__instance) : null;
                __state = (objEffect, midEffect);
                if (ObjectNailEffect != null) ObjectNailEffect(__instance) = null;
                if (MidpointNailEffect != null) MidpointNailEffect(__instance) = null;
            }
        }

        private static void Postfix(BreakableObject __instance, (GameObject, GameObject) __state)
        {
            if (__state.Item1 != null && ObjectNailEffect != null) ObjectNailEffect(__instance) = __state.Item1;
            if (__state.Item2 != null && MidpointNailEffect != null) MidpointNailEffect(__instance) = __state.Item2;
        }
    }

    [HarmonyPatch(typeof(BreakablePoleSimple), "OnTriggerEnter2D")]
    internal static class ProjectileSimplePoleEffectPatch
    {
        private static readonly AccessTools.FieldRef<BreakablePoleSimple, GameObject> SlashEffect =
            AccessTools.FieldRefAccess<BreakablePoleSimple, GameObject>("slashEffectPrefab");

        private static void Prefix(BreakablePoleSimple __instance, out GameObject __state)
        {
            __state = null;
            if (ProjectileHitPresentation.Active && SlashEffect != null)
            {
                __state = SlashEffect(__instance);
                SlashEffect(__instance) = null;
            }
        }

        private static void Postfix(BreakablePoleSimple __instance, GameObject __state)
        {
            if (__state != null && SlashEffect != null)
            {
                SlashEffect(__instance) = __state;
            }
        }
    }
}
