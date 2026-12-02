using System;
#if !CUPHEAD_STATIC
using System.Collections.Generic;
#endif
#if !CUPHEAD_STATIC
using System.Reflection;
#endif
#if !CUPHEAD_STATIC
using System.Reflection.Emit;
#endif
#if !CUPHEAD_STATIC
using HarmonyLib;
#endif
using UnityEngine;
using HitScope = CupheadHallownest.OwnedHitScope<object, UnityEngine.GameObject>;

namespace CupheadHallownest
{
#if CUPHEAD_STATIC
    internal static class ProjectileHitPresentation
    {
        internal static bool Suppress(object target, GameObject source) => HitScope.Matches(target, source);
    }
#else
    [HarmonyPatch(typeof(HealthManager), "TakeDamage", typeof(HitInstance))]
    internal static class ProjectileHitPresentation
    {
        // The public HK 1.5.78 contract places these visual-only cases after
        // Soul/recoil/events and before the shared receiver and HP accounting.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var strike = AccessTools.Field(typeof(HealthManager), "strikeNailPrefab");
            var slash = AccessTools.Field(typeof(HealthManager), "slashImpactPrefab");
            var fireball = AccessTools.Field(typeof(HealthManager), "fireballHitPrefab");
            var receiver = AccessTools.Field(typeof(HealthManager), "hitEffectReceiver");
            var source = AccessTools.Field(typeof(HitInstance), "Source");
            int slashIndex = code.FindIndex(i => Loads(i, slash));
            int fireballIndex = code.FindIndex(i => Loads(i, fireball));
            if (slashIndex < 9 || fireballIndex <= slashIndex || strike == null || source == null || receiver == null)
                return Unmatched(code);

            // Back up from the first two prefabs to HitInstance.Source and the shared effect position.
            int nailStart = code.FindLastIndex(slashIndex - 1, i => Loads(i, source)) - 1;
            int spellStart = fireballIndex - 1;
            int strikeIndex = code.FindIndex(i => Loads(i, strike));
            int firstReceiver = code.FindIndex(i => Loads(i, receiver)) - 1;
            int rotation = code.FindIndex(slashIndex, i => i.opcode == OpCodes.Switch);
            if (nailStart < 0 || strikeIndex <= nailStart || strikeIndex >= slashIndex || spellStart <= slashIndex ||
                rotation <= slashIndex || rotation >= spellStart || firstReceiver <= fireballIndex + 8 ||
                strikeIndex + 3 >= slashIndex || slashIndex + 3 >= rotation ||
                !StartsWithArgument(code[nailStart], OpCodes.Ldarg_1) ||
                !StartsWithArgument(code[spellStart], OpCodes.Ldarg_0) ||
                !(code[rotation].operand is Label[] branches) || branches.Length != 4 ||
                !IsSpawnCall(code[strikeIndex + 3]) || !IsSpawnCall(code[slashIndex + 3]) ||
                !IsSpawnCall(code[fireballIndex + 8]))
                return Unmatched(code);

            var continuation = code[rotation + 1].operand;
            if (!(continuation is Label resume) || !code[firstReceiver].labels.Contains(resume) ||
                !SkipsTo(code[rotation + 1], resume))
                return Unmatched(code);

            // Verify that every slash path rejoins this same continuation without passing through the spell case.
            foreach (var branch in branches)
            {
                int start = code.FindIndex(i => i.labels.Contains(branch));
                if (start <= rotation || start >= spellStart) return Unmatched(code);
                int exit = code.FindIndex(start, spellStart - start, i => i.opcode.FlowControl == FlowControl.Branch);
                if (exit < 0 || !SkipsToInstruction(code[exit], code[firstReceiver])) return Unmatched(code);
            }
            int spellExit = code.FindIndex(fireballIndex, firstReceiver - fireballIndex, i => i.opcode.FlowControl == FlowControl.Branch);
            if (spellExit < 0 || !SkipsToInstruction(code[spellExit], code[firstReceiver])) return Unmatched(code);

            InsertGuard(code, spellStart, resume, source);
            InsertGuard(code, nailStart, resume, source);
            return code;
        }

