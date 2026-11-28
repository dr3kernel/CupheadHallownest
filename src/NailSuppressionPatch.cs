using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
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
            ModEntry.Instance.Host.ClearAttackQueue(__instance);
            return false;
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
    internal static class CupheadQueueInputPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> original)
        {
            var code = new List<CodeInstruction>(original);
            InsertEdgeFilter(code, "dash", nameof(FilterDash));
            InsertEdgeFilter(code, "jump", nameof(FilterJump));
            return code;
        }

        private static void InsertEdgeFilter(List<CodeInstruction> code, string fieldName, string filter)
        {
            var action = AccessTools.Field(typeof(HeroActions), fieldName);
            int edge = code.FindIndex(i => i.opcode == OpCodes.Ldfld && Equals(i.operand, action));
            if (edge < 0 || edge + 1 >= code.Count ||
                !(code[edge + 1].operand is MethodInfo read) || read.Name != "get_WasPressed")
                throw new InvalidOperationException("Native input edge was not found: " + fieldName);
            code.Insert(edge + 2, new CodeInstruction(OpCodes.Ldarg_0));
            code.Insert(edge + 3, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CupheadQueueInputPatch), filter)));
        }

        private static bool Prefix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance) || ModEntry.Instance.Parry == null) return true;
            if (ModEntry.Instance.EquipmentCapturesInput) return false;
            if (ModEntry.Instance.Visual?.HoldBenchExitInput() == true) return false;
            try
            {
                var parry = ModEntry.Instance.Parry;
                parry.AdvanceHitStop();
                return !parry.IsFrozen;
            }
            catch (Exception error)
            {
                ModEntry.Instance.Fail(error);
                return true;
            }
        }

        private static bool FilterJump(bool nativeEdge, HeroController hero)
        {
            if (!ModEntry.Applies(hero) || ModEntry.Instance.Parry == null) return nativeEdge;
            try
            {
                var mod = ModEntry.Instance;
                bool buffered = mod.Parry.TakeBufferedInput(ParryInput.Jump);
                bool pressed = nativeEdge || buffered || Input.GetKeyDown(mod.Inputs.KeyJump) || Input.GetKeyDown(KeyCode.Space);
                return mod.Parry.FilterJumpEdge(pressed);
            }
            catch (Exception error)
            {
                ModEntry.Instance.Fail(error);
                return nativeEdge;
            }
        }

        private static bool FilterDash(bool nativeEdge, HeroController hero)
        {
            if (!ModEntry.Applies(hero) || ModEntry.Instance.Parry == null) return nativeEdge;
            var mod = ModEntry.Instance;
            bool buffered = mod.Parry.TakeBufferedInput(ParryInput.Dash);
            return nativeEdge || buffered || Input.GetKeyDown(mod.Inputs.KeyDash);
        }

        private static void Postfix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance) || ModEntry.Instance.EquipmentCapturesInput) return;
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

    [HarmonyPatch(typeof(HeroController), "LookForInput")]
    internal static class BenchExitMovementInputPatch
    {
        private static bool Prefix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance) || (!ModEntry.Instance.EquipmentCapturesMovement &&
                ModEntry.Instance.Visual?.HoldBenchExitInput() != true)) return true;
            __instance.move_input = 0f;
            __instance.vertical_input = 0f;
            return false;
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
            foreach (string name in new[] { "CanCast", "CanFocus", "CanDreamNail", "CanDreamGate", "CanSuperDash", "CanTalk" })
            {
                var method = AccessTools.Method(typeof(HeroController), name, Type.EmptyTypes);
                if (method != null) yield return method;
            }
        }

        private static bool Prefix(HeroController __instance, MethodBase __originalMethod, ref bool __result)
        {
            if (!ModEntry.Applies(__instance)) return true;
            var mod = ModEntry.Instance;
            if (!mod.EquipmentCapturesInput && mod.Visual?.HoldBenchExitInput() != true &&
                mod.Inputs?.UsesCupheadChord(__originalMethod.Name) != true) return true;
            __result = false;
            return false;
        }
    }
}
