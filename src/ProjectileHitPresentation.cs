using System;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    // Scoped to synchronous contacts from Cuphead. The game's attack types, Soul,
    // native guard checks and damage/phase events stay on their usual paths.
    // Audiovisual presentation is completely decoupled from damage and progression:
    // no presentation effect is permitted to null mandatory prefabs or interrupt
    // native IHitResponder processing.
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
}
