using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CupheadHallownest;
using HarmonyLib;
using UnityEngine;
using HitScope = CupheadHallownest.OwnedHitScope<object, UnityEngine.GameObject>;

// Synthetic IL fixture for the two presentation blocks. It contains no game assembly or assets.
namespace UnityEngine { internal sealed class GameObject { } }

namespace CupheadHallownest
{
    internal sealed class ModEntry
    {
        internal static readonly ModEntry Instance = new ModEntry();
        internal int Warnings;
        internal void Log(string message) { Warnings++; }
    }
}

internal struct HitInstance
{
    public GameObject Source;
    public int AttackType;
    public float Direction;
}

internal sealed class HealthManager
{
    public readonly object strikeNailPrefab = new object(), slashImpactPrefab = new object(), fireballHitPrefab = new object();
    public readonly object hitEffectReceiver = new object(), effectOrigin = new object();
    public float evasionByHitRemaining = 0;
    public int Hits, Soul;
    public void TakeDamage(HitInstance hit) { }
    public void NonFatalHit() { }
    public void ApplyDamage() { Hits++; }
    public void GiveSoul() { Soul++; }
    public object GetOrigin() => effectOrigin;
    public static object Locate(object origin) => origin;
    public static object Combine(object one, object two) => one;
}

internal sealed class Breakable
{
    public readonly object spellHitEffectPrefab = new object(), strikeEffectPrefab = new object();
    public readonly object nailHitEffectPrefab = new object(), dustHitRegularPrefab = new object();
    public int Broken;
    public void Hit(HitInstance hit) { }
    public void Break() { Broken++; }
    public static object SpawnNailHitEffect(object prefab, object point, float angle) =>
        ObjectPoolExtensions.Spawn(prefab, point, null);
}

internal static class ObjectPoolExtensions
{
    internal static int Spawned;
    public static object Spawn(object prefab, object point, object rotation)
    {
        Spawned++;
        return prefab;
    }
}

static class NativeShape
{
    private static CodeInstruction Field(Type owner, string name) =>
        new CodeInstruction(OpCodes.Ldfld, owner.GetField(name));

    private static CodeInstruction Call(Type owner, string name) =>
        new CodeInstruction(OpCodes.Call, owner.GetMethod(name));

    private static CodeInstruction Op(OpCode op) => new CodeInstruction(op);

    private static Action<HealthManager, HitInstance> Build(bool matching, bool distinctResumeLabels = false, bool wrongBranchTarget = false)
    {
        var method = new DynamicMethod("ContactFixture", typeof(void), new[] { typeof(HealthManager), typeof(HitInstance) }, typeof(NativeShape), true);
        ILGenerator il = method.GetILGenerator();
        LocalBuilder source = il.DeclareLocal(typeof(GameObject));
        Label spell = il.DefineLabel(), resume = il.DefineLabel(), wrongDest = il.DefineLabel();
        var rotations = new[] { il.DefineLabel(), il.DefineLabel(), il.DefineLabel(), il.DefineLabel() };
        var hm = typeof(HealthManager);
        var hit = typeof(HitInstance);
        var fx = typeof(ObjectPoolExtensions);
        var code = new List<CodeInstruction>
        {
            Op(OpCodes.Ldarg_1), Field(hit, "AttackType"), new CodeInstruction(OpCodes.Brtrue, spell),
            Op(OpCodes.Ldarg_0), Call(hm, "GiveSoul"),
            Op(OpCodes.Ldarg_1), Field(hit, "Source"), new CodeInstruction(OpCodes.Stloc, source),
            Op(OpCodes.Ldarg_0), Field(hm, "strikeNailPrefab"), new CodeInstruction(OpCodes.Ldloc, source),
                Op(OpCodes.Ldnull), Call(fx, "Spawn"), Op(OpCodes.Pop),
            Op(OpCodes.Ldarg_0), Field(hm, matching ? "slashImpactPrefab" : "strikeNailPrefab"),
                new CodeInstruction(OpCodes.Ldloc, source), Op(OpCodes.Ldnull), Call(fx, "Spawn"), Op(OpCodes.Pop),
            Op(OpCodes.Ldc_I4_0), new CodeInstruction(OpCodes.Switch, rotations), new CodeInstruction(OpCodes.Br, resume)
        };
        var afterVisual = Op(OpCodes.Ldarg_0);
        afterVisual.labels.Add(resume);
        for (int idx = 0; idx < rotations.Length; idx++)
        {
            Label target = resume;
            if (wrongBranchTarget && idx == 1) target = wrongDest;
            else if (distinctResumeLabels)
            {
                target = il.DefineLabel();
                afterVisual.labels.Add(target);
            }
            var branch = new CodeInstruction(OpCodes.Br, target);
            branch.labels.Add(rotations[idx]);
            code.Add(branch);
        }
        var spellStart = Op(OpCodes.Ldarg_0);
        spellStart.labels.Add(spell);
        Label spellResume = resume;
        if (distinctResumeLabels)
        {
            spellResume = il.DefineLabel();
            afterVisual.labels.Add(spellResume);
        }
        var applyDamage = Op(OpCodes.Ldarg_0);
        if (wrongBranchTarget) applyDamage.labels.Add(wrongDest);
        code.AddRange(new[]
        {
            spellStart, Field(hm, "fireballHitPrefab"),
            Op(OpCodes.Ldarg_0), Call(hm, "GetOrigin"), Call(hm, "Locate"),
            Op(OpCodes.Ldarg_0), Field(hm, "effectOrigin"), Call(hm, "Combine"), Op(OpCodes.Ldnull), Call(fx, "Spawn"),
            Op(OpCodes.Pop), new CodeInstruction(OpCodes.Br, spellResume),
            afterVisual, Field(hm, "hitEffectReceiver"), Op(OpCodes.Pop),
            applyDamage, Call(hm, "ApplyDamage"), Op(OpCodes.Ret)
        });

        Emit(il, typeof(ProjectileHitPresentation), code);
        return (Action<HealthManager, HitInstance>)method.CreateDelegate(typeof(Action<HealthManager, HitInstance>));
    }

