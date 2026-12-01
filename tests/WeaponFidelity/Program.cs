using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEngine;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;

namespace CupheadHallownest
{
    internal static class Program
    {
        private static readonly MethodInfo BulletStep =
            typeof(CupheadBullet).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo SuperStep =
            typeof(CupheadSuperSystem).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo SuperUpdate =
            typeof(CupheadSuperSystem).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo PoseState = typeof(CupheadAnimationSystem)
            .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ReplacementField = typeof(CupheadAnimationSystem)
            .GetField("replacement", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool StateIs(ModEntry m, string pose) => (string)PoseState.GetValue(m.Visual) == pose;
        private static Sprite CurrentSprite(ModEntry m) => ((SpriteRenderer)ReplacementField.GetValue(m.Visual))?.sprite;
        private static int passed, failed;

        private static int Main(string[] args)
        {
            if (args.SequenceEqual(new[] { "--compare" })) return Compare();
            if (args.SequenceEqual(new[] { "--benchmark" })) return Benchmark();
            if (args.Length != 0) return 2;
            return TestLatest();
        }

        private static int TestLatest()
        {
            Basic("Peashooter", "Peashooter", 1, 4, .11f, 2250);
            Basic("Spread", "Spread", 5, 2, .13f, 2250);
            Basic("Chaser", "Chaser", 1, 3, .15f, 1000);
            Basic("Lobber", "Lobber", 1, 7, .33f, 1200);
            Basic("Roundabout", "Roundabout", 1, 5, .25f, 1400);
            Basic("Crackshot", "Crackshot", 1, 5, .32f, 1050);
            Basic("Converge", "Converge", 3, 2, .22f, 1800);
            Basic("TwistUp", "TwistUp", 3, 2, .20f, 630);
            Run("Charge tap versus threshold and held release", Charge);
            EX("Peashooter", 1, 25, 1500);
            EX("Spread", 8, 4, 500);
            EX("Chaser", 4, 7, 1500);
            EX("Lobber", 1, 28, 1200);
            EX("Roundabout", 1, 5, 1000);
            EX("Charge", 1, 26, 0);
            EX("Crackshot", 1, 12, 200);
            EX("Converge", 1, 21, 0);
            EX("TwistUp", 1, 8, 195);
            Run("capacity rejection for a whole volley spends no card", Capacity);
            Run("partial volley rejection and exception roll back pool and EX card", VolleyRollback);
            Run("a volley cancelled during asset lookup cannot spend EX or reclaim a new rental", VolleyCancelledDuringInit);
            Run("first-lane reentry cannot launch or spend from the same weapon system", VolleyReentrantFirstLane);
            Run("failed Chaser replacement leaves the existing orbit active", OrbitRollback);
            Run("Charge buffers release across cooldown and cancels at suspension", ChargeBuffer);
            Run("source Charge uses the recovered binary threshold and speeds", SourceCharge);
            Run("original damage retains exact fractional carry and respects immune targets", OriginalDamageProfile);
            Run("keyboard layouts validate conflicts before changing any binding", KeyboardLayout);
            Run("definitive death plays the body sequence before a looping ghost", DeathPresentation);
            Run("missing firing art keeps legal volleys available without bypassing native locks", VisualIndependentEmission);
            Run("all weapons fire without a native Nail permission and honor native control locks", FreeFire);
            Run("held shots keep cadence phase without accumulating missed fire", HeldCadence);
            Run("Spread EX starts centrally, reaches 100 px and stops at nearer terrain", SpreadShape);
            Run("Converge range follows the recovered 2000 pixels", ConvergeRange);
            Run("Converge aim lock narrows the fan and EX follows the selected axis", ConvergeAim);
            Run("Roundabout crosses turn threshold within a step at 50/120 Hz", RoundaboutStage);
            Run("Roundabout return delivers calibrated damage through the native Nail contract", RoundaboutReturnDamage);
            Run("Crackshot emits a separate second-stage trace at 290 pixels", CrackshotStage);
            Run("Lobber basic and Twist-Up integrate at 50/120 Hz", FixedSteps);
            Run("Lobber EX detonates on first ground contact without an Arc fuse or bounce", LobberGroundImpact);
            Run("Lobber EX detonates once on enemy contact", LobberDirect);
            Run("vertical sweeps split at the apex and solve true query contact time", Apex);
            Run("Lobber collides and spends exactly two floor bounces at 50 and 120 Hz", LobberBounces);
            Run("an overlap fallback does not damage across a wall", OverlapWall);
            Run("discarded flat-floor casts keep the initial enemy overlap fallback", FloorGrazeOverlap);
            Run("Chaser retargets a vulnerable visible enemy using the eased turn", Homing);
            Run("Chaser angular ease and Crackshot acquisition cone use the handoff values", HandoffHoming);
            Run("Roundabout EX freezes itself and shares 35 damage across targets", ReboundPulses);
            Run("Roundabout EX decelerates outward and is caught on return", ReboundReturn);
            Run("Roundabout EX samples the player's return destination at the turn", ReboundSamplesTurn);
            Run("a hit accepted before a native exception still spends one Rebound pulse", ReboundNativeException);
            Run("a normal hit accepted before a native exception terminates and credits meter", BasicNativeException);
            Run("a synchronous hit cannot consume a freshly recycled projectile", ReentrantImpact);
            Run("a triggered turret homing scan cannot overwrite a radial shot's contacts", NestedQueries);
            Run("saturated overlap buffers are reused without retaining scene colliders", SaturatedQueries);
            Run("warmed projectile box queries have no recurring fixture allocations", SteadyQueryAllocations);
            Run("an idle P. Turret retries at its host interval", IdleTurret);
            Run("Chaser EX orbits and a new activation releases the old group", Orbit);
            Run("Chaser EX exits on target, trigger release or elapsed timeout", OrbitExit);
            Run("Charge EX hits visible entity only once, excluding blocked one", Radial);
            Run("Converge EX stops at an earlier solid and has a bounded life", Converge);
            Run("Peashooter EX hits one entity through multiple colliders, recycles history", PeaPulses);
            Run("Peashooter EX uses its intro, body loop, offset circle and accepted-hit sound", PeaExPresentation);
            Run("Charge full collider follows the intro keys into the loop", ChargeFullContactKeys);
            Run("Cyclone EX sweeps the tapered footprint upright", CycloneContactGeometry);
            Run("P. Turret loop stops on replacement and a delayed second parry consumes it", SecondTurretParry);
            Run("Peashooter EX keeps all pulses until a target accepts damage", () => ImmunePulses("Peashooter", 25, 3));
            Run("Twist-Up EX keeps all pulses until a target accepts damage", () => ImmunePulses("TwistUp", 37, 5));
            Run("Peashooter EX shares three pulses and a 25-damage budget between targets", PeaGlobalBudget);
            Run("Peashooter EX freeze does not stop other projectiles or hero velocity", PeaLocalFreeze);
            Run("Peashooter EX resumes only for the unfrozen fraction of a physics step", PartialFreezeStep);
            Run("Twist-Up EX follows the integrated angular and radial curves", CyclonePath);
            Run("Twist-Up EX refreshes the same entity up to its damage cap", Cyclone);
            Run("Energy Beam consumes full meter, blocks on terrain, releases pose and lock", Beam);
            Run("Super II ends after its time budget, or immediately on death", Invincibility);
            Run("pause preserves Super II budget and blocks protected firing pose", SuperPause);
            Run("Giant Ghost steers with retained heading, pulses for 5.6 seconds and cleans up", Ghost);
            Run("Parry hit-stop delays regular shot, EX and Super activation", FrozenBlocks);
            Run("Parry hands native jump and dash replay off before buffered shot", BufferedShot);
            Run("airborne diagonal input uses directional aim; progression keeps its chord", Direction);
            Run("eight-way aiming agrees across input, poses, muzzle and all nine weapons", EightWayAiming);
            Run("upper-left keyboard shot keeps a direction already sampled by the host", UpperLeftKeyboardChord);
            Run("keyboard fire and EX share digital aim when the combined input drops an axis", KeyboardWeaponAim);
            Run("ordinary shots preserve distinct simultaneous projectile identities", ConcurrentShots);
            Run("aim lock affects native horizontal speeds only on the ground", AimLockMotion);
            Run("source jump release preserves ascent and restores host fields", JumpReleaseMotion);
            Run("animation differentiates emission, free air, Parry, dash and cinematic drop", AirPoses);
            Run("wall slide anchors both sides and wall jump preserves its pose, aim and native ascent", WallIntegration);
            Run("ground and air Dash keep the body visible at 24 FPS with optional Smoke Bomb hiding", DashPresentation);
            Run("HUD owns only its renderer flags and respects cache invalidation", HudPersistence);
            Run("missing and corrupt HUD assets fall back to numeric counters", HudFallback);
            Run("HUD shows fractional meter and reflects EX and Super spending", HudMeter);
            Run("exclusive HUD replaces Geo and Soul and clips partial cards inside their slots", UpperLeftHud);
            Run("Soul and reserves fill proportionally and stay separate from the cards", SoulGauge);
            Run("HUD labels align and remain on-screen in multiple aspect ratios", HudAlignment);
            Run("Invincibility body presentation ends independently of native protection", InvincibilityBodyPresentation);
            Run("visual feet retain the source pivot and recover an initially empty body collider", StableVisualAnchor);
            Run("exclusive HUD keeps native counters suppressed through transitions", HudTransitions);
            Run("exclusive HUD restores native counters after a repaint failure", HudRepaintFailure);
            Run("HUD keeps masks suppressed if a transition begins before repaint", HudRepaintTransition);
            Run("HUD invalidates a relative asset cache on root change before repaint", HudAssetRootChange);
            Run("fatal activation is latched across scene and config changes", FatalActivation);
            Run("matching FSM action receives one scoped Nail carrier", NativeAction);
            Run("Native contact routing preserves breakables and Whetstone respects enemy immunity", ParryNativeContacts);
            Run("Offensive roll retries refused HP, Geo and Soul contacts without duplicate damage", OffensiveRollConfirmation);
            Run("Z roll scans native receivers and skips a refused enemy before breaking scenery", LiveOffensiveRoll);
            Run("Z roll uses the enemy hurtbox instead of its attack-range trigger and nearby clutter", LiveEnemyRoll);
            Run("Z roll sends eight damage to an enemy whose contact damage uses the spike code", LiveEnemyContactDamageRoll);
            Run("Z roll confirms GeoRock only when its native Hits counter decreases", LiveGeoRock);
            Run("Z Whetstone retries evasion, honors directional shields and spends on confirmed HP", LiveWhetstone);
            Run("Z keeps native pogo on an immune enemy below the hero", LiveProgressionPogo);
            Run("Z keeps native pogo on actual spikes with the same damage code", LiveSpikePogo);
            Run("Equipment capture clears Cuphead combat commands until release", EquipmentCapture);
            Run("Ground P. Sugar presents a roll only after Dash and releases to Idle", GroundSugarPose);
            Run("two colliders dispatch independently per projectile without bypassing immunity", Immunity);
            Run("Crackshot turret fires independently and Parry changes its role", Turret);
            Run("P. Turret contact deals twelve once and launch targets an enemy", TurretBody);
            Run("Twist-Up EX enforces global 37 damage ceiling across multiple targets", CycloneGlobalCeiling);
            Run("Cyclone ledger accepts all five distinct targets without growing", CycloneLedgerCapacity);
            Run("Chaser executes 0.50s aim lock cadence ramp with instantaneous release reset", ChaserLockCadenceRamp);
            Run("P. Turret executes authentic 37x35 px hover oscillation in frequency, amplitude and phase", TurretHoverOscillation);
            Run("P. Turret parry detects contact at horizontal and vertical extremes and rejects anchor mismatch", TurretParryOscillationContact);
            Run("aerial somersault sphere jump pose is preserved across all 8 shooting angles in midair", AerialSomersaultShootingAngles);
            Run("native hero audio suppression prevents dual playback on dash and hurt", NativeHeroAudioSuppression);
            Run("reentrant P. Turret Parry stops body hits and cannot emit another pellet", TurretReentrantParry);
            Run("grounded consecutive shots actively cycle finger firing animation and restart recoil frames on cadence", GroundedConsecutiveShootingFingerCycle);
            Run("landing from high fall immediately breaks sphere into hard land without delay", LandingFromHighFallBreaksSphereImmediately);
            Run("all nine weapons and EX compensate runtime PPU without changing their authored scale", AllWeaponsProjectilesRenderAtAuthenticPixelScale);
            Run("serialized projectile playback preserves Crackshot FPS, Converge EX ending and volley art variants", AuthoredProjectilePlayback);
            Run("authored muzzle rates, EX dust and Lobber trail variants use the registered effect tracks", WeaponEffectPlayback);
            Run("spawn intro waits for scene and bench control and plays once", SaveLoadIntroWaitsForNativeControl);
            Run("bench poses follow native frames and movement resumes on native release", BenchExitIdle);
            Run("movement, jump, dash and real emission cancel the spawn intro", SpawnIntroInterruptions);
            Run("Whetstone keeps its own body frame through hit-stop and leaves bench poses behind", WhetstonePresentation);
            Run("keyboard routes A to Soul healing, V to EX and B to Super", KeyboardHealExAndSuper);
            Run("native Knight vertical jump, gravity, variable jump and Parry bounce are default with opt-in Cuphead vertical physics", NativeKnightVerticalPhysicsAndOptInCuphead);
            Run("Cuphead Classic HUD renders retro HP, EX cards, SOUL cup, Geo, A/B weapons, Charm and supports legacy fallback", CupheadClassicHudAndFallback);
            Run("Super Arts I/II/III enforce Energy Beam midair hover, Invincibility FX pulse and Giant Ghost spatial bounds", SuperArtsMidairHoverInvincibilityFxAndGhostBounds);
            Run("Aim Lock recovers ghosted keyboard diagonal axis and hot-path pool recycling stays bounded", DiagonalAimLockAndPoolStability);
            Run("CameraFollowPatch tracks fast falls, horizontal dash and top-gate drops without disturbing cinematics", CameraFollowTracksFastFallsTopGatesAndPreservesLockedModes);
            Run("Aim Integrity unifies all 8 directions on ground/air for Z+X+Up+Left and anti-ghosting WASD", AimIntegrityAllEightDirectionsAndAntiGhostingPreset);
            Run("UnrestrictedCombat profile passes through terrain to hit enemies and barrels while preserving Lobber bounces and deduplication", UnrestrictedCombatProfileAndLobberBounces);
            Run("Hallownest HUD renders frameless integrated aesthetic with masks, SOUL vessel, EX cards, Geo, A/B, Charm and Classic fallback", HallownestHudPresentationAndClassicFallback);
            Run("LookForQueueInput transpiler handles 0, 1 and multiple matches without partial injection and preserves native controls when Parry is disabled", LookForQueueInputTranspilerAndParryDisabledFallback);
            Run("Shift+Up+Left+X and Shift+Up+Right+X resolve symmetrically across LeftShift and RightShift", ShiftAimLockUpperDiagonalsSymmetric);
            Run("BounceApexTracker waits for next physics step, tracks ascent to apex, flags inconclusive without upward impulse and handles interruption", BounceApexTelemetryTracksAscentApexInconclusiveAndInterruption);
            Run("LeftControl primary AimLock preserves Shift alternatives and supports all 8 directions, EX and airborne aiming", LeftControlPrimaryAimLockAndShiftFallbackAllEightDirections);
            Run("AimLockToggle enables 3-key Up+Left+X locked diagonal, toggles off on second tap and resets on focus/menu loss", AimLockToggleModeSupportsThreeKeyUpperLeftDiagonalAndResetsSafely);
            Run("ShootAltKey and optional NumPad7 enable upper-left diagonal while preserving arrows and X", AlternateShootKeyAndNumPad7EnableUpperLeftWithoutAlteringArrows);
            Console.WriteLine($"SUMMARY {passed} passed, {failed} failed");
            return failed == 0 ? 0 : 1;
        }

        private static void Run(string label, Action test)
        {
            try { test(); passed++; Console.WriteLine("PASS " + label); }
            catch (Exception error) { failed++; Console.WriteLine("FAIL " + label + ": " + error); }
        }

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
        }

        private static void Near(float value, float expected, string label, float epsilon = .001f) =>
            Check(Math.Abs(value - expected) <= epsilon, $"{label}: observed {value}, expected {expected}");

        private static ModEntry Fixture(string weapon = "Peashooter")
        {
            CupheadAudioSystem.Events.Clear();
            Time.time = Time.fixedTime = Time.unscaledTime = 0;
            Time.deltaTime = Time.fixedDeltaTime = .02f;
            Time.frameCount = 0;
            Physics2D.Cast = null;
            Physics2D.BoxCast = null;
            Physics2D.OverlapBox = null;
            Physics2D.Overlap = null;
            Physics2D.Line = null;
            FixtureCombat.Hits.Clear();
            Input.Down.Clear();
            Input.Held.Clear();
            GameManager.instance = new GameManager();
            var mod = new ModEntry();
            mod.Hero.cState.onGround = true;
            for (int i = 0; mod.Weapons.CurrentWeapon.ToString() != weapon && i < 9; i++)
                mod.Weapons.CycleWeapon();
            Check(mod.Weapons.CurrentWeapon.ToString() == weapon, "weapon selection");
            return mod;
        }

        private static void Basic(string weapon, string asset, int count, int damage, float period, float speedPx)
        {
            Run(weapon + " basic volley and cooldown", () =>
            {
                var m = Fixture(weapon);
                m.Hero.attackQueuing = true;
                m.Weapons.TryShoot(m.Hero);
                Check(m.Trace.Count == count && !m.Hero.attackQueuing, "initial volley clears the native attack queue");
                Check(m.Trace.All(s => s.Stage == "spawn" && s.Weapon == asset && !s.EX && s.Damage == damage && s.Range > 0f && s.Radius > 0f),
                    "initial spawn payload");
                Near(m.Trace[weapon == "Spread" ? count / 2 : 0].Speed, speedPx * m.MotionScale, "reference speed");
                if (weapon == "Spread")
                {
                    Near(m.Trace[0].Speed, .75f * speedPx * m.MotionScale, "outer pellets");
                    Near(m.Trace[1].Speed, .5f * speedPx * m.MotionScale, "inner pellets");
                    Near(m.Trace[0].Range, (375f - 40f) * m.MotionScale, "outer pellet distance");
                    Near(m.Trace[1].Range, (375f - 20f) * m.MotionScale, "inner pellet distance");
                }
                if (weapon == "Spread" || weapon == "Converge")
                {
                    Near(m.Trace[0].Direction.y, -m.Trace[count - 1].Direction.y, "symmetric outer shots");
                    Check(m.Trace[0].Direction.y < -.4f && m.Trace[count / 2].Direction.y == 0f, "distinct fan lanes");
                }
                Time.time = period - .001f;
                m.Hero.attackQueuing = true;
                m.Weapons.TryShoot(m.Hero);
                Check(m.Trace.Count == count && m.Hero.attackQueuing, "cooldown leaves the native attack queue untouched");
                Time.time = period + .001f;
                m.Weapons.TryShoot(m.Hero);
                Check(m.Trace.Count == count * 2 && m.Pool.ActiveCount == count * 2, "second volley");
                Check(!m.Hero.attackQueuing, "successful retry clears the native attack queue");
            });
        }

        private static void Charge()
        {
            var m = Fixture("Charge");
            m.Weapons.HandleAttackInput(m.Hero, true);
            Time.time = .98f;
            m.Weapons.HandleAttackInput(m.Hero, false);
            Check(m.Trace.Single().Damage == 4 && m.Trace.Single().Weapon == "Charge", "partial is the weak variant");
            Time.time = 2f;
            m.Weapons.HandleAttackInput(m.Hero, true);
            Time.time = 3.02f;
            m.Weapons.HandleAttackInput(m.Hero, true);
            Check(m.Trace.Count == 1, "must wait for release");
            m.Weapons.HandleAttackInput(m.Hero, false);
            Check(m.Trace.Last().Damage == 28 && m.Trace.Last().Weapon == "ChargeFull", "full damage is the current adapted value");
            Near(m.Trace.Last().Speed, 1300f * m.MotionScale, "charged speed");
        }

        private static void EX(string weapon, int count, int damage, float speedPx)
        {
            Run(weapon + " EX volley and single-card consumption", () =>
            {
                var m = Fixture(weapon);
                m.Meter.Set(20f);
                m.Weapons.TriggerEXShot(m.Hero);
                Check(m.Trace.Count == count && m.Trace.All(s => s.EX && s.Damage == damage), "EX mapped spawn and payload");
                Near(m.Trace[0].Speed, speedPx * m.MotionScale, "EX speed");
                Near(m.Meter.Value, 0f, "EX costs one card");
                m.Weapons.TriggerEXShot(m.Hero);
                Check(m.Trace.Count == count, "EX rejected with no card");
                if (weapon == "Spread" || weapon == "Chaser")
                    Check(m.Trace.Select(s => Math.Round(Math.Atan2(s.Direction.y, s.Direction.x), 3)).Distinct().Count() == count,
                        "distinct radial directions");
            });
        }

        private static void Capacity()
        {
            var m = Fixture("Spread");
            m.Pool.Capacity = 4;
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 0, "no partial basic fan");
            m.Pool.Capacity = 7;
            m.Meter.Set(20f);
            m.Weapons.TriggerEXShot(m.Hero);
            Check(m.Trace.Count == 0 && m.Meter.Value == 20f, "no partial EX or card loss");
        }

        private static void VolleyRollback()
        {
            var m = Fixture("Spread");
            m.Pool.FailOnSpawn = 2;
            m.Hero.attackQueuing = true;
            m.Weapons.TryShoot(m.Hero);
            Check(m.Pool.ActiveCount == 0 && m.Hero.attackQueuing, "partial normal batch rolled back");
            int initializations = 0;
            m.Atlas.OnProjectile = () =>
            {
                if (++initializations == 3) throw new InvalidOperationException("injected init error");
            };
            m.Meter.Set(20f);
            try
            {
                m.Weapons.TriggerEXShot(m.Hero);
                throw new Exception("expected initialization failure");
            }
            catch (InvalidOperationException error) when (error.Message == "injected init error") { }
            Check(m.Pool.ActiveCount == 0 && m.Meter.Value == 20f, "exception leaves no EX or card spend");
            m.Atlas.OnProjectile = null;
            m.Weapons.TriggerEXShot(m.Hero);
            Check(m.Pool.ActiveCount == 8 && m.Meter.Value == 0f, "retry commits exactly once");
        }

        private static void OrbitRollback()
        {
            var m = Fixture("Chaser");
            m.Weapons.TriggerEXShot(m.Hero);
            m.Pool.FailOnSpawn = 6;
            m.Weapons.TriggerEXShot(m.Hero);
            Check(m.Meter.Value == 20f && m.Pool.ActiveCount == 4, "only the previous volley remains");
            for (int i = 0; i < 45; i++) Step(m, .02f);
            Near(((Vector2)m.Pool.Active[0].transform.position).magnitude, 100f / 55f, "previous orbit was never released");
        }

        private static void VolleyCancelledDuringInit()
        {
            var m = Fixture("Spread");
            CupheadBullet fresh = null;
            int lane = 0;
            m.Atlas.OnProjectile = () =>
            {
                if (++lane != 3) return;
                m.Atlas.OnProjectile = null;
                m.Pool.DespawnAll();
                fresh = CupheadBullet.SpawnPooled(m, m.Hero, Vector3.zero, Vector2.right, 4, 20f, 10f,
                    false, "Peashooter", false, 0f, 0f, null, false);
                Check(CupheadBullet.Spawn(m, m.Hero, Vector3.zero, Vector2.right, 4, 20f, 10f,
                    false, "Peashooter"), "previous lane is rented again in the same callback");
            };
            m.Weapons.TriggerEXShot(m.Hero);
            Check(fresh != null && m.Pool.Active.Contains(fresh) && m.Pool.ActiveCount == 2, "the replacement rentals survive");
            Check(m.Meter.Value == 40f, "the interrupted EX did not spend a card");
            Check(m.Trace.Count(t => t.Weapon == "Peashooter") == 2 && m.Trace.Count(t => t.EX) == 2,
                "dispatch stopped at the interrupted lane");
            Step(m, .02f);
            Check(fresh.transform.position.x > 0f, "new rental kept its original projectile state");
        }

        private static void VolleyReentrantFirstLane()
        {
            var m = Fixture();
            m.Atlas.OnProjectile = () =>
            {
                m.Atlas.OnProjectile = null;
                m.Weapons.TriggerEXShot(m.Hero);
            };
            m.Weapons.TriggerEXShot(m.Hero);
            Check(m.Pool.ActiveCount == 1 && m.Trace.Count == 1 && m.Meter.Value == 20f,
                "only the outer request owns the volley and can debit the card");
        }

        private static void ChargeBuffer()
        {
            var m = Fixture("Charge");
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Weapons.HandleAttackInput(m.Hero, false);
            Time.time = .05f;
            m.Weapons.HandleAttackInput(m.Hero, true);
            Time.time = .15f;
            m.Weapons.HandleAttackInput(m.Hero, false);
            Check(m.Trace.Count == 1, "release is buffered through cadence");
            Time.time = .26f;
            m.Weapons.HandleAttackInput(m.Hero, false);
            m.Weapons.HandleAttackInput(m.Hero, false);
            Check(m.Trace.Count == 2, "release replays once");
            Time.time = .30f;
            m.Weapons.HandleAttackInput(m.Hero, true);
            Time.time = .35f;
            m.Weapons.HandleAttackInput(m.Hero, false);
            m.Weapons.Suspend();
            Time.time = 1f;
            m.Weapons.HandleAttackInput(m.Hero, false);
            Check(m.Trace.Count == 2, "suspension cannot emit a stale charge");
        }

        private static void SourceCharge()
        {
            var m = Fixture("Charge");
            m.UseOriginalChargeDamage.Value = true;
            foreach (float elapsed in new[] { .399f, .40f, .999f, 1f })
            {
                // Use a zero-based clock so the test exercises the exact float threshold.
                Time.time = 0f;
                m.Weapons.Reset();
                m.Weapons.HandleAttackInput(m.Hero, true);
                Time.time = elapsed;
                m.Weapons.HandleAttackInput(m.Hero, false);
            }
            Check(m.Trace.Select(t => t.Damage).SequenceEqual(new[] { 6, 6, 6, 46 }), "binary source damage");
            Check(m.Trace.Take(3).All(t => t.Weapon == "Charge") && m.Trace.Last().Weapon == "ChargeFull", "binary art");
            Near(m.Trace[0].Speed, 1050f * m.MotionScale, "tap projectile speed");
            Near(m.Trace[3].Speed, 1300f * m.MotionScale, "full charge projectile speed");
        }