        internal static bool Loads(CodeInstruction instruction, FieldInfo field) =>
            field != null && instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, field);

        internal static bool StartsWithArgument(CodeInstruction instruction, OpCode opcode) =>
            instruction.opcode == opcode && instruction.blocks.Count == 0;

        private static bool IsSpawnCall(CodeInstruction instruction) =>
            instruction.opcode == OpCodes.Call && instruction.operand is MethodInfo method &&
            method.Name == "Spawn" && method.DeclaringType?.Name == "ObjectPoolExtensions";

        internal static bool SkipsTo(CodeInstruction instruction, Label resume) =>
            (instruction.opcode == OpCodes.Br || instruction.opcode == OpCodes.Br_S) && Equals(instruction.operand, resume);

        internal static bool SkipsToInstruction(CodeInstruction instruction, CodeInstruction target) =>
            (instruction.opcode == OpCodes.Br || instruction.opcode == OpCodes.Br_S) &&
            instruction.operand is Label label && target.labels.Contains(label);

        internal static void InsertGuard(List<CodeInstruction> code, int start, Label resume, FieldInfo source)
        {
            var load = new CodeInstruction(OpCodes.Ldarg_0);
            load.labels.AddRange(code[start].labels);
            code[start].labels.Clear();
            code.InsertRange(start, new[]
            {
                load,
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldfld, source),
                new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(ProjectileHitPresentation), nameof(Suppress))),
                new CodeInstruction(OpCodes.Brtrue, resume)
            });
        }

        private static bool Suppress(object target, GameObject source) => HitScope.Matches(target, source);

        internal static IEnumerable<CodeInstruction> Unmatched(List<CodeInstruction> code)
        {
            ModEntry.Instance?.Log("CH_HIT_PRESENTATION_CONTRACT_UNMATCHED");
            return code;
        }
    }

    [HarmonyPatch(typeof(Breakable), "Hit", typeof(HitInstance))]
    internal static class BreakableHitPresentation
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var owner = typeof(Breakable);
            var spell = AccessTools.Field(owner, "spellHitEffectPrefab");
            var strike = AccessTools.Field(owner, "strikeEffectPrefab");
            var nail = AccessTools.Field(owner, "nailHitEffectPrefab");
            var dust = AccessTools.Field(owner, "dustHitRegularPrefab");
            var hitDirection = AccessTools.Field(typeof(HitInstance), "Direction");
            var source = AccessTools.Field(typeof(HitInstance), "Source");
            int spellStart = code.FindIndex(i => ProjectileHitPresentation.Loads(i, spell)) - 1;
            int strikeStart = code.FindIndex(i => ProjectileHitPresentation.Loads(i, strike)) - 1;
            int nailIndex = code.FindIndex(i => ProjectileHitPresentation.Loads(i, nail));
            int dustIndex = code.FindIndex(i => ProjectileHitPresentation.Loads(i, dust));
            if (spellStart < 0 || strikeStart <= spellStart || nailIndex <= strikeStart ||
                dustIndex <= nailIndex + 6 || source == null ||
                !ProjectileHitPresentation.StartsWithArgument(code[spellStart], OpCodes.Ldarg_0) ||
                !ProjectileHitPresentation.StartsWithArgument(code[strikeStart], OpCodes.Ldarg_0))
                return ProjectileHitPresentation.Unmatched(code);

            int shared = nailIndex + 5;
            int exit = code.FindIndex(spellStart, strikeStart - spellStart, i => i.opcode.FlowControl == FlowControl.Branch);
            var spawn = AccessTools.DeclaredMethod(owner, "SpawnNailHitEffect");
            if (exit < 0 || !(code[exit].operand is Label resume) || !ProjectileHitPresentation.SkipsTo(code[exit], resume) ||
                !code[shared].labels.Contains(resume) || code[shared].opcode != OpCodes.Ldarg_1 ||
                !ProjectileHitPresentation.Loads(code[shared + 1], hitDirection) ||
                spawn == null || code[nailIndex + 3].opcode != OpCodes.Call ||
                !Equals(code[nailIndex + 3].operand, spawn) || code[nailIndex + 4].opcode != OpCodes.Pop)
                return ProjectileHitPresentation.Unmatched(code);

            // Dust, hit direction, force, audio and Break() remain on the shared native path.
            ProjectileHitPresentation.InsertGuard(code, strikeStart, resume, source);
            ProjectileHitPresentation.InsertGuard(code, spellStart, resume, source);
            return code;
        }
    }
#endif

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HealthManager), "NonFatalHit")]
#endif
    internal static class ProjectileEvasionPatch
    {
#if CUPHEAD_STATIC
        private static ref float Evasion(HealthManager health) => ref health.evasionByHitRemaining;
#else
        private static readonly AccessTools.FieldRef<HealthManager, float> Evasion =
            AccessTools.FieldRefAccess<HealthManager, float>("evasionByHitRemaining");
#endif

        internal static void Prefix(HealthManager __instance, out float __state)
        {
            __state = HitScope.IsRapidFor(__instance) ? Evasion(__instance) : float.NaN;
        }

        internal static void Postfix(HealthManager __instance, float __state)
        {
            // Preserve a pre-existing cooldown and any immunity installed by the game.
            // Only the standard recoil timer created by this accepted projectile is cleared.
            if (__state <= 0f && Evasion(__instance) == 0.2f) Evasion(__instance) = __state;
        }
    }
}
