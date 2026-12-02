using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

static class HookEquivalence
{
    internal static void Run()
    {
        const string host = """
            using System;
            using System.Collections;
            using System.Collections.Generic;
            public class GameManager
            {
                public int Health = 6;
                public List<string> Events = new List<string>();
                public void Save(Action<bool> callback) => SaveGame(1, callback);
                private void SaveGame(int slot, Action<bool> callback)
                {
                    Events.Add("stored=" + Health);
                    callback(true);
                }
                public void FreezeMoment(int type) { Events.Add("freeze=" + type); }
                public IEnumerator FreezeMoment(float seconds) { yield return seconds; }
            }
            """;
        const string checks = """
            using System;
            namespace CupheadHallownest
            {
                internal static class NativeSaveHealthPatch
                {
                    internal static bool Active;
                    internal static void Prefix(GameManager host, out int state)
                    {
                        state = host.Health;
                        if (Active) host.Health -= 2;
                    }
                    internal static void Finalizer(GameManager host, int state) { host.Health = state; }
                }
                internal static class NativeParryImpactFreezePatch
                {
                    internal static bool Prefix(int type) => !NativeSaveHealthPatch.Active || type != 1;
                }
            }
            public static class Test
            {
                public static string Run(bool active)
                {
                    CupheadHallownest.NativeSaveHealthPatch.Active = active;
                    var host = new GameManager();
                    host.Save(ok => host.Events.Add("callback=" + ok));
                    try { host.Save(_ => throw new InvalidOperationException("callback failed")); }
                    catch (InvalidOperationException error) { host.Events.Add(error.Message); }
                    host.Events.Add("current=" + host.Health);
                    host.FreezeMoment(1);
                    host.FreezeMoment(2);
                    var iterator = host.FreezeMoment(.5f);
                    host.Events.Add("iterator=" + (iterator.MoveNext() && (float)iterator.Current == .5f));
                    return string.Join("|", host.Events);
                }
            }
            """;
        var baseline = Compile(host, checks);
        var integrated = Compile(HostHooks.Rewrite("GameManager", host), checks);
        Equal(Invoke(baseline, false), Invoke(integrated, false), "inactive host trace");
        const string expected = "stored=4|callback=True|stored=4|callback failed|current=6|freeze=2|iterator=True";
        Equal(expected, Invoke(integrated, true), "active save, exception propagation, freeze gate and overload");

        try
        {
            HostHooks.Rewrite("GameManager", host.Replace("int slot", "long slot", StringComparison.Ordinal));
            throw new Exception("Changed overload was accepted.");
        }
        catch (InvalidDataException error) when (error.Message.Contains("SaveGame(int,Action<bool>)", StringComparison.Ordinal))
        {
            Console.WriteLine("PASS changed host contract rejected");
        }
        HitPresentation();
    }

    private static void HitPresentation()
    {
        const string host = """
            using System.Collections.Generic;
            public enum AttackTypes { Nail, NailBeam, Spell, Generic }
            public struct HitInstance { public AttackTypes AttackType; public object Source; }
            public class HealthManager
            {
                public readonly List<string> Events = new List<string>();
                private float evasionByHitRemaining;
                private const string strikeNailPrefab = "strike", slashImpactPrefab = "slash", fireballHitPrefab = "spell";
                public void Hit(HitInstance hit) => TakeDamage(hit);
                private void SoulGain() => Events.Add("soul");
                private void TakeDamage(HitInstance hitInstance)
                {
                    Events.Add("recoil");
                    switch (hitInstance.AttackType)
                    {
                        case AttackTypes.Nail:
                        case AttackTypes.NailBeam:
                        {
                            if (hitInstance.AttackType == AttackTypes.Nail) SoulGain();
                            Events.Add(strikeNailPrefab);
                            Events.Add(slashImpactPrefab);
                            break;
                        }
                        case AttackTypes.Spell:
                            Events.Add(fireballHitPrefab);
                            break;
                        case AttackTypes.Generic:
                            Events.Add(strikeNailPrefab);
                            break;
                    }
                    Events.Add("receiver");
                    Events.Add("damage");
                    NonFatalHit(false);
                }
                private void NonFatalHit(bool ignoreEvasion) { evasionByHitRemaining = 0.2f; }
            }
            """;
        const string fixture = """
            namespace CupheadHallownest
            {
                internal static class ProjectileHitPresentation
                {
                    internal static bool Suppress(object target, object source) => ReferenceEquals(target, source);
                }
                internal static class ProjectileEvasionPatch
                {
                    internal static void Prefix(HealthManager target, out int state) => state = 0;
                    internal static void Postfix(HealthManager target, int state) { }
                }
            }
            public static class Test
            {
                public static string Run(bool owned)
                {
                    var host = new HealthManager();
                    var source = owned ? host : new object();
                    host.Hit(new HitInstance { AttackType = AttackTypes.Nail, Source = source });
                    host.Hit(new HitInstance { AttackType = AttackTypes.Spell, Source = source });
                    host.Hit(new HitInstance { AttackType = AttackTypes.Generic, Source = source });
                    return string.Join("|", host.Events);
                }
            }
            """;
        var baseline = Compile(host, fixture);
        var integrated = Compile(HostHooks.Rewrite("HealthManager", host), fixture);
        Equal(Invoke(baseline, false), Invoke(integrated, false), "native hit effects and damage trace");
        Equal("recoil|soul|receiver|damage|recoil|receiver|damage|recoil|strike|receiver|damage",
            Invoke(integrated, true), "projectile effects leave Soul, recoil, receiver, damage and Generic effects intact");
    }

    private static Assembly Compile(params string[] source)
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var compilation = CSharpCompilation.Create("Fixture" + Guid.NewGuid().ToString("N"),
            source.Select(code => CSharpSyntaxTree.ParseText(code)),
            trusted.Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var assembly = new MemoryStream();
        var result = compilation.Emit(assembly);
        if (!result.Success) throw new InvalidDataException(string.Join(Environment.NewLine, result.Diagnostics));
        return Assembly.Load(assembly.ToArray());
    }

    private static string Invoke(Assembly assembly, bool active) =>
        (string)assembly.GetType("Test")!.GetMethod("Run")!.Invoke(null, new object[] { active })!;

    private static void Equal(string expected, string actual, string name)
    {
        if (expected != actual) throw new InvalidDataException($"{name}: expected {expected}; got {actual}");
        Console.WriteLine("PASS " + name);
    }
}