        private static void VisualIndependentEmission()
        {
            var m = Fixture();
            m.Hero.cState.onGround = false;
            m.Animations.Get("shoot_forward_fire").Frames[0] = null;
            m.Weapons.TryShoot(m.Hero);
            m.Weapons.TriggerEXShot(m.Hero);
            Check(m.Trace.Count == 2 && m.Trace.Any(s => s.EX), "missing art still emits normal and EX");
            Time.time = .3f;
            m.Hero.cState.dashing = true;
            m.Weapons.TryShoot(m.Hero);
            m.Weapons.TriggerEXShot(m.Hero);
            Check(m.Trace.Count == 2 && m.Meter.Value == 20f, "dash lock still blocks both");
            m.Hero.cState.dashing = false;
            m.Hero.hero_state = GlobalEnums.ActorStates.hard_landing;
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 2, "native hard landing still blocks fire");
        }

        private static void HeldCadence()
        {
            var m = Fixture();
            Time.deltaTime = 1f / 60f;
            for (int frame = 0; frame <= 60; frame++)
            {
                Time.time = frame * Time.deltaTime;
                m.Weapons.HandleAttackInput(m.Hero, true);
            }
            Check(m.Trace.Count == 10, "sub-frame remainder prevents systematic rate loss at 60 Hz");
            Time.time = 5f;
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Weapons.HandleAttackInput(m.Hero, true);
            Check(m.Trace.Count == 11, "long stall does not queue multiple shots");
        }

        private static void SpreadShape()
        {
            var m = Fixture("Spread");
            m.Weapons.TryShoot(m.Hero);
            Near((float)Math.Atan2(m.Trace[0].Direction.y, m.Trace[0].Direction.x) * Mathf.Rad2Deg, -30f, "outermost normal ray");
            m.Pool.DespawnAll();
            var wall = Target(0, .5f, true);
            m.Weapons.TriggerEXShot(m.Hero);
            var spikes = m.Trace.Skip(5).ToArray();
            Check(spikes.All(r => ((Vector2)r.Position).magnitude == 0f), "all eight children start at the emission center");
            foreach (var spike in spikes) Near(spike.Range, 100f / 55f, "documented radial distance");
            Physics2D.Cast = (start, radius, dir, max) =>
                dir.x > .99f && start.x + max >= .5f ? new[] { Sample(wall, .5f - start.x) } : null;
            for (int i = 0; i < 4; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 7, "wall truncates only its ray before the distance limit");
            for (int i = 0; i < 8; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 0, "all rays expire at radial limit");
        }

        private static void ConvergeRange()
        {
            var m = Fixture("Converge");
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 3, "three converging shots");
            foreach (var sample in m.Trace) Near(sample.Range, 2000f / 55f, "uniform converted range");
        }

        private static void ConvergeAim()
        {
            var m = Fixture("Converge");
            m.Weapons.TryShoot(m.Hero);
            float outer = (float)Math.Atan2(m.Trace[0].Direction.y, m.Trace[0].Direction.x) * Mathf.Rad2Deg;
            Near(outer, -25f, "unlocked outer lane");
            Input.Held.Add(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Time.time = .23f;
            m.Weapons.TryShoot(m.Hero);
            var locked = m.Trace[3].Direction;
            Near((float)Math.Atan2(locked.y, locked.x) * Mathf.Rad2Deg, -(25f - 21f * .23f / 1.1f), "gradual closure");
            Time.time = 1.1f;
            m.Weapons.TryShoot(m.Hero);
            locked = m.Trace[6].Direction;
            Near((float)Math.Atan2(locked.y, locked.x) * Mathf.Rad2Deg, -4f, "8-degree closed span");
            Input.Held.Remove(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Time.time = 2f;
            m.Weapons.TryShoot(m.Hero);
            var opening = m.Trace[9].Direction;
            Near((float)Math.Atan2(opening.y, opening.x) * Mathf.Rad2Deg, -14.5f, "halfway through 1.8-second opening");
            m.Hero.vertical_input = 1f;
            m.Weapons.TriggerEXShot(m.Hero);
            Near(m.Trace.Last().Direction.x, 0f, "EX zero horizontal component");
            Near(m.Trace.Last().Direction.y, 1f, "EX vertical launch");
        }

        private static void Step(ModEntry m, float dt)
        {
            Time.fixedDeltaTime = dt;
            Time.fixedTime += dt;
            Time.time = Time.fixedTime;
            SuperStep.Invoke(m.Super, null);
            foreach (var bullet in m.Pool.Active.ToArray())
                if (m.Pool.Active.Contains(bullet)) BulletStep.Invoke(bullet, null);
        }

        private static (Vector3 Point, ProjectileSample Start, ProjectileSample Stage) StageAt(string weapon, int rate)
        {
            var m = Fixture(weapon);
            m.Weapons.TryShoot(m.Hero);
            for (int i = 0; i < rate; i++) Step(m, 1f / rate);
            return (m.Pool.Active.Single().transform.position, m.Trace.First(), m.Trace.Last());
        }

        private static void RoundaboutStage()
        {
            var a = StageAt("Roundabout", 50);
            var b = StageAt("Roundabout", 120);
            Check(a.Stage.Stage == "second-stage" && a.Stage.Direction.x < 0f, "reverse");
            Near(a.Stage.Position.x - a.Start.Position.x, 550f / 55f, "550 px from the actual fixture muzzle");
            Near(a.Stage.Position.y - a.Start.Position.y, 50f / 55f, "half lateral turn");
            Near(a.Stage.Speed, 1400f / 55f, "recovered return speed");
            Near(a.Point.x, b.Point.x, "end position both rates");
            Check(a.Start.Damage == 5 && a.Stage.Damage == 8, "return applies calibrated 8 independently of speed");
        }

        private static void RoundaboutReturnDamage()
        {
            var m = Fixture("Roundabout");
            var enemy = Target(1, 10f);
            Physics2D.Cast = (start, radius, direction, max) =>
                direction.x < 0f ? new[] { Sample(enemy, 0) } : null;
            m.Weapons.TryShoot(m.Hero);
            for (int i = 0; i < 40 && m.Pool.ActiveCount != 0; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 8, AttackTypes.Nail),
                "return stage applies the new damage through the same native contract");
        }

        private static void CrackshotStage()
        {
            var m = Fixture("Crackshot");
            m.Weapons.TryShoot(m.Hero);
            for (int i = 0; i < 20 && m.Trace.Count < 2; i++) Step(m, .02f);
            var start = m.Trace.First();
            var stage = m.Trace.Last();
            Check(start.Id == stage.Id && stage.Weapon == "CrackshotHoming" && stage.Damage == 3, "same projectile, new stage");
            Near(stage.Position.x - start.Position.x, 290f / 55f, "split from muzzle");
            Near(stage.Speed, 2500f / 55f, "comet speed");
        }

        private static Vector3 PositionAt(string weapon, int rate)
        {
            var m = Fixture(weapon);
            m.Weapons.TryShoot(m.Hero);
            for (int i = 0; i < rate / 5; i++) Step(m, 1f / rate);
            return m.Pool.Active[0].transform.position;
        }

        private static void FixedSteps()
        {
            foreach (string weapon in new[] { "Lobber", "TwistUp" })
            {
                var a = PositionAt(weapon, 50);
                var b = PositionAt(weapon, 120);
                Near(a.x, b.x, weapon + " x");
                Near(a.y, b.y, weapon + " y");
            }
            Check(PositionAt("TwistUp", 50).y > .5f, "ascends");
        }

        private static void LobberGroundImpact()
        {
            var m = Fixture("Lobber");
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 1 && FixtureCombat.Hits.Count == 0, "flight is harmless before impact");
            var floor = Target(0, 0, true);
            var at = m.Pool.Active[0].transform.position;
            var target = Target(1, at.x);
            target.transform.position = target.Enemy.transform.position = at + new Vector3(.7f, .2f, 0);
            Physics2D.Overlap = (origin, radius) => new[] { target, target };
            Physics2D.Cast = (origin, radius, direction, distance) => new[]
            {
                new RaycastHit2D { collider = floor, distance = .02f, point = at, centroid = at, normal = Vector2.up }
            };
            Step(m, .02f);
            Check(m.Pool.ActiveCount == 0 && FixtureCombat.Hits.Single() == (1, 28, AttackTypes.Spell),
                "first contact applies one explosion hit and recycles the projectile");
        }

        private static void LobberDirect()
        {
            var m = Fixture("Lobber");
            var enemy = Target(1, 2f);
            var allyInBlast = Target(2, 3f);
            var behindWall = Target(3, 4f);
            var wall = Target(0, 3.5f, true);
            m.Weapons.TriggerEXShot(m.Hero);
            Physics2D.Cast = (origin, radius, dir, range) => new[] { Sample(enemy, .1f) };
            Physics2D.Line = (origin, end) => end.x > 3.5f ? new[] { Sample(wall, .1f) } : null;
            Physics2D.Overlap = (origin, radius) =>
            {
                Near(radius, 140f / 55f, "separate Bouncer explosion prefab radius");
                return new[] { enemy, allyInBlast, behindWall };
            };
            Step(m, .02f);
            Check(FixtureCombat.Hits.Select(hit => hit.Id).SequenceEqual(new[] { 1, 2 }) &&
                  FixtureCombat.Hits.All(hit => hit.Damage == 28) && m.Pool.ActiveCount == 0, "direct target deduplicated, wall respected");
        }

        private static void Apex()
        {
            Near(BallisticRules.SliceAtApex(4f, -20f, .4f), .2f, "apex within the slice");
            Near(BallisticRules.SweepContactTime(0f, 20f, .1f, .2f), .1f, "accelerative contact");
            Near(BallisticRules.SweepContactTime(10f, 0f, 1f, .2f), .1f, "linear contact");
            Near(BallisticRules.SweepContactTime(4f, -20f, .3f, .2f), .1f, "decelerating contact");
        }

        private static void LobberBounces()
        {
            foreach (int rate in new[] { 50, 120 })
            {
                var m = Fixture("Lobber");
                m.Hero.cState.onGround = false;
                m.Hero.vertical_input = -1f;
                m.Weapons.TryShoot(m.Hero);
                float floorY = m.Trace.Single().Position.y - .16f;
                var floor = Target(0, 0, true);
                int floorContacts = 0;
                Physics2D.Cast = (start, radius, direction, distance) =>
                {
                    if (direction.y >= 0 || start.y + direction.y * distance > floorY) return null;
                    floorContacts++;
                    return new[]
                    {
                        new RaycastHit2D
                        {
                            collider = floor, distance = (floorY - start.y) / direction.y,
                            centroid = new Vector2(start.x, floorY), point = new Vector2(start.x, floorY - radius),
                            normal = Vector2.up
                        }
                    };
                };
                for (int i = 0; i < 2 * rate && m.Pool.ActiveCount != 0; i++) Step(m, 1f / rate);
                Check(m.Pool.ActiveCount == 0 && floorContacts == 3, "two rebounds and one terminal floor impact");
            }
        }

        private static void FloorGrazeOverlap()
        {
            var m = Fixture();
            m.Weapons.TryShoot(m.Hero);
            var shot = m.Trace.Single();
            var floor = Target(0, shot.Position.x, solid: true);
            floor.transform.position = shot.Position - new Vector3(0f, shot.Radius, 0f);
            var enemy = Target(1, shot.Position.x + .1f);
            Physics2D.Cast = (at, radius, direction, distance) =>
                radius > 0f && at.y <= shot.Position.y + .001f ? new[] { Sample(floor, 0f) } : null;
            Physics2D.Overlap = (at, radius) => new[] { enemy };
            Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 4, AttackTypes.Nail), "the enemy overlaps the unblocked launch");
        }

        private static void OverlapWall()
        {
            var m = Fixture();
            var enemy = Target(1, 1.2f);
            var wall = Target(0, 1.1f, true);
            m.Weapons.TryShoot(m.Hero);
            Physics2D.Overlap = (from, r) => new[] { enemy };
            Physics2D.Line = (from, to) => new[] { Sample(wall, .1f) };
            Step(m, .02f);
            Check(enemy.Enemy.hp == 500, "occluded overlap refused");
        }

        private static void Homing()
        {
            Near(BallisticRules.HomingStep(0f, .4f, 8f, .4f), 1.6f, "ease over whole interval");
            Near(BallisticRules.HomingStep(0f, .2f, 8f, .4f) + BallisticRules.HomingStep(.2f, .2f, 8f, .4f),
                1.6f, "same ease with timestep split");
            var m = Fixture("Chaser");
            m.Weapons.TryShoot(m.Hero);
            var start = m.Trace.Single().Position;
            var immune = Target(1, 2f);
            immune.Enemy.IsInvincible = true;
            var occluded = Target(2, 3f);
            occluded.transform.position = occluded.Enemy.transform.position = new Vector3(3, -2, 0);
            var visible = Target(3, 5f);
            visible.transform.position = visible.Enemy.transform.position = new Vector3(5, 4, 0);
            var wall = Target(0, 2.5f, true);
            Physics2D.Overlap = (at, r) => r > 1f ? new[] { immune, occluded, visible } : null;
            Physics2D.Line = (from, to) => to.y < -.5f ? new[] { Sample(wall, 1f) } : null;
            for (int i = 0; i < 4; i++) Step(m, .02f);
            Check(m.Pool.Active.Single().transform.position.y > start.y, "takes the distant visible, vulnerable target");
            visible.Enemy.IsInvincible = true;
            immune.Enemy.IsInvincible = false;
            immune.transform.position = immune.Enemy.transform.position = new Vector3(6, -0.1f, 0);
            float previousY = m.Pool.Active.Single().transform.position.y;
            for (int i = 0; i < 7; i++) Step(m, .02f);
            Check(m.Pool.Active.Single().transform.position.y < previousY, "reacquires when its prior target becomes immune");
        }

        private static void HandoffHoming()
        {
            var m = Fixture("Chaser");
            var above = Target(1, 2f);
            above.transform.position = above.Enemy.transform.position = new Vector3(2f, 5f, 0);
            Physics2D.Overlap = (at, radius) => radius > 1f ? new[] { above } : null;
            m.Weapons.TryShoot(m.Hero);
            Vector3 origin = m.Trace[0].Position;
            Step(m, .02f);
            Vector3 delta = m.Pool.Active.Single().transform.position - origin;
            float observed = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            Near(observed, .25f, "first angular step integrates 500 deg/sec over the ease window");

            m = Fixture("Crackshot");
            var behind = Target(2, 5f);
            above = Target(3, 8f);
            m.Weapons.TryShoot(m.Hero);
            float axisY = m.Trace[0].Position.y;
            behind.transform.position = behind.Enemy.transform.position = new Vector3(5f, axisY, 0);
            above.transform.position = above.Enemy.transform.position = new Vector3(8f, axisY + 3f, 0);
            Physics2D.Overlap = (at, radius) => radius > 1f ? new[] { behind, above } : null;
            for (int i = 0; i < 18; i++) Step(m, .02f);
            Check(m.Trace.Last().Weapon == "CrackshotHoming" && m.Pool.Active.Single().transform.position.y > axisY,
                "comet ignores the closer target directly behind its 170-degree cone");
        }

        private static void ReboundPulses()
        {
            var m = Fixture("Roundabout");
            m.MotionScale = .005f;
            var targets = Enumerable.Range(1, 9).Select(i => Target(i, i)).ToArray();
            var immune = Target(10, 2);
            immune.Enemy.IsInvincible = true;
            int index = 0;
            Physics2D.Cast = (at, radius, direction, distance) => new[]
            {
                Sample(immune, 0), Sample(targets[index], 0), Sample(targets[index], 0)
            };
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            Check(FixtureCombat.Hits.Count == 1, "immune and duplicate colliders do not spend the budget");
            Vector3 stopped = m.Pool.Active.Single().transform.position;
            for (int i = 0; i < 4; i++) Step(m, .02f);
            Near(m.Pool.Active.Single().transform.position.x, stopped.x, "freeze remains local for 100 ms");
            Check(FixtureCombat.Hits.Count == 1, "frozen projectile cannot hit");
            index = 1;
            for (; index < targets.Length && m.Pool.ActiveCount > 0; index++)
            {
                for (int i = 0; i < 6 && m.Pool.ActiveCount > 0; i++) Step(m, .02f);
            }
            Check(m.Pool.ActiveCount == 0 && FixtureCombat.Hits.Select(h => h.Id).Distinct().Count() == 7 &&
                  FixtureCombat.Hits.Sum(h => h.Damage) == 35, "seven accepted pulses share one 35-damage cap");
        }

        private static void ReboundNativeException()
        {
            var m = Fixture("Roundabout");
            var target = Target(1, 2f);
            target.Enemy.OnHit = () => throw new InvalidOperationException("after native damage");
            m.Weapons.TriggerEXShot(m.Hero);
            var rebound = m.Pool.Active.Single();
            Physics2D.Cast = (at, radius, dir, distance) => new[] { Sample(target, .04f) };
            Step(m, .02f);
            Check(FixtureCombat.Hits.Count == 1, "first pulse landed before the exception");
            float stopped = rebound.transform.position.x;
            Step(m, .02f);
            Check(FixtureCombat.Hits.Count == 1 && rebound.transform.position.x == stopped,
                "spent pulse still produces local freeze");
        }

        private static void ReboundReturn()
        {
            var m = Fixture("Roundabout");
            m.Weapons.TriggerEXShot(m.Hero);
            var rebound = m.Pool.Active.Single();
            float start = rebound.transform.position.x;
            Step(m, .02f);
            float firstAdvance = rebound.transform.position.x - start;
            float before = rebound.transform.position.x;
            Step(m, .02f);
            Check(rebound.transform.position.x - before < firstAdvance, "outbound harmonic step decelerates");
            for (int i = 0; i < 8; i++) Step(m, .02f);
            Near(rebound.transform.position.x - start, Mathf.Sin(Mathf.PI / 4f) * 400f / 55f, "halfway elliptical x");
            Near(rebound.transform.position.y - m.Trace[0].Position.y, Mathf.Sin(Mathf.PI / 4f) * 55f / 55f,
                "halfway sine-eased lateral component");
            float furthest = rebound.transform.position.x;
            for (int i = 0; i < 70 && m.Pool.ActiveCount != 0; i++)
            {
                Step(m, .02f);
                furthest = Math.Max(furthest, rebound.transform.position.x);
            }
            Check(m.Pool.ActiveCount == 0 && rebound.transform.position.x < furthest - .5f, "returns and is caught");
        }

        private static void ReboundSamplesTurn()
        {
            var m = Fixture("Roundabout");
            m.Weapons.TriggerEXShot(m.Hero);
            var shot = m.Pool.Active.Single();
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Vector2 turn = shot.transform.position;
            Vector2 origin = m.Hero.transform.position;
            Vector2 destination = origin + (origin - turn).normalized * (400f / 55f);
            m.Hero.transform.position = new Vector3(0f, 6f, 0f);
            m.Hero.Body.bounds.center = m.Hero.transform.position;
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Vector2 halfway = (turn + destination) * .5f;
            Near(shot.transform.position.x, halfway.x, "sine return halfway x");
            Near(shot.transform.position.y, halfway.y, "mid-leg wheel keeps its sampled heading");
            Check(m.Pool.ActiveCount == 1, "wheel stays active when the player misses the catch");
            m.Hero.Body.bounds.center = shot.transform.position;
            Step(m, .02f);
            Check(m.Pool.ActiveCount == 0, "return can be caught when the player enters its radial reach");
        }

        private static void BasicNativeException()
        {
            var m = Fixture();
            m.Meter.Set(0f);
            var first = Target(1, 1);
            var second = Target(2, 1.1f);
            first.Enemy.OnHit = () => throw new InvalidOperationException("after native damage");
            Physics2D.Cast = (at, radius, direction, distance) =>
                new[] { Sample(first, .02f), Sample(second, .04f) };
            m.Weapons.TryShoot(m.Hero);
            Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 4, AttackTypes.Nail) && m.Pool.ActiveCount == 0,
                "the first hit was applied and must terminate the projectile");
            Near(m.Meter.Value, .5f, "accepted four damage keeps its meter credit");
        }

        private static void ReentrantImpact()
        {
            var m = Fixture();
            m.Weapons.TryShoot(m.Hero);
            var target = Target(1, 2);
            target.Enemy.OnHit = () =>
            {
                m.Pool.DespawnAll();
                Time.time = .5f;
                m.Weapons.TryShoot(m.Hero);
            };
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(target, .1f) };
            Step(m, .02f);
            Check(m.Pool.ActiveCount == 1 && m.Trace.Count == 2, "old hit loop cannot recycle its replacement");
            Check(FixtureCombat.Hits.Count == 1, "replacement does not hit in the same step");
        }

        private static void NestedQueries()
        {
            var m = Fixture("Crackshot");
            m.Weapons.TriggerEXShot(m.Hero);
            var turret = m.Pool.Active.Single();
            for (int i = 0; i < 27; i++) Step(m, .02f);
            Check(turret.CanParryTurret(m.Hero), "turret anchored before radial hit");
            for (int i = 0; m.Weapons.CurrentWeapon.ToString() != "Charge" && i < 9; i++) m.Weapons.CycleWeapon();

            var first = Target(1, 2f);
            var second = Target(2, 3f);
            var other = Target(3, 7f);
            first.Enemy.OnHit = () => turret.LaunchTurret(Vector2.right);
            var radialResults = new[] { first, second };
            var homingResults = new[] { other, other };
            Physics2D.Overlap = (at, radius) =>
                radius >= WeaponProfiles.HomingScanRadius ? homingResults :
                (radius > 2f ? radialResults : null);
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            Check(FixtureCombat.Hits.Select(h => h.Id).SequenceEqual(new[] { 1, 2 }),
                "the radial attack visits only its own snapshot after the native callback");
        }

        private static void SaturatedQueries()
        {
            var m = Fixture("Charge");
            var dense = Enumerable.Range(1, 40).Select(i => Target(i, 2f)).ToArray();
            Physics2D.Overlap = (at, radius) => dense;
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            var expanded = Physics2D.LastOverlapBuffer;
            Check(FixtureCombat.Hits.Count == 40 && expanded.Length > dense.Length,
                "all targets survive buffer saturation");
            Check(expanded.All(c => c == null), "returned overlap results release collider references");
            Physics2D.Overlap = (at, radius) => dense;
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            Check(ReferenceEquals(expanded, Physics2D.LastOverlapBuffer), "dense queries reuse the same backing storage");
        }

        private static void SteadyQueryAllocations()
        {
            var m = Fixture("Converge");
            m.Weapons.TriggerEXShot(m.Hero);
            var bullet = m.Pool.Active.Single();
            var tick = (Action<CupheadBullet>)BulletStep.CreateDelegate(typeof(Action<CupheadBullet>));
            Physics2D.BoxCast = (at, size, angle, axis, distance) => null;
            for (int i = 0; i < 256; i++) tick(bullet);

            // Hold a live beam at the same clock value and measure the query path without
            // scheduler, reflection invocation, test callbacks or Unity's profiler overhead.
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 512; i++) tick(bullet);
            Check(GC.GetAllocatedBytesForCurrentThread() == before && m.Pool.ActiveCount == 1,
                "warmed box checks allocate zero managed bytes in this fixture");
        }

        private static void IdleTurret()
        {
            var m = Fixture("Crackshot");
            int scans = 0;
            Physics2D.Overlap = (at, r) => { if (r > 1f) scans++; return null; };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 30; i++) Step(m, .02f);
            Check(scans == 1, "the anchored turret tries once before its retry interval");
            for (int i = 0; i < 12; i++) Step(m, .02f);
            Check(scans == 2 && m.Pool.ActiveCount == 1, "retry does not consume a shot or the turret");
        }

        private static Collider2D Target(int id, float x, bool solid = false)
        {
            var collider = new Collider2D();
            collider.gameObject.layer = solid ? 8 : 0;
            collider.transform.position = new Vector3(x, 0, 0);
            if (id != 0)
            {
                collider.Enemy = new HealthManager { Id = id };
                collider.Enemy.transform.position = collider.transform.position;
            }
            return collider;
        }

        private static RaycastHit2D Sample(Collider2D collider, float distance) => new RaycastHit2D
        {
            collider = collider, point = collider.transform.position, centroid = collider.transform.position,
            distance = distance, normal = Vector2.left
        };

        private static void Orbit()
        {
            var m = Fixture("Chaser");
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 39; i++) Step(m, .02f);
            var first = m.Pool.Active[0];
            Near(((Vector2)first.transform.position).magnitude, 100f / 55f, "orbit settles at radius");
            m.Weapons.TriggerEXShot(m.Hero);
            foreach (var orbit in m.Pool.Active.Skip(4))
                Near(((Vector2)orbit.transform.position).magnitude, 0f, "new group starts at body");
            var old = first.transform.position;
            Step(m, .02f);
            Near(((Vector2)first.transform.position - (Vector2)old).magnitude, 1500f / 55f * .02f, "released straight movement with no target");
        }

        private static void OrbitExit()
        {
            for (int exit = 0; exit < 3; exit++)
            {
                var m = Fixture("Chaser");
                var center = m.Hero.Body.bounds;
                m.Weapons.TriggerEXShot(m.Hero);
                var first = m.Pool.Active.First();
                if (exit == 0)
                {
                    var enemy = Target(1, 4f);
                    Physics2D.Overlap = (at, r) => r > 2f ? new[] { enemy } : null;
                    Step(m, .02f);
                }
                else if (exit == 1)
                {
                    m.Weapons.HandleAttackInput(m.Hero, true);
                    m.Weapons.HandleAttackInput(m.Hero, false);
                }
                else
                {
                    for (int i = 0; i < 125; i++) Step(m, .02f);
                    Step(m, .02f);
                }
                for (int i = 0; i < 10; i++) Step(m, .02f);
                Check(((Vector2)first.transform.position - (Vector2)center.center).magnitude > 100f / 55f + .1f,
                    "released orb advances away from the orbit radius");
            }
        }

        private static void Radial()
        {
            var m = Fixture("Charge");
            var visible = Target(1, 2f);
            var blocked = Target(2, 3f);
            Physics2D.Overlap = (at, radius) =>
            {
                Near(radius, 119.67706f / 55f, "burst prefab radius");
                Near(at.x, (125f - 14.04756f) / 55f, "burst prefab collider offset");
                return new[] { visible, visible, blocked };
            };
            Physics2D.Line = (from, to) => to.x > 2.5f ? new[] { Sample(Target(0, 2.5f, true), 2.5f) } : null;
            m.Weapons.TriggerEXShot(m.Hero);
            Near(m.Trace.Single().Position.x, 125f / 55f, "burst is offset toward facing");
            Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 26, AttackTypes.Spell), "one unoccluded hit");
            Check(m.Pool.ActiveCount == 1, "burst remains for the source clip");
            for (int i = 0; i < 32; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 0 && FixtureCombat.Hits.Count == 1, "burst lifetime and single hit per target");
        }

        private static void Converge()
        {
            var m = Fixture("Converge");
            m.Hero.vertical_input = 1f;
            Collider2D front = Target(1, 2), behind = Target(2, 5), wall = Target(0, 3, true), below = Target(3, 6);
            Vector3 anchor = default;
            int queries = 0;
            Physics2D.BoxCast = (at, size, angle, dir, length) =>
            {
                queries++;
                Near(size.y, 80f / 55f, "beam cross-section");
                Near(Math.Abs(angle), 90f, "local long axis rotated to world vertical");
                Near(length + size.x, (dir.y > 0 ? 1925f : 75f) / 55f, "asymmetric local endpoints");
                Near(at.y - size.x * .5f * dir.y, anchor.y, "cast starts at anchor, not a rounded end");
                return dir.y > 0 ? new[] { Sample(behind, 5), Sample(wall, 3), Sample(front, 2) } :
                    new[] { Sample(front, 0), Sample(below, 3) };
            };
            m.Weapons.TriggerEXShot(m.Hero);
            anchor = m.Trace.Single().Position;
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Check(queries > 2 && FixtureCombat.Hits.Select(h => h.Id).SequenceEqual(new[] { 1, 3 }) &&
                  FixtureCombat.Hits.All(h => h.Damage == 21), "each half stops at terrain and shares deduplication");
            Check(m.Pool.ActiveCount == 0, "bounded visual/hitbox life");
        }

        private static void PeaExPresentation()
        {
            var m = Fixture();
            var intro = new Sprite { name = "intro", pixelsPerUnit = 3f };
            var loop = new Sprite { name = "loop", pixelsPerUnit = 2f };
            m.Atlas.IntroFrames = new[] { intro, intro, intro };
            m.Atlas.ProjectileFrames = new[] { loop };
            m.Weapons.TriggerEXShot(m.Hero);
            var bullet = m.Pool.Active.Single();
            var renderer = bullet.transform.Find("Visual").GetComponent<SpriteRenderer>();
            var late = typeof(CupheadBullet).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(renderer.sprite == intro, "first displayed frame is the EX intro");
            Near(renderer.transform.localScale.x / intro.pixelsPerUnit, m.Visual.PixelScale, "intro PPU");
            var spawn = m.Trace.Single();
            int casts = 0;
            Physics2D.Cast = (at, radius, axis, length) =>
            {
                if (radius == 0f) return null;
                if (casts++ == 0)
                {
                    Near(at.x - spawn.Position.x, 120f / 55f, "EX collider forward offset");
                    Near(at.y - spawn.Position.y, -5f / 55f, "EX collider vertical offset");
                    Near(radius, 70f / 55f, "EX collider radius");
                }
                return null;
            };
            for (int i = 0; i < 7; i++) Step(m, .02f);
            late.Invoke(bullet, null);
            Check(casts > 0 && renderer.sprite == loop, "EX intro hands off to its flight loop");
            Near(renderer.transform.localScale.x / loop.pixelsPerUnit, m.Visual.PixelScale, "loop PPU");
            var target = Target(7, 6f);
            Physics2D.Cast = (at, radius, axis, length) => radius > 0f ? new[] { Sample(target, .01f) } : null;
            Step(m, .02f);
            Check(CupheadAudioSystem.Events.Count(e => e == "Peashooter/EX-impact") == 1,
                "impact sound only after an accepted pulse");
        }

        private static void ChargeFullContactKeys()
        {
            var m = Fixture("Charge");
            m.Weapons.HandleAttackInput(m.Hero, true);
            Time.time = Time.fixedTime = 1.01f;
            m.Weapons.HandleAttackInput(m.Hero, false);
            Check(m.Trace.Single().Weapon == "ChargeFull", "charged stage launches");
            var observed = new List<Vector2>();
            Physics2D.BoxCast = (at, size, angle, dir, range) => { observed.Add(size); return null; };
            for (int i = 0; i < 8; i++) Step(m, .02f);
            Check(observed.Count == 8 && observed[0].y < observed[4].y, "intro collider grows");
            Near(observed.Last().x, 152.40141f / 55f, "full loop width");
            Near(observed.Last().y, 80f / 55f, "full loop height");
        }

        private static void CycloneContactGeometry()
        {
            var m = Fixture("TwistUp");
            var widths = new List<float>();
            Physics2D.BoxCast = (at, size, angle, dir, range) =>
            {
                Near(angle, 0f, "collider upright while the path rotates");
                widths.Add(size.x);
                return null;
            };
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            Check(widths.Count == 8 && widths.Zip(widths.Skip(1), (a, b) => a < b).All(x => x),
                "tapered lower and upper sections");
            Near(widths[0] / widths[7], 64.5f / 180f, "narrow edge relative to wide edge");
        }

        private static void SecondTurretParry()
        {
            var m = Fixture("Crackshot");
            m.Weapons.TriggerEXShot(m.Hero);
            var previous = m.Pool.Active.Single();
            int id = previous.ProjectileId;
            for (int i = 0; i < 28; i++) Step(m, .02f);
            Check(previous.CanParryTurret(m.Hero) && CupheadAudioSystem.Events.Contains("turret-start/" + id),
                "turret hum starts at deployment");
            m.Meter.Set(100f);
            m.Weapons.TriggerEXShot(m.Hero);
            Check(previous.TurretLaunched && !previous.CanParryTurret(m.Hero) &&
                CupheadAudioSystem.Events.Contains("turret-stop/" + id), "replacement launches the old turret and releases its loop");
            for (int i = 0; i < 8; i++) Step(m, .02f);
            Check(previous.CanParryTurret(m.Hero), "flying turret is parryable only after the source timeout");
            previous.LaunchTurret(Vector2.right);
            Check(!m.Pool.Active.Contains(previous), "second parry consumes the flying turret");
        }

        private static void PeaPulses()
        {
            var m = Fixture();
            var target = Target(1, 2);
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(target, 0), Sample(target, 0) };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Select(h => h.Damage).SequenceEqual(new[] { 8, 8, 9 }) && m.Pool.ActiveCount == 0,
                "three spaced pulses and global 25 cap");
            Check(m.Effects.Effects.Count(effect => effect.Origin == "weapon-ex-contact") == 3,
                "one Peashooter EX spark per accepted pulse");
            m.Pool.DespawnAll();
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            Check(FixtureCombat.Hits.Last().Damage == 8 && FixtureCombat.Hits.Count == 4, "recycled pulse state is fresh");
        }

        private static void PeaGlobalBudget()
        {
            var m = Fixture();
            var enemies = Enumerable.Range(1, 6).Select(n => Target(n, n)).ToArray();
            Physics2D.Cast = (at, radius, direction, max) => enemies.Select(e => Sample(e, 0)).ToArray();
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 12; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Select(h => h.Id).Distinct().Count() == 3 &&
                  FixtureCombat.Hits.Select(h => h.Damage).SequenceEqual(new[] { 8, 8, 9 }) &&
                  m.Pool.ActiveCount == 0, "three distinct targets share the budget");
        }

        private static void PeaLocalFreeze()
        {
            var m = Fixture();
            var target = Target(1, 2);
            var body = m.Hero.GetComponent<Rigidbody2D>();
            body.velocity = new Vector2(2f, 4f);
            Physics2D.Cast = (at, radius, dir, max) => radius > .4f ? new[] { Sample(target, 0) } : null;
            m.Weapons.TriggerEXShot(m.Hero);
            var ex = m.Pool.Active.Single();
            m.Weapons.TryShoot(m.Hero);
            var normal = m.Pool.Active.Last();
            Step(m, .02f);
            float stopped = ex.transform.position.x, moving = normal.transform.position.x;
            Step(m, .02f);
            Step(m, .02f);
            Near(ex.transform.position.x, stopped, "EX remains frozen before .05 seconds");
            Check(normal.transform.position.x > moving && body.velocity.y == 4f, "physics and normal shot remain independent");
            Step(m, .02f);
            Check(ex.transform.position.x > stopped, "EX resumes on first step after its local timer");
        }

        private static void PartialFreezeStep()
        {
            foreach (float dt in new[] { 1f / 50f, 1f / 120f })
            {
                var m = Fixture();
                var enemy = Target(1, 1);
                Physics2D.Cast = (at, radius, direction, distance) => new[] { Sample(enemy, 0f) };
                m.Weapons.TriggerEXShot(m.Hero);
                var shot = m.Pool.Active.Single();
                Step(m, dt);
                float hitTime = Time.fixedTime;
                float hitPosition = shot.transform.position.x;
                Physics2D.Cast = null;
                do { Step(m, dt); } while (Time.fixedTime - hitTime <= .050001f);
                float activeTime = Time.fixedTime - hitTime - .05f;
                Near(shot.transform.position.x - hitPosition, activeTime * 1500f * m.MotionScale,
                    "movement integrates only the active remainder");
            }
        }

        private static void CyclonePath()
        {
            var m = Fixture("TwistUp");
            m.Weapons.TriggerEXShot(m.Hero);
            var start = m.Trace.Single().Position;
            for (int i = 0; i < 10; i++) Step(m, .02f);
            Vector3 delta = m.Pool.Active.Single().transform.position - start;
            float radius = (195f * .2f + (365f - 195f) * .2f * .2f / (2f * 1.8f)) / 55f;
            float angle = (375f * .2f + (185f - 375f) * .2f * .2f / (2f * 1.8f)) * Mathf.Deg2Rad;
            Near(delta.x, radius * Mathf.Cos(angle), "cyclone x(t)");
            Near(delta.y, radius * Mathf.Sin(angle), "cyclone y(t)");
            for (int i = 10; i < 197; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 1, "native lifetime reaches four seconds without a distance cutoff");
            var target = Target(1, 2f);
            Physics2D.Cast = (at, size, heading, distance) => size > 0f ? new[] { Sample(target, 0f) } : null;
            Step(m, .02f);
            Check(FixtureCombat.Hits.Count == 1, "late hit starts a local freeze");
            for (int i = 0; i < 4; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 0, "four-second lifetime still expires during local freeze");
        }

        private static void ImmunePulses(string weapon, int totalDamage, int pulseCount)
        {
            var m = Fixture(weapon);
            m.MotionScale = .002f;
            var target = Target(1, 2);
            target.Enemy.IsInvincible = true;
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(target, 0), Sample(target, 0) };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 80; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Count == 0 && target.Enemy.hp == 500, "no damage through immunity");
            target.Enemy.IsInvincible = false;
            for (int i = 0; i < 80; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Count == pulseCount && target.Enemy.hp == 500 - totalDamage,
                "refused pulses did not spend budget or reserve the identity");
        }

        private static void Cyclone()
        {
            var m = Fixture("TwistUp");
            var target = Target(1, 2);
            m.MotionScale = .002f;
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(target, 0), Sample(target, 0) };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 78; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Select(h => h.Damage).SequenceEqual(new[] { 8, 8, 8, 8, 5 }), "capped spaced hits");
            Check(m.Effects.Effects.Count(effect => effect.Origin == "cyclone-contact") == 5,
                "one authored contact spark per accepted pulse across duplicate colliders");
        }

        private static void Beam()
        {
            var m = Fixture();
            Collider2D near = Target(1, 2), behind = Target(2, 5), wall = Target(0, 3, true);
            var floor = Target(0, 0, true);
            floor.transform.position = new Vector3(0f, -2f, 0f);
            Physics2D.BoxCast = (at, size, angle, dir, max) =>
            {
                Near(at.x, m.Visual.VisualFeet.x + 46.5f * m.Visual.PixelScale, "beam origin");
                Near(at.y, m.Visual.VisualFeet.y + 76f * m.Visual.PixelScale, "beam height above anchor");
                Near(size.y, 460f * m.Visual.PixelScale, "beam vertical contact extent");
                Near(max + size.x, 1532f * m.Visual.PixelScale, "beam length");
                return new[] { Sample(floor, 0), Sample(behind, 5), Sample(wall, 3), Sample(near, 2), Sample(near, 2) };
            };
            m.Meter.Set(100);
            Check(m.Super.TriggerSuper() && m.Meter.Value == 0 && m.Super.LocksHorizontalMovement && StateIs(m, "super_beam"), "beam state");
            for (int i = 0; i < 75; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Count == 0, "beam startup has no damage");
            for (int i = 0; i < 70; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Select(h => h.Damage).SequenceEqual(new[] { 15, 14, 15, 14, 15 }) &&
                  FixtureCombat.Hits.All(h => h.Id == 1), "five legal pulses only");
            Check(m.Effects.BeamImpacts == 5, "one effect per accepted pulse");
            Check(!m.Super.IsExecuting && !m.Super.LocksHorizontalMovement && !StateIs(m, "super_beam"), "beam ownership released");
        }

        private static void Invincibility()
        {
            var m = Fixture();
            m.Super.CycleSuper();
            m.Meter.Set(100);
            Check(m.Super.TriggerSuper() && m.Super.IsInvincible && !m.Super.LocksHorizontalMovement, "Super II active");
            for (int i = 0; i < 232; i++) Step(m, .02f);
            Check(m.Super.IsInvincible && !StateIs(m, "super_invincible"), "effect ends before protection");
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Check(!m.Super.IsInvincible && !m.Super.IsExecuting, "protection expires");
            m.Meter.Set(100);
            Check(m.Super.TriggerSuper(), "restart");
            m.Hero.cState.dead = true;
            SuperUpdate.Invoke(m.Super, null);
            Check(!m.Super.IsExecuting && !StateIs(m, "super_invincible"), "death cancels");
        }

        private static void SuperPause()
        {
            var m = Fixture();
            m.Super.CycleSuper();
            m.Meter.Set(100f);
            Check(m.Super.TriggerSuper(), "protection starts");
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 0, "custom animation denies emission in the active effect phase");
            GameManager.instance.isPaused = true;
            for (int i = 0; i < 50; i++) Step(m, .1f);
            Check(m.Super.IsInvincible && StateIs(m, "super_invincible"), "paused ticks consume no budget");
            GameManager.instance.isPaused = false;
            for (int i = 0; i < 48; i++) Step(m, .1f);
            Check(m.Super.IsInvincible && !StateIs(m, "super_invincible"), "visual and protection budgets are separate");
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 1, "normal fire resumes during the remaining protected interval");
        }

        private static void Ghost()
        {
            var m = Fixture();
            m.Super.CycleSuper();
            m.Super.CycleSuper();
            m.Meter.Set(100);
            var target = Target(1, 4);
            Physics2D.Overlap = (at, radius) => throw new InvalidOperationException("Ghost must not search for enemies");
            Physics2D.OverlapBox = (at, size, angle) =>
            {
                Near(at.y - m.Effects.GhostPoint.y, 175f * m.Visual.PixelScale, "ghost box follows the Cuphead node and collider offset");
                Near(size.x, 200f * m.Visual.PixelScale, "ghost box width");
                Near(size.y, 300f * m.Visual.PixelScale, "ghost box height");
                return new[] { target };
            };
            Check(m.Super.TriggerSuper() && m.Effects.GhostActive, "ghost begins");
            for (int i = 0; i < 130; i++) Step(m, .02f);
            Check(m.Effects.GhostAge < 0f && FixtureCombat.Hits.Count == 0, "summon stays harmless before animation event");
            var start = m.Effects.GhostPoint;
            Input.Held.Add(KeyCode.UpArrow);
            for (int i = 0; i < 30; i++) Step(m, .02f);
            Near(m.Effects.GhostPoint.x, start.x, "upward input wins over nearby enemies");
            Check(m.Effects.GhostPoint.y > start.y && FixtureCombat.Hits.Any(h => h.Id == 1), "steering and damage start after the intro");
            Input.Held.Clear();
            var released = m.Effects.GhostPoint;
            for (int i = 0; i < 10; i++) Step(m, .02f);
            Near(m.Effects.GhostPoint.x, released.x, "neutral retains heading");
            Check(m.Effects.GhostPoint.y > released.y, "ghost keeps moving in the previous direction");
            for (int i = 0; i < 230; i++) Step(m, .02f);
            Check(m.Super.IsExecuting && m.Effects.GhostActive, "ghost stays active through the fast phase");
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Check(!m.Super.IsExecuting && !m.Effects.GhostActive && FixtureCombat.Hits.Count == 26 &&
                FixtureCombat.Hits.Sum(h => h.Damage) == 132, "5.6-second window samples 5.1 damage at 0.22-second intervals");

            m.Meter.Set(100);
            Check(m.Super.TriggerSuper(), "ghost restarts");
            m.Hero.cState.transitioning = true;
            Step(m, .02f);
            Check(!m.Super.IsExecuting && !m.Effects.GhostActive && FixtureCombat.Hits.Count == 26, "transition cleanup");
        }

        private static CupheadParryEngine BeginParry(ModEntry m)
        {
            var engine = m.Parry.Engine;
            Check(engine.TryStart(0, false, false, true) && engine.ObserveContact(.01f, true) == ParryOutcome.Hit &&
                  engine.TryBeginFreeze(.01d, false), "fixture parry starts");
            return engine;
        }

        private static void FrozenBlocks()
        {
            var m = Fixture();
            var engine = BeginParry(m);
            m.Meter.Set(100);
            m.Weapons.TryShoot(m.Hero);
            m.Weapons.TriggerEXShot(m.Hero);
            Check(!m.Super.TriggerSuper() && m.Trace.Count == 0 && m.Meter.Value == 100, "all attacks blocked while frozen");
            Check(engine.AdvanceFreeze(.20, ParryInput.None) && engine.CompleteRecovery(), "clock releases");
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 1, "attack allowed again");
        }

        private static void BufferedShot()
        {
            var m = Fixture();
            var engine = BeginParry(m);
            engine.AdvanceFreeze(.10, ParryInput.Jump | ParryInput.Dash | ParryInput.Shoot);
            Check(engine.AdvanceFreeze(.20, ParryInput.None) && engine.CompleteRecovery(), "one recovery");
            m.Inputs.PollInput();
            Check(m.Trace.Count == 0, "shot waits for native edges");
            Check(engine.TakeInput(ParryInput.Jump) && engine.TakeInput(ParryInput.Dash), "native edges can advance");
            m.Inputs.PollInput();
            m.Inputs.PollInput();
            Check(m.Trace.Count == 1 && !engine.HasReplay, "shot replays once");
        }

        private static void Direction()
        {
            var m = Fixture();
            m.Hero.move_input = -1f;
            m.Hero.vertical_input = -1f;
            m.Hero.cState.onGround = false;
            var d = m.Inputs.ReadAim().Direction;
            Near(d.x, -.707107f, "air x");
            Near(d.y, -.707107f, "air y");
            m.Hero.cState.onGround = true;
            Near(m.Inputs.ReadAim().Direction.y, 0f, "ground crouch");
            var actions = m.Hero.inputHandler.inputActions;
            m.Hero.playerData.hasSpell = true;
            actions.cast.IsPressed = actions.cast.WasPressed = true;
            m.Inputs.PollInput();
            Check(m.Trace.Count == 0, "unmodified Cast is reserved for the spell");
            m.CupheadGamepadModifier.Value = KeyCode.LeftShift;
            Input.Held.Add(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Check(m.Trace.Single().EX, "explicit chord fires EX");
        }

        // Read-only observations. Running the same executable source against the two
        // Git trees reports changes without making old behavior a requirement.
        private static int Compare()
        {
            var m = Fixture();
            m.Hero.cState.onGround = false;
            Input.Held.Add(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Console.WriteLine(FormattableString.Invariant($"aim_lock_air_run_speed={RunThroughMovePatch(m.Hero):F5}"));
            m.Hero.cState.onGround = true;
            Console.WriteLine(FormattableString.Invariant($"aim_lock_ground_run_speed={RunThroughMovePatch(m.Hero):F5}"));

            m = Fixture();
            m.Weapons.TryShoot(m.Hero);
            Time.time = .10f;
            Console.WriteLine($"peashooter_shooting_at_100ms={m.Weapons.Shooting}");
            Time.time = .108f;
            m.Weapons.TryShoot(m.Hero);
            Time.time = .112f;
            m.Weapons.TryShoot(m.Hero);
            Console.WriteLine($"peashooter_volleys_at_112ms={m.Trace.Count}");

            m = Fixture();
            m.Hero.cState.onGround = false;
            m.Hero.cState.casting = true;
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Visual.Tick();
            Console.WriteLine($"rising_with_held_shot_without_emission_pose={PoseState.GetValue(m.Visual)}");

            m = Fixture();
            var jar = Target(0, 1);
            var jarFsm = jar.gameObject.AddComponent<PlayMakerFSM>();
            jarFsm.FsmName = "Bottle Control";
            jarFsm.Fsm.ActiveState = State("NAIL HIT");
            var dispatched = new ImpactHistory(4);
            int transitions = 0;
            jarFsm.OnEvent = name =>
            {
                if (!jarFsm.Fsm.ActiveState.Transitions.Any(t => t.EventName == name)) return;
                transitions++;
                // Deliberately scripted second state to detect fall-through between events.
                jarFsm.Fsm.ActiveState = transitions == 1 ? State("HIT") : State();
            };
            bool accepted = Contact(m, jar, dispatched, AttackTypes.Nail);
            string events = string.Join(",", jarFsm.Events);
            Console.WriteLine($"grub_shape_dispatched={accepted};events={events};scripted_transitions={transitions}");

            var generic = Target(0, 1);
            var genericFsm = generic.gameObject.AddComponent<PlayMakerFSM>();
            genericFsm.FsmName = "Unrelated Control";
            genericFsm.Fsm.ActiveState = State("TAKE DAMAGE");
            bool acceptedGeneric = Contact(m, generic, new ImpactHistory(4), AttackTypes.Spell);
            Console.WriteLine($"generic_state_dispatched={acceptedGeneric};events={string.Join(",", genericFsm.Events)}");

            var noTransition = Target(0, 1);
            var ignored = noTransition.gameObject.AddComponent<PlayMakerFSM>();
            ignored.FsmName = "Bottle Control";
            ignored.Fsm.ActiveState = State();
            Console.WriteLine($"idle_bottle_dispatched={Contact(m, noTransition, new ImpactHistory(4), AttackTypes.Nail)}");
            HudObservations();

            m = Fixture("Roundabout");
            var enemy = Target(1, 2);
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(enemy, 0) };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 30; i++) Step(m, .02f);
            Console.WriteLine($"roundabout_ex_damage_at_persistent_contact={string.Join(",", FixtureCombat.Hits.Select(h => h.Damage))}");

            m = Fixture("Converge");
            m.Hero.vertical_input = 1;
            m.Weapons.TryShoot(m.Hero);
            var openFan = m.Trace.Select(p => p.Direction.x).ToArray();
            m.Pool.DespawnAll();
            Input.Held.Add(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Time.time = .24f;
            m.Weapons.TryShoot(m.Hero);
            bool sameAngles = openFan.SequenceEqual(m.Trace.Skip(3).Select(p => p.Direction.x));
            Console.WriteLine($"converge_same_fan_with_lock={sameAngles}");
            return 0;
        }

        private static int Benchmark()
        {
            var m = Fixture("Peashooter");
            var enemy = Target(1, 2);
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(enemy, 0) };

            for (int i = 0; i < 500; i++)
            {
                Time.time = i * 0.02f;
                m.Weapons.TryShoot(m.Hero);
                Step(m, 0.02f);
                m.Visual.Tick();
            }

            int iterations = 10000;
            double[] frameTimesUs = new double[iterations];
            var sw = new System.Diagnostics.Stopwatch();
            var frameSw = new System.Diagnostics.Stopwatch();

            int gen0Before = GC.CollectionCount(0);
            int gen1Before = GC.CollectionCount(1);
            int gen2Before = GC.CollectionCount(2);
            long bytesBefore = GC.GetAllocatedBytesForCurrentThread();
            long memBefore = GC.GetTotalMemory(false);

            sw.Start();
            for (int i = 0; i < iterations; i++)
            {
                frameSw.Restart();
                Time.time = (500 + i) * 0.02f;
                m.Weapons.TryShoot(m.Hero);
                Step(m, 0.02f);
                m.Visual.Tick();
                frameSw.Stop();
                frameTimesUs[i] = frameSw.Elapsed.TotalMilliseconds * 1000.0;
            }
            sw.Stop();

            long bytesAfter = GC.GetAllocatedBytesForCurrentThread();
            long memAfter = GC.GetTotalMemory(false);
            int gen0After = GC.CollectionCount(0);
            int gen1After = GC.CollectionCount(1);
            int gen2After = GC.CollectionCount(2);

            Array.Sort(frameTimesUs);
            double minUs = frameTimesUs[0];
            double maxUs = frameTimesUs[iterations - 1];
            double p50Us = frameTimesUs[(int)(iterations * 0.50)];
            double p95Us = frameTimesUs[(int)(iterations * 0.95)];
            double p99Us = frameTimesUs[(int)(iterations * 0.99)];
            double avgUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iterations;
            double fps = iterations / sw.Elapsed.TotalSeconds;

            Console.WriteLine("==================== ATHENA PERFORMANCE BENCHMARK ====================");
            Console.WriteLine(FormattableString.Invariant($"iterations={iterations}"));
            Console.WriteLine(FormattableString.Invariant($"total_time_ms={sw.Elapsed.TotalMilliseconds:F2}"));
            Console.WriteLine(FormattableString.Invariant($"throughput_fps={fps:F0}"));
            Console.WriteLine(FormattableString.Invariant($"avg_frame_time_us={avgUs:F2}"));
            Console.WriteLine(FormattableString.Invariant($"min_frame_time_us={minUs:F2}"));
            Console.WriteLine(FormattableString.Invariant($"p50_frame_time_us={p50Us:F2}"));
            Console.WriteLine(FormattableString.Invariant($"p95_frame_time_us={p95Us:F2}"));
            Console.WriteLine(FormattableString.Invariant($"p99_frame_time_us={p99Us:F2}"));
            Console.WriteLine(FormattableString.Invariant($"max_frame_time_us={maxUs:F2}"));
            Console.WriteLine(FormattableString.Invariant($"gen0_collections={gen0After - gen0Before}"));
            Console.WriteLine(FormattableString.Invariant($"gen1_collections={gen1After - gen1Before}"));
            Console.WriteLine(FormattableString.Invariant($"gen2_collections={gen2After - gen2Before}"));
            Console.WriteLine(FormattableString.Invariant($"allocated_bytes_per_frame={(double)(bytesAfter - bytesBefore) / iterations:F2}"));
            Console.WriteLine(FormattableString.Invariant($"net_memory_delta_bytes={memAfter - memBefore}"));
            Console.WriteLine("======================================================================");
            return 0;
        }

        private static FsmState State(params string[] names) => new FsmState
        {
            Transitions = names.Select(n => new FsmTransition { EventName = n }).ToArray()
        };

        private static bool Contact(ModEntry m, Collider2D collider, ImpactHistory history, AttackTypes attack)
        {
            var hit = CupheadCombatSystem.CreateHit(m.Hero, 4, attack, Vector2.right);
            return CupheadCombatSystem.HitTarget(m.Hero, collider, collider.transform.position, m.SuperContact, history, hit, false);
        }

        private static float RunThroughMovePatch(HeroController hero)
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var patch = typeof(SourceRunPatch);
            object[] prefix = { hero, hero.move_input, null };
            patch.GetMethod("Prefix", flags).Invoke(null, prefix);
            try { return hero.RUN_SPEED; }
            finally { patch.GetMethod("Finalizer", flags).Invoke(null, new[] { hero, prefix[2], null }); }
        }

        private static void AimLockMotion()
        {
            var m = Fixture();
            m.Hero.cState.onGround = false;
            Input.Held.Add(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Near(RunThroughMovePatch(m.Hero), 490f / 55f, "origin horizontal run speed while airborne");
            m.Hero.cState.onGround = true;
            Near(RunThroughMovePatch(m.Hero), 0f, "ground aim lock");
            Near(m.Hero.RUN_SPEED, 8f, "original host parameter restored");
            m.Hero.cState.onGround = false;
            m.Meter.Set(100);
            Check(m.Super.TriggerSuper(), "beam starts");
            Near(RunThroughMovePatch(m.Hero), 0f, "beam independently owns horizontal lock");
            m.Super.CancelSuper();
            Near(RunThroughMovePatch(m.Hero), 490f / 55f, "air lock released");

            Input.Held.Clear();
            m.Inputs.PollInput();
            m.Hero.cState.onGround = true;
            m.Hero.move_input = 1f;
            m.Hero.vertical_input = -1f;
            Near(RunThroughMovePatch(m.Hero), 0f, "down diagonal stops the Cuphead motor");
            m.Hero.cState.inWalkZone = true;
            Near(RunThroughMovePatch(m.Hero), 8f, "native walk-zone settings stay in charge");
        }

        private static void JumpReleaseMotion()
        {
            var m = Fixture();
            m.VerticalPhysicsProfile.Value = VerticalMotionProfile.Cuphead;
            var hero = m.Hero;
            hero.cState.onGround = false;
            var body = hero.GetComponent<Rigidbody2D>();
            var patch = typeof(SourceJumpReleasePatch);
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var prefix = patch.GetMethod("Prefix", flags);
            var finalizer = patch.GetMethod("Finalizer", flags);
            Time.fixedDeltaTime = .02f;

            void Release(bool source)
            {
                body.velocity = new Vector2(3f, 19f);
                if (source) m.Host.BeginSourceAscent();
                object[] args = { hero, null };
                prefix.Invoke(null, args);
                Check(hero.JUMP_STEPS_MIN == (source ? 1 : 3), "minimum hold only changes with source ownership");
                body.velocity = new Vector2(3f, 0f); // HeroController.JumpReleased cancels ascent.
                finalizer.Invoke(null, new[] { hero, args[1], null });
                Near(body.velocity.y, source ? 19f : 0f, "restored vertical velocity");
                Near(body.velocity.x, 3f, "horizontal velocity");
                Check(hero.JUMP_STEPS_MIN == 3, "host minimum hold was restored");
            }

            Release(false);
            Release(true);
        }

        private static void NativeKnightVerticalPhysicsAndOptInCuphead()
        {
            var m = Fixture();
            var hero = m.Hero;
            hero.cState.onGround = false;
            var body = m.Host.Body;
            body.gravityScale = 0.79f;
            Time.fixedDeltaTime = 0.02f;

            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var jumpPrefix = typeof(SourceJumpPatch).GetMethod("Prefix", flags);
            var jumpFinalizer = typeof(SourceJumpPatch).GetMethod("Finalizer", flags);
            var releasePrefix = typeof(SourceJumpReleasePatch).GetMethod("Prefix", flags);
            var releaseFinalizer = typeof(SourceJumpReleasePatch).GetMethod("Finalizer", flags);

            // 1. Default S03 Natural Hybrid mode: +4% initial impulse (+6.3% height), 100% natural native gravity & hold
            Check(m.VerticalPhysicsProfile.Value == VerticalMotionProfile.Hybrid, "Hybrid vertical profile is the default");
            object[] jumpArgs = { hero, null };
            jumpPrefix.Invoke(null, jumpArgs);
            Near(hero.JUMP_SPEED, 18f * CupheadMotor.HybridJumpSpeedMultiplier, "Natural Hybrid applies gentle +4% impulse");
            Check(hero.JUMP_STEPS == 8, "Natural Hybrid preserves native JUMP_STEPS hold window");
            jumpFinalizer.Invoke(null, new[] { hero, jumpArgs[1], null });

            body.velocity = new Vector2(2f, 18f);
            m.Host.BeginSourceAscent();
            object[] releaseArgs = { hero, null };
            releasePrefix.Invoke(null, releaseArgs);
            Check(hero.JUMP_STEPS_MIN == 3, "Natural Hybrid preserves native JUMP_STEPS_MIN");
            body.velocity = new Vector2(2f, 0f);
            releaseFinalizer.Invoke(null, new[] { hero, releaseArgs[1], null });
            Near(body.velocity.y, 0f, "Natural Hybrid preserves native variable jump cut");

            // Free air in Natural Hybrid leaves native gravity untouched (no artificial slam)
            body.velocity = new Vector2(2f, -4f);
            Check(!m.Host.CanUseSourceGravity(), "Natural Hybrid preserves native gravity in free air");
            m.Host.CompletePhysicsStep();
            Check(m.Host.VerticalGravityOwner == "native", "Natural Hybrid reports native gravity ownership");
            Near(body.gravityScale, 0.79f, "Natural Hybrid leaves native gravityScale untouched");
            Near(body.velocity.y, -4f, "Natural Hybrid applies zero artificial gravity slam");

            // Verify vertical accessibility: strictly higher and >= horizontal reach vs bed702f Native
            const float hkJumpSpeed = 16.65f, hkHoldSec = 0.20f, hkNativeG = 36f;
            float nativeH = hkJumpSpeed * hkHoldSec + (hkJumpSpeed * hkJumpSpeed) / (2f * hkNativeG);
            float s03Speed = hkJumpSpeed * CupheadMotor.HybridJumpSpeedMultiplier;
            float s03H = s03Speed * hkHoldSec + (s03Speed * s03Speed) / (2f * hkNativeG);
            float heightGain = (s03H - nativeH) / nativeH;
            Check(heightGain >= 0.05f && heightGain <= 0.08f, "S03 Natural Hybrid height is slightly higher (+5-8%) over Native, got " + heightGain);

            // Hybrid Parry bounce delegates to native HeroController.Bounce()
            var bridge = new ParryBridge(hero, m);
            var engineField = typeof(ParryBridge).GetField("engine", BindingFlags.Instance | BindingFlags.NonPublic);
            var engine = (CupheadParryEngine)engineField.GetValue(bridge);
            engine.TryStart(1f, false, false, false);
            engine.ObserveContact(1.05f, true);
            var completeBounce = typeof(ParryBridge).GetMethod("CompleteBounce", BindingFlags.Instance | BindingFlags.NonPublic);
            body.velocity = new Vector2(0f, -5f);
            completeBounce.Invoke(bridge, null);
            Check(hero.cState.bouncing, "Hybrid Parry bounce invokes native HeroController.Bounce()");
            Near(body.velocity.y, -5f, "Hybrid Parry bounce does not inject custom Cuphead velocity");

            // 2. Native mode: 100% native ascent AND descent
            m.VerticalPhysicsProfile.Value = VerticalMotionProfile.Native;
            hero.cState.bouncing = false;
            body.velocity = new Vector2(2f, -3f);
            Check(!m.Host.CanUseSourceGravity(), "Native profile never overrides gravity");
            m.Host.CompletePhysicsStep();
            Near(body.gravityScale, 0.79f, "Native profile leaves gravityScale untouched on fall");
            Near(body.velocity.y, -3f, "Native profile leaves fall velocity untouched");

            // 3. Cuphead mode: full Cuphead jump, OriginGravity and 1620 px/s Parry impulse
            m.VerticalPhysicsProfile.Value = VerticalMotionProfile.Cuphead;
            Check(m.Host.CanUseSourceGravity(), "Cuphead profile enables full OriginGravity");
            object[] optJumpArgs = { hero, null };
            jumpPrefix.Invoke(null, optJumpArgs);
            Near(hero.JUMP_SPEED, CupheadMotor.JumpSpeed(m.MotionScale), "Cuphead profile applies Cuphead jump speed");
            jumpFinalizer.Invoke(null, new[] { hero, optJumpArgs[1], null });

            engine.TryStart(2f, false, false, false);
            engine.ObserveContact(2.05f, true);
            body.velocity = new Vector2(0f, -5f);
            completeBounce.Invoke(bridge, null);
            Check(!hero.cState.bouncing, "Cuphead Parry bounce clears native bouncing");
            Near(body.velocity.y, ParryRules.BounceVelocity(m.MotionScale), "Cuphead Parry bounce uses 1620 px/s impulse");
        }

        private static void WallIntegration()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var m = Fixture();
            m.VerticalPhysicsProfile.Value = VerticalMotionProfile.Cuphead;
            var hero = m.Hero;
            var s = hero.cState;
            var body = m.Host.Body;
            var box = (BoxCollider2D)hero.Body;
            box.size = new Vector2(1.1f, 1.5f);
            box.offset = new Vector2(.1f, .2f);
            s.onGround = false;
            s.falling = true;
            body.velocity = new Vector2(0f, -3f);
            hero.wallSlidingL = true;
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "contact direction alone leaves normal falling art");

            s.wallSliding = true;
            foreach (bool right in new[] { false, true })
            {
                int side = right ? 1 : -1;
                hero.wallSlidingR = right;
                hero.wallSlidingL = !right;
                hero.transform.localScale = new Vector3(-side, 1f, 1f);
                s.facingRight = !right;
                Time.deltaTime = .2f;
                m.Visual.Tick();
                var sprite = CurrentSprite(m);
                Check(sprite.name == "jump:0" && m.Visual.FacingRight == right, "slide holds the first frame toward the native contact");
                float wallEdge = -side * box.offset.x + side * box.size.x * .5f;
                Near(m.Visual.VisualFeet.x + side * sprite.bounds.max.x * m.Visual.PixelScale, wallEdge, "sprite edge stays on the contact face");
                Near(m.Visual.VisualFeet.y, box.offset.y - box.size.y * .5f, "wall retains vertical foot anchor");
            }
            Check(!m.Host.CanUseSourceGravity(), "native gravity owns wall slide");
            m.Weapons.TryShoot(hero);
            Check(m.Trace.Count == 0, "wall slide has no phantom emission");

            s.wallSliding = false;
            hero.wallSlidingR = false;
            s.jumping = true;
            s.facingRight = false;
            hero.wallLocked = true;
            m.Host.BeginSourceAscent();
            typeof(NativeWallJumpStartPatch).GetMethod("Postfix", flags).Invoke(null, new object[] { hero });
            body.velocity = new Vector2(-8f, 16f);
            hero.animCtrl.animator.CurrentClip.name = "Fall";
            Input.Held.Add(KeyCode.RightArrow);
            m.Visual.Tick();
            Check(StateIs(m, "jump") && !m.Visual.FacingRight, "native launch beats stale fall and opposite aim");
            Near(m.Visual.VisualFeet.x, -box.offset.x, "wall jump restores centered anchor");
            m.Weapons.TryShoot(hero);
            Check(m.Trace.Single().Direction.x > .99f && m.LastEmission.Muzzle.x > m.Visual.VisualFeet.x &&
                !m.Visual.FacingRight, "native launch facing does not flip the directional muzzle");
            Check(!m.Host.TryGetSourceAscent(out _), "native jump clears any inherited Cuphead jump release");
            hero.wallLocked = false;
            Check(!m.Host.CanUseSourceGravity(), "unlocking horizontal movement leaves vertical wall jump native");
            var jumpPatch = typeof(SourceJumpPatch);
            object[] jumpArgs = { hero, null };
            jumpPatch.GetMethod("Prefix", flags).Invoke(null, jumpArgs);
            Near(hero.JUMP_SPEED, 18f, "held wall jump keeps native impulse even after unlock");
            jumpPatch.GetMethod("Finalizer", flags).Invoke(null, new[] { hero, jumpArgs[1], null });

            s.jumping = false;
            typeof(NativeWallJumpEndPatch).GetMethod("Postfix", flags).Invoke(null, new object[] { hero });
            body.velocity = new Vector2(-8f, -2f);
            m.Host.CompletePhysicsStep();
            Near(body.velocity.x, -8f, "free air handoff preserves horizontal velocity");
            Check(body.gravityScale == 0f && body.velocity.y < -2f, "Cuphead gravity resumes on the first free step");
            m.Host.RestoreGravity();
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend") && m.Visual.FacingRight, "released wall returns to normal falling art and aim");

            s.wallSliding = true;
            hero.wallSlidingR = true;
            s.dashing = true;
            Time.time = 1f;
            m.Visual.Tick();
            m.Weapons.TryShoot(hero);
            Check(StateIs(m, "dash_air") && !m.Visual.FacingRight && m.Trace.Count == 1, "dash takes priority over lingering slide and blocks shots");
            s.dashing = false;
            m.Visual.Tick();
            Check(CurrentSprite(m).name == "jump:0" && m.Visual.FacingRight, "dash end can reattach on the native side");
        }

        private static void AirPoses()
        {
            var m = Fixture();
            m.Hero.cState.onGround = false;
            m.Hero.cState.casting = true;
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Visual.Tick();
            Check(StateIs(m, "jump"), "held without an emission retains rising pose");
            m.Hero.cState.falling = true;
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "free fall retains descending pose");
            m.Hero.cState.casting = false;
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "actual emission maintains somersault ball descent pose during ordinary fall");
            m.Parry.PoseActive = true;
            m.Visual.Tick();
            Check(StateIs(m, "parry"), "Parry beats firing and falling");
            m.Parry.PoseActive = false;
            m.Hero.cState.dashing = true;
            m.Visual.Tick();
            Check(StateIs(m, "dash_air"), "air dash beats firing and falling");
            m.Hero.cState.dashing = false;
            m.Hero.transitionState = GlobalEnums.HeroTransitionState.DROPPING_DOWN;
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "cinematic drop beats firing");
            m.Hero.cState.onGround = true;
            m.Visual.Tick();
            Check(StateIs(m, "hard_land"), "cinematic landing completes after the drop");
            Time.deltaTime = 0.05f;
            for (int i = 0; i < 8; i++) { Time.frameCount++; Time.time += Time.deltaTime; m.Visual.Tick(); }
            Check(StateIs(m, "idle"), "landing transitions cleanly to idle");
            m.Hero.transitionState = GlobalEnums.HeroTransitionState.WAITING;

            // Mid-air shooting & airborne transitions
            m.Hero.cState.onGround = false;
            m.Hero.cState.falling = false;
            m.Visual.Tick();
            Check(StateIs(m, "jump"), "mid-air rising without shot plays jump");
            m.Hero.cState.casting = false;
            Time.frameCount++;
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Visual.Tick();
            Check(StateIs(m, "jump"), "airborne fire while rising maintains somersault ball jump pose");
            m.Visual.Tick();
            Check(StateIs(m, "jump"), "continuous airborne fire maintains somersault ball jump pose without resetting");
            // Cease shooting in mid-air
            m.Weapons.HandleAttackInput(m.Hero, false);
            Time.time += 0.3f;
            m.Visual.Tick();
            Check(StateIs(m, "jump"), "ceasing fire while rising returns to jump");
            m.Hero.cState.falling = true;
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "falling in mid-air plays jump_descend");
            // Touchdown to ground while shooting transitions to ground shoot pose
            m.Hero.cState.onGround = true;
            m.Hero.cState.falling = false;
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Visual.Tick();
            Check(StateIs(m, "shoot_forward_fire") || StateIs(m, "shoot_forward_hold"), "touchdown to ground while shooting switches to ground shoot pose");
            // Releasing shoot on ground transitions to idle
            m.Weapons.HandleAttackInput(m.Hero, false);
            Time.time += 0.3f;
            m.Visual.Tick();
            Check(StateIs(m, "idle"), "landing on ground without fire returns to idle");
        }

        private sealed class HudScene
        {
            internal readonly ModEntry Mod = Fixture();
            internal readonly GameObject Canvas = new GameObject("Canvas"), Health = new GameObject("Health"),
                Soul = new GameObject("Soul Orb"), Geo = new GameObject("Geo Counter");
            internal readonly Renderer HealthMask, SoulOrb, GeoCounter;
            internal readonly MethodInfo Late = typeof(UIManager).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

            internal HudScene(bool soulAvailable)
            {
                Health.transform.SetParent(Canvas.transform, false);
                HealthMask = Health.AddComponent<Renderer>();
                Soul.transform.SetParent(Canvas.transform, false);
                SoulOrb = Soul.AddComponent<Renderer>();
                Geo.transform.SetParent(Canvas.transform, false);
                GeoCounter = Geo.AddComponent<Renderer>();
                var soulFsm = Soul.AddComponent<PlayMakerFSM>();
                GameCameras.instance = new GameCameras
                {
                    hudCanvas = Canvas, soulOrbFSM = soulAvailable ? soulFsm : null
                };
                Mod.UI = new UIManager();
                Mod.UI.Init(Mod);
            }

            internal void LateUpdate() => Late?.Invoke(Mod.UI, null);
        }

        private static void HudPersistence()
        {
            var directory = Directory.CreateTempSubdirectory("origin-hud-");
            try
            {
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "override"));
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 1 });
                var hud = new HudScene(soulAvailable: false);
                hud.Mod.AssetRoot = directory.FullName;
                hud.Mod.HudAssetDirectory.Value = "override";
                var preHidden = hud.Health.AddComponent<Renderer>();
                preHidden.forceRenderingOff = true;
                var acquisition = new GameObject("Max Up 1");
                acquisition.transform.SetParent(hud.Health.transform, false);
                var acquisitionEffect = acquisition.AddComponent<Renderer>();
                hud.LateUpdate();
                var loaded = ImageConversion.LastDecoded;
                Check(hud.HealthMask.forceRenderingOff && hud.HealthMask.enabled, "hide via independent flag");
                Check(!acquisitionEffect.forceRenderingOff, "contextual mask acquisition stays native");
                Check(hud.SoulOrb.enabled && hud.SoulOrb.forceRenderingOff, "Soul rendering is replaced without disabling the host");
                hud.HealthMask.enabled = false;
                hud.HealthMask.forceRenderingOff = false;
                Time.unscaledTime = .02f;
                hud.LateUpdate();
                Check(hud.Health.transform.RendererScans == 1, "no polling when a Soul root is missing");
                Check(hud.HealthMask.forceRenderingOff, "reassert render ownership without rescanning");
                Time.unscaledTime = .51f;
                hud.LateUpdate();
                Check(hud.Health.transform.RendererScans == 2, "refresh reuses storage on its own interval");
                hud.Mod.Hero.playerData.healthBlue = 1;
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff && !hud.HealthMask.enabled && preHidden.forceRenderingOff,
                    "renderer flags remain owned independently during blue health");
                hud.Mod.Hero.playerData.healthBlue = 0;
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff, "plain health owns the mask again");
                hud.Mod.Hero.playerData.equippedCharm_29 = true;
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff, "ordinary masks stay hidden during Hiveblood");
                hud.Mod.Hero.playerData.equippedCharm_29 = false;
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff, "plain health resumes");
                hud.Mod.SuppressNativeHUD.Value = false;
                hud.LateUpdate();
                Check(!hud.HealthMask.forceRenderingOff, "opt-out restores immediately");
                hud.Mod.SuppressNativeHUD.Value = true;
                hud.LateUpdate();
                GameCameras.instance = new GameCameras { hudCanvas = new GameObject("Other canvas") };
                hud.LateUpdate();
                Check(!hud.HealthMask.forceRenderingOff && preHidden.forceRenderingOff, "new camera releases old hierarchy");
                hud.Mod.UI.ReleaseAssets();
                Check(loaded.Destroyed, "loaded texture destroyed");
            }
            finally { directory.Delete(recursive: true); }
        }

        private static void HudFallback()
        {
            var directory = Directory.CreateTempSubdirectory("origin-missing-hud-");
            try
            {
                var hud = new HudScene(soulAvailable: true);
                hud.Mod.AssetRoot = directory.FullName;
                hud.LateUpdate();
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff && hud.SoulOrb.forceRenderingOff &&
                      hud.Health.transform.RendererScans == 1, "missing art uses textual replacement for HP and Soul");
                GUI.LastLabel = null;
                typeof(UIManager).GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud.Mod.UI, null);
                Check(GUI.Labels.Contains("Super 2/5"), "card count remains readable");
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "bad"));
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 0 });
                hud.Mod.HudAssetDirectory.Value = assets.FullName;
                hud.LateUpdate();
                Check(ImageConversion.LastDecoded.Destroyed && hud.HealthMask.forceRenderingOff, "decode failure releases texture while HP remains represented");
            }
            finally { directory.Delete(recursive: true); }
        }

        private static void HudMeter()
        {
            var hud = new HudScene(soulAvailable: true);
            hud.Mod.Meter.Set(45f);
            PaintHud(hud);
            Check(GUI.Labels.Contains("Super 2/5  +25%"), "fallback retains partial cards");
            hud.Mod.Weapons.TriggerEXShot(hud.Mod.Hero);
            PaintHud(hud);
            Check(GUI.Labels.Contains("Super 1/5  +25%"), "EX subtracts a single card");
            hud.Mod.Meter.Set(100f);
            PaintHud(hud);
            Check(GUI.Labels.Contains("Super 5/5"), "full meter remains distinct");
            Check(hud.Mod.Super.TriggerSuper(), "full meter selects Super");
            PaintHud(hud);
            Check(GUI.Labels.Contains("Super 0/5"), "Super clears all five cards");
        }

        private static void UpperLeftHud()
        {
            var directory = Directory.CreateTempSubdirectory("origin-upper-left-hud-");
            try
            {
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "hud"));
                for (int i = 1; i <= 6; i++)
                    File.WriteAllBytes(Path.Combine(assets.FullName, $"hud_ch_card_flip_{i:D4}.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "equip_icon_weapon_peashot_0001.png"), new byte[] { 1 });
                var hud = new HudScene(soulAvailable: true);
                hud.Mod.AssetRoot = directory.FullName;
                hud.Mod.Meter.Set(45f);
                hud.LateUpdate();
                PaintHud(hud);
                Check(hud.HealthMask.forceRenderingOff && hud.SoulOrb.forceRenderingOff && hud.GeoCounter.forceRenderingOff,
                    "all three represented native counters are suppressed");
                Check(GUI.TextureRects.Count(rect => rect.y < 90f && rect.x >= 0f && rect.x < 460f &&
                    rect.y > 0f && rect.y + rect.height <= 90f) == 9, "HP, icon, five slots and two full cards share the upper-left row");
                var partial = GUI.CroppedTextures.Single();
                Near(partial.Draw.height, 7.5f, "one quarter of the third card");
                Near(partial.Draw.y + partial.Draw.height, 83f, "partial card remains inside the slot");
                Near(partial.UV.y, .75f, "top of the rising card is the visible portion");
                PaintHud(hud);
                Near(GUI.CroppedTextures.Single().Draw.height, partial.Draw.height, "repaint count cannot change card fill");
                hud.Mod.SuppressNativeHUD.Value = false;
                PaintHud(hud);
                Check(!hud.HealthMask.forceRenderingOff && !GUI.Labels.Contains("/ 5") && GUI.TextureRects.Count == 8,
                    "native mask opt-out removes the duplicate badge");
                hud.Mod.UI.ReleaseAssets();
            }
            finally { directory.Delete(recursive: true); }
        }

        private static void SoulGauge()
        {
            var hud = new HudScene(soulAvailable: true);
            var data = hud.Mod.Hero.playerData;
            data.MPCharge = 49;
            data.MPReserve = 11;
            data.MPReserveMax = 33;
            PaintHud(hud);
            Near(GUI.TextureRects.Single(r => r.y == 117f && r.width < 214f).width, 214f * 49f / 99f,
                "primary fill matches current Soul");
            Near(GUI.TextureRects.Single(r => r.y == 130f && r.width < 214f).width, 214f / 3f,
                "reserve fill uses its own capacity");
            string before = GUI.Labels.Single(label => label.StartsWith("Super "));
            data.MPCharge = 0;
            data.soulLimited = true;
            PaintHud(hud);
            Check(GUI.TextureRects.All(r => r.y != 117f || r.width == 214f), "empty Soul leaves only the track");
            Check(GUI.Labels.Contains(before) && GUI.Labels.Contains("SOUL   0 / 99  ·  Limited"),
                "restrictions and charge do not change Super progress");
        }

        private static void HudAlignment()
        {
            var hud = new HudScene(soulAvailable: true);
            var data = hud.Mod.Hero.playerData;
            data.geo = 12345;
            data.MPReserveMax = 33;
            data.healthBlue = 2;
            hud.Mod.Meter.Set(45f);
            hud.Mod.UI.ShowNotification("Equipment changed");
            try
            {
                foreach (var (width, height) in new[] { (800, 600), (1280, 720), (2560, 1080), (640, 960) })
                {
                    Screen.width = width;
                    Screen.height = height;
                    PaintHud(hud);
                    var hp = GUI.LabelLayouts.Single(item => item.Text.StartsWith("HP ")).Bounds;
                    var weapon = GUI.LabelLayouts.Single(item => item.Text == "Peashooter").Bounds;
                    var cards = GUI.LabelLayouts.Single(item => item.Text == "Super 2/5  +25%").Bounds;
                    var charm = GUI.LabelLayouts.Single(item => item.Text == "Smoke Bomb").Bounds;
                    Check(hp.y == weapon.y && weapon.y == cards.y && cards.y == charm.y &&
                        hp.x + hp.width < weapon.x && weapon.x + weapon.width < cards.x &&
                        cards.x + cards.width < charm.x, "top-row labels share a baseline and have distinct slots");
                    var geo = GUI.LabelLayouts.Single(item => item.Text == "Geo 12345").Bounds;
                    var soul = GUI.LabelLayouts.Single(item => item.Text.StartsWith("SOUL")).Bounds;
                    var reserve = GUI.LabelLayouts.Single(item => item.Text.StartsWith("Reserve")).Bounds;
                    var special = GUI.LabelLayouts.Single(item => item.Text.StartsWith("Lifeblood")).Bounds;
                    Check(geo.y == soul.y && geo.x + geo.width <= soul.x &&
                        special.y >= reserve.y + reserve.height, "counters and special status do not overlap");
                    foreach (var item in GUI.LabelLayouts)
                        Check(item.Bounds.x >= 0f && item.Bounds.y >= 0f &&
                            (item.Bounds.x + item.Bounds.width) * item.Scale.x <= width + .01f &&
                            (item.Bounds.y + item.Bounds.height) * item.Scale.y <= height + .01f,
                            item.Text + " stays inside the viewport at " + width + "×" + height);
                    var notification = GUI.LabelLayouts.Single(item => item.Text == "Equipment changed");
                    Near(height / notification.Scale.y - notification.Bounds.y, 110f,
                        "notification keeps its bottom margin");
                }
            }
            finally
            {
                Screen.width = 1280;
                Screen.height = 720;
            }
        }

        private static void CupheadClassicHudAndFallback()
        {
            var directory = Directory.CreateTempSubdirectory("origin-classic-hud-");
            try
            {
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "hud"));
                for (int i = 1; i <= 6; i++)
                    File.WriteAllBytes(Path.Combine(assets.FullName, $"hud_ch_card_flip_{i:D4}.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "equip_icon_weapon_peashot_0001.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "equip_icon_weapon_spread_grey_0001.png"), new byte[] { 1 });

                var hud = new HudScene(soulAvailable: true);
                hud.Mod.AssetRoot = directory.FullName;
                hud.Mod.ClassicHUD.Value = true;
                hud.Mod.EquippedWeaponB = ModEntry.Weapon.Spread;
                hud.Mod.IsUsingWeaponB = false;
                var data = hud.Mod.Hero.playerData;
                data.health = 3;
                data.geo = 4321;
                data.MPCharge = 66;
                data.maxMP = 99;
                data.MPReserve = 22;
                data.MPReserveMax = 33;
                hud.Mod.Meter.Set(45f);
                hud.LateUpdate();

                foreach (var (width, height) in new[] { (800, 600), (1280, 720), (2560, 1080), (640, 960) })
                {
                    Screen.width = width;
                    Screen.height = height;
                    PaintHud(hud);
                    Check(hud.HealthMask.forceRenderingOff && hud.SoulOrb.forceRenderingOff && hud.GeoCounter.forceRenderingOff,
                        "Classic HUD suppresses native HP, Soul and Geo when enabled");
                    Check(GUI.Labels.Contains("/ 5"), "Classic HUD shows retro HP capacity");
                    Check(GUI.Labels.Contains("66/99"), "Classic HUD shows SOUL cup readout");
                    Check(GUI.Labels.Contains("Geo 4321"), "Classic HUD shows Geo counter");
                    Check(GUI.Labels.Contains("A") && GUI.Labels.Contains("B") && GUI.Labels.Contains("Peashooter"),
                        "Classic HUD shows A/B weapon slots and active weapon name");
                    Check(GUI.Labels.Contains("Smoke Bomb"), "Classic HUD shows equipped Charm");
                    Near(GUI.CroppedTextures.Single().Draw.height, 7.5f, "Classic HUD renders original partial EX card");
                    foreach (var item in GUI.LabelLayouts)
                        Check(item.Bounds.x >= 0f && item.Bounds.y >= 0f &&
                            (item.Bounds.x + item.Bounds.width) * item.Scale.x <= width + .01f &&
                            (item.Bounds.y + item.Bounds.height) * item.Scale.y <= height + .01f,
                            item.Text + " stays inside viewport in Classic HUD at " + width + "x" + height);
                }

                // Fallback to previous upper-left HUD
                Screen.width = 1280;
                Screen.height = 720;
                hud.Mod.ClassicHUD.Value = false;
                PaintHud(hud);
                Check(GUI.LabelLayouts.Single(item => item.Text == "Peashooter").Bounds.y == 52f,
                    "disabling ClassicHUD restores the previous upper-left HUD");

                // Native HUD restoration preserved
                hud.Mod.ClassicHUD.Value = true;
                hud.Mod.SuppressNativeHUD.Value = false;
                PaintHud(hud);
                Check(!hud.HealthMask.forceRenderingOff && !hud.SoulOrb.forceRenderingOff && !hud.GeoCounter.forceRenderingOff,
                    "disabling SuppressNativeHUD restores native Hollow Knight HUD");

                hud.Mod.UI.ReleaseAssets();
            }
            finally
            {
                Screen.width = 1280;
                Screen.height = 720;
                directory.Delete(recursive: true);
            }
        }

        private static void InvincibilityBodyPresentation()
        {
            var m = Fixture();
            m.Super.SelectSuper(CupheadSuperSystem.SuperType.SuperII_Invincibility);
            m.Meter.Set(100f);
            Check(m.Super.TriggerSuper() && StateIs(m, "super_invincible"), "Invincibility starts its own body clip");
            Time.deltaTime = 1f;
            m.Visual.Tick();
            Check(StateIs(m, "super_invincible"), "body presentation still owns the pose before frame 32");
            Time.deltaTime = .34f;
            m.Visual.Tick();
            Check(StateIs(m, "idle") && m.Super.IsInvincible && m.Super.BlocksWeaponEmission,
                "ending the visual intro preserves the approved combat protection and emission gate");
        }

        private static void SuperArtsMidairHoverInvincibilityFxAndGhostBounds()
        {
            var m = Fixture();
            var hero = m.Hero;
            hero.cState.onGround = false;
            var body = m.Host.Body;
            body.gravityScale = 0.79f;
            Time.fixedDeltaTime = 0.02f;

            // 1. Super I Energy Beam suspends gravity & velocity in midair and restores on cancel
            m.Super.SelectSuper(CupheadSuperSystem.SuperType.SuperI_EnergyBeam);
            m.Meter.Set(100f);
            Check(m.Super.TriggerSuper() && m.Super.SuspendsGravity, "Energy Beam activates midair gravity suspension");
            body.velocity = new Vector2(5f, -12f);
            m.Host.CompletePhysicsStep();
            Near(body.gravityScale, 0f, "Energy Beam zeroes gravityScale while channeling");
            Near(body.velocity.y, 0f, "Energy Beam zeroes vertical fall velocity while channeling");
            m.Super.CancelSuper("test");
            Near(body.gravityScale, 0.79f, "Energy Beam cancellation restores native gravityScale");

            // 2. Super II Invincibility tints Cuphead during FX window and restores white on cancel
            m.Super.SelectSuper(CupheadSuperSystem.SuperType.SuperII_Invincibility);
            m.Meter.Set(100f);
            Check(m.Super.TriggerSuper() && m.Super.IsInvincibleFxActive, "Invincibility FX window active on trigger");
            Time.unscaledTime = 0.10f;
            m.Visual.Tick();
            var renderer = (SpriteRenderer)ReplacementField.GetValue(m.Visual);
            Check(!renderer.color.Equals(Color.white), "Invincibility FX applies golden shimmer tint");
            m.Super.CancelSuper("test");
            m.Visual.Tick();
            Check(renderer.color.Equals(Color.white), "ending Invincibility restores Color.white");

            // 3. Super III Giant Ghost respects spatial bounds around hero
            m.Super.SelectSuper(CupheadSuperSystem.SuperType.SuperIII_GiantGhost);
            m.Meter.Set(100f);
            Check(m.Super.TriggerSuper(), "Giant Ghost triggers");
            var advance = typeof(CupheadSuperSystem).GetMethod("AdvanceGhost", BindingFlags.Instance | BindingFlags.NonPublic);
            var posField = typeof(CupheadSuperSystem).GetField("ghostPosition", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 120; i++) advance.Invoke(m.Super, new object[] { 0.05f, 0.5f + i * 0.05f });
            var pos = (Vector2)posField.GetValue(m.Super);
            Vector2 anchor = m.Visual.VisualFeet;
            Check(Mathf.Abs(pos.x - anchor.x) <= CupheadSuperSystem.GhostMaxHorizontalRange + 0.01f &&
                  Mathf.Abs(pos.y - anchor.y) <= CupheadSuperSystem.GhostMaxVerticalRange + 0.01f,
                "Giant Ghost stays within spatial combat bounds");
            m.Super.CancelSuper("test");
        }

        private static void DiagonalAimLockAndPoolStability()
        {
            var m = Fixture();
            var hero = m.Hero;
            hero.cState.onGround = true;

            // 1. Aim Lock recovers ghosted diagonal axis when keyboard drops one arrow under Shift
            Input.Held.Clear();
            Input.Held.Add(KeyCode.LeftArrow);
            Input.Held.Add(m.Inputs.KeyLockAim);
            hero.inputHandler.inputActions.left.IsPressed = true;
            hero.inputHandler.inputActions.up.IsPressed = true;
            m.Inputs.PollInput();
            var aim = m.Inputs.ReadAim();
            Check(aim.Locked && aim.Direction.x < -0.5f && aim.Direction.y > 0.5f,
                "Aim Lock recovers upper-left diagonal from native action when keyboard chord ghosts");
            Input.Held.Clear();
            hero.inputHandler.inputActions.left.IsPressed = false;
            hero.inputHandler.inputActions.up.IsPressed = false;

            // 2. Bounded pool recycling across 200 spawn/despawn cycles without saturation or leak
            for (int i = 0; i < 200; i++)
            {
                var bullet = m.Pool.Spawn();
                Check(bullet != null, "BulletPool never saturates when recycled");
                m.Pool.Despawn(bullet);
            }
            Check(m.Pool.ActiveCount == 0 && m.Pool.HasCapacity(16),
                "BulletPool returns cleanly to zero active with full capacity");
        }

        private static void CameraFollowTracksFastFallsTopGatesAndPreservesLockedModes()
        {
            var m = Fixture();
            var cam = new GameObject("Camera").AddComponent<CameraController>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var prefix = typeof(CameraFollowPatch).GetMethod("Prefix", flags);
            var finalizer = typeof(CameraFollowPatch).GetMethod("Finalizer", flags);

            // 1. Long fall exceeding native 25 un/s cap raises tracking velocity and restores in Finalizer
            m.Host.Body.velocity = new Vector2(0f, -29.45f);
            object[] args = { cam, null };
            prefix.Invoke(null, args);
            Check(cam.maxVelocityCurrent >= 35f && cam.maxVelocityFalling >= 35f,
                "fast fall raises camera velocity cap above Cuphead terminal fall speed");
            finalizer.Invoke(null, new[] { cam, args[1], null });
            Near(cam.maxVelocityCurrent, 12f, "Finalizer restores maxVelocityCurrent");
            Near(cam.maxVelocityFalling, 25f, "Finalizer restores maxVelocityFalling");

            // 2. Top-gate drop tightens dampTimeY to dampTimeFalling and restores in Finalizer
            m.Hero.transitionState = GlobalEnums.HeroTransitionState.DROPPING_DOWN;
            m.Host.Body.velocity = new Vector2(0f, -14f);
            args = new object[] { cam, null };
            prefix.Invoke(null, args);
            Near(cam.dampTimeY, cam.dampTimeFalling, "top-gate drop tightens vertical camera damping");
            finalizer.Invoke(null, new[] { cam, args[1], null });
            Near(cam.dampTimeY, 0.25f, "Finalizer restores dampTimeY");
            m.Hero.transitionState = GlobalEnums.HeroTransitionState.WAITING_TO_TRANSITION;

            // 3. Cinematics / panning modes are never modified
            cam.mode = CameraController.CameraMode.PANNING;
            m.Host.Body.velocity = new Vector2(0f, -29.45f);
            args = new object[] { cam, null };
            prefix.Invoke(null, args);
            Near(cam.maxVelocityCurrent, 12f, "cinematic PANNING mode is left untouched");
            finalizer.Invoke(null, new[] { cam, args[1], null });

            // 4. Native upper room/lock ceiling clamping (Tutorial_01 yLimit=71.70, Crossroads_01 yLockMax=13.00) is detected and preserved
            Check(CameraFollowPatch.IsUpperCeilingClamped(97.00f, 71.70f, CameraController.CameraMode.FOLLOWING, 71.70f, float.NaN, out float tutCeil),
                "Tutorial_01 opening drop above yLimit=71.70 is recognized as native ceiling clamp");
            Near(tutCeil, 71.70f, "Tutorial_01 ceiling matches yLimit");
            Check(CameraFollowPatch.IsUpperCeilingClamped(31.00f, 13.00f, CameraController.CameraMode.LOCKED, 30.00f, 13.00f, out float crossCeil),
                "Crossroads_01 top-gate drop above yLockMax=13.00 is recognized as native lock ceiling clamp");
            Near(crossCeil, 13.00f, "Crossroads_01 ceiling matches yLockMax");
            Check(!CameraFollowPatch.IsUpperCeilingClamped(60.00f, 65.00f, CameraController.CameraMode.FOLLOWING, 71.70f, float.NaN, out _),
                "Free fall below room ceiling is NOT clamped and receives fast-fall tracking");
        }

        private static void AimIntegrityAllEightDirectionsAndAntiGhostingPreset()
        {
            var m = Fixture();
            var hero = m.Hero;
            hero.cState.onGround = false;

            // 1. Z + X + Up + Left airborne chord resolves exact upper-left diagonal (-0.707, +0.707)
            Input.Held.Clear();
            Input.Held.Add(m.Inputs.KeyJump);
            Input.Held.Add(m.Inputs.KeyShoot);
            Input.Held.Add(KeyCode.UpArrow);
            Input.Held.Add(KeyCode.LeftArrow);
            var aim = m.Inputs.ReadAim();
            Near(aim.Direction.x, -0.70710677f, "Z+X+Up+Left horizontal component");
            Near(aim.Direction.y, 0.70710677f, "Z+X+Up+Left vertical component");
            Check(!aim.FacingRight, "Z+X+Up+Left faces left");

            // 2. When hardware drops UpArrow under Z+Left, native action still recovers upper-left diagonal
            Input.Held.Clear();
            Input.Held.Add(m.Inputs.KeyJump);
            Input.Held.Add(KeyCode.LeftArrow);
            hero.inputHandler.inputActions.left.IsPressed = true;
            hero.inputHandler.inputActions.up.IsPressed = true;
            aim = m.Inputs.ReadAim();
            Check(aim.Direction.x < -0.5f && aim.Direction.y > 0.5f,
                "Z+Left recovers ghosted Up axis from native input actions");
            hero.inputHandler.inputActions.left.IsPressed = false;
            hero.inputHandler.inputActions.up.IsPressed = false;

            // 3. Anti-ghosting WASD preset resolves all 8 directions cleanly in midair and remaps Heal off A -> H
            m.UseAlternativeWASD.Value = true;
            Check(m.Inputs.EffectiveHealKey == KeyCode.H, "UseAlternativeWASD remaps Heal from A to H to avoid conflict");
            var eightDirs = new (KeyCode[] keys, float ex, float ey)[]
            {
                (new[] { KeyCode.D }, 1f, 0f),
                (new[] { KeyCode.W, KeyCode.D }, 0.70710677f, 0.70710677f),
                (new[] { KeyCode.W }, 0f, 1f),
                (new[] { KeyCode.W, KeyCode.A }, -0.70710677f, 0.70710677f),
                (new[] { KeyCode.A }, -1f, 0f),
                (new[] { KeyCode.S, KeyCode.A }, -0.70710677f, -0.70710677f),
                (new[] { KeyCode.S }, 0f, -1f),
                (new[] { KeyCode.S, KeyCode.D }, 0.70710677f, -0.70710677f)
            };
            foreach (var (keys, ex, ey) in eightDirs)
            {
                Input.Held.Clear();
                foreach (var k in keys) Input.Held.Add(k);
                aim = m.Inputs.ReadAim();
                Near(aim.Direction.x, ex, "8-way WASD x for (" + ex + "," + ey + ")");
                Near(aim.Direction.y, ey, "8-way WASD y for (" + ex + "," + ey + ")");
            }
            Input.Held.Clear();
        }

        private static void UnrestrictedCombatProfileAndLobberBounces()
        {
            var m = Fixture("Peashooter");
            m.UnrestrictedCombat.Value = true;
            var wall = Target(0, 1.5f, true);
            var enemy = Target(7, 3.5f);
            Physics2D.Line = (origin, end) => new[] { Sample(wall, 0.5f) };

            // 1. ClipMuzzle and HasLineOfSight bypass terrain obstacles in UnrestrictedCombat
            var muzzle = CupheadCombatSystem.ClipMuzzle(Vector2.zero, new Vector3(3f, 0f, 0f), out var obstruction);
            Check(obstruction == null && muzzle.x == 3f, "UnrestrictedCombat ClipMuzzle does not clip on terrain");
            Check(CupheadCombatSystem.HasLineOfSight(Vector2.zero, new Vector2(4f, 0f), projectile: true),
                "UnrestrictedCombat HasLineOfSight passes through terrain for projectiles");
            Check(!CupheadCombatSystem.HasLineOfSight(Vector2.zero, new Vector2(4f, 0f)),
                "UnrestrictedCombat HasLineOfSight still respects terrain for Parry/Whetstone/Turret");

            // 2. Peashooter passes through solid wall and hits target behind it once (deduplicated)
            m.Weapons.TryShoot(m.Hero);
            Physics2D.Cast = (origin, radius, dir, dist) => new[] { Sample(wall, 0.05f), Sample(enemy, 0.15f) };
            Step(m, 0.02f);
            Check(FixtureCombat.Hits.Count == 1 && FixtureCombat.Hits[0].Id == 7,
                "Peashooter passes through terrain wall and damages target behind it once");

            // 3. Lobber still performs its 2 floor bounces + 1 terminal floor impact in UnrestrictedCombat
            m = Fixture("Lobber");
            m.UnrestrictedCombat.Value = true;
            m.Hero.cState.onGround = false;
            m.Hero.vertical_input = -1f;
            m.Weapons.TryShoot(m.Hero);
            float floorY = m.Trace.Single().Position.y - .16f;
            var floor = Target(0, 0, true);
            int floorContacts = 0;
            Physics2D.Cast = (start, radius, direction, distance) =>
            {
                if (direction.y >= 0 || start.y + direction.y * distance > floorY) return null;
                floorContacts++;
                return new[]
                {
                    new RaycastHit2D
                    {
                        collider = floor, distance = (floorY - start.y) / direction.y,
                        centroid = new Vector2(start.x, floorY), point = new Vector2(start.x, floorY - radius),
                        normal = Vector2.up
                    }
                };
            };
            for (int i = 0; i < 100 && m.Pool.ActiveCount != 0; i++) Step(m, 0.02f);
            Check(m.Pool.ActiveCount == 0 && floorContacts == 3,
                "Lobber preserves two rebounds and one terminal floor impact in UnrestrictedCombat");
        }

        private static void HallownestHudPresentationAndClassicFallback()
        {
            var directory = Directory.CreateTempSubdirectory("origin-hallownest-hud-");
            try
            {
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "hud"));
                for (int i = 1; i <= 6; i++)
                    File.WriteAllBytes(Path.Combine(assets.FullName, $"hud_ch_card_flip_{i:D4}.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "equip_icon_weapon_peashot_0001.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(assets.FullName, "equip_icon_weapon_spread_grey_0001.png"), new byte[] { 1 });

                var hud = new HudScene(soulAvailable: true);
                hud.Mod.AssetRoot = directory.FullName;
                hud.Mod.HudStyle.Value = HudPresentationStyle.Hallownest;
                hud.Mod.EquippedWeaponB = ModEntry.Weapon.Spread;
                var data = hud.Mod.Hero.playerData;
                data.health = 3;
                data.healthBlue = 2;
                data.geo = 8888;
                data.MPCharge = 75;
                data.maxMP = 99;
                data.MPReserve = 33;
                data.MPReserveMax = 66;
                hud.Mod.Meter.Set(45f);
                hud.LateUpdate();

                foreach (var (width, height) in new[] { (800, 600), (1280, 720), (2560, 1080), (640, 960) })
                {
                    Screen.width = width;
                    Screen.height = height;
                    hud.Mod.UI.RevealEquipmentTemporary(3.5f);
                    PaintHud(hud);
                    Check(GUI.TextureRects.All(r => r.width < 500f),
                        "Hallownest Dynamic HUD has no rectangular plaque");
                    Check(GUI.Labels.Contains("/ 5") && GUI.Labels.Contains("SOUL 75/99 (+33)") && GUI.Labels.Contains("Geo 8888"),
                        "Hallownest Dynamic HUD displays HP, SOUL and Geo cleanly");
                    Check(GUI.Labels.Contains("A") && GUI.Labels.Contains("B") && GUI.Labels.Contains("Peashooter") &&
                          GUI.Labels.Contains("Smoke Bomb"), "Hallownest Dynamic HUD reveals A/B weapons and Charm temporarily");
                    Near(GUI.CroppedTextures.Single().Draw.height, 7.5f, "Hallownest Dynamic HUD renders original partial EX card");
                    foreach (var item in GUI.LabelLayouts)
                        Check(item.Bounds.x >= 0f && item.Bounds.y >= 0f &&
                            (item.Bounds.x + item.Bounds.width) * item.Scale.x <= width + .01f &&
                            (item.Bounds.y + item.Bounds.height) * item.Scale.y <= height + .01f,
                            item.Text + " stays inside viewport in Hallownest HUD at " + width + "x" + height);
                }

                // Temporary equipment fades out cleanly after 3.5s
                Screen.width = 1280;
                Screen.height = 720;
                Time.unscaledTime += 4.0f;
                PaintHud(hud);
                Check(!GUI.Labels.Contains("Peashooter") && !GUI.Labels.Contains("Smoke Bomb"),
                    "temporary equipment fades out after reveal window");

                // Simulated Quit_To_Menu rendering failure recovers on new session attach
                var failMethod = typeof(UIManager).GetMethod("FailRendering", BindingFlags.Instance | BindingFlags.NonPublic);
                failMethod.Invoke(hud.Mod.UI, new object[] { new NullReferenceException("GameCameras.get_instance") });
                PaintHud(hud);
                Check(GUI.Labels.Count == 0, "failed render latches off within broken scene");
                hud.Mod.UI.RecoverForNewSession();
                PaintHud(hud);
                Check(GUI.Labels.Contains("/ 5") && GUI.Labels.Contains("Geo 8888"),
                    "RecoverForNewSession restores HUD cleanly on New Game / scene attach");

                // Fallback to Classic HUD works seamlessly
                hud.Mod.HudStyle.Value = HudPresentationStyle.Classic;
                PaintHud(hud);
                Check(GUI.TextureRects.Any(r => r.width >= 550f),
                    "switching HudStyle to Classic restores the Cuphead Classic plaque HUD");

                hud.Mod.UI.ReleaseAssets();
            }
            finally
            {
                Screen.width = 1280;
                Screen.height = 720;
                directory.Delete(recursive: true);
            }
        }

        private static void StableVisualAnchor()
        {
            var m = Fixture();
            var layer = m.Hero.GetComponent<MeshRenderer>();
            layer.sortingLayerID = 4;
            layer.sortingOrder = -3;
            layer.bounds = new Bounds { center = new Vector3(0f, 2f, 0f), extents = Vector3.one };
            m.Visual.Dispose();
            m.Hero.Body.bounds = default;
            using (var visual = new CupheadAnimationSystem(m.Hero, m))
            {
                Near(visual.VisualFeet.y, 1f, "empty collider falls back to the native renderer");
                m.Hero.Body.bounds = new Bounds { extents = new Vector3(.5f, .75f, 0f) };
                visual.Tick();
                Near(visual.VisualFeet.y, -.75f, "restored collider calibrates the feet");
                m.Hero.vertical_input = -1f;
                visual.Tick();
                Near(visual.VisualFeet.y, -.75f, "crouch uses its own silhouette with the unchanged source pivot");
                Check(visual.SortingLayerId == 4 && visual.SortingOrder == -3, "native renderer owns the draw order");
            }

            m = Fixture();
            m.Visual.Dispose();
            m.VisualSize.Value = 1.20f;
            m.VisualY.Value = .08f;
            var box = (BoxCollider2D)m.Hero.Body;
            box.size = new Vector2(.5f, 1.28125f);
            box.offset = new Vector2(.125f, -.75f);
            m.Hero.transform.position = new Vector3(2f, 5f, 0f);
            using (var visual = new CupheadAnimationSystem(m.Hero, m))
            {
                var renderer = (SpriteRenderer)ReplacementField.GetValue(visual);
                Near(visual.VisualFeet.x, 2.125f, "rendered hero transform supplies the box center");
                Near(visual.VisualFeet.y, 5f - 1.390625f + .08f, "local box base wins over stale physics bounds");
                Near(visual.PixelScale, 1.8f / 128f, "the evaluation multiplier scales the idle height to 1.80");

                Vector3 beforeDuck = visual.VisualFeet;
                m.Animations.Get("duck_transition_in").Frames[0].bounds = new Bounds
                {
                    center = new Vector3(0f, 20f, 0f), extents = new Vector3(40f, 34f, 0f)
                };
                m.Hero.vertical_input = -1f;
                visual.Tick();
                Check((string)PoseState.GetValue(visual) == "duck_transition_in" && renderer.sprite.bounds.min.y == -14f,
                    "the source silhouette keeps its own frame-to-frame movement");
                Near(visual.VisualFeet.y, beforeDuck.y, "duck changes the artwork without replanting the feet");

                box.enabled = false;
                m.Hero.transform.localScale = new Vector3(-1f, 1.25f, 1f);
                box.offset = new Vector2(.25f, -.50f);
                m.Hero.vertical_input = 0f;
                visual.Tick();
                Near(visual.VisualFeet.x, 2f - .125f, "mirroring follows the last valid local box center");
                Near(visual.VisualFeet.y, 5f - 1.25f * 1.390625f + .08f, "disabled box retains its last valid base");

                box.enabled = true;
                visual.Tick();
                float expectedY = 5f - 1.25f * (0.5f + 1.28125f / 2f) + .08f;
                Near(visual.VisualFeet.y, expectedY, "re-enabled box refreshes the anchor");
                Near(visual.ParryVisualCenter.y, expectedY + 50f * visual.PixelScale, "Parry keeps its visual reference");
                Check(visual.TryPrepareEmission(m.Inputs.ReadAim(), out Vector3 muzzle), "muzzle is available after re-anchoring");
                Near(muzzle.y, expectedY + 64f * visual.PixelScale, "muzzle retains the authored offset from the same feet");
            }
        }

        private static void HudTransitions()
        {
            var directory = Directory.CreateTempSubdirectory("origin-transition-hud-");
            try
            {
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "hud"));
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 1 });
                var hud = new HudScene(soulAvailable: true);
                hud.Mod.AssetRoot = directory.FullName;
                var hero = hud.Mod.Hero;
                hero.playerData.MPCharge = 42;
                hero.playerData.MPReserve = 8;
                hero.playerData.MPReserveMax = 33;
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff && hud.SoulOrb.forceRenderingOff, "replacement owns ordinary HP and Soul");
                PaintHud(hud);
                Check(GUI.Labels.Contains("Geo 0") && GUI.Labels.Any(text => text.StartsWith("SOUL")), "exclusive HUD preserves both native values");
                hud.Mod.ShowSoulStatus.Value = true;
                hero.controlReqlinquished = true;
                hero.acceptingInput = false;
                PaintHud(hud);
                Check(GUI.Labels.Contains("/ 5") && GUI.Labels.Contains("SOUL   42 / 99") && GUI.Labels.Contains("Reserve   8 / 33"),
                    "input locks do not erase HP, cards or Soul");
                hero.playerData.soulLimited = true;
                PaintHud(hud);
                Check(GUI.Labels.Any(text => text.EndsWith("Limited")) && hud.SoulOrb.forceRenderingOff, "limit is visible");
                hero.cState.transitioning = true;
                hud.LateUpdate();
                PaintHud(hud);
                Check(GUI.Labels.Count == 0 && hud.HealthMask.forceRenderingOff && hud.SoulOrb.forceRenderingOff,
                    "native indicators remain when the custom HUD is withheld");
                hud.Mod.UI.ReleaseAssets();
            }
            finally { directory.Delete(recursive: true); }
        }

        private static void HudRepaintFailure()
        {
            var hud = new HudScene(soulAvailable: true);
            hud.LateUpdate();
            Check(hud.SoulOrb.forceRenderingOff && hud.GeoCounter.forceRenderingOff, "replacement owns native counters");
            GUI.BeforeLabel = () => throw new InvalidOperationException("fixture repaint failure");
            try { PaintHud(hud); }
            finally { GUI.BeforeLabel = null; }
            Check(!hud.SoulOrb.forceRenderingOff && !hud.GeoCounter.forceRenderingOff, "failed repaint releases rendering vetoes");
            hud.LateUpdate();
            Check(!hud.SoulOrb.forceRenderingOff && !hud.GeoCounter.forceRenderingOff, "failed HUD stays available natively");
        }

        private static void HudRepaintTransition()
        {
            var directory = Directory.CreateTempSubdirectory("origin-repaint-hud-");
            try
            {
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "hud"));
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 1 });
                var hud = new HudScene(soulAvailable: true);
                hud.Mod.AssetRoot = directory.FullName;
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff, "replacement owns the ordinary mask");
                hud.Mod.Hero.cState.transitioning = true;
                PaintHud(hud); // Unity may start a transition between LateUpdate and Repaint.
                Check(hud.HealthMask.forceRenderingOff && hud.SoulOrb.forceRenderingOff && GUI.Labels.Count == 0,
                    "a withheld repaint releases the native health presentation");
                hud.Mod.UI.ReleaseAssets();
            }
            finally { directory.Delete(recursive: true); }
        }

        private static void PaintHud(HudScene hud)
        {
            GUI.Labels.Clear();
            GUI.LabelLayouts.Clear();
            GUI.TextureRects.Clear();
            GUI.CroppedTextures.Clear();
            typeof(UIManager).GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud.Mod.UI, null);
        }

        private static void HudAssetRootChange()
        {
            var directory = Directory.CreateTempSubdirectory("origin-repaint-root-");
            try
            {
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "hud"));
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 1 });
                var hud = new HudScene(soulAvailable: true);
                hud.Mod.AssetRoot = directory.FullName;
                hud.Mod.HudAssetDirectory.Value = "hud";
                hud.LateUpdate();
                var old = ImageConversion.LastDecoded;
                Check(hud.HealthMask.forceRenderingOff, "replacement owns ordinary health");
                hud.Mod.AssetRoot = Path.Combine(directory.FullName, "empty");
                PaintHud(hud);
                Check(old.Destroyed && hud.HealthMask.forceRenderingOff && hud.SoulOrb.forceRenderingOff,
                    "a root change releases native health and preserves the textual Soul replacement");
                Check(GUI.Labels.Contains("Super 2/5") && !GUI.Labels.Contains("/ 5"), "meter fallback still renders");
                hud.Mod.UI.ReleaseAssets();
            }
            finally { directory.Delete(recursive: true); }
        }

        private static void FatalActivation()
        {
            var gate = new ActivationGate();
            Check(!gate.CanAttach(false, true) && !gate.CanAttach(true, false), "readiness and policy gate both hooks");
            Check(gate.CanAttach(true, true), "ordinary gameplay activates");
            Check(gate.TryFault() && !gate.TryFault(), "fault reports once");
            Check(!gate.CanAttach(false, false) && !gate.CanAttach(true, true), "fault outlives menu and config cycles");
        }

        private static void HudObservations()
        {
            var hud = new HudScene(soulAvailable: false);
            for (int i = 0; i < 3; i++)
            {
                Time.time = i * .02f;
                hud.LateUpdate();
            }
            GUI.DrawCalls = 0;
            typeof(UIManager).GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud.Mod.UI, null);
            Console.WriteLine($"hud_without_assets_draw_calls={GUI.DrawCalls};native_health_visible={hud.HealthMask.enabled};health_hierarchy_scans_3_frames={hud.Health.transform.RendererScans}");
            hud.Mod.SuppressNativeHUD.Value = false;
            hud.LateUpdate();
            Console.WriteLine($"hud_runtime_opt_out_native_health_visible={hud.HealthMask.enabled}");
        }

        private static void NativeAction()
        {
            var m = Fixture();
            var target = Target(0, 1);
            var fsm = target.gameObject.AddComponent<PlayMakerFSM>();
            fsm.FsmName = "Verified Damage Receiver";
            var state = fsm.Fsm.ActiveState = State();
            int attempts = 0;
            state.Actions = new HutongGames.PlayMaker.ActionState[]
            {
                new ReceivedDamage
                {
                    fsmName = new FsmString { Value = "damages_enemy" },
                    collideTag = new FsmString { Value = "Nail Attack" },
                    sendEvent = new object(),
                    OnContact = col =>
                    {
                        attempts++;
                        Check(col.gameObject.tag == "Nail Attack" && !col.enabled, "scoped carrier");
                        Check(PlayMakerFSM.FindFsmOnGameObject(col.gameObject, "damages_enemy").FsmVariables
                              .FindFsmInt("damageDealt").Value == 4, "payload is visible during dispatch");
                    }
                }
            };
            var impacts = new ImpactHistory(4);
            Check(Contact(m, target, impacts, AttackTypes.Nail), "matching native receiver");
            Check(!Contact(m, target, impacts, AttackTypes.Nail) && attempts == 1, "same contact identity dispatched once");
            Check(m.SuperContact.Fsm.FsmVariables.FindFsmInt("damageDealt").Value == 0, "scope restored");
        }

        private static void EquipmentCapture()
        {
            var m = Fixture();
            m.Hero.cState.onGround = true;
            m.Meter.Set(100f);
            var keys = m.Inputs;
            m.EquipmentCapturesInput = true;
            Input.Held.Add(keys.KeyShoot);
            Input.Down.Add(keys.KeyJump);
            Input.Down.Add(keys.KeyEX);
            Input.Down.Add(keys.KeySuper);
            keys.PollInput();
            Check(keys.ReadParryInput() == ParryInput.None && m.Pool.ActiveCount == 0 && !m.Super.IsExecuting &&
                m.Meter.Value == 100f, "modal owns remapped commands and EX/Super budget");
            m.EquipmentCapturesInput = false;
            Input.Down.Clear();
            keys.PollInput();
            Check(m.Pool.ActiveCount == 1, "normal fire resumes after release");
        }

        private static void GroundSugarPose()
        {
            var m = Fixture();
            var s = m.Hero.cState;
            s.onGround = true;
            s.dashing = true;
            m.Parry.PoseActive = true;
            m.Visual.Tick();
            Check(StateIs(m, "dash_ground"), "actual dash takes precedence over a queued roll");
            s.dashing = false;
            m.Parry.GroundSugarActive = true;
            m.Visual.Tick();
            Check(StateIs(m, "parry"), "a bounded grounded window can show P. Sugar");
            m.Parry.GroundSugarActive = false;
            m.Parry.PoseActive = false;
            m.Visual.Tick();
            Check(StateIs(m, "idle"), "expiry returns to grounded idle");
        }

        private static void ParryNativeContacts()
        {
            var m = Fixture();
            var wall = new GameObject("Breakable wall");
            var collider = wall.AddComponent<Collider2D>();
            var fsm = wall.AddComponent<PlayMakerFSM>();
            fsm.FsmName = "Verified Damage Receiver";
            var state = fsm.Fsm.ActiveState = State();
            int strikes = 0;
            state.Actions = new HutongGames.PlayMaker.ActionState[]
            {
                new ReceivedDamage
                {
                    fsmName = new FsmString { Value = "damages_enemy" },
                    collideTag = new FsmString { Value = "Nail Attack" },
                    sendEvent = new object(),
                    OnContact = carrier =>
                    {
                        strikes++;
                        Check(PlayMakerFSM.FindFsmOnGameObject(carrier.gameObject, "damages_enemy").FsmVariables
                            .FindFsmInt("damageDealt").Value == 8, "native contact preserves the receiver payload");
                        fsm.Fsm.ActiveState = State();
                    }
                }
            };
            var history = new ImpactHistory(4);
            var slap = CupheadCombatSystem.CreateHit(m.Hero, ParryGeometry.OffensiveRollDamage, AttackTypes.Nail, Vector2.up);
            Check(CupheadCombatSystem.FindOffensiveRollReceiver(collider, m.SuperContact) == fsm && strikes == 0,
                "network of native contracts is only probed before contact");
            Check(CupheadCombatSystem.HitCupheadContact(m.Hero, collider, Vector2.zero, m.SuperContact, history, slap, false, offensiveRoll: true) &&
                  !CupheadCombatSystem.HitCupheadContact(m.Hero, collider, Vector2.zero, m.SuperContact, history, slap, false, offensiveRoll: true) &&
                  strikes == 1, "the native contact router dispatches an eligible breakable once");
            ((ReceivedDamage)state.Actions[0]).collideTag.Value = "";
            fsm.Fsm.ActiveState = state;
            history.Clear();
            Check(CupheadCombatSystem.FindOffensiveRollReceiver(collider, m.SuperContact) == null &&
                !CupheadCombatSystem.HitCupheadContact(m.Hero, collider, Vector2.zero, m.SuperContact, history, slap, false, offensiveRoll: true) &&
                strikes == 1, "generic trigger is neither classified nor activated by an offensive roll");

            var target = Target(1, 2);
            history.Clear();
            Check(CupheadCombatSystem.HitCupheadContact(m.Hero, target, Vector2.zero, m.SuperContact, history, slap, false, offensiveRoll: true) &&
                !CupheadCombatSystem.HitCupheadContact(m.Hero, target, Vector2.zero, m.SuperContact, history, slap, false, offensiveRoll: true) &&
                target.Enemy.hp == 492 && m.Meter.Value == 40f, "offensive roll accepts one hit and grants no meter");

            var enemyBody = new GameObject("Whetstone enemy");
            var health = enemyBody.AddComponent<HealthManager>();
            var child = new GameObject("Whetstone enemy contact");
            child.transform.SetParent(enemyBody.transform, false);
            var secondaryResponder = child.AddComponent<Breakable>();
            var contact = child.AddComponent<Collider2D>();
            var otherContact = enemyBody.AddComponent<Collider2D>();
            var axe = CupheadCombatSystem.CreateHit(m.Hero, 16, AttackTypes.Nail, Vector2.up);
            bool Strike(Collider2D col) => CupheadCombatSystem.HitCupheadContact(m.Hero, col, Vector2.zero,
                m.SuperContact, history, axe, false, whetstoneTarget: health);
            history.Clear();
            health.IsInvincible = true;
            Strike(contact);
            Check(health.hp == 500 && !secondaryResponder.isBroken, "Whetstone honors enemy immunity without hitting another receiver");
            history.Clear();
            health.IsInvincible = false;
            Check(Strike(contact) && !Strike(otherContact) && health.hp == 484 &&
                  !secondaryResponder.isBroken && m.Meter.Value == 40f,
                  "Whetstone applies 16 damage once across colliders on the selected native receiver");
        }

        private static void OffensiveRollConfirmation()
        {
            var m = Fixture();
            var history = new ImpactHistory(4);
            var hit = CupheadCombatSystem.CreateHit(m.Hero, ParryGeometry.OffensiveRollDamage, AttackTypes.Nail, Vector2.up);
            bool Roll(Collider2D col) => CupheadCombatSystem.HitCupheadContact(m.Hero, col, Vector2.zero,
                m.SuperContact, history, hit, false, offensiveRoll: true);

            var small = Target(1, 1);
            var large = Target(2, 4);
            large.bounds.extents = new Vector3(3, 2, 0);
            var extraCollider = large.gameObject.AddComponent<Collider2D>();
            small.Enemy.IsInvincible = true;
            Check(!Roll(small) && small.Enemy.hp == 500, "invulnerability refuses the roll");
            small.Enemy.IsInvincible = false;
            large.Enemy.Evading = true;
            Check(!Roll(large) && large.Enemy.hp == 500, "temporarily evading HP does not confirm contact");
            large.Enemy.Evading = false;
            large.Enemy.OnHit = () => Check(!Roll(extraCollider), "in-flight HP contact is reserved across colliders");
            Check(Roll(small) && Roll(large) && !Roll(extraCollider) && small.Enemy.hp == 492 &&
                large.Enemy.hp == 492 && m.Meter.Value == 40f, "both enemy sizes take exactly eight once with no meter");

            var enemyBody = new GameObject("enemy body");
            var health = enemyBody.AddComponent<HealthManager>();
            var child = new GameObject("enemy contact");
            child.transform.SetParent(enemyBody.transform, false);
            var secondaryResponder = child.AddComponent<Breakable>();
            Check(Roll(child.AddComponent<Collider2D>()) && health.hp == 492 && !secondaryResponder.isBroken,
                "a nearer scene responder cannot swallow the selected enemy's eight damage");

            var prop = new GameObject("Breakable");
            var propCollider = prop.AddComponent<Collider2D>();
            var breakable = prop.AddComponent<Breakable>();
            breakable.RefuseHit = true;
            Check(CupheadCombatSystem.FindOffensiveRollReceiver(propCollider, m.SuperContact) == breakable &&
                !Roll(propCollider), "intact destructible does not confirm a refused hit");
            breakable.RefuseHit = false;
            Check(Roll(propCollider) && breakable.isBroken && !Roll(propCollider), "confirmed break is deduplicated");

            foreach (bool geo in new[] { true, false })
            {
                var propObject = new GameObject(geo ? "Geo Rock" : "Soul Totem");
                var collider = propObject.AddComponent<Collider2D>();
                var rock = geo ? propObject.AddComponent<GeoRock>() : null;
                var fsm = propObject.AddComponent<PlayMakerFSM>();
                fsm.FsmName = geo ? "Geo Rock" : "soul_totem";
                var hits = new FsmInt("Hits") { Value = 2 };
                if (geo) fsm.FsmVariables.IntVariables = new[] { hits };
                var waiting = fsm.Fsm.ActiveState = State(geo ? "TAKE DAMAGE" : "HIT");
                bool ready = false;
                int reactions = 0;
                void ReceiveNail(GameObject sender)
                {
                    if (!ready) return;
                    var variables = PlayMakerFSM.FindFsmOnGameObject(sender, "damages_enemy").FsmVariables;
                    Check(sender.tag == "Nail Attack" && variables.FindFsmInt("damageDealt").Value == 8 &&
                        variables.FindFsmInt("attackType").Value == (int)AttackTypes.Nail, "native Nail payload");
                    reactions++;
                    if (geo) hits.Value--;
                    else fsm.Fsm.ActiveState = State();
                }
                if (geo)
                    fsm.Fsm.OnProcessEvent = (evt, sender) =>
                    {
                        Check(evt.Name == "TAKE DAMAGE" && sender.SentByFsm == m.SuperContact.Fsm.Fsm,
                            "Geo's GetEventSender resolves the native attack carrier");
                        ReceiveNail(sender.SentByGameObject);
                    };
                else
                    waiting.Actions = new HutongGames.PlayMaker.ActionState[]
                    {
                        new ReceivedDamage
                        {
                            fsmName = new FsmString { Value = "damages_enemy" },
                            collideTag = new FsmString { Value = "" },
                            sendEvent = new object(),
                            OnContact = carrier => ReceiveNail(carrier.gameObject)
                        }
                    };
                Check(CupheadCombatSystem.FindOffensiveRollReceiver(collider, m.SuperContact) == ((Component)rock ?? fsm) &&
                    !Roll(collider) && reactions == 0, "probe and refused event leave Geo and Soul ready for another contact");
                ready = true;
                Check(Roll(collider) && !Roll(collider) && reactions == 1 && fsm.Events.Count == 0,
                    "Geo and Soul use their native damage paths exactly once");
            }
        }

        private static readonly BindingFlags QueueHook = BindingFlags.NonPublic | BindingFlags.Static;

        private static bool PressParryZ(ModEntry mod)
        {
            Time.frameCount++;
            Input.Down.Add(KeyCode.Z);
            try
            {
                return (bool)typeof(CupheadQueueInputPatch).GetMethod("FilterJump", QueueHook)
                    .Invoke(null, new object[] { false, mod.Hero });
            }
            finally { Input.Down.Remove(KeyCode.Z); }
        }

        private static void PollParry(ModEntry mod) =>
            typeof(CupheadQueueInputPatch).GetMethod("Postfix", QueueHook).Invoke(null, new object[] { mod.Hero });

        private static ModEntry AirborneParry()
        {
            var mod = Fixture();
            Time.timeScale = TimeController.GenericTimeScale = 1f;
            mod.Hero.cState.onGround = false;
            mod.Parry.Live = new ParryBridge(mod.Hero, mod);
            return mod;
        }

        private static Collider2D ParryCollider(GameObject target, Vector2 point)
        {
            target.transform.position = point;
            var collider = target.AddComponent<Collider2D>();
            collider.bounds.center = point;
            collider.isTrigger = true;
            return collider;
        }

        private static void LiveOffensiveRoll()
        {
            var mod = AirborneParry();
            var enemy = new GameObject("evading enemy");
            var health = enemy.AddComponent<HealthManager>();
            health.Evading = true;
            int attempts = 0;
            health.OnAttempt = hit => attempts++;
            var first = ParryCollider(enemy, new Vector2(.30f, .1f));
            var duplicate = ParryCollider(enemy, new Vector2(.30f, .1f));
            var crate = new GameObject("crate");
            var breakable = crate.AddComponent<Breakable>();
            var second = ParryCollider(crate, new Vector2(.9f, .1f));
            var distant = new GameObject("out of reach").AddComponent<Breakable>();
            var outside = ParryCollider(distant.gameObject, new Vector2(1.61f, 0f));
            Physics2D.Overlap = (_, __) => new[] { first, duplicate, second, outside };
            mod.Hero.NativeDoubleJump = true;
            Check(!PressParryZ(mod), "nearby native receiver gives Z priority over double jump");
            Check(attempts == 0 && !breakable.isBroken, "Z preflight performs no native damage");
            PollParry(mod);
            Check(attempts == 1 && health.hp == 500 && breakable.isBroken && !distant.isBroken &&
                mod.ParryEvents.Count(entry => entry.StartsWith("SUCCESS_HIT")) == 1,
                "one refused receiver across colliders, one accepted break, original reach");
            Time.time = Time.unscaledTime = .21f;
            mod.Parry.AdvanceHitStop();
            health.Evading = false;
            Check(!PressParryZ(mod), "another Z can return to the refused receiver");
            PollParry(mod);
            Check(attempts == 2 && health.hp == 492, "confirmed roll delivers eight exactly once");
        }

        private static void LiveGeoRock()
        {
            foreach (string nativeEvent in new[] { "TAKE DAMAGE", "HIT" })
            {
                var mod = AirborneParry();
                var target = new GameObject("GeoRock");
                target.AddComponent<GeoRock>();
                var fsm = target.AddComponent<PlayMakerFSM>();
                fsm.Fsm.ActiveState = State(nativeEvent);
                var hits = new FsmInt("Hits") { Value = 2 };
                fsm.FsmVariables.IntVariables = new[] { hits };
                var first = ParryCollider(target, new Vector2(1f, 0));
                var duplicate = ParryCollider(target, new Vector2(1f, 0));
                Physics2D.Overlap = (_, __) => new[] { first, duplicate };
                int attempts = 0;
                bool accept = false;
                fsm.Fsm.OnProcessEvent = (evt, sender) =>
                {
                    attempts++;
                    Check(evt.Name == nativeEvent && sender.SentByFsm == mod.SuperContact.Fsm.Fsm &&
                        sender.SentByGameObject.tag == "Nail Attack" &&
                        mod.SuperContact.Fsm.FsmVariables.FindFsmInt("damageDealt").Value == 8,
                        "Geo receives the declared event with native Nail sender and roll payload");
                    fsm.Fsm.ActiveState = State(nativeEvent);
                    if (accept) hits.Value--;
                };
                Check(!PressParryZ(mod), "Z opens a roll window");
                PollParry(mod);
                Check(attempts == 1 && hits.Value == 2 && !mod.Parry.IsFrozen &&
                    !mod.ParryEvents.Any(entry => entry.StartsWith("SUCCESS_HIT")),
                    "a changed state with unchanged Hits is a refusal");
                accept = true;
                Time.time = .02f;
                PollParry(mod);
                Check(attempts == 2 && hits.Value == 1 && mod.Parry.IsFrozen,
                    "same rock can accept on a later tick of the original Z window");
                Time.time = Time.unscaledTime = .21f;
                mod.Parry.AdvanceHitStop();
                PressParryZ(mod);
                PollParry(mod);
                Check(attempts == 2 && hits.Value == 1, "accepted GeoRock remains deduplicated while in reach");
            }
        }

        private static void LiveEnemyRoll()
        {
            var mod = AirborneParry();
            var enemy = new GameObject("Zombie Runner") { layer = LayerMask.NameToLayer("Enemies") };
            var health = enemy.AddComponent<HealthManager>();
            var body = ParryCollider(enemy, new Vector2(-1.6f, 0f));
            body.isTrigger = false;
            var detector = new GameObject("Attack Range") { layer = 13 };
            detector.transform.SetParent(enemy.transform, false);
            var sensor = ParryCollider(detector, new Vector2(.1f, 0f));
            var clutter = new GameObject("crossroads breakable").AddComponent<Breakable>();
            var prop = ParryCollider(clutter.gameObject, new Vector2(.2f, 0f));
            Physics2D.Overlap = (_, __) => new[] { sensor, prop };
            Check(!PressParryZ(mod), "Z opens a manual roll");
            PollParry(mod);
            Check(health.hp == 500 && clutter.isBroken, "the attack-range sensor alone cannot stand in for the enemy body");

            Time.time = Time.unscaledTime = .21f;
            mod.Parry.AdvanceHitStop();
            clutter = new GameObject("another crossroads breakable").AddComponent<Breakable>();
            prop = ParryCollider(clutter.gameObject, new Vector2(.2f, 0f));
            Physics2D.Overlap = (_, __) => new[] { sensor, prop, body };
            float direction = 0f;
            health.OnAttempt = hit =>
            {
                direction = hit.Direction;
                Check(hit.AttackType == AttackTypes.Nail && hit.Source == mod.Hero.gameObject &&
                    hit.DamageDealt == 8 && !hit.IgnoreInvulnerable, "roll uses a native Nail hit with base 8");
            };
            Check(!PressParryZ(mod), "Z rearms after the accepted obstacle hit");
            PollParry(mod);
            Check(health.hp == 492 && !clutter.isBroken && mod.Parry.IsFrozen,
                "the hostile body takes precedence and HP confirms the roll");
            Near(direction, 180f, "the hit points toward the body on the opposite side from the sensor");
        }

        private static void LiveWhetstone()
        {
            var mod = AirborneParry();
            mod.Charms.HasWhetstone = true;
            mod.Host.Body.velocity = Vector2.up;
            var shell = new GameObject("enemy hitbox") { layer = LayerMask.NameToLayer("Enemies") };
            shell.AddComponent<DamageHero>();
            var receiver = new GameObject("native receiver");
            receiver.transform.SetParent(shell.transform, false);
            var health = receiver.AddComponent<HealthManager>();
            var secondary = shell.AddComponent<Breakable>();
            var point = (Vector2)mod.Visual.ParryVisualCenter + Vector2.right * .4f;
            var first = ParryCollider(shell, point);
            var second = ParryCollider(receiver, point);
            Physics2D.Overlap = (_, __) => new[] { first, second };
            health.IsInvincible = true;
            health.BlockedDirection = DirectionUtils.GetCardinalDirection(0);
            int attempts = 0;
            health.OnAttempt = hit =>
            {
                attempts++;
                Check(hit.AttackType == AttackTypes.Nail && hit.Source == mod.Hero.gameObject &&
                    hit.DamageDealt == 16 && !hit.IgnoreInvulnerable, "axe preserves its native hit payload");
            };

            Check(!PressParryZ(mod) && StateIs(mod, "parry_axe"), "Z starts the existing axe animation");
            PollParry(mod);
            Check(attempts == 0 && health.hp == 500 && !mod.Parry.IsFrozen, "shielded side rejects the axe");
            health.BlockedDirection = DirectionUtils.GetCardinalDirection(90);
            health.Evading = true;
            Time.time = .02f;
            PollParry(mod);
            Check(attempts == 1 && health.hp == 500 && mod.Charms.CanUseWhetstone(true) &&
                !mod.ParryEvents.Any(entry => entry.StartsWith("SUCCESS_HIT")), "evasion preserves the attempt and axe charge");
            health.Evading = false;
            Time.time = .04f;
            PollParry(mod);
            Check(attempts == 2 && health.hp == 484 && !secondary.isBroken && mod.Parry.IsFrozen &&
                !mod.Charms.CanUseWhetstone(true) && mod.Meter.Value == 40f,
                "open side takes sixteen once without spilling to another receiver or awarding meter");
            Time.unscaledTime = .14f;
            mod.Parry.AdvanceHitStop();
            Check(!mod.Parry.IsFrozen && mod.Host.Body.velocity.y > 0f, "confirmed axe keeps reduced hit-stop and bounce");
            PressParryZ(mod);
            PollParry(mod);
            Check(attempts == 2 && health.hp == 484, "spent axe cannot immediately roll into the same enemy");
        }

        private static void LiveProgressionPogo()
        {
            var mod = AirborneParry();
            mod.Charms.HasWhetstone = true;
            mod.Host.Body.velocity = Vector2.down;
            var enemy = new GameObject("immune progression target") { layer = LayerMask.NameToLayer("Enemies") };
            enemy.AddComponent<DamageHero>();
            var health = enemy.AddComponent<HealthManager>();
            health.IsInvincible = true;
            var collider = ParryCollider(enemy, new Vector2(0f, -.5f));
            Physics2D.Overlap = (_, __) => new[] { collider };
            Check(!PressParryZ(mod), "Z opens a descending parry");
            PollParry(mod);
            Check(mod.Hero.cState.bouncing && health.hp == 500 && !mod.Parry.IsFrozen &&
                mod.Charms.CanUseWhetstone(true), "native pogo keeps its bounce and immunity without spending the axe");
        }

        private static void LiveEnemyContactDamageRoll()
        {
            var mod = AirborneParry();
            mod.Host.Body.velocity = Vector2.down;
            var enemy = new GameObject("Zombie Runner") { layer = LayerMask.NameToLayer("Enemies") };
            var health = enemy.AddComponent<HealthManager>();
            health.hp = 15;
            enemy.AddComponent<DamageHero>();
            var body = ParryCollider(enemy, new Vector2(.15f, -.3f));
            body.isTrigger = false;
            var detector = new GameObject("Attack Range") { layer = 13 };
            detector.transform.SetParent(enemy.transform, false);
            var sensor = ParryCollider(detector, new Vector2(.05f, -.15f));
            Physics2D.Overlap = (_, __) => new[] { sensor, body };
            Check(!PressParryZ(mod), "second Z opens the falling manual roll");
            PollParry(mod);
            Check(health.hp == 7 && mod.Parry.IsFrozen && !mod.Hero.cState.bouncing,
                "enemy body dispatches a confirmed eight-damage Nail hit instead of a progression pogo");
            Check(FixtureCombat.Hits.Count == 1 && FixtureCombat.Hits[0].Type == AttackTypes.Nail,
                "the sensor cannot create a second hit");
        }

        private static void LiveSpikePogo()
        {
            var mod = AirborneParry();
            mod.Host.Body.velocity = Vector2.down;
            var spike = new GameObject("spikes");
            spike.AddComponent<DamageHero>();
            var collider = ParryCollider(spike, new Vector2(0f, -.5f));
            Physics2D.Overlap = (_, __) => new[] { collider };
            Check(!PressParryZ(mod), "Z opens a descending window on real spikes");
            PollParry(mod);
            Check(mod.Hero.cState.bouncing && !mod.Parry.IsFrozen && FixtureCombat.Hits.Count == 0,
                "the spike remains a native progression pogo");
        }

        private static void Immunity()
        {
            var m = Fixture("Converge");
            var primary = Target(1, 2);
            var otherCollider = Target(0, 2);
            otherCollider.Enemy = primary.Enemy;
            primary.Enemy.IsInvincible = true;
            Physics2D.Cast = (at, radius, dir, dist) => new[] { Sample(primary, 0), Sample(otherCollider, 0) };
            m.Weapons.TryShoot(m.Hero);
            Step(m, .02f);
            Check(primary.Enemy.hp == 500 && m.Meter.Value == 40, "legitimate immunity and meter respected");
            primary.Enemy.IsInvincible = false;
            m.Pool.DespawnAll();
            Time.fixedTime = Time.time = .25f;
            m.Weapons.TryShoot(m.Hero);
            Step(m, .02f);
            Check(primary.Enemy.hp == 494 && FixtureCombat.Hits.Count == 3, "one hit per pellet across two colliders");
            Near(m.Meter.Value, 40.75f, "only accepted damage builds meter");
        }

        private static void Turret()
        {
            var m = Fixture("Crackshot");
            var nearby = Target(1, 7f);
            Physics2D.Overlap = (at, r) => ((Vector2)nearby.transform.position - at).magnitude <= r ? new[] { nearby } : null;
            m.Weapons.TriggerEXShot(m.Hero);
            var turret = m.Pool.Active.Single();
            for (int i = 0; i < 24; i++) Step(m, .02f);
            Check(!turret.CanParryTurret(m.Hero), "deployment not anchored before 0.5 seconds");
            for (int i = 0; i < 3; i++) Step(m, .02f);
            Near(turret.transform.position.x - m.Trace[0].Position.x, 100f / 55f, "100-pixel deployment");
            Check(turret.CanParryTurret(m.Hero), "turret anchors and becomes eligible");
            Check(m.Trace.Any(p => p.Stage == "spawn" && p.Weapon == "CrackshotHoming" && p.Damage == 4),
                "turret fires a separate projectile");
            turret.LaunchTurret(Vector2.right);
            Check(!turret.CanParryTurret(m.Hero), "launched turret cannot be replayed");
            var previous = turret.transform.position;
            Step(m, .02f);
            Check(turret.transform.position.x > previous.x, "launched turret moves");
        }

        private static void TurretBody()
        {
            var m = Fixture("Crackshot");
            var touching = Target(1, 2);
            var above = Target(2, 7);
            above.transform.position = above.Enemy.transform.position = new Vector3(7, 4, 0);
            Physics2D.Cast = (at, r, dir, length) => new[] { Sample(touching, 0), Sample(touching, 0) };
            m.Weapons.TriggerEXShot(m.Hero);
            var turret = m.Pool.Active.Single();
            for (int i = 0; i < 25; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 12, AttackTypes.Spell), "body contact is not missile damage");
            Physics2D.Overlap = (at, r) => r > 1f ? new[] { above } : new[] { touching };
            Step(m, .02f);
            Check(FixtureCombat.Hits.Count == 1 && turret.CanParryTurret(m.Hero), "deployment and anchor deduplicate body contact");
            var before = turret.transform.position;
            turret.LaunchTurret(Vector2.left);
            Physics2D.Cast = null;
            Physics2D.Overlap = (at, r) => r > 1f ? new[] { above } : null;
            Step(m, .02f);
            Check(turret.transform.position.y > before.y, "Parry launches directly toward the nearest eligible target");
        }

        private static void ConcurrentShots()
        {
            var m = Fixture();
            m.Weapons.TryShoot(m.Hero);
            Time.time = .12f;
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 2 && m.Trace[0].Id != m.Trace[1].Id, "simultaneous independent contact identities");
            var target = Target(1, 2);
            Physics2D.Cast = (at, r, d, max) => new[] { Sample(target, 0) };
            Step(m, .02f);
            Check(FixtureCombat.Hits.Select(hit => hit.Damage).SequenceEqual(new[] { 4, 4 }),
                "two regular shots do not share contact history");
        }
        private static void CycloneGlobalCeiling()
        {
            var m = Fixture("TwistUp");
            var targetA = Target(1, 2);
            var targetB = Target(2, 2);
            m.MotionScale = .002f;
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(targetA, 0), Sample(targetB, 0) };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 78; i++) Step(m, .02f);
            int totalDamage = FixtureCombat.Hits.Sum(h => h.Damage);
            Check(totalDamage == 37, $"global damage ceiling must be exactly 37 across all targets, observed {totalDamage}");
            Check(FixtureCombat.Hits.Count > 1, "both targets should participate in shared damage");
            Check(m.Pool.Active.Count == 0, "projectile must despawn upon exhausting global 37 budget");
        }

        private static void ChaserLockCadenceRamp()
        {
            Near(BallisticRules.ChaserLockRatio(0f, true, 0.25f, 0.50f), 0.50f, "lock ratio at half ramp");
            Near(BallisticRules.ChaserLockRatio(0.50f, true, 0.30f, 0.50f), 1.00f, "lock ratio clamped at 1.0");
            Near(BallisticRules.ChaserLockRatio(0.80f, false, 0.05f, 0.50f), 0.00f, "unlocked ratio resets immediately");
            Near(BallisticRules.ChaserCadence(0f), 0.15f, "unlocked cadence matches 0.15s");
            Near(BallisticRules.ChaserCadence(0.50f), 0.15f, "mid-ramp cadence matches 0.15s");
            Near(BallisticRules.ChaserCadence(1f), 0.15f, "locked cadence matches 0.15s");

            var m = Fixture("Chaser");
            Input.Held.Add(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Check(m.IsAimLocked, "aim lock active via Input");
            for (int i = 0; i < 25; i++) Step(m, 0.02f);
            Near(m.Weapons.CurrentCadence, 0.15f, "weapon system cadence under lock");
            Input.Held.Remove(KeyCode.LeftShift);
            m.Inputs.PollInput();
            Check(!m.IsAimLocked, "aim lock released via Input");
            Step(m, 0.02f);
            Near(m.Weapons.CurrentCadence, 0.15f, "weapon system cadence on release");
        }

        private static void TurretHoverOscillation()
        {
            float scale = 1f / 55f;
            Near(BallisticRules.TurretHoverOffsetX(0f, 1f, scale), 0f, "turret hover X start at 0");
            Near(BallisticRules.TurretHoverOffsetY(0f, scale), 0f, "turret hover Y start at 0");

            // At quarter cycle t = (PI/2)/0.9: cos(PI/2 + PI/2) = -1. For facingRight (sign=1): (-1)*(-1)*37*scale = +37*scale
            float tQuarter = (float)(Math.PI * 0.5 / 0.9);
            Near(BallisticRules.TurretHoverOffsetX(tQuarter, 1f, scale), 37f * scale, "turret hover X amplitude facing right");
            Near(BallisticRules.TurretHoverOffsetX(tQuarter, -1f, scale), -37f * scale, "turret hover X amplitude facing left");
            Near(BallisticRules.TurretHoverOffsetY(tQuarter, scale), 0f, "turret hover Y at quarter cycle is 0");

            // At eighth cycle t = (PI/4)/0.9: sin(2 * PI/4) = sin(PI/2) = 1. Y = 35*scale
            float tEighth = (float)(Math.PI * 0.25 / 0.9);
            Near(BallisticRules.TurretHoverOffsetY(tEighth, scale), 35f * scale, "turret hover Y amplitude");

            // Verify active bullet integration
            var m = Fixture("Crackshot");
            var nearby = Target(1, 7f);
            Physics2D.Overlap = (at, r) => ((Vector2)nearby.transform.position - at).magnitude <= r ? new[] { nearby } : null;
            m.Weapons.TriggerEXShot(m.Hero);
            var turret = m.Pool.Active.Single();
            for (int i = 0; i < 27; i++) Step(m, 0.02f);
            Check(turret.CanParryTurret(m.Hero), "turret is anchored");
            Vector2 hover = turret.TurretHoverOffset;
            float expectedX = BallisticRules.TurretHoverOffsetX(0.54f, 1f, scale);
            float expectedY = BallisticRules.TurretHoverOffsetY(0.54f, scale);
            Near(hover.x, expectedX, "active turret hover X offset");
            Near(hover.y, expectedY, "active turret hover Y offset");
        }
        private static void TurretReentrantParry()
        {
            var m = Fixture("Crackshot");
            m.Weapons.TriggerEXShot(m.Hero);
            var turret = m.Pool.Active.Single();
            for (int i = 0; i < 25; i++) Step(m, .02f);
            var first = Target(1, turret.TurretPosition.x);
            var second = Target(2, turret.TurretPosition.x + .2f);
            var nearby = new[] { first, second };
            first.Enemy.OnHit = () => turret.LaunchTurret(Vector2.right);
            Physics2D.Overlap = (at, radius) => nearby;
            Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 12, AttackTypes.Spell), "the original contact finishes and remaining body contacts stop");
            Check(!turret.CanParryTurret(m.Hero) && m.Pool.ActiveCount == 1, "one missile and no turret pellet");
        }

        private static void CycloneLedgerCapacity()
        {
            var hits = new CycloneHits();
            for (int i = 1; i < 5; i++)
            {
                Check(hits.TryReserve(i, 0f, out int damage) && damage == 8, "the first four contacts use eight points each");
                hits.Complete(true);
            }
            Check(hits.TryReserve(5, 0f, out int lastDamage) && lastDamage == 5, "the fifth distinct target receives the remainder");
            long before = GC.GetAllocatedBytesForCurrentThread();
            hits.Complete(true);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(allocated == 0 && hits.Remaining == 0 && !hits.TryReserve(6, 0f, out _),
                "the maximum target count fits in the preallocated ledger");
        }

        private static void TurretParryOscillationContact()
        {
            var m = Fixture("Crackshot");
            m.Weapons.TriggerEXShot(m.Hero);
            var turret = m.Pool.Active.Single();

            // Advance past deployment (0.50s) to anchor the turret
            for (int i = 0; i < 25; i++) Step(m, 0.02f);
            Check(turret.CanParryTurret(m.Hero), "turret must be anchored");

            Vector2 basePos = turret.transform.position;

            // 1. HORIZONTAL EXTREME:
            // Quarter cycle: t = (PI / 2) / 0.9 = 1.745329f.
            // num = PI / 2. cos(PI/2 + PI/2) = -1. (-1)*(-sign)*37 = +37 px.
            // In HK units: dx = +37 / 55 ~= +0.672727f. dy = sin(PI) = 0.
            float tQuarter = (float)(Math.PI * 0.5 / 0.9);
            Time.time = Time.fixedTime = tQuarter;

            Vector2 realPosH = turret.TurretPosition;
            float expectedDx = 37f / 55f;
            Near(realPosH.x - basePos.x, expectedDx, "horizontal extreme matches 37px amplitude");
            Near(realPosH.y - basePos.y, 0f, "vertical offset at quarter cycle is 0");

            // Probe at real oscillated position: MUST HIT
            float tightReachSq = 0.20f * 0.20f;
            var hitH = m.Pool.FindParryTurret(m.Hero, realPosH, tightReachSq);
            Check(hitH == turret, "Parry detection must succeed when hero probe is at the real horizontal extreme");

            // Probe at static anchor: MUST BE REJECTED (0.50 reach falls short of 0.6727 distance)
            float anchorReachSq = 0.50f * 0.50f;
            var rejectAnchorH = m.Pool.FindParryTurret(m.Hero, basePos, anchorReachSq);
            Check(rejectAnchorH == null, "Parry detection must reject probe at static anchor when turret has oscillated horizontally beyond reach");

            // Probe outside real position: MUST BE REJECTED
            var rejectOutsideH = m.Pool.FindParryTurret(m.Hero, realPosH + Vector2.right * 0.50f, tightReachSq);
            Check(rejectOutsideH == null, "Parry detection must reject probe outside the real horizontal position");

            // 2. VERTICAL EXTREME:
            // Eighth cycle: t = (PI / 4) / 0.9 = 0.8726646f.
            // sin(2 * PI / 4) = sin(PI / 2) = 1. dy = +35 px.
            // In HK units: dy = +35 / 55 ~= +0.636364f.
            float tEighth = (float)(Math.PI * 0.25 / 0.9);
            Time.time = Time.fixedTime = tEighth;

            Vector2 realPosV = turret.TurretPosition;
            float expectedDy = 35f / 55f;
            Near(realPosV.y - basePos.y, expectedDy, "vertical extreme matches 35px amplitude");

            // Probe at real vertical extreme: MUST HIT
            var hitV = m.Pool.FindParryTurret(m.Hero, realPosV, tightReachSq);
            Check(hitV == turret, "Parry detection must succeed when hero probe is at the real vertical extreme");

            // Probe at static anchor: MUST BE REJECTED (0.40 reach falls short of 0.6364 distance)
            float anchorVReachSq = 0.40f * 0.40f;
            var rejectAnchorV = m.Pool.FindParryTurret(m.Hero, basePos, anchorVReachSq);
            Check(rejectAnchorV == null, "Parry detection must reject probe at static anchor when turret has oscillated vertically beyond reach");

            // Probe outside real position: MUST BE REJECTED
            var rejectOutsideV = m.Pool.FindParryTurret(m.Hero, realPosV + Vector2.up * 0.50f, tightReachSq);
            Check(rejectOutsideV == null, "Parry detection must reject probe outside the real vertical position");

            // 3. LAUNCH FROM REAL POSITION:
            turret.LaunchTurret(Vector2.right);
            Near(turret.transform.position.y, realPosV.y, "turret launch origin matches instantaneous vertical oscillation");
            Near(turret.transform.position.x, realPosV.x, "turret launch origin matches instantaneous horizontal oscillation");
        }

        private static void UpperLeftKeyboardChord()
        {
            void Shoot(KeyCode arrow, Vector2 native, Vector2 sampled, Vector2 expected, string pose)
            {
                var m = Fixture();
                m.Hero.inputHandler.inputActions.moveVector = new MoveVectorAction { Vector = native };
                m.Hero.move_input = sampled.x;
                m.Hero.vertical_input = sampled.y;
                Input.Held.UnionWith(new[] { KeyCode.X, arrow });
                m.Inputs.PollInput();
                var shot = m.Trace.Single();
                Near(shot.Direction.x, expected.x, "keyboard launch X");
                Near(shot.Direction.y, expected.y, "keyboard launch Y");
                Near(shot.Position.x, m.LastEmission.Muzzle.x, "launch and authored muzzle agree");
                Check(m.LastEmission.Pose == pose && m.Visual.FacingRight == (expected.x >= 0f),
                    "the firing pose and facing use the same keyboard direction");
                if (expected.x < 0f) Check(shot.Position.x < 0f, "the left-facing muzzle is mirrored");
            }

            var upperLeft = new Vector2(-1f, 1f).normalized;
            Shoot(KeyCode.LeftArrow, upperLeft, Vector2.zero, upperLeft, "shoot_diagonal_up_fire");
            Shoot(KeyCode.UpArrow, Vector2.up, upperLeft, upperLeft, "shoot_diagonal_up_fire");
            Shoot(KeyCode.UpArrow, Vector2.right, upperLeft, Vector2.up, "shoot_up_fire");
            Shoot(KeyCode.UpArrow, Vector2.up, Vector2.zero, Vector2.up, "shoot_up_fire");
            Shoot(KeyCode.LeftArrow, Vector2.left, Vector2.zero, Vector2.left, "shoot_forward_fire");
        }

        private static void EightWayAiming()
        {
            var axes = new[]
            {
                Vector2.right, new Vector2(1, 1), Vector2.up, new Vector2(-1, 1),
                Vector2.left, new Vector2(-1, -1), Vector2.down, new Vector2(1, -1)
            };
            foreach (string weapon in Enum.GetNames(typeof(ModEntry.Weapon)))
            {
                foreach (var axis in axes)
                {
                    var m = Fixture(weapon);
                    m.Hero.cState.onGround = false;
                    m.Hero.inputHandler.inputActions.moveVector = new MoveVectorAction { Vector = axis };
                    m.Hero.move_input = -axis.x;
                    var heading = axis.normalized;
                    if (weapon == "Charge")
                    {
                        m.Weapons.HandleAttackInput(m.Hero, true);
                        Time.time = .1f;
                        m.Weapons.HandleAttackInput(m.Hero, false);
                    }
                    else m.Weapons.TryShoot(m.Hero);

                    int middle = weapon == "Spread" ? 2 : weapon == "Converge" ? 1 : 0;
                    var shot = m.Trace[middle];
                    var emission = m.LastEmission;
                    Near(emission.Direction.x, heading.x, weapon + " muzzle horizontal");
                    Near(emission.Direction.y, heading.y, weapon + " muzzle vertical");
                    string suffix = MuzzleRules.DirectionSuffix(heading.x, heading.y);
                    Check(emission.Pose == "shoot_" + suffix + "_fire" &&
                        StateIs(m, "jump") && m.Visual.FacingRight == (axis.x >= 0f), weapon + " shared facing and air pose");
                    Near(shot.Position.x, emission.Muzzle.x, weapon + " spawn X");
                    Near(shot.Position.y, emission.Muzzle.y, weapon + " spawn Y");
                    float angle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg;
                    if (weapon == "Lobber" && axis.x != 0f)
                        angle += (axis.y == 0f ? 22.5f : axis.y < 0f ? 10f : 0f) * Math.Sign(axis.x);
                    Near(shot.Direction.x, Mathf.Cos(angle * Mathf.Deg2Rad), weapon + " launch X");
                    Near(shot.Direction.y, Mathf.Sin(angle * Mathf.Deg2Rad), weapon + " launch Y");

                    int basicCount = m.Trace.Count;
                    m.Weapons.TriggerEXShot(m.Hero);
                    Near(m.LastEmission.Direction.x, heading.x, weapon + " EX muzzle horizontal");
                    Near(m.LastEmission.Direction.y, heading.y, weapon + " EX muzzle vertical");
                    if (weapon == "Spread")
                    {
                        Check(m.Trace.Count == basicCount + 8 &&
                            m.Trace.Skip(basicCount).Any(lane => (lane.Direction - heading).sqrMagnitude < .0001f),
                            "Spread EX retains all eight radial lanes");
                    }
                    else
                    {
                        var ex = m.Trace[basicCount];
                        Near(ex.Direction.x, Mathf.Cos(angle * Mathf.Deg2Rad), weapon + " EX launch X");
                        Near(ex.Direction.y, Mathf.Sin(angle * Mathf.Deg2Rad), weapon + " EX launch Y");
                    }
                }
            }

            var locked = Fixture();
            locked.Hero.move_input = 1f;
            locked.Hero.inputHandler.inputActions.moveVector = new MoveVectorAction { Vector = Vector2.up };
            locked.Hero.transform.localScale = new Vector3(-1f, 1f, 1f);
            Input.Held.UnionWith(new[] { KeyCode.LeftShift, KeyCode.LeftArrow, KeyCode.DownArrow, KeyCode.X });
            locked.Inputs.PollInput();
            Check(StateIs(locked, "shoot_diagonal_down_fire") && !locked.Visual.FacingRight &&
                locked.LastEmission.Muzzle.x < locked.Hero.transform.position.x, "Shift down-left matches the mirrored muzzle despite stale movement");
            Input.Held.Remove(KeyCode.LeftArrow);
            Time.time = .02f;
            Time.frameCount++;
            locked.Inputs.PollInput();
            locked.Visual.Tick();
            Check(StateIs(locked, "shoot_down_hold") && !locked.Visual.FacingRight && locked.Trace.Count == 1,
                "pure vertical keeps the last horizontal facing and updates the held pose between shots");
            Input.Held.Remove(KeyCode.LeftShift);
            Time.time = .16f;
            Time.frameCount++;
            locked.Inputs.PollInput();
            Check(StateIs(locked, "duck_shooting_fire") && locked.Trace.Last().Direction.x < -.99f &&
                locked.Trace.Last().Direction.y == 0f, "releasing Shift turns ground down into a horizontal crouched shot");

            var analog = Fixture();
            analog.Hero.cState.onGround = false;
            var stick = analog.Hero.inputHandler.inputActions.moveVector = new MoveVectorAction { Vector = new Vector2(-.28f, .2f) };
            Near(analog.Inputs.ReadAim().Direction.x, 1f, "radial dead zone preserves facing");
            stick.Vector = new Vector2(.9f, .3f);
            Near(analog.Inputs.ReadAim().Direction.y, 0f, "shallow analog deflection stays horizontal");
            stick.Vector = new Vector2(.7f, -.7f);
            Near(analog.Inputs.ReadAim().Direction.y, -.707107f, "air stick selects diagonal down");

            var converge = Fixture("Converge");
            Input.Held.UnionWith(new[] { KeyCode.LeftShift, KeyCode.LeftArrow, KeyCode.DownArrow });
            converge.Inputs.PollInput();
            converge.Weapons.TriggerEXShot(converge.Hero);
            Near(converge.Trace.Single().Direction.x, -.707107f, "Converge EX diagonal horizontal");
            Near(converge.Trace.Single().Direction.y, -.707107f, "Converge EX diagonal vertical");
            Check(converge.LastEmission.Pose == "shoot_diagonal_down_fire", "Converge EX uses the matching muzzle");

            var twist = Fixture("TwistUp");
            twist.Hero.cState.onGround = false;
            twist.Hero.vertical_input = 1;
            twist.Weapons.TryShoot(twist.Hero);
            var bullet = twist.Pool.Active.First();
            Vector3 start = bullet.transform.position;
            Step(twist, .04f);
            Check(bullet.transform.position.y > start.y && bullet.transform.position.x < start.x,
                "Twist-Up rotates its existing arc into the selected vertical axis");
        }

        private static void KeyboardWeaponAim()
        {
            var upperLeft = new Vector2(-1f, 1f).normalized;
            foreach (string weapon in Enum.GetNames(typeof(ModEntry.Weapon)))
            {
                var m = Fixture(weapon);
                m.Hero.cState.onGround = false;
                var actions = m.Hero.inputHandler.inputActions;
                actions.moveVector = new MoveVectorAction { Vector = Vector2.up };
                actions.up.IsPressed = actions.left.IsPressed = true;
                Input.Held.UnionWith(new[] { KeyCode.UpArrow, KeyCode.X });
                m.Inputs.PollInput();
                if (weapon == "Charge")
                {
                    Input.Held.Remove(KeyCode.X);
                    Input.Held.Add(KeyCode.LeftArrow);
                    Time.time = .10f;
                    Time.frameCount++;
                    m.Inputs.PollInput();
                    Input.Held.Remove(KeyCode.LeftArrow);
                }
                int centerLane = weapon == "Spread" ? 2 : weapon == "Converge" ? 1 : 0;
                var basic = m.Trace[centerLane];
                Check((basic.Direction - upperLeft).sqrMagnitude < .0001f &&
                    m.LastEmission.Pose == "shoot_diagonal_up_fire" && !m.Visual.FacingRight,
                    weapon + " uses the same upper-left for base fire and pose");
                Near(basic.Position.x, m.LastEmission.Muzzle.x, weapon + " left muzzle X");
                Near(basic.Position.y, m.LastEmission.Muzzle.y, weapon + " upper muzzle Y");

                int initialCount = m.Trace.Count;
                Input.Held.Remove(KeyCode.X);
                Input.Down.Add(KeyCode.V);
                m.Inputs.PollInput();
                var ex = m.Trace.Skip(initialCount).ToArray();
                Check(ex.Length > 0 && ex.All(lane => lane.EX) &&
                    ex.Any(lane => (lane.Direction - upperLeft).sqrMagnitude < .0001f) &&
                    (m.LastEmission.Direction - upperLeft).sqrMagnitude < .0001f &&
                    m.LastEmission.Pose == "shoot_diagonal_up_fire" && !m.Visual.FacingRight,
                    weapon + " EX preserves its authored launch pattern and matching pose");
            }

            var shared = Fixture();
            shared.Hero.cState.onGround = false;
            Input.Held.UnionWith(new[] { KeyCode.UpArrow, KeyCode.LeftArrow, KeyCode.X });
            Input.Down.Add(KeyCode.V);
            shared.Atlas.OnProjectile = () => Input.Held.Remove(KeyCode.LeftArrow);
            shared.Inputs.PollInput();
            Check(shared.Trace.Count == 2 && shared.Trace.All(shot => (shot.Direction - upperLeft).sqrMagnitude < .0001f),
                "base and EX emitted in one poll share the same input sample");

            var missing = Fixture();
            Input.Held.Add(KeyCode.UpArrow);
            missing.Inputs.PollInput();
            Check(missing.Trace.Count == 0, "a shot key that never arrives cannot produce a shot");
            Input.Held.Add(KeyCode.X);
            missing.Inputs.PollInput();
            Check((missing.Trace.Single().Direction - Vector2.up).sqrMagnitude < .0001f,
                "a missing arrow without corroboration stays cardinal");
        }

        private static void DashPresentation()
        {
            foreach (bool grounded in new[] { true, false })
            {
                var m = Fixture();
                var s = m.Hero.cState;
                var body = m.Hero.GetComponent<Rigidbody2D>();
                var renderer = (SpriteRenderer)ReplacementField.GetValue(m.Visual);
                var pose = grounded ? "dash_ground" : "dash_air";
                s.onGround = grounded;
                s.facingRight = true;
                body.velocity = grounded ? Vector2.right : Vector2.up;
                m.Hero.move_input = grounded ? 1f : 0f;
                m.Visual.Tick();
                Check(StateIs(m, grounded ? "run" : "jump"), "Dash can start from running or rising");
                var scale = renderer.transform.localScale;
                m.Visual.PlayCustomState("super_invincible", false);
                s.dashing = true;
                float started = Time.time;
                m.Visual.Tick();
                for (int renderFrame = 0; renderFrame < 36; renderFrame++)
                {
                    Time.time = started + renderFrame / 120f + .0001f;
                    Time.frameCount++;
                    if (renderFrame == 10) s.onGround = !grounded;
                    if (renderFrame == 15) s.facingRight = false;
                    m.Visual.Tick();
                    Check(StateIs(m, pose) && renderer.sprite.name == pose + ":" + Math.Min(renderFrame / 5, 5) &&
                        renderer.enabled && renderer.transform.localScale.Equals(scale) &&
                        m.Visual.FacingRight == s.facingRight && m.Charms.ProtectsDash(m.Hero),
                        "visible authored frame and direction across Dash sample " + renderFrame);
                }
                Check(m.Charms.DashSmokeCount == 1, "pooled smoke is complementary and emitted once per Dash");
                s.dashing = false;
                s.onGround = grounded;
                s.falling = !grounded;
                body.velocity = grounded ? Vector2.right : -Vector2.up;
                m.Visual.Tick();
                Check(StateIs(m, grounded ? "run" : "jump_descend"), "Dash returns directly to running or falling");
                s.onGround = true;
                s.falling = false;
                m.Hero.move_input = 0f;
                body.velocity = Vector2.zero;
                m.Visual.Tick();
                Check(StateIs(m, "idle") && renderer.enabled, "Dash settles naturally to idle");
            }

            var smoke = Fixture();
            var replacement = (SpriteRenderer)ReplacementField.GetValue(smoke.Visual);
            smoke.Charms.HideDuringSmokeBombDash = true;
            smoke.Hero.cState.dashing = true;
            smoke.Visual.Tick();
            Check(!replacement.enabled && smoke.Charms.DashSmokeCount == 1 &&
                smoke.Charms.ProtectsDash(smoke.Hero), "opt-in disappearance uses smoke and leaves protection active");
            smoke.Hero.cState.dashing = false;
            smoke.Visual.Tick();
            Check(replacement.enabled, "opt-in disappearance ends on native Dash release");
            smoke.Charms.DashSmokeAvailable = false;
            smoke.Hero.cState.dashing = true;
            smoke.Visual.Tick();
            Check(replacement.enabled && smoke.Charms.ProtectsDash(smoke.Hero), "an unavailable effect leaves the body visible");
        }

        private static void AerialSomersaultShootingAngles()
        {
            var m = Fixture();
            m.Hero.cState.onGround = false;
            m.Hero.cState.casting = false;
            m.Weapons.HandleAttackInput(m.Hero, true);

            Vector2[] angles = new[]
            {
                new Vector2(1f, 0f), new Vector2(-1f, 0f),
                new Vector2(0f, 1f), new Vector2(0f, -1f),
                new Vector2(1f, 1f).normalized, new Vector2(-1f, 1f).normalized,
                new Vector2(1f, -1f).normalized, new Vector2(-1f, -1f).normalized
            };

            foreach (var angle in angles)
            {
                m.Hero.move_input = angle.x;
                m.Hero.vertical_input = angle.y;
                m.Hero.cState.facingRight = angle.x >= 0f;
                m.Hero.cState.falling = false;
                m.Visual.Tick();
                Check(StateIs(m, "jump"), $"rising midair shot at angle {angle} must preserve somersault sphere pose");

                m.Hero.cState.falling = true;
                m.Visual.Tick();
                Check(StateIs(m, "jump_descend"), $"falling midair shot at angle {angle} must preserve descending somersault sphere pose");
            }
        }

        private static void NativeHeroAudioSuppression()
        {
            var m = Fixture();
            var audioCtrl = m.Hero.gameObject.AddComponent<HeroAudioController>();
            var prefix = typeof(CupheadHeroAudioPatch).GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static);
            Check(prefix != null, "CupheadHeroAudioPatch.Prefix must exist");

            // When Cuphead is active on the hero, DASH and TAKE_HIT must return false (suppressed)
            bool dashAllowed = (bool)prefix.Invoke(null, new object[] { audioCtrl, GlobalEnums.HeroSounds.DASH });
            Check(!dashAllowed, "native DASH sound must be suppressed when Cuphead is active");

            bool hitAllowed = (bool)prefix.Invoke(null, new object[] { audioCtrl, GlobalEnums.HeroSounds.TAKE_HIT });
            Check(!hitAllowed, "native TAKE_HIT sound must be suppressed when Cuphead is active");

            // JUMP should be intercepted (TryPlayVariation plays cuphead sfx and returns false if played)
            bool jumpAllowed = (bool)prefix.Invoke(null, new object[] { audioCtrl, GlobalEnums.HeroSounds.JUMP });
            Check(!jumpAllowed, "native JUMP sound must be intercepted by Cuphead jump audio");
        }

        private static void GroundedConsecutiveShootingFingerCycle()
        {
            var m = Fixture();
            m.Hero.cState.onGround = true;

            // Shot 1: Standing forward emission starts at frame 0
            bool shot1 = m.Visual.TryPrepareEmission(m.Inputs.ReadAim(), out _);
            Check(shot1, "first emission must succeed");
            Check(StateIs(m, "shoot_forward_fire"), "state must be shoot_forward_fire on first emission");
            var spr1 = CurrentSprite(m);
            Check(spr1 != null && spr1.name == "shoot_forward_fire:0",
                $"first emission must start on frame 0 (was {spr1?.name})");

            // Advance time past frame 0 into recoil frame (index 1)
            Time.time += 0.05f;
            Time.deltaTime = 0.05f;
            Time.frameCount++;
            m.Visual.Tick();
            Check(StateIs(m, "shoot_forward_fire"), "state must remain shoot_forward_fire during active recoil");
            var spr2 = CurrentSprite(m);
            Check(spr2 != null && spr2.name == "shoot_forward_fire:1",
                $"recoil frame must be shoot_forward_fire:1 (was {spr2?.name})");

            // Advance time past recoil into settle frame (index 2)
            Time.time += 0.05f;
            Time.deltaTime = 0.05f;
            Time.frameCount++;
            m.Visual.Tick();
            var spr3 = CurrentSprite(m);
            Check(spr3 != null && spr3.name == "shoot_forward_fire:2",
                $"settle frame must be shoot_forward_fire:2 (was {spr3?.name})");

            // Shot 2: Consecutive emission must immediately restart from frame 0
            Time.time += 0.02f;
            Time.deltaTime = 0.02f;
            Time.frameCount++;
            bool shot2 = m.Visual.TryPrepareEmission(m.Inputs.ReadAim(), out _);
            Check(shot2, "consecutive emission must succeed");
            Check(StateIs(m, "shoot_forward_fire"), "state must remain shoot_forward_fire on consecutive emission");
            var spr4 = CurrentSprite(m);
            Check(spr4 != null && spr4.name == "shoot_forward_fire:0",
                $"consecutive emission must actively restart from frame 0 (was {spr4?.name})");

            // Ducking emission test
            m.Hero.vertical_input = -1f;
            bool duckShot1 = m.Visual.TryPrepareEmission(m.Inputs.ReadAim(), out _);
            Check(duckShot1, "ducking emission must succeed");
            Check(StateIs(m, "duck_shooting_fire"), "state must be duck_shooting_fire");
            var duckSpr1 = CurrentSprite(m);
            Check(duckSpr1 != null && duckSpr1.name == "duck_shooting_fire:0",
                $"ducking emission must start on frame 0 (was {duckSpr1?.name})");

            // Consecutive ducking shot must also restart from frame 0
            Time.time += 0.06f;
            Time.deltaTime = 0.06f;
            Time.frameCount++;
            m.Visual.Tick();
            bool duckShot2 = m.Visual.TryPrepareEmission(m.Inputs.ReadAim(), out _);
            Check(duckShot2, "consecutive ducking emission must succeed");
            var duckSpr2 = CurrentSprite(m);
            Check(duckSpr2 != null && duckSpr2.name == "duck_shooting_fire:0",
                $"consecutive ducking emission must restart from frame 0 (was {duckSpr2?.name})");
        }

        private static void LandingFromHighFallBreaksSphereImmediately()
        {
            var m = Fixture();
            m.Hero.hero_state = GlobalEnums.ActorStates.idle;
            m.Hero.cState.onGround = false;
            m.Hero.cState.falling = true;
            m.Hero.cState.willHardLand = true;
            m.Hero.GetComponent<Rigidbody2D>().velocity = new Vector2(0f, -12f);
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "airborne fall must show somersault sphere jump_descend");

            // Frame of impact: HK switches hero_state to hard_landing, but cState.onGround is still false
            m.Hero.hero_state = GlobalEnums.ActorStates.hard_landing;
            m.Hero.cState.onGround = false;
            m.Visual.Tick();
            Check(StateIs(m, "hard_land"), "ground impact must immediately break somersault sphere and start hard_land");

            // Advance through hard_land animation
            Time.time += 1.5f;
            Time.deltaTime = 0.5f;
            Time.frameCount += 30;
            m.Hero.hero_state = GlobalEnums.ActorStates.idle;
            m.Hero.cState.onGround = true;
            m.Hero.cState.falling = false;
            m.Hero.cState.willHardLand = false;
            m.Visual.Tick();
            Check(StateIs(m, "idle"), "after hard_land duration player must settle into idle");

            // Normal fall & landing (not hard landing) must also immediately transition to idle without delay
            m.Hero.cState.onGround = false;
            m.Hero.cState.falling = true;
            m.Hero.GetComponent<Rigidbody2D>().velocity = new Vector2(0f, -5f);
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "normal fall must show jump_descend");

            // Normal ground contact
            m.Hero.cState.falling = false;
            m.Hero.cState.onGround = true;
            m.Hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            m.Visual.Tick();
            Check(StateIs(m, "idle"), "normal ground contact must immediately transition to idle, no residual sphere");
        }

        private static void AuthoredProjectilePlayback()
        {
            var late = typeof(CupheadBullet).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            var crackshot = Fixture("Crackshot");
            var frames = new[] { new Sprite { name = "first" }, new Sprite { name = "second" } };
            crackshot.Atlas.ProjectileFrames = frames;
            crackshot.Weapons.TryShoot(crackshot.Hero);
            var bullet = crackshot.Pool.Active.Single();
            var renderer = bullet.transform.Find("Visual").GetComponent<SpriteRenderer>();
            Time.time = .035f;
            late.Invoke(bullet, null);
            Check(renderer.sprite == frames[1], "basic Crackshot advances at 30 FPS");

            var converge = Fixture("Converge");
            converge.Atlas.ProjectileFrames = frames;
            converge.Weapons.TriggerEXShot(converge.Hero);
            bullet = converge.Pool.Active.Single();
            renderer = bullet.transform.Find("Visual").GetComponent<SpriteRenderer>();
            Time.time = .09f;
            late.Invoke(bullet, null);
            Check(renderer.sprite == null && converge.Pool.ActiveCount == 1, "Converge EX ends its art without despawning its hitbox");

            foreach (string weapon in new[] { "Converge", "TwistUp" })
            {
                var mod = Fixture(weapon);
                mod.Weapons.TryShoot(mod.Hero);
                Time.time = 1f;
                mod.Weapons.TryShoot(mod.Hero);
                Check(mod.Atlas.ArtVariants.SequenceEqual(new[] { 1, 2, 0, 2, 0, 1 }),
                    weapon + " uses the three original variants across consecutive volleys");
            }
        }

        private static void WeaponEffectPlayback()
        {
            var pea = Fixture();
            pea.Weapons.TryShoot(pea.Hero);
            Check(pea.Effects.Effects.Single().Fps == 20f, "basic Peashooter flash uses the authored sample rate");
            pea.Weapons.TriggerEXShot(pea.Hero);
            Check(pea.Effects.Effects.Last().Origin == "weapon-ex-dust", "EX emits the original dust track");

            var lobber = Fixture("Lobber");
            var variants = new[] { new[] { new Sprite() }, new[] { new Sprite() }, new[] { new Sprite() } };
            lobber.Atlas.TrailVariants = variants;
            lobber.Weapons.TriggerEXShot(lobber.Hero);
            var bullet = lobber.Pool.Active.Single();
            var late = typeof(CupheadBullet).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < variants.Length; i++)
            {
                Time.time = i * .09f;
                late.Invoke(bullet, null);
            }
            Check(lobber.Effects.Effects.Where(effect => effect.Origin == "projectile-trail")
                .Select(effect => effect.Frames).SequenceEqual(variants), "Lobber EX uses all three recovered trail clips");
        }

        private static void AllWeaponsProjectilesRenderAtAuthenticPixelScale()
        {
            string[] weapons = { "Peashooter", "Spread", "Chaser", "Lobber", "Roundabout", "Crackshot", "Converge", "TwistUp" };
            var rendField = typeof(CupheadBullet).GetField("renderer", BindingFlags.Instance | BindingFlags.NonPublic);
            var animated = Fixture();
            animated.Atlas.ProjectileFrames = new[] { new Sprite { pixelsPerUnit = 1f }, new Sprite { pixelsPerUnit = 2f } };
            animated.Weapons.TryShoot(animated.Hero);
            var animatedBullet = animated.Pool.Active.Single();
            var animate = typeof(CupheadBullet).GetMethod("Animate", BindingFlags.Instance | BindingFlags.NonPublic);
            var animatedRenderer = (SpriteRenderer)rendField.GetValue(animatedBullet);
            Near(animatedRenderer.transform.localScale.x, animated.Visual.PixelScale, "source PPU keeps the original local scale");
            Time.time = .05f;
            animate.Invoke(animatedBullet, null);
            Near(animatedRenderer.transform.localScale.x / animatedRenderer.sprite.pixelsPerUnit,
                animated.Visual.PixelScale, "reimported animation frame keeps the same scale per source pixel");

            foreach (var weapon in weapons)
            {
                var m = Fixture(weapon);
                m.Weapons.TryShoot(m.Hero);
                Check(m.Pool.Active.Count > 0, $"spawned {weapon} bullet must exist in pool");
                var bullet = m.Pool.Active.Last();
                var rend = (SpriteRenderer)rendField.GetValue(bullet);
                Check(rend != null, $"bullet sprite renderer must exist for {weapon}");
                float expectedScale = m.Visual.PixelScale * rend.sprite.pixelsPerUnit;
                float actualScale = rend.transform.localScale.x;
                Check(Mathf.Abs(actualScale - expectedScale) < 0.0001f,
                    $"{weapon} bullet localScale.x must match 1:1 PixelScale {expectedScale:F6} (was {actualScale:F6})");

                // Test EX bullet scale as well
                m.Meter.Set(20f);
                m.Weapons.TriggerEXShot(m.Hero);
                var exBullet = m.Pool.Active.Last();
                Check(exBullet != null, $"spawned {weapon} EX bullet must exist");
                var exRend = (SpriteRenderer)rendField.GetValue(exBullet);
                Check(exRend != null, $"ex bullet renderer must exist for {weapon}");
                expectedScale = m.Visual.PixelScale * exRend.sprite.pixelsPerUnit * (weapon == "TwistUp" ? .5f : 1f);
                float actualExScale = exRend.transform.localScale.x;
                Check(Mathf.Abs(actualExScale - expectedScale) < 0.0001f,
                    $"{weapon} EX bullet localScale.x must match 1:1 PixelScale {expectedScale:F6} (was {actualExScale:F6})");
            }

            // Charge weapon
            {
                var m = Fixture("Charge");
                m.Weapons.HandleAttackInput(m.Hero, true);
                Time.time = .98f;
                m.Weapons.HandleAttackInput(m.Hero, false);
                Check(m.Pool.Active.Count > 0, "spawned charge bullet must exist in pool");
                var bullet = m.Pool.Active.Last();
                var rend = (SpriteRenderer)rendField.GetValue(bullet);
                Check(rend != null, "charge bullet renderer must exist");
                float expectedScale = m.Visual.PixelScale * rend.sprite.pixelsPerUnit;
                float actualScale = rend.transform.localScale.x;
                Check(Mathf.Abs(actualScale - expectedScale) < 0.0001f,
                    $"Charge bullet localScale.x must match 1:1 PixelScale {expectedScale:F6} (was {actualScale:F6})");

                m.Meter.Set(20f);
                m.Weapons.TriggerEXShot(m.Hero);
                var exBullet = m.Pool.Active.Last();
                Check(exBullet != null, "spawned charge EX bullet must exist");
                var exRend = (SpriteRenderer)rendField.GetValue(exBullet);
                Check(exRend != null, "charge ex bullet renderer must exist");
                expectedScale = m.Visual.PixelScale * exRend.sprite.pixelsPerUnit;
                float actualExScale = exRend.transform.localScale.x;
                Check(Mathf.Abs(actualExScale - expectedScale) < 0.0001f,
                    $"Charge EX bullet localScale.x must match 1:1 PixelScale {expectedScale:F6} (was {actualExScale:F6})");
            }
        }

        private static void SaveLoadIntroWaitsForNativeControl()
        {
            var m = Fixture("Peashooter");
            for (int i = 0; i < 20; i++)
            {
                m.Visual.ResetScene();
                m.Visual.QueueSaveLoadIntro();
                m.Hero.controlReqlinquished = true;
                m.Hero.acceptingInput = false;
                m.Hero.cState.onGround = true;
                m.Hero.playerData.atBench = true;
                m.Hero.animCtrl.animator.CurrentClip.name = "Bench Sit";
                m.Hero.transitionState = GlobalEnums.HeroTransitionState.ENTERING_SCENE;
                m.Hero.cState.transitioning = true;
                m.Visual.Tick();
                Check(!StateIs(m, "intro"), "intro leaves entry and its fade under native control");

                m.Hero.transitionState = GlobalEnums.HeroTransitionState.WAITING_TO_TRANSITION;
                m.Hero.cState.transitioning = false;
                m.Visual.Tick();
                Check(StateIs(m, "bench_rest") && m.Hero.controlReqlinquished && !m.Hero.acceptingInput,
                      "bench still owns control after entry finishes");

                m.Hero.controlReqlinquished = false;
                m.Hero.acceptingInput = true;
                m.Hero.playerData.atBench = false;
                GameManager.instance.IsLoadingSceneTransition = true;
                m.Visual.Tick();
                Check(StateIs(m, "idle"), "a stale Bench Sit clip cannot reapply resting after the bench releases");
                GameManager.instance.IsLoadingSceneTransition = false;
                m.Visual.Tick();
                Check(StateIs(m, "intro"), "native control and settled scene allow the intro");

                Time.deltaTime = 1f;
                m.Visual.Tick();
                Check(StateIs(m, "idle"), "intro goes to idle after its complete duration");
                m.Visual.Tick();
                Check(StateIs(m, "idle"), "intro fires once per native entry");
            }
            m.Visual.QueueSaveLoadIntro();
            m.Visual.ResetScene();
            m.Visual.Tick();
            Check(StateIs(m, "idle"), "scene reset discards a stale intro");
        }

        private static void BenchExitIdle()
        {
            var m = Fixture();
            var animator = m.Hero.animCtrl.animator;
            var original = m.Hero.GetComponent<MeshRenderer>();
            m.Visual.PlayCustomState("super_ghost_intro", true);
            m.Hero.playerData.atBench = true;
            m.Hero.cState.onGround = false;
            m.Hero.controlReqlinquished = true;
            m.Hero.acceptingInput = false;
            animator.CurrentClip.name = "Sit";
            m.Visual.Tick();
            Check(StateIs(m, "bench_sit") && CurrentSprite(m).name == "bench_sit:0" && !m.Visual.HasCustomState,
                "sit starts in the standing pose and replaces the previous visual override");
            animator.CurrentFrame = 7;
            m.Visual.Tick();
            Check(CurrentSprite(m).name == "bench_sit:7", "sit advances with the native animation frame");
            animator.CurrentClip.name = "Sit Idle";
            m.Visual.Tick();
            Check(StateIs(m, "bench_rest") && !m.Inputs.IsInputAllowed(), "bench uses crouch art even with the collider off");

            m.Hero.playerData.atBench = false;
            animator.CurrentClip.name = "Get Off";
            animator.CurrentFrame = 0;
            m.Visual.Tick();
            Check(StateIs(m, "bench_recovery") && CurrentSprite(m).name == "bench_recovery:7" &&
                !m.Inputs.IsInputAllowed(), "recovery starts seated while the bench still owns control");
            animator.CurrentFrame = 7;
            m.Visual.Tick();
            Check(CurrentSprite(m).name == "bench_recovery:0" && original.forceRenderingOff,
                "recovery ends standing while the Knight stays hidden");
            m.Hero.RegainControl();
            m.Hero.AcceptInput();
            m.Hero.cState.onGround = true;
            m.Hero.move_input = 1f;
            m.Hero.GetComponent<Rigidbody2D>().velocity = Vector2.right;
            m.Visual.Tick();
            Check(StateIs(m, "run") && m.Inputs.IsInputAllowed() && original.forceRenderingOff,
                "movement resumes in the release frame even with a stale Get Off clip");
            m.Weapons.TryShoot(m.Hero);
            Check(m.Trace.Count == 1, "combat commands also resume on native release");

            m.Hero.playerData.atBench = true;
            m.Hero.controlReqlinquished = true;
            m.Visual.Tick();
            m.Hero.playerData.atBench = false;
            animator.CurrentClip.name = "Wake";
            m.Visual.Tick();
            Check(StateIs(m, "bench_recovery"), "getting up from sleep uses the same stand animation");
            m.Hero.cState.transitioning = true;
            m.Visual.Tick();
            m.Hero.cState.transitioning = false;
            m.Visual.Tick();
            Check(!StateIs(m, "bench_recovery") && original.forceRenderingOff,
                "a scene handoff clears recovery even if a bench animation remains selected");
        }

        private static void FreeFire()
        {
            foreach (var weapon in Enum.GetNames(typeof(ModEntry.Weapon)))
            {
                var m = Fixture(weapon);
                m.Hero.cState.inWalkZone = true;
                m.Hero.controlReqlinquished = true;
                m.Weapons.HandleAttackInput(m.Hero, true);
                m.Weapons.TriggerEXShot(m.Hero);
                Check(m.Trace.Count == 0 && m.Meter.Value == 40, "dialogue lock protects " + weapon);
                m.Hero.controlReqlinquished = false;
                m.Hero.hero_state = GlobalEnums.ActorStates.no_input;
                m.Weapons.TriggerEXShot(m.Hero);
                Check(m.Trace.Count == 0, "native no_input blocks EX for " + weapon);
                m.Hero.hero_state = GlobalEnums.ActorStates.idle;
                m.Weapons.HandleAttackInput(m.Hero, true);
                m.Weapons.HandleAttackInput(m.Hero, false);
                Check(m.Trace.Any(p => !p.EX), "basic shot in a native walk zone: " + weapon);
                m.Weapons.TriggerEXShot(m.Hero);
                Check(m.Trace.Any(p => p.EX) && m.Meter.Value == 20, "EX in a native walk zone: " + weapon);
            }
        }

        private static void OriginalDamageProfile()
        {
            var m = Fixture();
            var enemy = Target(1, 2);
            var contact = m.SuperContact;
            contact.OriginalMilliDamage = 1240;
            var history = new ImpactHistory(4);
            var hit = CupheadCombatSystem.CreateHit(m.Hero, 2, AttackTypes.Nail, Vector2.right);
            enemy.Enemy.IsInvincible = true;
            CupheadCombatSystem.HitCupheadContact(m.Hero, enemy, Vector2.zero, contact, history, hit, false, weaponDamage: true);
            Check(enemy.Enemy.hp == 500, "immunity refuses the original hit");
            enemy.Enemy.IsInvincible = false;
            for (int i = 0; i < 25; i++)
            {
                history.Clear();
                CupheadCombatSystem.HitCupheadContact(m.Hero, enemy, Vector2.zero, contact, history, hit, false, weaponDamage: true);
            }
            Check(enemy.Enemy.hp == 469, "25 accepted hits at 1.24 deal 31 damage");
        }

        private static void KeyboardLayout()
        {
            var m = Fixture();
            Check(!m.Inputs.TryApplyKeyboardLayout("Z,X,C,V,A,A,LeftShift,Tab") &&
                m.Inputs.KeySuper == KeyCode.B, "reject a duplicate without partial changes");
            Check(m.Inputs.TryApplyKeyboardLayout("Z,X,C,B,V,A,LeftShift,Tab") &&
                m.Inputs.KeySuper == KeyCode.V && m.Inputs.KeyEX == KeyCode.B, "apply a validated layout");
        }

        private static void DeathPresentation()
        {
            var m = Fixture();
            m.Hero.cState.dead = true;
            m.Visual.Tick();
            Check(StateIs(m, "death_start"), "definitive death begins on the body");
            Time.deltaTime = .6f;
            m.Visual.Tick();
            Check(StateIs(m, "death_ghost"), "body completion hands off to the ghost");
            Time.deltaTime = .04f;
            m.Visual.Tick();
            var previous = CurrentSprite(m);
            float previousY = m.Visual.VisualFeet.y;
            Time.time += .25f;
            m.Visual.Tick();
            Check(CurrentSprite(m) != previous, "the ghost keeps animating");
            Near(m.Visual.VisualFeet.y - previousY, 125f / 55f * .25f, "the solo ghost rises at source speed");
            m.Hero.cState.dead = false;
            m.Hero.cState.hazardRespawning = true;
            m.Visual.Tick();
            Check(!StateIs(m, "death_ghost"), "the native hazard recovery can replace the death presentation");
        }

        private static void SpawnIntroInterruptions()
        {
            var cases = new (Action<ModEntry> Start, string Pose)[]
            {
                (m =>
                {
                    m.Hero.move_input = 1f;
                    m.Hero.GetComponent<Rigidbody2D>().velocity = Vector2.right;
                }, "run"),
                (m => m.Hero.cState.onGround = false, "jump"),
                (m => m.Hero.cState.dashing = true, "dash_ground"),
                (m => m.Weapons.TryShoot(m.Hero), "shoot_forward_fire")
            };
            foreach (var item in cases)
            {
                var m = Fixture();
                m.Visual.QueueSaveLoadIntro();
                m.Visual.Tick();
                Check(StateIs(m, "intro"), "intro starts before the action");
                item.Start(m);
                m.Visual.Tick();
                Check(StateIs(m, item.Pose), "action owns the pose immediately: " + item.Pose);
                if (item.Pose == "shoot_forward_fire")
                    Check(m.Trace.Count == 1, "the shot is emitted without waiting for the intro");
            }
        }

        private static void WhetstonePresentation()
        {
            var m = Fixture();
            m.Hero.playerData.atBench = true;
            m.Hero.animCtrl.animator.CurrentClip.name = "Bench Sit";
            m.Visual.Tick();
            Check(StateIs(m, "bench_rest"), "native rest owns the grounded bench pose");
            m.Hero.playerData.atBench = false;
            m.Visual.Tick();
            Time.time = 1f;
            m.Visual.Tick();
            m.Hero.cState.onGround = false;
            m.Parry.PoseActive = true;
            m.Visual.RestartParryPose("parry_axe");
            Time.deltaTime = .071f;
            m.Visual.Tick();
            Check(CurrentSprite(m).name == "parry_axe:0", "the first render keeps the attack's initial frame");
            Time.frameCount++;
            m.Visual.Tick();
            var strikeFrame = CurrentSprite(m);
            Check(strikeFrame.name == "parry_axe:2", "Whetstone body advances at 30 FPS");

            var engine = m.Parry.Engine;
            Check(engine.TryStart(0, false, false, true) && engine.ObserveContact(.01f, true) == ParryOutcome.Hit &&
                  engine.TryBeginFreeze(.01d, true), "axe hit-stop starts");
            m.Visual.HoldParryFrame();
            m.Visual.Tick();
            Check(CurrentSprite(m) == strikeFrame, "hit-stop keeps the axe body rather than swapping to normal pink Parry");

            engine.AdvanceFreeze(.15d, ParryInput.None);
            engine.CompleteRecovery();
            m.Visual.ReleaseParryFrame();
            m.Parry.PoseActive = false;
            m.Visual.Tick();
            Check(StateIs(m, "jump"), "axe recovery returns to airborne movement despite the stale bench clip");
            m.Hero.cState.onGround = true;
            m.Visual.Tick();
            Check(StateIs(m, "idle"), "landing has no residual crouch after Whetstone");
        }

        private static void KeyboardHealExAndSuper()
        {
            var m = Fixture("Peashooter");
            m.Hero.cState.onGround = true;
            m.Hero.playerData.MPCharge = 66;
            Input.Down.Add(KeyCode.A);
            Input.Held.Add(KeyCode.A);
            m.Inputs.PollInput();
            Check(m.Hero.playerData.health == 4 && m.Hero.playerData.MPCharge == 33, "A heals one mask for one native Focus cost");
            Check(m.Inputs.UsesCupheadChord("CanCast") && m.Inputs.UsesCupheadChord("CanFocus"), "A reserves the key from native casting and Focus");
            Input.Down.Clear();
            m.Inputs.PollInput();
            Check(m.Hero.playerData.health == 4 && m.Hero.playerData.MPCharge == 33, "holding A does not charge a second time");
            Input.Held.Clear();

            m.Meter.Set(100);
            Input.Down.Add(KeyCode.V);
            m.Inputs.PollInput();
            Check(m.Trace.Single().EX && !m.Super.IsExecuting && m.Meter.Value == 80, "V spends one card on the equipped EX with a full meter");
            Input.Down.Clear();

            m.Meter.Set(100);
            Input.Down.Add(KeyCode.B);
            m.Inputs.PollInput();
            Check(m.Super.IsExecuting && m.Trace.Count == 1, "B starts the Super without firing an EX");
        }

        private sealed class FakeWasPressedStub { public bool get_WasPressed() => false; }

        private static void LookForQueueInputTranspilerAndParryDisabledFallback()
        {
            var dashField = HarmonyLib.AccessTools.Field(typeof(HeroActions), "dash");
            var jumpField = HarmonyLib.AccessTools.Field(typeof(HeroActions), "jump");
            var wasPressed = typeof(FakeWasPressedStub).GetMethod("get_WasPressed");
            Check(dashField != null && jumpField != null && wasPressed != null, "HeroActions test contract fields exist");

            // 1) 0 matches -> unmodified IL, PatchApplied == false
            var zeroInput = new List<HarmonyLib.CodeInstruction>
            {
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Nop),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ret)
            };
            var zeroOut = CupheadQueueInputPatch.Transpiler(zeroInput).ToList();
            Check(!CupheadQueueInputPatch.PatchApplied && zeroOut.Count == zeroInput.Count, "0 matches skips transpiler cleanly");

            // 2) Multiple matches (1 dash + 2 jump) -> NO partial injection of FilterDash!
            var multiInput = new List<HarmonyLib.CodeInstruction>
            {
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, dashField),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Callvirt, wasPressed),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, jumpField),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Callvirt, wasPressed),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, jumpField),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Callvirt, wasPressed),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ret)
            };
            var multiOut = CupheadQueueInputPatch.Transpiler(multiInput).ToList();
            Check(!CupheadQueueInputPatch.PatchApplied && multiOut.Count == multiInput.Count,
                "multiple matches skips transpiler with zero partial injection");

            // 3) Exact 1 match each -> PatchApplied == true, +4 instructions (2 pairs of Ldarg_0 + Call)
            var singleInput = new List<HarmonyLib.CodeInstruction>
            {
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, dashField),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Callvirt, wasPressed),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, jumpField),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Callvirt, wasPressed),
                new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ret)
            };
            var singleOut = CupheadQueueInputPatch.Transpiler(singleInput).ToList();
            Check(CupheadQueueInputPatch.PatchApplied && singleOut.Count == singleInput.Count + 4,
                "exact 1 match injects both FilterDash and FilterJump");

            // 4) Parry disabled (Parry == null) -> native jump & dash edges pass through verbatim
            var m = Fixture("Peashooter");
            HarmonyLib.AccessTools.Field(typeof(ModEntry), "Parry").SetValue(m, null);
            Input.Down.Add(KeyCode.Z);
            Input.Down.Add(KeyCode.C);
            Check(CupheadQueueInputPatch.FilterJump(true, m.Hero) && !CupheadQueueInputPatch.FilterJump(false, m.Hero),
                "FilterJump passes nativeEdge verbatim when Parry is disabled");
            Check(CupheadQueueInputPatch.FilterDash(true, m.Hero) && !CupheadQueueInputPatch.FilterDash(false, m.Hero),
                "FilterDash passes nativeEdge verbatim when Parry is disabled");
            Input.Down.Clear();
        }

        private static void ShiftAimLockUpperDiagonalsSymmetric()
        {
            foreach (var shiftKey in new[] { KeyCode.LeftShift, KeyCode.RightShift })
            {
                // Up-Right: Shift + Up + Right + X
                var mRight = Fixture("Peashooter");
                mRight.Hero.cState.onGround = true;
                Input.Held.Add(shiftKey);
                Input.Held.Add(KeyCode.UpArrow);
                Input.Held.Add(KeyCode.RightArrow);
                Input.Held.Add(KeyCode.X);
                mRight.Inputs.PollInput();
                Check(mRight.IsAimLocked, $"{shiftKey}+Up+Right locks aim");
                Check(mRight.Trace.Count == 1, $"{shiftKey}+Up+Right fires shot");
                Near(mRight.Trace[0].Direction.x, 0.7071f, $"{shiftKey}+Up+Right aim.x", 0.01f);
                Near(mRight.Trace[0].Direction.y, 0.7071f, $"{shiftKey}+Up+Right aim.y", 0.01f);
                Input.Held.Clear();

                // Up-Left: Shift + Up + Left + X (identical conditions)
                var mLeft = Fixture("Peashooter");
                mLeft.Hero.cState.onGround = true;
                Input.Held.Add(shiftKey);
                Input.Held.Add(KeyCode.UpArrow);
                Input.Held.Add(KeyCode.LeftArrow);
                Input.Held.Add(KeyCode.X);
                mLeft.Inputs.PollInput();
                Check(mLeft.IsAimLocked, $"{shiftKey}+Up+Left locks aim");
                Check(mLeft.Trace.Count == 1, $"{shiftKey}+Up+Left fires shot");
                Near(mLeft.Trace[0].Direction.x, -0.7071f, $"{shiftKey}+Up+Left aim.x", 0.01f);
                Near(mLeft.Trace[0].Direction.y, 0.7071f, $"{shiftKey}+Up+Left aim.y", 0.01f);
                Input.Held.Clear();
            }
        }

        private static void BounceApexTelemetryTracksAscentApexInconclusiveAndInterruption()
        {
            // 1) Negative velocity before next physics step must NOT emit a false apex;
            //    next physics step with positive vy latches InitialVy and tracks peak Y until apex.
            var tracker = new BounceApexTracker();
            tracker.Arm(ParryTargetKind.OffensiveRoll, startY: 10.0f, currentFixedTime: 1.00f, expiryTime: 1.20f);
            Check(tracker.Step(currentFixedTime: 1.00f, currentTime: 1.005f, y: 9.9f, vy: -12.0f, grounded: false) == BounceApexStatus.Pending,
                "negative vy on same fixed step stays pending without false apex");
            Check(!tracker.Ascending && tracker.Active, "remains armed waiting for physics impulse");

            Check(tracker.Step(currentFixedTime: 1.02f, currentTime: 1.02f, y: 10.2f, vy: 16.5f, grounded: false) == BounceApexStatus.Pending,
                "positive vy on next physics step begins ascent");
            Check(tracker.Ascending, "ascent confirmed");
            Near(tracker.InitialVy, 16.5f, "effective initial upward velocity recorded");

            Check(tracker.Step(currentFixedTime: 1.04f, currentTime: 1.04f, y: 12.8f, vy: 9.0f, grounded: false) == BounceApexStatus.Pending,
                "rising tracks intermediate Y");
            Check(tracker.Step(currentFixedTime: 1.06f, currentTime: 1.06f, y: 13.7f, vy: 1.5f, grounded: false) == BounceApexStatus.Pending,
                "rising tracks peak Y");
            Check(tracker.Step(currentFixedTime: 1.08f, currentTime: 1.08f, y: 13.6f, vy: -0.5f, grounded: false) == BounceApexStatus.Apex,
                "vy <= 0 after ascent finalizes apex");
            Check(!tracker.Active, "tracker disarms after apex");
            Near(tracker.PeakY, 13.7f, "highest Y preserved at apex");
            Near(tracker.DeltaY, 3.7f, "deltaY computed from startY to peakY");

            // 2) No upward impulse before deadline/ground -> Inconclusive (never false Apex)
            var noImpulse = new BounceApexTracker();
            noImpulse.Arm(ParryTargetKind.NativeHazard, startY: 5.0f, currentFixedTime: 2.00f, expiryTime: 2.20f);
            Check(noImpulse.Step(currentFixedTime: 2.02f, currentTime: 2.02f, y: 4.8f, vy: -8.0f, grounded: false) == BounceApexStatus.Pending,
                "negative vy before deadline stays pending");
            Check(noImpulse.Step(currentFixedTime: 2.22f, currentTime: 2.22f, y: 4.0f, vy: -10.0f, grounded: false) == BounceApexStatus.Inconclusive,
                "no upward impulse past deadline reports inconclusive");
            Check(!noImpulse.Active && noImpulse.InitialVy == 0f, "inconclusive leaves tracker inactive with zero initialVy");

            // 3) Interruption mid-ascent -> Interrupted, no subsequent apex
            var interrupted = new BounceApexTracker();
            interrupted.Arm(ParryTargetKind.Whetstone, startY: 8.0f, currentFixedTime: 3.00f, expiryTime: 3.20f);
            Check(interrupted.Step(currentFixedTime: 3.02f, currentTime: 3.02f, y: 8.5f, vy: 14.0f, grounded: false) == BounceApexStatus.Pending,
                "ascent begins before interruption");
            Check(interrupted.Interrupt() == BounceApexStatus.Interrupted, "interruption reports Interrupted");
            Check(!interrupted.Active && !interrupted.Ascending, "interruption clears active state");
            Check(interrupted.Step(currentFixedTime: 3.04f, currentTime: 3.04f, y: 9.0f, vy: -1.0f, grounded: false) == BounceApexStatus.Pending,
                "no stale apex emitted after interruption");
        }

        private static void LeftControlPrimaryAimLockAndShiftFallbackAllEightDirections()
        {
            var m = Fixture("Peashooter");
            Check(m.Inputs.TryApplyKeyboardLayout("Z,X,C,V,B,A,LeftControl,Tab"), "LeftControl layout accepted");
            Check(m.Inputs.KeyLockAim == KeyCode.LeftControl, "KeyLockAim set to LeftControl");
            m.Hero.cState.onGround = true;

            // 1) All 8 directions with LeftControl + Arrows + X
            var directions = new[]
            {
                (Keys: new[] { KeyCode.RightArrow }, Ex: 1f, Ey: 0f),
                (Keys: new[] { KeyCode.RightArrow, KeyCode.UpArrow }, Ex: 0.7071f, Ey: 0.7071f),
                (Keys: new[] { KeyCode.UpArrow }, Ex: 0f, Ey: 1f),
                (Keys: new[] { KeyCode.LeftArrow, KeyCode.UpArrow }, Ex: -0.7071f, Ey: 0.7071f),
                (Keys: new[] { KeyCode.LeftArrow }, Ex: -1f, Ey: 0f),
                (Keys: new[] { KeyCode.LeftArrow, KeyCode.DownArrow }, Ex: -0.7071f, Ey: -0.7071f),
                (Keys: new[] { KeyCode.DownArrow }, Ex: 0f, Ey: -1f),
                (Keys: new[] { KeyCode.RightArrow, KeyCode.DownArrow }, Ex: 0.7071f, Ey: -0.7071f)
            };
            foreach (var d in directions)
            {
                m.Trace.Clear();
                Time.time += 0.25f;
                Input.Held.Clear();
                Input.Held.Add(KeyCode.LeftControl);
                Input.Held.Add(KeyCode.X);
                foreach (var k in d.Keys) Input.Held.Add(k);
                m.Inputs.PollInput();
                Check(m.IsAimLocked, "LeftControl locks aim");
                Check(m.Trace.Count == 1, "LeftControl + arrows fires shot");
                Near(m.Trace[0].Direction.x, d.Ex, "LeftControl 8-way aim.x", 0.01f);
                Near(m.Trace[0].Direction.y, d.Ey, "LeftControl 8-way aim.y", 0.01f);
            }

            // 2) LeftShift and RightShift remain active as alternatives when LeftControl is primary
            foreach (var altShift in new[] { KeyCode.LeftShift, KeyCode.RightShift })
            {
                Input.Held.Clear();
                Input.Held.Add(altShift);
                m.Inputs.PollInput();
                Check(m.IsAimLocked, $"{altShift} remains valid AimLock alternative");
            }

            // 3) EX (V) with LeftControl + Up + Left
            m.Trace.Clear();
            m.Meter.Set(40);
            Input.Held.Clear();
            Input.Held.Add(KeyCode.LeftControl);
            Input.Held.Add(KeyCode.UpArrow);
            Input.Held.Add(KeyCode.LeftArrow);
            Input.Down.Add(KeyCode.V);
            m.Inputs.PollInput();
            Check(m.Trace.Count == 1 && m.Trace[0].EX, "EX fires with LeftControl + Up + Left");
            Near(m.Trace[0].Direction.x, -0.7071f, "EX Up+Left aim.x", 0.01f);
            Near(m.Trace[0].Direction.y, 0.7071f, "EX Up+Left aim.y", 0.01f);
            Input.Down.Clear();

            // 4) Airborne diagonal shot (Up + Left + X)
            m.Hero.cState.onGround = false;
            m.Trace.Clear();
            Time.time += 0.25f;
            Input.Held.Clear();
            Input.Held.Add(KeyCode.UpArrow);
            Input.Held.Add(KeyCode.LeftArrow);
            Input.Held.Add(KeyCode.X);
            m.Inputs.PollInput();
            Check(m.Trace.Count == 1, "airborne Up+Left+X fires shot");
            Near(m.Trace[0].Direction.x, -0.7071f, "airborne Up+Left aim.x", 0.01f);
            Near(m.Trace[0].Direction.y, 0.7071f, "airborne Up+Left aim.y", 0.01f);
            Input.Held.Clear();
        }

        private static void AimLockToggleModeSupportsThreeKeyUpperLeftDiagonalAndResetsSafely()
        {
            var m = Fixture("Peashooter");
            m.Hero.cState.onGround = true;
            m.AimLockToggle.Value = true;

            // 1) Tap LeftControl once -> AimLock stays active after releasing LeftControl
            Input.Down.Add(KeyCode.LeftControl);
            m.Inputs.PollInput();
            Input.Down.Clear();
            Check(m.IsAimLocked, "first LeftControl tap latches AimLock");

            // 2) Only 3 keys held (Up + Left + X, no modifier held!) -> fires Up-Left diagonal while locked
            m.Trace.Clear();
            Time.time += 0.25f;
            Input.Held.Add(KeyCode.UpArrow);
            Input.Held.Add(KeyCode.LeftArrow);
            Input.Held.Add(KeyCode.X);
            m.Inputs.PollInput();
            Check(m.IsAimLocked, "AimLock remains active with only 3 keys held");
            Check(m.Trace.Count == 1, "3-key Up+Left+X fires shot while AimLock toggled");
            Near(m.Trace[0].Direction.x, -0.7071f, "toggled 3-key Up+Left aim.x", 0.01f);
            Near(m.Trace[0].Direction.y, 0.7071f, "toggled 3-key Up+Left aim.y", 0.01f);
            Input.Held.Clear();

            // 3) Second tap turns AimLock off
            Input.Down.Add(KeyCode.LeftControl);
            m.Inputs.PollInput();
            Input.Down.Clear();
            Check(!m.IsAimLocked, "second LeftControl tap releases AimLock");

            // 4) ResetAimLock clears toggle safely (focus loss / scene transition)
            Input.Down.Add(KeyCode.LeftControl);
            m.Inputs.PollInput();
            Input.Down.Clear();
            Check(m.IsAimLocked, "re-latched AimLock");
            m.Inputs.ResetAimLock();
            Check(!m.IsAimLocked, "ResetAimLock clears toggled state");
        }

        private static void AlternateShootKeyAndNumPad7EnableUpperLeftWithoutAlteringArrows()
        {
            var m = Fixture("Peashooter");
            m.Hero.cState.onGround = true;

            // 1) Disabled by default: J and Keypad7 do nothing
            Input.Held.Clear();
            Input.Held.Add(KeyCode.Keypad7);
            Input.Held.Add(KeyCode.J);
            m.Inputs.PollInput();
            Check(m.Trace.Count == 0, "J does not shoot when ShootAltKey is None");
            var defaultAim = m.Inputs.ReadAim();
            Near(defaultAim.Direction.x, 1f, "Keypad7 does not alter aim when disabled", 0.01f);
            Near(defaultAim.Direction.y, 0f, "Keypad7 y stays 0 when disabled", 0.01f);
            Input.Held.Clear();

            // 2) ShootAltKey = J with LeftControl + Up + Left fires upper-left locked shot
            m.ShootAltKey.Value = KeyCode.J;
            Time.time += 0.25f;
            Input.Held.Add(KeyCode.LeftControl);
            Input.Held.Add(KeyCode.UpArrow);
            Input.Held.Add(KeyCode.LeftArrow);
            Input.Held.Add(KeyCode.J);
            m.Inputs.PollInput();
            Check(m.IsAimLocked, "LeftControl locks aim with ShootAltKey");
            Check(m.Trace.Count == 1, "ShootAltKey fires shot with Up+Left");
            Near(m.Trace[0].Direction.x, -0.7071f, "ShootAltKey Up+Left aim.x", 0.01f);
            Near(m.Trace[0].Direction.y, 0.7071f, "ShootAltKey Up+Left aim.y", 0.01f);
            Input.Held.Clear();

            // 3) Optional NumPad7 with X fires upper-left diagonal only while held
            m.EnableNumPadUpLeft.Value = true;
            m.Trace.Clear();
            Time.time += 0.25f;
            Input.Held.Add(KeyCode.Keypad7);
            Input.Held.Add(KeyCode.X);
            m.Inputs.PollInput();
            Check(m.Trace.Count == 1, "Keypad7 + X fires shot");
            Near(m.Trace[0].Direction.x, -0.7071f, "Keypad7 aim.x", 0.01f);
            Near(m.Trace[0].Direction.y, 0.7071f, "Keypad7 aim.y", 0.01f);
            Input.Held.Clear();

            // 4) Releasing Keypad7 stops aiming up-left immediately (no synthesized/sticky input)
            var releasedAim = m.Inputs.ReadAim();
            Near(releasedAim.Direction.y, 0f, "releasing Keypad7 clears vertical aim immediately", 0.01f);
        }
    }
}
