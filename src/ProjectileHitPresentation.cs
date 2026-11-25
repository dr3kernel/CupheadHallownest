using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace CupheadHallownest
{
    // Scoped to synchronous contacts from Cuphead. The game's attack types, Soul,
    // native guard checks and damage/phase events stay on their usual paths.
    internal static class ProjectileHitPresentation
    {
        [ThreadStatic] internal static bool Active;
        [ThreadStatic] internal static HealthManager RapidReceiver;

        private static bool UseCupheadEffect() => Active;

        private static int FieldLoad(List<CodeInstruction> code, FieldInfo field, int start = 0)
        {
            int index = code.FindIndex(start, i => i.opcode == OpCodes.Ldfld && Equals(i.operand, field));
            if (index < 1) throw new InvalidOperationException("Missing native hit effect anchor: " + field);
            return index;
        }

        internal static IEnumerable<CodeInstruction> SkipVisuals(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator, Type type, string firstField, string nextField, Type nextType = null, string afterField = null)
        {
            var code = new List<CodeInstruction>(instructions);
            int first = FieldLoad(code, AccessTools.Field(type, firstField)) - 1;
            int after = afterField == null ? first + 2 : FieldLoad(code, AccessTools.Field(type, afterField), first + 2) + 1;
            int next = FieldLoad(code, AccessTools.Field(nextType ?? type, nextField), after) - 1;
            if (code[first].opcode != OpCodes.Ldarg_0 ||
                (code[next].opcode != OpCodes.Ldarg_0 && code[next].opcode != OpCodes.Ldarg_1))
                throw new InvalidOperationException("Unexpected native hit effect stack: " + type.Name);

            var resume = generator.DefineLabel();
            code[next].labels.Add(resume);
            InsertGuard(code, first, resume);
            return code;
        }

        internal static IEnumerable<CodeInstruction> SkipOptionalVisuals(IEnumerable<CodeInstruction> instructions,
            Type type, params string[] fields)
        {
            var code = new List<CodeInstruction>(instructions);
            foreach (string name in fields)
            {
                int index = FieldLoad(code, AccessTools.Field(type, name));
                var branch = code[index + 2];
                if (code[index - 1].opcode != OpCodes.Ldarg_0 ||
                    !(code[index + 1].operand is MethodInfo check) || check.Name != "op_Implicit" ||
                    (branch.opcode != OpCodes.Brfalse && branch.opcode != OpCodes.Brfalse_S) ||
                    !(branch.operand is Label label))
                    throw new InvalidOperationException("Unexpected optional hit effect: " + type.Name + "." + name);
                InsertGuard(code, index - 1, label);
            }
            return code;
        }

        private static void InsertGuard(List<CodeInstruction> code, int index, Label resume)
        {
            var test = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ProjectileHitPresentation), nameof(UseCupheadEffect)));
            test.labels.AddRange(code[index].labels);
            code[index].labels.Clear();
            code.Insert(index, test);
            code.Insert(index + 1, new CodeInstruction(OpCodes.Brtrue, resume));
        }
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
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator generator)
        {
            return ProjectileHitPresentation.SkipVisuals(code, generator, typeof(HealthManager), "strikeNailPrefab", "hitEffectReceiver");
        }
    }

    [HarmonyPatch(typeof(Breakable), "Hit")]
    internal static class ProjectileBreakableEffectPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator generator)
        {
            return ProjectileHitPresentation.SkipVisuals(code, generator, typeof(Breakable), "strikeEffectPrefab",
                "Direction", typeof(HitInstance), "nailHitEffectPrefab");
        }
    }

    [HarmonyPatch(typeof(BreakablePole), "Hit")]
    internal static class ProjectilePoleEffectPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator generator)
        {
            return ProjectileHitPresentation.SkipVisuals(code, generator, typeof(BreakablePole), "slashImpactPrefab", "hitClip");
        }
    }

    [HarmonyPatch(typeof(BreakableObject), "OnTriggerEnter2D")]
    internal static class ProjectileBreakableObjectEffectPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return ProjectileHitPresentation.SkipOptionalVisuals(code, typeof(BreakableObject),
                "objectNailEffectPrefab", "midpointNailEffectPrefab");
        }
    }

    [HarmonyPatch(typeof(BreakablePoleSimple), "OnTriggerEnter2D")]
    internal static class ProjectileSimplePoleEffectPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return ProjectileHitPresentation.SkipOptionalVisuals(code, typeof(BreakablePoleSimple), "slashEffectPrefab");
        }
    }
}