    private static void Emit(ILGenerator il, Type patch, IEnumerable<CodeInstruction> code)
    {
        var transpiler = AccessTools.DeclaredMethod(patch, "Transpiler");
        var patched = (IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object[] { code });
        foreach (var instruction in patched)
        {
            foreach (Label label in instruction.labels) il.MarkLabel(label);
            if (instruction.operand is MethodInfo call) il.Emit(instruction.opcode, call);
            else if (instruction.operand is FieldInfo field) il.Emit(instruction.opcode, field);
            else if (instruction.operand is float value) il.Emit(instruction.opcode, value);
            else if (instruction.operand is LocalBuilder local) il.Emit(instruction.opcode, local);
            else if (instruction.operand is Label target) il.Emit(instruction.opcode, target);
            else if (instruction.operand is Label[] labels) il.Emit(instruction.opcode, labels);
            else if (instruction.operand == null) il.Emit(instruction.opcode);
            else throw new InvalidOperationException("Unexpected operand " + instruction.operand);
        }
    }

    private static Action<Breakable, HitInstance> BuildBreakable()
    {
        var method = new DynamicMethod("BreakFixture", typeof(void), new[] { typeof(Breakable), typeof(HitInstance) }, typeof(NativeShape), true);
        ILGenerator il = method.GetILGenerator();
        Label strike = il.DefineLabel(), resume = il.DefineLabel();
        var owner = typeof(Breakable);
        var hit = typeof(HitInstance);
        var fx = typeof(ObjectPoolExtensions);
        var strikeStart = Op(OpCodes.Ldarg_0);
        strikeStart.labels.Add(strike);
        var afterVisual = Op(OpCodes.Ldarg_1);
        afterVisual.labels.Add(resume);
        var code = new[]
        {
            Op(OpCodes.Ldarg_1), Field(hit, "AttackType"), new CodeInstruction(OpCodes.Brfalse, strike),
            Op(OpCodes.Ldarg_0), Field(owner, "spellHitEffectPrefab"),
            Op(OpCodes.Ldnull), Op(OpCodes.Ldnull), Call(fx, "Spawn"), Op(OpCodes.Pop),
            new CodeInstruction(OpCodes.Br, resume),
            strikeStart, Field(owner, "strikeEffectPrefab"), Op(OpCodes.Ldnull), Op(OpCodes.Ldnull),
            Call(fx, "Spawn"), Op(OpCodes.Pop),
            Op(OpCodes.Ldarg_0), Field(owner, "nailHitEffectPrefab"), Op(OpCodes.Ldnull),
            new CodeInstruction(OpCodes.Ldc_R4, 0f), Call(owner, "SpawnNailHitEffect"), Op(OpCodes.Pop),
            afterVisual, Field(hit, "Direction"), Op(OpCodes.Pop),
            Op(OpCodes.Ldarg_0), Field(owner, "dustHitRegularPrefab"), Op(OpCodes.Ldnull), Op(OpCodes.Ldnull),
            Call(fx, "Spawn"), Op(OpCodes.Pop),
            Op(OpCodes.Ldarg_0), Call(owner, "Break"), Op(OpCodes.Ret)
        };
        Emit(il, typeof(BreakableHitPresentation), code);
        return (Action<Breakable, HitInstance>)method.CreateDelegate(typeof(Action<Breakable, HitInstance>));
    }

