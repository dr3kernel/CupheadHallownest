#if ATHENA_VERIFICATION
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace CupheadHallownest
{
    // Compiled only into the verification DLL, and dormant outside an isolated Sandbox run.
    internal static class AthenaProbe
    {
        private const string SessionOption = "--athena-run=";
        private static ModEntry mod;
        private static string session;
        private static float nextSample;
        private static bool fixtureRan;
        private static Component bossReceiver;
        private static readonly HashSet<Sprite[]> ScaledSequences = new HashSet<Sprite[]>();

        internal static void Initialize(ModEntry entry)
        {
            foreach (string argument in Environment.GetCommandLineArgs())
            {
                if (!argument.StartsWith(SessionOption, StringComparison.Ordinal)) continue;
                if (!Guid.TryParseExact(argument.Substring(SessionOption.Length), "N", out var id))
                    throw new InvalidOperationException("Invalid Athena run ID");
                bool isSandbox = string.Equals(Environment.UserName, "WDAGUtilityAccount", StringComparison.OrdinalIgnoreCase);
                bool isLocalAllowed = string.Equals(Environment.GetEnvironmentVariable("CH_ALLOW_LOCAL_VERIFICATION"), "1", StringComparison.Ordinal);
                if (Application.platform != RuntimePlatform.WindowsPlayer || (!isSandbox && !isLocalAllowed))
                    throw new InvalidOperationException("Athena verification requires a disposable Windows Sandbox session or local verification mode");

                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string expected = Path.GetFullPath(Path.Combine(profile, "AppData", "LocalLow", "Team Cherry", "Hollow Knight"));
                string actual = Path.GetFullPath(Application.persistentDataPath.TrimEnd('/', '\\'));
                if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Unexpected Unity persistence directory: " + actual);

                mod = entry;
                session = id.ToString("N");
                Write("session", PluginVersion.Value, actual);
                Debug.Log("CH_ATHENA_PLAYER " + session);
                Require(mod.SuperContact.HasNativeContract(), "damages_enemy");
                return;
            }
        }

        internal static void ObserveHero(HeroController hero, VisualBridge visual)
        {
            if (session == null || hero == null || hero.cState == null || hero.playerData == null || GameManager.instance == null) return;
            string scene = UnitySceneManager.GetActiveScene().name;
            if (!fixtureRan && scene == "Tutorial_01" && hero.cState.onGround &&
                mod.Inputs != null && mod.Inputs.IsInputAllowed() && visual.IsCupheadDisplayed)
            {
                fixtureRan = true;
                RunCombatFixture(hero);
                mod.StartCoroutine(RunProjectileFixture(hero));
            }

            // Explicit test-only way to prepare a Super without changing the game save.
            if (Input.GetKeyDown(KeyCode.F11) && mod.Super != null && !mod.Super.IsExecuting)
                mod.Super.AddMeter(100f);

            if (Time.unscaledTime < nextSample) return;
            nextSample = Time.unscaledTime + 0.10f;
            var position = hero.transform.position;
            var pd = hero.playerData;
            Write("hero", scene, Number(position.x), Number(position.y), visual.IsCupheadDisplayed ? "1" : "0",
                  GameManager.instance.profileID.ToString(CultureInfo.InvariantCulture), pd.hasDreamNail ? "1" : "0",
                  pd.dreamOrbs.ToString(CultureInfo.InvariantCulture), hero.cState.wallJumping ? "1" : "0",
                  hero.cState.superDashing ? "1" : "0", pd.quakeLevel > 0 && hero.cState.spellQuake ? "1" : "0",
                  pd.falseKnightDefeated ? "1" : "0", pd.completedQuakeArea ? "1" : "0");
            if (bossReceiver != null)
            {
                foreach (var fsm in bossReceiver.GetComponentsInParent<PlayMakerFSM>())
                {
                    if (fsm != null && fsm.isActiveAndEnabled)
                        Write("bossfsm", scene, bossReceiver.name, fsm.FsmName, fsm.ActiveStateName);
                }
            }
        }

        internal static void ObserveDreamNail(EnemyDreamnailReaction receiver)
        {
            var hero = HeroController.SilentInstance;
            if (session != null && ModEntry.Applies(hero) && hero.playerData.hasDreamNail)
                Write("dreamnail", UnitySceneManager.GetActiveScene().name, receiver.name);
        }

        internal static void ObserveBreakable(string type, string name, int identity, Bounds bounds,
                                              AttackTypes attack, bool contract)
        {
            if (session == null) return;
            Write("obstacle", UnitySceneManager.GetActiveScene().name, type, name,
                  identity.ToString(CultureInfo.InvariantCulture), Number(bounds.min.x), Number(bounds.max.x),
                  attack.ToString(), contract ? "1" : "0");
        }

        internal static void ObserveResponder(Component receiver, bool buildMeter, int before, int after)
        {
            if (session == null || before <= after || receiver == null) return;
            string scene = UnitySceneManager.GetActiveScene().name;
            if (receiver.name.IndexOf("False Knight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                receiver.name.IndexOf("Maggot", StringComparison.OrdinalIgnoreCase) >= 0)
                bossReceiver = receiver;
            Write("damage", scene, receiver.name,
                  receiver.GetInstanceID().ToString(CultureInfo.InvariantCulture), before.ToString(CultureInfo.InvariantCulture),
                  after.ToString(CultureInfo.InvariantCulture), buildMeter ? "Nail" : "Spell");
        }

        internal static void ObserveSuper(string action, SuperManager.SuperType art, string detail, bool restored = true)
        {
            if (session != null) Write("super", action, art.ToString(), detail, restored ? "1" : "0");
        }

        internal static void ExpectEffect(bool impact, float expected, Sprite[] frames, float scale)
        {
            if (session == null || !ScaledSequences.Add(frames)) return;
            float maximum = 0f;
            int usable = 0;
            foreach (var frame in frames)
            {
                if (frame == null) continue;
                var size = frame.bounds.size;
                float extent = Mathf.Max(size.x, size.y) * scale;
                Require(extent > 0f && extent <= expected + 0.002f, "effect frame extent");
                maximum = Mathf.Max(maximum, extent);
                usable++;
            }
            Require(usable == frames.Length && Mathf.Abs(maximum - expected) <= 0.002f, "effect sequence extent");
            Write("sequence", impact ? "impact" : "muzzle", Number(expected), Number(maximum),
                  usable.ToString(CultureInfo.InvariantCulture));
        }

        internal static void ObserveEffect(bool impact, int frame, float expected, Vector3 renderedBounds,
                                           Vector3 spriteBounds, Vector3 scale)
        {
            if (session == null || frame != 0) return;
            float extent = Mathf.Max(spriteBounds.x * Mathf.Abs(scale.x), spriteBounds.y * Mathf.Abs(scale.y));
            float envelope = Mathf.Max(renderedBounds.x, renderedBounds.y);
            Require(extent > 0f && extent <= expected + 0.002f && envelope > 0f &&
                    envelope <= expected * Mathf.Sqrt(2f) + 0.002f, "effect renderer extent");
            Write("rendered", impact ? "impact" : "muzzle", Number(expected), Number(extent), Number(envelope));
        }

        private static void RunCombatFixture(HeroController hero)
        {
            var fixture = new GameObject("CH_AthenaCombatFixture");
            try
            {
                // Use real Physics2D queries in an unoccupied part of the scene.
                Vector2 origin = new Vector2(-1500f, -1500f);
                fixture.transform.position = origin;
                var front = MakeReceiver(fixture.transform, "near", 0.75f, 2);
                var second = MakeReceiver(fixture.transform, "second", 1.60f, 1);
                var hidden = MakeReceiver(fixture.transform, "behind wall", 2.75f, 2);
                var wall = MakeCollider(fixture.transform, "wall", 2.15f, 8, false);
                var unrelated = MakeCollider(fixture.transform, "other tagged trigger", 0.40f, 0, true);
                unrelated.tag = "Nail Attack";
                Physics2D.SyncTransforms();

                var history = new ImpactHistory(8);
                var hit = InteractionBridge.CreateHit(hero, 25, AttackTypes.Spell, Vector2.right);
                Require(!InteractionBridge.HitTarget(hero, unrelated, origin, mod.SuperContact, history, hit, false),
                        "unrelated tag rejected");
                Require(SuperManager.FireBeamTick(hero, origin, Vector2.right, mod.SuperContact, history, null) &&
                        front.Hits == 1 && second.Hits == 1 && hidden.Hits == 0, "beam terrain and entity deduplication");
                SuperManager.FireBeamTick(hero, origin, Vector2.right, mod.SuperContact, history, null);
                Require(front.Hits == 2 && second.Hits == 2 && hidden.Hits == 0 &&
                        front.Damage == 28, "beam reaches distinct entities on successive pulses");
                SuperManager.FireGhostTick(hero, origin, mod.SuperContact, history, null);
                Require(front.Hits == 3 && second.Hits == 3 && hidden.Hits == 0 &&
                        front.Damage == 34, "ghost terrain and entity deduplication");

                wall.enabled = false;
                Physics2D.SyncTransforms();
                SuperManager.FireGhostTick(hero, origin, mod.SuperContact, history, null);
                Require(hidden.Hits == 1 && hidden.Damage == 6, "ghost reaches exposed target");

                var previousArt = mod.Super.ActiveSuper;
                float previousMeter = mod.Super.Meter;
                bool nativeInvulnerability = hero.cState.invulnerable;
                try
                {
                    mod.Super.SetVerificationSuper(SuperManager.SuperType.SuperII_Invincibility, 100f);
                    bool started = mod.Super.TriggerSuper();
                    Require(started && mod.Super.IsInvincible && mod.Visual.HasCustomState, "super II starts");
                    mod.Super.CancelSuper("fixture");
                    Require(!mod.Super.IsExecuting && !mod.Super.IsInvincible && !mod.Visual.HasCustomState &&
                            AudioManager.SuperAudioStopped && hero.cState.invulnerable == nativeInvulnerability,
                            "super II restores only its own state");
                }
                finally
                {
                    mod.Super.CancelSuper("fixture cleanup");
                    mod.Super.SetVerificationSuper(previousArt, previousMeter);
                }
                Write("fixture", "passed");
            }
            finally
            {
                fixture.SetActive(false);
                UnityEngine.Object.Destroy(fixture);
            }
        }

        private static IEnumerator RunProjectileFixture(HeroController hero)
        {
            var fixture = new GameObject("CH_AthenaProjectileFixture");
            try
            {
                Vector2 origin = new Vector2(-1500f, -1510f);
                fixture.transform.position = origin;
                var targets = new AthenaHitCounter[6];
                for (int i = 0; i < targets.Length; i++)
                    targets[i] = MakeReceiver(fixture.transform, "pierce target " + i, 0.8f + i * 0.65f, 2);
                Physics2D.SyncTransforms();
                CupheadBullet.Spawn(mod, hero, origin, Vector2.right, 25, 28f, 6f, false, "Peashooter", true);
                yield return new WaitForSeconds(0.40f);

                for (int i = 0; i < 5; i++)
                    Require(targets[i].Hits == 1 && targets[i].Damage == 25, "peashooter EX target " + (i + 1));
                Require(targets[5].Hits == 0, "peashooter EX piercing cap");
                Write("fixture", "projectile passed");
            }
            finally
            {
                fixture.SetActive(false);
                UnityEngine.Object.Destroy(fixture);
            }
        }

        private static BoxCollider2D MakeCollider(Transform parent, string name, float x, int layer, bool trigger)
        {
            var entity = new GameObject(name);
            entity.transform.SetParent(parent, false);
            entity.transform.localPosition = new Vector3(x, 0f, 0f);
            entity.layer = layer;
            var collider = entity.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.20f, 0.60f);
            collider.isTrigger = trigger;
            return collider;
        }

        private static AthenaHitCounter MakeReceiver(Transform parent, string name, float x, int colliderCount)
        {
            var first = MakeCollider(parent, name, x, 0, true);
            var receiver = first.gameObject.AddComponent<AthenaHitCounter>();
            if (colliderCount > 1) MakeCollider(receiver.transform, name + " child", 0.06f, 0, true);
            return receiver;
        }

        private static void Require(bool condition, string check)
        {
            Write("assert", check, condition ? "1" : "0");
            if (!condition) throw new InvalidOperationException("Athena check failed: " + check);
        }

        private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static void Write(string kind, params string[] fields)
        {
            for (int i = 0; i < fields.Length; i++)
                fields[i] = (fields[i] ?? "").Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ');
            mod.Log("CH_ATHENA " + session + "|" + kind + "|" + string.Join("|", fields));
        }
    }

    [HarmonyPatch(typeof(EnemyDreamnailReaction), "RecieveDreamImpact")]
    internal static class AthenaDreamNailPatch
    {
        private static void Postfix(EnemyDreamnailReaction __instance) { AthenaProbe.ObserveDreamNail(__instance); }
    }

    public sealed class AthenaHitCounter : MonoBehaviour, IHitResponder
    {
        internal int Hits { get; private set; }
        internal int Damage { get; private set; }

        public void Hit(HitInstance hit)
        {
            Hits++;
            Damage += hit.DamageDealt;
        }
    }
}
#endif
