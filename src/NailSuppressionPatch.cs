using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    [HarmonyPatch(typeof(HeroController), "DoAttack")]
    internal static class BasicAttackPatch
    {
        private static bool Prefix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance)) return true;
            try
            {
                ModEntry.Instance.TryShoot(__instance);
                return false;
            }
            catch (Exception e)
            {
                ModEntry.Instance.Fail(e);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(HeroController), "Attack", typeof(GlobalEnums.AttackDirection))]
    internal static class DirectAttackPatch
    {
        private static bool Prefix(HeroController __instance)
        {
            return !ModEntry.Applies(__instance);
        }
    }

    [HarmonyPatch(typeof(HeroController), "LookForQueueInput")]
    internal static class HoldFirePatch
    {
        private static bool Prefix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance)) return true;
            try
            {
                return ModEntry.Instance.Parry == null || !ModEntry.Instance.Parry.TryStart();
            }
            catch (Exception e)
            {
                ModEntry.Instance.Fail(e);
                return true;
            }
        }

        private static void Postfix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance)) return;
            try
            {
                if (ModEntry.Instance.Parry != null) ModEntry.Instance.Parry.Tick();
            }
            catch (Exception e)
            {
                ModEntry.Instance.Fail(e);
            }
        }
    }

    [HarmonyPatch(typeof(HeroController), "CanNailCharge")]
    internal static class ChargePatch
    {
        private static bool Prefix(HeroController __instance, ref bool __result)
        {
            if (!ModEntry.Applies(__instance)) return true;
            ModEntry.Instance.BlockCharge(__instance);
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(HeroController), "CanNailArt")]
    internal static class NailArtPatch
    {
        private static bool Prefix(HeroController __instance, ref bool __result)
        {
            if (!ModEntry.Applies(__instance)) return true;
            ModEntry.Instance.BlockCharge(__instance);
            __result = false;
            return false;
        }
    }

    // Reserve the native abilities unless the player explicitly holds the Cuphead modifier.
    [HarmonyPatch]
    internal static class CupheadAbilityChordPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "CanCast", "CanFocus", "CanDreamNail", "CanDreamGate", "CanSuperDash" })
            {
                var method = AccessTools.Method(typeof(HeroController), name, Type.EmptyTypes);
                if (method != null) yield return method;
            }
        }

        private static bool Prefix(HeroController __instance, MethodBase __originalMethod, ref bool __result)
        {
            if (!ModEntry.Applies(__instance) || ModEntry.Instance.Inputs == null ||
                !ModEntry.Instance.Inputs.UsesCupheadChord(__originalMethod.Name)) return true;
            __result = false;
            return false;
        }
    }
}