    static void Require(bool valid, string name)
    {
        if (!valid) throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
    }

    static void Main()
    {
        var receiver = new HealthManager();
        var source = new GameObject();
        var hit = new HitInstance { Source = source, Direction = 90f };
        var execute = Build(true);
        execute(receiver, hit);
        Require(ObjectPoolExtensions.Spawned == 2 && receiver.Hits == 1 && receiver.Soul == 1,
                "unscoped Nail spawns both original effects and keeps Soul and damage");
        using (new HitScope.Lease(receiver, source, true)) execute(receiver, hit);
        Require(ObjectPoolExtensions.Spawned == 2 && receiver.Hits == 2 && receiver.Soul == 2,
                "owned Nail skips only the visual block");
        hit.AttackType = 2;
        using (new HitScope.Lease(receiver, source, false))
        {
            execute(receiver, hit);
            var unrelated = new HealthManager();
            execute(unrelated, hit);
            Require(ObjectPoolExtensions.Spawned == 3 && receiver.Hits == 3 && unrelated.Hits == 1,
                    "owned Spell keeps damage and unrelated spell keeps its flash");
        }
        var changed = Build(false);
        using (new HitScope.Lease(receiver, source, false)) changed(receiver, hit);
        Require(ObjectPoolExtensions.Spawned == 4 && receiver.Hits == 4 && ModEntry.Instance.Warnings == 1,
                "unknown native shape keeps original IL and announces that suppression is unavailable");
        var breakable = new Breakable();
        var breakHit = BuildBreakable();
        hit.AttackType = 0;
        breakHit(breakable, hit);
        Require(ObjectPoolExtensions.Spawned == 7 && breakable.Broken == 1,
                "native breakable retains its strike, slash and environmental dust");
        using (new HitScope.Lease(breakable, source, false))
        {
            breakHit(breakable, hit);
            hit.AttackType = 2;
            breakHit(breakable, hit);
        }
        Require(ObjectPoolExtensions.Spawned == 9 && breakable.Broken == 3,
                "owned Nail and Spell leave dust and destruction intact");

        // Distinct HarmonyX-style Labels pointing to the same firstReceiver instruction must match cleanly
        int warningsBefore = ModEntry.Instance.Warnings;
        var distinctExec = Build(true, distinctResumeLabels: true);
        var distinctTarget = new HealthManager();
        var distinctHit = new HitInstance { Source = source, AttackType = 0, Direction = 90f };
        int spawnedBefore = ObjectPoolExtensions.Spawned;
        using (new HitScope.Lease(distinctTarget, source, true)) distinctExec(distinctTarget, distinctHit);
        Require(ModEntry.Instance.Warnings == warningsBefore &&
                ObjectPoolExtensions.Spawned == spawnedBefore &&
                distinctTarget.Hits == 1 && distinctTarget.Soul == 1,
                "distinct Labels targeting the same firstReceiver instruction match and suppress owned Nail flash while preserving Soul and damage");

        // Branch pointing to a different instruction must be rejected
        var mismatchedDest = Build(true, wrongBranchTarget: true);
        var wrongTarget = new HealthManager();
        using (new HitScope.Lease(wrongTarget, source, true)) mismatchedDest(wrongTarget, distinctHit);
        Require(ModEntry.Instance.Warnings == warningsBefore + 1 &&
                ObjectPoolExtensions.Spawned == spawnedBefore + 2 &&
                wrongTarget.Hits == 1,
                "branch targeting a different instruction is rejected and preserves original IL");
    }
}
