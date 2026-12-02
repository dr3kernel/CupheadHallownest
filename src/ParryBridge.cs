using System;
#if !CUPHEAD_STATIC
using HarmonyLib;
#endif
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace CupheadHallownest
{
    internal sealed class ParryBridge
    {
        private readonly HeroController hero;
        private readonly ModEntry mod;
        private readonly Collider2D body;
        private readonly Rigidbody2D motion;
        private readonly ImpactHistory slapHits = new ImpactHistory(4);
        private readonly CupheadParryEngine engine = new CupheadParryEngine();
        private BounceShroom pendingShroom;
        private ParryTargetKind pendingKind;
        private float poseUntil = -1f;
        private float nextPreview;
        private int hitStopScene;
        private bool wasGrounded, wasDashing;
        private float groundSugarUntil = -1f;
        private readonly ParryContactHistory contacts = new ParryContactHistory();
        private int[] refusedIds = new int[16];
        private int refusedCount;
        private int lastEdgeFrame = -1;
        private string phase;
        private BounceApexTracker diagBounce;
        private int diagBounceRemaining = 32;
        private int jumpPriorityRemaining = 48;
#if ATHENA_VERIFICATION
        private static int nextAttemptId;
        private int attemptId;
        private bool sampleBounce;
        private float bounceFixedTime, bounceDeadline;
#endif

#if CUPHEAD_STATIC
        private static readonly Func<HeroController, bool> CanWallJump = h => h.CanWallJump();
        private static readonly Func<HeroController, bool> CanJump = h => h.CanJump();
        private static readonly Func<HeroController, bool> CanDoubleJump = h => h.CanDoubleJump();
        private static readonly NativeField<HeroController, bool> JumpQueue = (HeroController h) => ref h.jumpQueuing;
        private static readonly NativeField<HeroController, bool> DoubleQueue = (HeroController h) => ref h.doubleJumpQueuing;
        private static readonly NativeField<HeroController, bool> AirDashed = (HeroController h) => ref h.airDashed;
        private static readonly Action<HeroController> CancelDoubleJump = h => h.CancelDoubleJump();
        private static readonly Action<HeroController> CancelBounce = h => h.CancelBounce();
#else
        private static readonly Func<HeroController, bool> CanWallJump = NativeCheck("CanWallJump");
        private static readonly Func<HeroController, bool> CanJump = NativeCheck("CanJump");
        private static readonly Func<HeroController, bool> CanDoubleJump = NativeCheck("CanDoubleJump");
        private static readonly AccessTools.FieldRef<HeroController, bool> JumpQueue = NativeBoolField("jumpQueuing");
        private static readonly AccessTools.FieldRef<HeroController, bool> DoubleQueue = NativeBoolField("doubleJumpQueuing");
        private static readonly AccessTools.FieldRef<HeroController, bool> AirDashed = NativeBoolField("airDashed");
        private static readonly Action<HeroController> CancelDoubleJump = NativeAction("CancelDoubleJump");
        private static readonly Action<HeroController> CancelBounce = NativeAction("CancelBounce");
#endif

        internal static bool VerifyNativeContracts(out string missing)
        {
            var absent = new System.Collections.Generic.List<string>(8);
            if (!CupheadQueueInputPatch.PatchApplied) absent.Add("LookForQueueInput.Transpiler");
            if (CanWallJump == null) absent.Add("CanWallJump");
            if (CanJump == null) absent.Add("CanJump");
            if (CanDoubleJump == null) absent.Add("CanDoubleJump");
            if (JumpQueue == null) absent.Add("jumpQueuing");
            if (DoubleQueue == null) absent.Add("doubleJumpQueuing");
            if (AirDashed == null) absent.Add("airDashed");
            if (CancelDoubleJump == null) absent.Add("CancelDoubleJump");
            missing = string.Join(",", absent);
            return absent.Count == 0;
        }

        private static Collider2D[] ParryBuffer = new Collider2D[16];
        private static readonly ContactFilter2D ParryFilter = new ContactFilter2D { useTriggers = true };
        private static readonly int EnemyLayer = LayerMask.NameToLayer("Enemies");

        internal bool PoseActive => Time.time < poseUntil;
        internal bool GroundSugarActive => groundSugarUntil > Time.time;
        internal bool IsFrozen => engine.IsFrozen;
        internal bool NativeReplayPending => engine.NativeReplayPending;
        internal bool DispatchingParryDamage { get; private set; }

        private struct Target
        {
            internal Collider2D Collider;
            internal CupheadBullet Turret;
            internal bool Found => Collider != null || Turret != null;
            internal GameObject Entity;
            internal BounceShroom Shroom;
            internal DamageHero ProjectileDamage;
            internal HealthManager Enemy;
            internal Component RollReceiver;
            internal int Identity;
            internal ParryTargetKind Kind;
            internal Reach Reach;
            internal Vector2 ContactPoint;
        }

        private readonly struct Reach
        {
            internal readonly Vector2 Center;
            internal readonly float Radius;
            internal float LimitSquared => Radius * Radius;

            internal Reach(Vector2 center, float radius)
            {
                Center = center;
                Radius = radius;
            }
        }

        internal ParryBridge(HeroController h, ModEntry m)
        {
            hero = h;
            mod = m;
            body = mod.Host.BodyCollider;
            motion = mod.Host.Body;
            // An attached, already airborne hero has no synthetic takeoff edge.
            wasGrounded = h.cState != null && h.cState.onGround;
        }

#if !CUPHEAD_STATIC
        private static Func<HeroController, bool> NativeCheck(string method)
        {
            try
            {
                var info = AccessTools.Method(typeof(HeroController), method, Type.EmptyTypes);
                return info != null && !info.IsStatic && info.ReturnType == typeof(bool)
                    ? (Func<HeroController, bool>)Delegate.CreateDelegate(typeof(Func<HeroController, bool>), info) : null;
            }
            catch { return null; }
        }

        private static Action<HeroController> NativeAction(string method)
        {
            try
            {
                var info = AccessTools.Method(typeof(HeroController), method, Type.EmptyTypes);
                return info != null && !info.IsStatic && info.ReturnType == typeof(void)
                    ? (Action<HeroController>)Delegate.CreateDelegate(typeof(Action<HeroController>), info) : null;
            }
            catch { return null; }
        }

        private static AccessTools.FieldRef<HeroController, bool> NativeBoolField(string name)
        {
            try
            {
                var field = AccessTools.Field(typeof(HeroController), name);
                return field != null && !field.IsStatic && field.FieldType == typeof(bool)
                    ? AccessTools.FieldRefAccess<HeroController, bool>(name) : null;
            }
            catch { return null; }
        }
#endif

        private bool Eligible()
        {
            if (body == null || !ModEntry.Applies(hero) || mod.Inputs?.IsInputAllowed() != true)
                return false;

            var s = hero.cState;
            return (!s.onGround || GroundSugarActive || (engine.IsFrozen && engine.RecoveryPending)) &&
                   !s.transitioning && !s.dead && !s.hazardDeath && !s.hazardRespawning &&
                   !s.casting && !s.focusing && !s.inAcid && !s.swimming && !s.dashing && !s.shadowDashing &&
                   !s.superDashing && !s.backDashing && !s.wallSliding && !s.wallJumping &&
                   !s.recoiling && !s.recoilFrozen && !s.recoilingLeft && !s.recoilingRight;
        }

        internal void ResetScene()
        {
            CancelHitStop();
            engine.Reset();
            contacts.Clear();
            poseUntil = -1f;
            nextPreview = 0f;
            lastEdgeFrame = -1;
            wasGrounded = hero != null && hero.cState != null && hero.cState.onGround;
            wasDashing = false;
            groundSugarUntil = -1f;
            LogBounceApex(diagBounce.Interrupt());
            mod.Charms?.ResetAirborneParryState();
#if ATHENA_VERIFICATION
            sampleBounce = false;
#endif
        }

        private bool CanKeepHitStop()
        {
            if (hero == null || hero.cState == null || GameManager.instance == null ||
                GameManager.instance.isPaused || !ModEntry.Applies(hero) || !hero.acceptingInput || hero.controlReqlinquished)
                return false;
            var state = hero.cState;
            return !state.dead && !state.hazardDeath && !state.hazardRespawning && !state.transitioning;
        }

        internal void CancelHitStop()
        {
            engine.CancelRecovery();
            engine.InterruptWindow();
            pendingShroom = null;
            pendingKind = ParryTargetKind.None;
            groundSugarUntil = -1f;
            poseUntil = -1f;
            LogBounceApex(diagBounce.Interrupt());
#if ATHENA_VERIFICATION
            sampleBounce = false;
#endif
            try { mod.Host?.RestoreClock(); }
            finally
            {
                mod.Visual?.ReleaseParryFrame();
                mod.Effects?.CancelParryEffects();
            }
        }

        internal void OnExternalTimeFactorWrite()
        {
            if (mod.Host?.ExternalClockWrite == true) CancelHitStop();
        }

        internal void AdvanceHitStop()
        {
            if (!engine.IsFrozen && !engine.HasReplay) return;
            if (!CanKeepHitStop() || (engine.IsFrozen && !Eligible()) ||
                UnitySceneManager.GetActiveScene().handle != hitStopScene)
            {
                CancelHitStop();
                return;
            }
            if (!engine.IsFrozen) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!engine.AdvanceFreeze(now, mod.Inputs?.ReadParryInput() ?? ParryInput.None)) return;

            try { mod.Host?.RestoreClock(); }
            finally { mod.Visual?.ReleaseParryFrame(); }
            CompleteBounce();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParryFreeze(attemptId, "end", phase, (float)(now - hitStopStarted), engine.ReplayMask);
#endif
        }

        internal bool TakeBufferedInput(ParryInput input) => engine.TakeInput(input);

#if ATHENA_VERIFICATION
        private double hitStopStarted;
#endif
        private bool BeginHitStop(bool whetstone)
        {
            // Host/native pause and scene ownership outrank a Cuphead hit-stop.
            double now = Time.realtimeSinceStartupAsDouble;
            if (!mod.Host.CanFreeze || !engine.TryBeginFreeze(now, whetstone)) return false;

            hitStopScene = UnitySceneManager.GetActiveScene().handle;
            try
            {
                mod.Host.Freeze();
                mod.Visual?.HoldParryFrame();
#if ATHENA_VERIFICATION
                hitStopStarted = now;
                AthenaProbe.ObserveParryFreeze(attemptId, "start", phase,
                    (float)(whetstone ? ParryRules.WhetstoneHitStopSeconds : ParryRules.HitStopSeconds), ParryInput.None);
#endif
                return true;
            }
            catch
            {
                CancelHitStop();
                throw;
            }
        }

        internal void InterruptByAction()
        {
            if (engine.IsFrozen) { CancelHitStop(); return; }
            engine.InterruptWindow();
            groundSugarUntil = -1f;
            poseUntil = -1f;
            LogBounceApex(diagBounce.Interrupt());
            mod.Effects?.CancelParryEffects(auraOnly: true);
        }

        internal bool FilterJumpEdge(bool pressed)
        {
            if (!pressed) return false;
            if (lastEdgeFrame == Time.frameCount) return false;
            lastEdgeFrame = Time.frameCount;
            if (!Eligible() || CanWallJump == null || CanJump == null || CanDoubleJump == null)
                return true;

            bool nativeJump = CanWallJump(hero) || CanJump(hero);
            bool doubleJump = !nativeJump && CanDoubleJump(hero);
            refusedCount = 0;
            bool target = doubleJump && FindParryTarget(manual: true).Found;
            bool started = engine.TryStart(Time.time, nativeJump, doubleJump, target, mod.Charms.HasPSugar);
            if (mod.EnableDiagnostics.Value && jumpPriorityRemaining > 0)
            {
                jumpPriorityRemaining--;
                mod.ParryLog($"PARRY_JUMP_PRIORITY nativeJump={nativeJump} doubleJump={doubleJump} target={target} sugar={mod.Charms.HasPSugar} started={started}");
            }
            if (!started) return true;
            BeginPose();
            JumpQueue(hero) = false;
            DoubleQueue(hero) = false;
            return false;
        }

        private void BeginPose()
        {
            bool attack = mod.Charms?.CanUseWhetstone(true) == true;
            string pose = attack && mod.Animations.HasWhetstonePose ? "parry_axe" : "parry";
            poseUntil = Time.time + mod.Animations.Get(pose).Duration;
            mod.Visual?.RestartParryPose(pose);
            if (attack) CupheadAudioSystem.PlayVariation("sfx_player_parry_axe");
            phase = motion != null && motion.velocity.y > 0f ? "rising" : "falling";
            mod.ParryLog("START window=0.20s " + phase);
#if ATHENA_VERIFICATION
            attemptId = ++nextAttemptId;
            sampleBounce = false;
            AthenaProbe.ObserveParry(attemptId, "start", phase, "", 0f);
#endif
        }

        internal void Tick()
        {
            if (!CanKeepHitStop())
            {
                if (hero == null || hero.cState == null || hero.cState.dead || hero.cState.hazardDeath ||
                    hero.cState.hazardRespawning || hero.cState.transitioning) ResetScene();
                else if (engine.CanCheckContact || engine.RecoveryPending || engine.HasReplay || PoseActive)
                    CancelHitStop();
                return;
            }
            if (engine.IsFrozen || DispatchingParryDamage) return;
            var state = hero.cState;
#if ATHENA_VERIFICATION
            if (sampleBounce)
            {
                if (Time.time > bounceDeadline || state.onGround) sampleBounce = false;
                else if (motion != null && Time.fixedTime > bounceFixedTime &&
                         motion.velocity.y > 0f)
                {
                    AthenaProbe.ObserveParry(attemptId, "bounce", phase, "", motion.velocity.y);
                    sampleBounce = false;
                }
            }
#endif
            bool grounded = state.onGround;
            if (diagBounce.Active)
            {
                float y = hero.transform.position.y;
                float vy = motion != null ? motion.velocity.y : 0f;
                LogBounceApex(diagBounce.Step(Time.fixedTime, Time.time, y, vy, grounded));
            }
            bool dashing = state.dashing || state.shadowDashing;
            bool leftGround = !grounded && wasGrounded;
            bool endedDash = wasDashing && !dashing;
            wasGrounded = grounded;
            wasDashing = dashing;

            if (grounded && endedDash && mod.Charms.HasPSugar)
                groundSugarUntil = Time.time + ParryRules.WindowSeconds;
            if (leftGround) groundSugarUntil = -1f;
            if (grounded && !GroundSugarActive)
            {
                if (!engine.HasReplay) engine.Reset();
                contacts.Clear();
                if (poseUntil >= 0f) mod.Effects?.CancelParryEffects(auraOnly: true);
                poseUntil = -1f;
                mod.Charms?.ResetAirborneParryState();
                return;
            }

            if (!Eligible())
            {
                if (state.recoiling || state.recoilFrozen || state.casting || state.focusing || engine.CanCheckContact)
                    InterruptByAction();
                return;
            }

            float now = Time.time;
            if (engine.ObserveSugarBoundary(mod.Charms != null && mod.Charms.HasPSugar, leftGround, endedDash))
                BeginPose();
            if (engine.ObserveContact(now, false) == ParryOutcome.Miss)
            {
                mod.ParryLog("MISS");
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveParry(attemptId, "miss", phase, "", 0f);
#endif
            }
            bool preview = !engine.CanCheckContact && mod.HighlightParryTargets.Value && now >= nextPreview;
            if (!engine.CanCheckContact && !contacts.Any && !preview) return;
            refusedCount = 0;
            var target = FindParryTarget(engine.ManualWindow);
            if (preview)
            {
                nextPreview = Time.time + ParryRules.WindowSeconds;
                if (target.Found) mod.Effects?.PreviewParryTarget(target.ContactPoint, mod.Visual);
            }
            while (engine.CanCheckContact && target.Found)
            {
                string targetName = target.Entity.name;
                Vector3 origin = target.Entity.transform.position;
                bool offensive = target.Kind == ParryTargetKind.OffensiveRoll;
                if ((offensive || target.Kind == ParryTargetKind.Whetstone) && !Strike(target, offensive))
                {
                    if (refusedCount == refusedIds.Length) Array.Resize(ref refusedIds, refusedIds.Length * 2);
                    refusedIds[refusedCount++] = target.Identity;
                    target = FindParryTarget(engine.ManualWindow);
                    continue;
                }
                if (engine.ObserveContact(now, true, mod.Charms.HasPSugar,
                    offensive || ParryGeometry.IsProgressionPogo(target.Kind)) == ParryOutcome.Hit)
                {
                    if (target.Turret == null) contacts.Remember(target.Identity);
                    ApplyParry(target, targetName, origin);
                }
                break;
            }
        }

        private bool Strike(Target target, bool offensive)
        {
            var hit = ParryStrike(target.Reach, target.Collider, target.ContactPoint,
                offensive ? ParryGeometry.OffensiveRollDamage : CupheadCharmSystem.WhetstoneDamage);
            slapHits.Clear();
            DispatchingParryDamage = true;
            try
            {
                return CupheadCombatSystem.HitCupheadContact(hero, target.Collider,
                    target.ContactPoint, mod.SuperContact, slapHits, hit, false, offensiveRoll: offensive,
                    whetstoneTarget: offensive ? null : target.Enemy, rollReceiver: target.RollReceiver);
            }
            finally { DispatchingParryDamage = false; }
        }

        private void ApplyParry(Target target, string targetName, Vector3 targetOrigin)
        {
            Vector3 contactPoint = new Vector3(target.ContactPoint.x, target.ContactPoint.y, targetOrigin.z);
            bool whetstone = target.Kind == ParryTargetKind.Whetstone;
            float multiplier = target.Turret != null && target.Turret.TurretLaunched
                ? 1f : ParryGeometry.RewardMultiplier(target.Kind);

            if (!engine.RecoveryPending || !Eligible())
            {
                CancelHitStop();
                return;
            }
            if (target.Turret != null)
            {
                target.Turret.LaunchTurret(ModEntry.Aim(hero));
            }
            if (target.ProjectileDamage != null)
                target.ProjectileDamage.damageDealt = 0;
            if (!engine.RecoveryPending || !Eligible())
            {
                CancelHitStop();
                return;
            }

            pendingShroom = target.Shroom;
            pendingKind = target.Kind;
            if (ParryGeometry.IsProgressionPogo(target.Kind))
            {
                CompleteBounce();
                return;
            }
            if (target.Kind != ParryTargetKind.OffensiveRoll) mod.Charms.SpendWhetstoneOnParry();
            mod.Effects?.ParryAura(mod.Visual, mod.ParryAura.Value);
            bool freezing = BeginHitStop(whetstone);
            CupheadAudioSystem.PlayVariation("sfx_player_parry_slap");

            // Contact is the only award point. Resumption owns animation, impulse and buffered inputs.
            ParryReward reward = multiplier > 0f ? mod.Charms.ClaimParryReward(hero, engine, multiplier) : default;
            mod.Effects.ParrySpark(targetOrigin, contactPoint, whetstone, reward.SuppressNormalSpark);
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParry(attemptId, "hit", phase, targetName, reward.Meter);
#endif
            mod.TraceParry(whetstone ? "whetstone" : "contact", target.Reach.Center, VisualFeet(),
                target.Reach.Radius, motion != null ? motion.velocity.y : 0f, target.Kind, reward);
            if (!freezing) CompleteBounce();
            mod.ParryLog("SUCCESS_HIT target=" + targetName);
        }

        private Vector3 VisualFeet() => mod.Visual != null ? mod.Visual.VisualFeet : mod.Host.Feet;

        private Reach VisualReach()
        {
            var visual = mod.Visual;
            if (visual != null) return new Reach(visual.ParryVisualCenter, ParryGeometry.Radius(visual.PixelScale));
            float scale = mod.VisualScale;
            return new Reach(mod.Host.Feet + Vector3.up * ParryGeometry.CenterHeight(scale), ParryGeometry.Radius(scale));
        }

        private Reach CompatibilityReach() => new Reach(
            (Vector2)hero.transform.position + new Vector2(0f, ParryGeometry.CenterPixels * mod.MotionScale),
            ParryGeometry.LegacyRadius(mod.ParryRadiusWorld.Value));

        private Reach OffensiveRollReach() => new Reach(body.bounds.center, ParryGeometry.OffensiveRollRadius);

        private HitInstance ParryStrike(Reach reach, Collider2D collider, Vector2 point, int damage)
        {
            Vector2 direction = point - reach.Center;
            if (direction.sqrMagnitude == 0f) direction = (Vector2)collider.bounds.center - reach.Center;
            if (direction.sqrMagnitude == 0f) direction = hero.cState.facingRight ? Vector2.right : Vector2.left;
            var hit = CupheadCombatSystem.CreateHit(hero, damage, AttackTypes.Nail, direction);
            hit.MagnitudeMultiplier = 1f;
            return hit;
        }

        private bool BlocksStrike(HealthManager health, Reach reach, Collider2D collider, Vector2 point) =>
            health != null && health.IsInvincible && health.IsBlockingByDirection(
                DirectionUtils.GetCardinalDirection(ParryStrike(reach, collider, point, 0).Direction), AttackTypes.Nail);

        private void CompleteBounce()
        {
            if (!engine.CompleteRecovery()) return;
            var shroom = pendingShroom;
            pendingShroom = null;
            var kind = pendingKind;
            pendingKind = ParryTargetKind.None;
            groundSugarUntil = -1f;
            bool progressionPogo = ParryGeometry.IsProgressionPogo(kind);
            bool hadAirDash = AirDashed(hero);
            hero.CancelHeroJump();
            if (hero.cState.doubleJumping) CancelDoubleJump(hero);
            if (shroom != null) shroom.BounceLarge(false);
            else if (progressionPogo || !mod.UsesCupheadVerticalPhysics)
            {
                if (hero.cState.bouncing)
                {
                    if (CancelBounce != null) CancelBounce(hero);
                    else hero.cState.bouncing = false;
                }
                hero.Bounce();
            }
            else if (motion != null)
            {
                // Opt-in previous Cuphead vertical physics: 1620 px/s impulse without arbitrary multipliers
                hero.cState.bouncing = false;
                hero.cState.falling = false;
                hero.cState.onGround = false;
                motion.velocity = new Vector2(motion.velocity.x, ParryRules.BounceVelocity(mod.MotionScale));
                mod.Host.BeginSourceAscent();
            }
            hero.ResetAirMoves();
            if (!progressionPogo) AirDashed(hero) = hadAirDash;
            var reach = kind == ParryTargetKind.OffensiveRoll ? OffensiveRollReach() :
                ParryGeometry.UsesVisualSpace(mod.ParryGeometryMode.Value, kind) ? VisualReach() : CompatibilityReach();
            mod.TraceParry("bounce", reach.Center, VisualFeet(), reach.Radius,
                motion != null ? motion.velocity.y : 0f, kind, default);
            if (mod.EnableDiagnostics.Value)
            {
                LogBounceApex(diagBounce.Interrupt());
                diagBounce.Arm(kind, hero.transform.position.y, Time.fixedTime, Time.time + ParryRules.WindowSeconds);
            }
#if ATHENA_VERIFICATION
            bounceFixedTime = Time.fixedTime;
            bounceDeadline = Time.time + ParryRules.WindowSeconds;
            sampleBounce = true;
#endif
        }

        private Target FindParryTarget(bool manual)
        {
            var profile = mod.ParryGeometryMode.Value;
            var visual = VisualReach();
            var native = CompatibilityReach();
            var roll = OffensiveRollReach();
            var query = visual;
            if (profile != ParryGeometryProfile.Original)
            {
                // One broad-phase query encloses both circles. Each candidate still uses
                // its own exact reach and line of sight before ranking.
                query = new Reach(visual.Center, Mathf.Max(visual.Radius,
                    Vector2.Distance(visual.Center, native.Center) + native.Radius));
            }
            if (manual || contacts.Any)
                query = new Reach(query.Center, Mathf.Max(query.Radius, Vector2.Distance(query.Center, roll.Center) + roll.Radius));

            int count;
            while ((count = Physics2D.OverlapCircle(query.Center, query.Radius, ParryFilter, ParryBuffer)) == ParryBuffer.Length)
            {
                Array.Resize(ref ParryBuffer, ParryBuffer.Length * 2);
            }

            Target best = default;
            int bestPriority = -1;
            float bestFraction = 1f;
            contacts.BeginScan();
            for (int i = 0; i < count; i++)
            {
                var col = ParryBuffer[i];
                if (CupheadCombatSystem.BelongsToHero(col, hero) || !col.isActiveAndEnabled) continue;
                var parentHealth = col.GetComponentInParent<HealthManager>();
                if (parentHealth != null && (parentHealth.isDead || !parentHealth.isActiveAndEnabled)) continue;
                var health = parentHealth ?? CupheadCombatSystem.FindEnemyBody(col);
                var shroom = col.GetComponentInParent<BounceShroom>();
                if (shroom != null && (!shroom.active || !shroom.isActiveAndEnabled)) continue;
                var hazard = col.GetComponentInParent<DamageHero>();
                bool enemy = IsHostileEnemy(health, col, hazard);
                // DamageHero defaults to SPIKES, including on native enemy bodies.
                bool spike = !enemy && hazard != null && hazard.isActiveAndEnabled && hazard.damageDealt > 0 &&
                    hazard.hazardType == (int)GlobalEnums.HazardType.SPIKES;
                var entity = health != null ? health.gameObject : shroom != null ? shroom.gameObject :
                    hazard != null ? hazard.gameObject : col.gameObject;
                bool marked = HasParryTag(col.gameObject) || (entity != col.gameObject && HasParryTag(entity));
                bool downwardPogo = motion != null && motion.velocity.y <= 0f &&
                    col.bounds.center.y < body.bounds.center.y;
                bool markedProjectile = marked && health == null && shroom == null && hazard != null &&
                    hazard.isActiveAndEnabled && hazard.resetOnEnable &&
                    HasParryTag(hazard.gameObject) &&
                    hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD;
                if (markedProjectile && hazard.damageDealt <= 0) continue;
                bool immune = health != null && health.IsInvincible;
                Vector2 axePoint = col.ClosestPoint(visual.Center);
                bool axeInReach = enemy && mod.Charms.CanUseWhetstone(true) &&
                    (axePoint - visual.Center).sqrMagnitude < visual.LimitSquared &&
                    !BlocksStrike(health, visual, col, axePoint) &&
                    CupheadCombatSystem.HasLineOfSight(visual.Center, axePoint);
                var kind = ParryGeometry.Classify(marked && shroom == null, markedProjectile, shroom != null, spike,
                    enemy, immune, axeInReach, downwardPogo);
                int identity = health != null ? health.GetInstanceID() : entity.GetInstanceID();
                Component rollReceiver = null;
                Vector2 rollPoint = default;
                if ((manual || contacts.Any) && shroom == null && !spike &&
                    (kind == ParryTargetKind.None || kind == ParryTargetKind.NativeHealth))
                {
                    rollPoint = col.ClosestPoint(roll.Center);
                    if ((rollPoint - roll.Center).sqrMagnitude <= roll.LimitSquared)
                    {
                        var receiver = CupheadCombatSystem.FindOffensiveRollReceiver(col, mod.SuperContact);
                        if (receiver != null)
                        {
                            // Attack-range triggers can belong to the enemy without being its hurtbox.
                            if (receiver is HealthManager && col.isTrigger && col.gameObject != receiver.gameObject &&
                                col.gameObject.layer != EnemyLayer) continue;
                            int receiverId = receiver.GetInstanceID();
                            if (contacts.See(receiverId)) continue;
                            if (manual && !BlocksStrike(receiver as HealthManager, roll, col, rollPoint) &&
                                CupheadCombatSystem.HasLineOfSight(roll.Center, rollPoint))
                            {
                                identity = receiverId;
                                entity = receiver.gameObject;
                                kind = ParryGeometry.WithOffensiveRoll(kind, manual, true);
                                rollReceiver = receiver;
                            }
                        }
                    }
                }
                if (kind == ParryTargetKind.None) continue;
                if (hero.cState.onGround && (ParryGeometry.IsProgressionPogo(kind) ||
                    kind == ParryTargetKind.Whetstone || kind == ParryTargetKind.OffensiveRoll)) continue;

                bool pogo = ParryGeometry.IsProgressionPogo(kind);
                if (pogo)
                {
                    var nonBouncer = col.GetComponentInParent<NonBouncer>();
                    if (nonBouncer != null && nonBouncer.active) continue;
                }
                bool offensive = kind == ParryTargetKind.OffensiveRoll;
                var reach = offensive ? roll :
                    ParryGeometry.UsesVisualSpace(profile, kind) ? visual : native;
                Vector2 point = offensive ? rollPoint : col.ClosestPoint(reach.Center);
                float fraction = (point - reach.Center).sqrMagnitude / reach.LimitSquared;
                if ((!offensive && fraction >= 1f) || contacts.See(identity) ||
                    Array.IndexOf(refusedIds, identity, 0, refusedCount) >= 0) continue;
                int priority = ParryGeometry.ContactPriority(kind, enemy && rollReceiver is HealthManager);
                if ((best.Found && (priority < bestPriority || (priority == bestPriority && fraction >= bestFraction))) ||
                    (!offensive && !CupheadCombatSystem.HasLineOfSight(reach.Center, point))) continue;
                bestFraction = fraction;
                bestPriority = priority;
                best = new Target
                {
                    Collider = col,
                    Entity = entity,
                    Identity = identity,
                    Shroom = shroom,
                    ProjectileDamage = kind == ParryTargetKind.MarkedProjectile ? hazard : null,
                    Enemy = health,
                    RollReceiver = rollReceiver,
                    Kind = kind,
                    Reach = reach,
                    ContactPoint = point
                };
            }
            contacts.EndScan();

            var turretReach = ParryGeometry.UsesVisualSpace(profile, ParryTargetKind.Turret) ? visual : native;
            float turretFraction = bestPriority < ParryGeometry.ContactPriority(ParryTargetKind.Turret) ? 1f : bestFraction;
            var turret = mod.Pool?.FindParryTurret(hero, turretReach.Center, turretReach.LimitSquared * turretFraction);
            return turret == null ? best : new Target
            {
                Entity = turret.gameObject,
                Turret = turret,
                Kind = ParryTargetKind.Turret,
                Reach = turretReach,
                ContactPoint = turret.TurretPosition
            };
        }

        private void LogBounceApex(BounceApexStatus status)
        {
            if (status == BounceApexStatus.Pending || !mod.EnableDiagnostics.Value || diagBounceRemaining <= 0) return;
            diagBounceRemaining--;
            string tag = status == BounceApexStatus.Apex ? "apex" :
                status == BounceApexStatus.Inconclusive ? "inconclusive" : "interrupted";
            float deltaY = status == BounceApexStatus.Inconclusive ? 0f : diagBounce.DeltaY;
            mod.ParryLog(FormattableString.Invariant(
                $"BOUNCE_APEX status={tag} kind={diagBounce.Kind} verticalProfile={mod.VerticalPhysicsProfile?.Value} geometryProfile={mod.ParryGeometryMode?.Value} initVy={diagBounce.InitialVy:F2} startY={diagBounce.StartY:F2} peakY={diagBounce.PeakY:F2} deltaY={deltaY:F2}"));
        }

        private static bool HasParryTag(GameObject target)
        {
            string tag = target.tag;
            return tag == "Parry" || tag == "Parryable" || tag == "CupheadParry";
        }

        private static bool IsHostileEnemy(HealthManager health, Collider2D collider, DamageHero hazard)
        {
            // HealthManager is also used by walls and interactive scenery. Evidence of
            // enemy death behavior or attached contact damage qualifies for the axe.
            if (health == null) return false;
            if (health.gameObject.layer == EnemyLayer || collider.gameObject.layer == EnemyLayer) return true;
            if (health.GetComponent<EnemyDeathEffects>() != null) return true;
            if (hazard == null || !hazard.transform.IsChildOf(health.transform))
                hazard = health.GetComponentInChildren<DamageHero>();
            return hazard != null && hazard.isActiveAndEnabled && hazard.damageDealt > 0 &&
                   hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD;
        }
    }

    internal enum BounceApexStatus { Pending, Apex, Inconclusive, Interrupted }

    internal struct BounceApexTracker
    {
        internal bool Active { get; private set; }
        internal bool Ascending { get; private set; }
        internal ParryTargetKind Kind { get; private set; }
        internal float StartY { get; private set; }
        internal float PeakY { get; private set; }
        internal float InitialVy { get; private set; }
        internal float DeltaY => PeakY - StartY;
        private float armedFixedTime;
        private float deadline;

        internal void Arm(ParryTargetKind kind, float startY, float currentFixedTime, float expiryTime)
        {
            Active = true;
            Ascending = false;
            Kind = kind;
            StartY = startY;
            PeakY = startY;
            InitialVy = 0f;
            armedFixedTime = currentFixedTime;
            deadline = expiryTime;
        }

        internal BounceApexStatus Step(float currentFixedTime, float currentTime, float y, float vy, bool grounded)
        {
            if (!Active) return BounceApexStatus.Pending;
            if (!Ascending)
            {
                if (currentFixedTime <= armedFixedTime) return BounceApexStatus.Pending;
                if (vy > 0f)
                {
                    Ascending = true;
                    InitialVy = vy;
                    if (y < StartY) StartY = y;
                    PeakY = y;
                    return BounceApexStatus.Pending;
                }
                if (grounded || currentTime > deadline)
                {
                    Active = false;
                    return BounceApexStatus.Inconclusive;
                }
                return BounceApexStatus.Pending;
            }

            if (y > PeakY) PeakY = y;
            if (grounded || vy <= 0f)
            {
                Active = false;
                return BounceApexStatus.Apex;
            }
            return BounceApexStatus.Pending;
        }

        internal BounceApexStatus Interrupt()
        {
            if (!Active) return BounceApexStatus.Pending;
            Active = false;
            Ascending = false;
            return BounceApexStatus.Interrupted;
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(TimeController), "GenericTimeScale", MethodType.Setter)]
#endif
    internal static class ParryTimeFactorPatch
    {
        internal static void Prefix() => ModEntry.Instance?.Parry?.OnExternalTimeFactorWrite();
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(GameManager), "FreezeMoment", typeof(int))]
#endif
    internal static class NativeParryImpactFreezePatch
    {
        // Native hit/kill presentation uses preset 1 during the same synchronous hit.
        // Its clock is replaced for this one slap while damage and FSM callbacks run unchanged.
        internal static bool Prefix(int __0) =>
            __0 != 1 || ModEntry.Instance?.Parry?.DispatchingParryDamage != true;
    }

}
