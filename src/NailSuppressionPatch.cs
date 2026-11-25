using System;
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

    [HarmonyPatch(typeof(HeroController), "Attack")]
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
                ModEntry.Instance.PollAttack(__instance);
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

    // Route Cast/Spell button to Super Arts and EX Attacks
    [HarmonyPatch(typeof(HeroController), "CanCast")]
    internal static class CanCastPatch
    {
        private static bool Prefix(HeroController __instance, ref bool __result)
        {
            if (!ModEntry.Applies(__instance)) return true;

            // Route to SuperManager / EX
            if (ModEntry.Instance.Super != null)
            {
                if (ModEntry.Instance.Super.CanUseSuper())
                {
                    ModEntry.Instance.Super.TriggerSuper();
                }
                else if (ModEntry.Instance.Super.CanUseEX())
                {
                    ModEntry.Instance.TriggerEXShot(__instance);
                }
            }

            __result = false; // Never cast native spells while Cuphead mode is active
            return false;
        }
    }
}