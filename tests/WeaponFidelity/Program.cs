using System;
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
        private static bool StateIs(ModEntry m, string pose) => (string)PoseState.GetValue(m.Visual) == pose;
        private static int passed, failed;

        private static int Main(string[] args)
        {
            if (args.SequenceEqual(new[] { "--compare" })) return Compare();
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
            EX("Lobber", 1, 28, 1600);
            EX("Roundabout", 1, 5, 1000);
            EX("Charge", 1, 26, 0);
            EX("Crackshot", 1, 14, 950);
            EX("Converge", 1, 21, 0);
            EX("TwistUp", 1, 8, 1100);
            Run("capacity rejection for a whole volley spends no card", Capacity);
            Run("partial volley rejection and exception roll back pool and EX card", VolleyRollback);
            Run("failed Chaser replacement leaves the existing orbit active", OrbitRollback);
            Run("Charge buffers release across cooldown and cancels at suspension", ChargeBuffer);
            Run("source Charge uses the recovered weak, medium and full thresholds", SourceCharge);
            Run("held shots keep cadence phase without accumulating missed fire", HeldCadence);
            Run("Spread uses recovered cone and clips radial starts before terrain", SpreadShape);
            Run("Converge range follows the recovered 2000 pixels", ConvergeRange);
            Run("Converge aim lock narrows the fan and EX follows the vertical axis", ConvergeAim);
            Run("Roundabout crosses turn threshold within a step at 50/120 Hz", RoundaboutStage);
            Run("Roundabout return delivers calibrated damage through the native Nail contract", RoundaboutReturnDamage);
            Run("Crackshot emits a separate second-stage trace at 290 pixels", CrackshotStage);
            Run("Lobber basic and Twist-Up integrate at 50/120 Hz", FixedSteps);
            Run("Lobber EX has its timed fuse at normal scale without a range cut", LobberFuse);
            Run("vertical sweeps split at the apex and solve true query contact time", Apex);
            Run("Lobber collides and spends exactly two floor bounces at 50 and 120 Hz", LobberBounces);
            Run("an overlap fallback does not damage across a wall", OverlapWall);
            Run("Chaser retargets a vulnerable visible enemy using the eased turn", Homing);
            Run("Roundabout EX pulses across both stages with per-entity limit", ReboundPulses);
            Run("a synchronous hit cannot consume a freshly recycled projectile", ReentrantImpact);
            Run("an idle P. Turret retries at its host interval", IdleTurret);
            Run("Chaser EX orbits and a new activation releases the old group", Orbit);
            Run("Charge EX hits visible entity only once, excluding blocked one", Radial);
            Run("Converge EX stops at an earlier solid and has a bounded life", Converge);
            Run("Peashooter EX hits one entity through multiple colliders, recycles history", PeaPulses);
            Run("Peashooter EX admits five targets and completes their pending pulses", PeaLastTarget);
            Run("Twist-Up EX refreshes the same entity up to its damage cap", Cyclone);
            Run("Energy Beam consumes full meter, blocks on terrain, releases pose and lock", Beam);
            Run("Super II ends after its time budget, or immediately on death", Invincibility);
            Run("pause preserves Super II budget and blocks protected firing pose", SuperPause);
            Run("Giant Ghost approaches a visible target and cleans up on transition", Ghost);
            Run("Parry hit-stop delays regular shot, EX and Super activation", FrozenBlocks);
            Run("Parry hands native jump and dash replay off before buffered shot", BufferedShot);
            Run("airborne diagonal input uses directional aim; progression keeps its chord", Direction);
            Run("ordinary shots preserve distinct simultaneous projectile identities", ConcurrentShots);
            Run("aim lock affects native horizontal speeds only on the ground", AimLockMotion);
            Run("animation differentiates emission, free air, Parry, dash and cinematic drop", AirPoses);
            Run("HUD owns only its renderer flags and respects cache invalidation", HudPersistence);
            Run("missing and corrupt HUD assets keep the native masks and Soul", HudFallback);
            Run("fatal activation is latched across scene and config changes", FatalActivation);
            Run("matching FSM action receives one scoped Nail carrier", NativeAction);
            Run("two colliders dispatch independently per projectile without bypassing immunity", Immunity);
            Run("Crackshot turret fires independently and Parry changes its role", Turret);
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
            Time.time = Time.fixedTime = Time.unscaledTime = 0;
            Time.deltaTime = Time.fixedDeltaTime = .02f;
            Time.frameCount = 0;
            Physics2D.Cast = null;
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
                m.Weapons.TryShoot(m.Hero);
                Check(m.Trace.Count == count, "initial volley size");
                Check(m.Trace.All(s => s.Stage == "spawn" && s.Weapon == asset && !s.EX && s.Damage == damage && s.Range > 0f && s.Radius > 0f),
                    "initial spawn payload");
                Near(m.Trace[0].Speed, speedPx * m.MotionScale, "initial speed");
                if (weapon == "Spread" || weapon == "Converge")
                {
                    Near(m.Trace[0].Direction.y, -m.Trace[count - 1].Direction.y, "symmetric outer shots");
                    Check(m.Trace[0].Direction.y < -.4f && m.Trace[count / 2].Direction.y == 0f, "distinct fan lanes");
                }
                Time.time = period - .001f;
                m.Weapons.TryShoot(m.Hero);
                Check(m.Trace.Count == count, "too early for a second volley");
                Time.time = period + .001f;
                m.Weapons.TryShoot(m.Hero);
                Check(m.Trace.Count == count * 2 && m.Pool.ActiveCount == count * 2, "second volley");
                Check(m.Host.AttackClears == 2, "clear native queue only on emission");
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
            m.Weapons.TryShoot(m.Hero);
            Check(m.Pool.ActiveCount == 0 && m.Host.AttackClears == 0, "partial normal batch rolled back");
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
            Check(m.Trace.Select(t => t.Damage).SequenceEqual(new[] { 6, 20, 20, 46 }), "source damage tiers");
            Check(m.Trace.Take(3).All(t => t.Weapon == "Charge") && m.Trace.Last().Weapon == "ChargeFull",
                "the medium tier preserves the available compatible presentation");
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
            Near((float)Math.Atan2(m.Trace[0].Direction.y, m.Trace[0].Direction.x) * Mathf.Rad2Deg, -30f, "outermost handoff ray");
            var wall = Target(0, .5f, true);
            Physics2D.Line = (start, end) => end.x > .5f ? new[] { Sample(wall, .5f) } : null;
            m.Weapons.TriggerEXShot(m.Hero);
            var rays = m.Trace.Skip(5).ToArray();
            Near(rays[0].Position.x, .5f, "ray cannot spawn on the far side of the wall");
            Near(((Vector2)rays[4].Position).magnitude, 100f / 55f, "unblocked ring radius");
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
            Near((float)Math.Atan2(locked.y, locked.x) * Mathf.Rad2Deg, -10f, "locked outer lane");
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
            for (int i = 0; i < rate / 2; i++) Step(m, 1f / rate);
            return (m.Pool.Active.Single().transform.position, m.Trace.First(), m.Trace.Last());
        }

        private static void RoundaboutStage()
        {
            var a = StageAt("Roundabout", 50);
            var b = StageAt("Roundabout", 120);
            Check(a.Stage.Stage == "second-stage" && a.Stage.Direction.x < 0f, "reverse");
            Near(a.Stage.Position.x - a.Start.Position.x, 550f / 55f, "550 px from the actual fixture muzzle");
            Near(a.Stage.Speed, 1400f / 55f * 1.6f, "return speed");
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
            for (int i = 0; i < 30 && m.Pool.ActiveCount != 0; i++) Step(m, .02f);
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

        private static void LobberFuse()
        {
            var m = Fixture("Lobber");
            m.Weapons.TriggerEXShot(m.Hero);
            var origin = m.Trace.Single().Position;
            for (int i = 0; i < 98; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 1, "before fuse");
            Check(((Vector2)(m.Pool.Active[0].transform.position - origin)).magnitude > 25f,
                "old 25-unit range cannot consume the fuse");
            for (int i = 0; i < 4; i++) Step(m, .02f);
            Check(m.Pool.ActiveCount == 0 && FixtureCombat.Hits.Count == 0, "fuse closes projectile");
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

        private static void ReboundPulses()
        {
            var a = Fixture("Roundabout");
            a.MotionScale = .005f;
            var target = Target(1, 2);
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(target, 0), Sample(target, 0) };
            a.Weapons.TriggerEXShot(a.Hero);
            Step(a, .02f);
            for (int i = 0; i < 8; i++) Step(a, .02f);
            Check(FixtureCombat.Hits.Count == 1, "duplicate colliders and the turn do not reset damage cadence");
            for (int i = 0; i < 85; i++) Step(a, .02f);
            Check(FixtureCombat.Hits.Count == 7 && FixtureCombat.Hits.Sum(x => x.Damage) == 35,
                "seven 5-damage pulses complete the capped budget");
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

        private static void IdleTurret()
        {
            var m = Fixture("Crackshot");
            int scans = 0;
            Physics2D.Overlap = (at, r) => { if (r > 1f) scans++; return null; };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 30; i++) Step(m, .02f);
            Check(scans == 1, "the anchored turret tries once before its retry interval");
            for (int i = 0; i < 8; i++) Step(m, .02f);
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

        private static void Radial()
        {
            var m = Fixture("Charge");
            var visible = Target(1, 2f);
            var blocked = Target(2, 3f);
            Physics2D.Overlap = (at, radius) =>
            {
                Near(radius, 300f / 55f, "radius of radial attack");
                return new[] { visible, visible, blocked };
            };
            Physics2D.Line = (from, to) => to.x > 2.5f ? new[] { Sample(Target(0, 2.5f, true), 2.5f) } : null;
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 26, AttackTypes.Spell), "one unoccluded hit");
            Check(m.Pool.ActiveCount == 0, "radial is one-shot");
        }

        private static void Converge()
        {
            var m = Fixture("Converge");
            Collider2D near = Target(1, 2), behind = Target(2, 5), wall = Target(0, 3, true);
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(behind, 5), Sample(wall, 3), Sample(near, 2) };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 20; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Single() == (1, 21, AttackTypes.Spell), "front target once, hidden target never");
            Check(m.Pool.ActiveCount == 0, "bounded visual/hitbox life");
        }

        private static void PeaPulses()
        {
            var m = Fixture();
            var target = Target(1, 2);
            Physics2D.Cast = (at, radius, direction, max) => new[] { Sample(target, 0), Sample(target, 0) };
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 8; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Select(h => h.Damage).SequenceEqual(new[] { 8, 8, 9 }), "25 per entity spaced by travel");
            m.Pool.DespawnAll();
            m.Weapons.TriggerEXShot(m.Hero);
            Step(m, .02f);
            Check(FixtureCombat.Hits.Last().Damage == 8 && FixtureCombat.Hits.Count == 4, "recycled pulse state is fresh");
        }

        private static void PeaLastTarget()
        {
            var m = Fixture();
            var enemies = Enumerable.Range(1, 6).Select(n => Target(n, n)).ToArray();
            Physics2D.Cast = (at, radius, direction, max) => enemies.Select(e => Sample(e, 0)).ToArray();
            m.Weapons.TriggerEXShot(m.Hero);
            for (int i = 0; i < 12; i++) Step(m, .02f);
            var perTarget = FixtureCombat.Hits.GroupBy(hit => hit.Id).ToArray();
            Check(perTarget.Length == 5 && perTarget.All(hits => hits.Sum(h => h.Damage) == 25),
                "admitted entities still receive all three pulses, sixth entity is excluded");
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
        }

        private static void Beam()
        {
            var m = Fixture();
            Collider2D near = Target(1, 2), behind = Target(2, 5), wall = Target(0, 3, true);
            Physics2D.Cast = (at, radius, dir, max) =>
            {
                Near(at.x, .5f, "beam origin");
                return new[] { Sample(behind, 5), Sample(wall, 3), Sample(near, 2), Sample(near, 2) };
            };
            m.Meter.Set(100);
            Check(m.Super.TriggerSuper() && m.Meter.Value == 0 && m.Super.LocksHorizontalMovement && StateIs(m, "super_beam"), "beam state");
            for (int i = 0; i < 70; i++) Step(m, .02f);
            Check(FixtureCombat.Hits.Select(h => h.Damage).SequenceEqual(new[] { 15, 14, 15, 14, 15 }) &&
                  FixtureCombat.Hits.All(h => h.Id == 1), "five legal pulses only");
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
            Physics2D.Overlap = (at, radius) => new[] { target };
            Check(m.Super.TriggerSuper() && m.Effects.GhostActive, "ghost begins");
            for (int i = 0; i < 12; i++) Step(m, .02f);
            Check(m.Effects.GhostPoint.x > 2f && FixtureCombat.Hits.Any(h => h.Id == 1), "ghost advances and pulses");
            int hits = FixtureCombat.Hits.Count;
            m.Hero.cState.transitioning = true;
            Step(m, .02f);
            Check(!m.Super.IsExecuting && !m.Effects.GhostActive && FixtureCombat.Hits.Count == hits, "transition cleanup");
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
            var d = CupheadInputController.GetAimDirection(m.Hero);
            Near(d.x, -.707107f, "air x");
            Near(d.y, -.707107f, "air y");
            m.Hero.cState.onGround = true;
            Near(CupheadInputController.GetAimDirection(m.Hero).y, 0f, "ground crouch");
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
            m.Host.AttackAllowed = false;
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
            object[] prefix = { hero, null };
            patch.GetMethod("Prefix", flags).Invoke(null, prefix);
            try { return hero.RUN_SPEED; }
            finally { patch.GetMethod("Finalizer", flags).Invoke(null, new[] { hero, prefix[1], null }); }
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
        }

        private static void AirPoses()
        {
            var m = Fixture();
            m.Hero.cState.onGround = false;
            m.Host.AttackAllowed = false;
            m.Weapons.HandleAttackInput(m.Hero, true);
            m.Visual.Tick();
            Check(StateIs(m, "jump"), "held without an emission retains rising pose");
            m.Hero.cState.falling = true;
            m.Visual.Tick();
            Check(StateIs(m, "jump_descend"), "free fall retains descending pose");
            m.Host.AttackAllowed = true;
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
            m.Host.AttackAllowed = true;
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
                Soul = new GameObject("Soul");
            internal readonly Renderer HealthMask, SoulOrb;
            internal readonly MethodInfo Late = typeof(UIManager).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

            internal HudScene(bool soulAvailable)
            {
                Health.transform.SetParent(Canvas.transform, false);
                HealthMask = Health.AddComponent<Renderer>();
                SoulOrb = Soul.AddComponent<Renderer>();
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
                hud.LateUpdate();
                var loaded = ImageConversion.LastDecoded;
                Check(hud.HealthMask.forceRenderingOff && hud.HealthMask.enabled, "hide via independent flag");
                Check(hud.SoulOrb.enabled && !hud.SoulOrb.forceRenderingOff, "Soul belongs to the host");
                hud.HealthMask.enabled = false;
                Time.unscaledTime = .02f;
                hud.LateUpdate();
                Check(hud.Health.transform.RendererScans == 1, "no polling when a Soul root is missing");
                Time.unscaledTime = .51f;
                hud.LateUpdate();
                Check(hud.Health.transform.RendererScans == 2, "refresh reuses storage on its own interval");
                hud.Mod.Hero.playerData.healthBlue = 1;
                hud.LateUpdate();
                Check(!hud.HealthMask.forceRenderingOff && !hud.HealthMask.enabled && preHidden.forceRenderingOff,
                    "native flags restored individually during blue health");
                hud.Mod.Hero.playerData.healthBlue = 0;
                hud.LateUpdate();
                Check(hud.HealthMask.forceRenderingOff, "plain health owns the mask again");
                hud.Mod.Hero.playerData.equippedCharm_29 = true;
                hud.LateUpdate();
                Check(!hud.HealthMask.forceRenderingOff, "Hiveblood indicator remains native");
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
                Check(!hud.HealthMask.forceRenderingOff && !hud.SoulOrb.forceRenderingOff &&
                      hud.Health.transform.RendererScans == 0, "missing assets leave the host HUD alone");
                GUI.LastLabel = null;
                typeof(UIManager).GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud.Mod.UI, null);
                Check(GUI.LastLabel == "Super 2/5", "card count remains readable");
                var assets = Directory.CreateDirectory(Path.Combine(directory.FullName, "bad"));
                File.WriteAllBytes(Path.Combine(assets.FullName, "hud_hp_3.png"), new byte[] { 0 });
                hud.Mod.HudAssetDirectory.Value = assets.FullName;
                hud.LateUpdate();
                Check(ImageConversion.LastDecoded.Destroyed && !hud.HealthMask.forceRenderingOff, "decode failure releases texture");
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
            for (int i = 0; i < 22; i++) Step(m, .02f);
            Check(turret.CanParryTurret(m.Hero), "turret anchors and becomes eligible");
            Check(m.Trace.Any(p => p.Stage == "spawn" && p.Weapon == "CrackshotHoming" && p.Damage == 4),
                "turret fires a separate projectile");
            turret.LaunchTurret(Vector2.right);
            Check(!turret.CanParryTurret(m.Hero), "launched turret cannot be replayed");
            var previous = turret.transform.position;
            Step(m, .02f);
            Check(turret.transform.position.x > previous.x, "launched turret moves");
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
    }
}
