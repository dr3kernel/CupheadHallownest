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
        internal static bool PatchApplied { get; private set; }

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> original)
        {
            PatchApplied = false;
            var source = new List<CodeInstruction>(original);
            int dashIndex = FindUniqueEdge(source, "dash", out int dashMatches);
            int jumpIndex = FindUniqueEdge(source, "jump", out int jumpMatches);
            if (dashMatches != 1 || jumpMatches != 1)
            {
                ModEntry.Instance?.Log($"CH_TRANSPILER_SKIPPED LookForQueueInput dashMatches={dashMatches} jumpMatches={jumpMatches}");
                return source;
            }

            var patched = new List<CodeInstruction>(source);
            var dashFilter = AccessTools.Method(typeof(CupheadQueueInputPatch), nameof(FilterDash));
            var jumpFilter = AccessTools.Method(typeof(CupheadQueueInputPatch), nameof(FilterJump));
            if (dashFilter == null || jumpFilter == null)
            {
                ModEntry.Instance?.Log("CH_TRANSPILER_SKIPPED missing filter methods");
                return source;
            }

            // Insert at the higher index first so the lower index stays valid.
            if (dashIndex > jumpIndex)
            {
                InsertFilterAt(patched, dashIndex, dashFilter);
                InsertFilterAt(patched, jumpIndex, jumpFilter);
            }
            else
            {
                InsertFilterAt(patched, jumpIndex, jumpFilter);
                InsertFilterAt(patched, dashIndex, dashFilter);
            }

            PatchApplied = true;
            return patched;
        }

        private static int FindUniqueEdge(List<CodeInstruction> code, string fieldName, out int matches)
        {
            matches = 0;
            int found = -1;
            var action = AccessTools.Field(typeof(HeroActions), fieldName);
            if (action == null) return -1;
            for (int i = 0; i < code.Count - 1; i++)
            {
                if (code[i].opcode != OpCodes.Ldfld || !Equals(code[i].operand, action)) continue;
                var next = code[i + 1];
                if ((next.opcode == OpCodes.Callvirt || next.opcode == OpCodes.Call) &&
                    next.operand is MethodInfo read && read.Name == "get_WasPressed" &&
                    read.GetParameters().Length == 0 && read.ReturnType == typeof(bool))
                {
                    matches++;
                    found = i;
                }
            }
            return matches == 1 ? found : -1;
        }

        private static void InsertFilterAt(List<CodeInstruction> code, int edge, MethodInfo filter)
        {
            code.Insert(edge + 2, new CodeInstruction(OpCodes.Ldarg_0));
            code.Insert(edge + 3, new CodeInstruction(OpCodes.Call, filter));
        }

        private static bool Prefix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance) || ModEntry.Instance.Parry == null) return true;
            if (ModEntry.Instance.EquipmentCapturesInput) return false;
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

        internal static bool FilterJump(bool nativeEdge, HeroController hero)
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

        internal static bool FilterDash(bool nativeEdge, HeroController hero)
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
    internal static class EquipmentMovementInputPatch
    {
        private static bool Prefix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance) || !ModEntry.Instance.EquipmentCapturesMovement) return true;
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
            if (!mod.EquipmentCapturesInput && mod.Inputs?.UsesCupheadChord(__originalMethod.Name) != true) return true;
            __result = false;
            return false;
        }
    }
}
