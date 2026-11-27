using System;
using HarmonyLib;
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
        private int hitStopScene;
        private bool wasGrounded, wasDashing;
        private readonly ParryContactHistory contacts = new ParryContactHistory();
        private bool sourceBounce;
        private int lastEdgeFrame = -1;
        private string phase;
#if ATHENA_VERIFICATION
        private static int nextAttemptId;
        private int attemptId;
        private bool sampleBounce;
        private float bounceFixedTime, bounceDeadline;
#endif

        private static readonly Func<HeroController, bool> CanWallJump = NativeCheck("CanWallJump");
        private static readonly Func<HeroController, bool> CanJump = NativeCheck("CanJump");
        private static readonly Func<HeroController, bool> CanDoubleJump = NativeCheck("CanDoubleJump");
        private static readonly AccessTools.FieldRef<HeroController, bool> JumpQueue =
            AccessTools.FieldRefAccess<HeroController, bool>("jumpQueuing");
        private static readonly AccessTools.FieldRef<HeroController, bool> DoubleQueue =
            AccessTools.FieldRefAccess<HeroController, bool>("doubleJumpQueuing");

        private static Collider2D[] ParryBuffer = new Collider2D[16];

        internal bool PoseActive => Time.time < poseUntil;
        internal bool IsFrozen => engine.IsFrozen;
        internal bool NativeReplayPending => engine.NativeReplayPending;
        internal bool DispatchingParryDamage { get; private set; }

        internal bool TryReadBounceVelocity(out float velocity)
        {
            velocity = 0f;
            if (!sourceBounce || motion == null || hero == null || hero.cState == null || !hero.cState.bouncing) return false;
            // Hollow Knight writes BOUNCE_VELOCITY throughout its pogo state.
            // Keep the current y so gravity acts on the single impulse above.
            velocity = motion.velocity.y;
            return true;
        }

        private struct Target
        {
            internal Collider2D Collider;
            internal CupheadBullet Turret;
            internal bool Found => Collider != null || Turret != null;
            internal GameObject Entity;
            internal BounceShroom Shroom;
            internal HealthManager Enemy;
            internal bool ConsumableProjectile;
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

        private static Func<HeroController, bool> NativeCheck(string method)
        {
            var info = AccessTools.Method(typeof(HeroController), method, Type.EmptyTypes);
            return info == null ? null : (Func<HeroController, bool>)Delegate.CreateDelegate(typeof(Func<HeroController, bool>), info);
        }

        private bool Eligible()
        {
            if (body == null || !ModEntry.Applies(hero) || !hero.acceptingInput ||
                hero.controlReqlinquished || GameManager.instance == null || GameManager.instance.isPaused || hero.cState == null)
                return false;

            var s = hero.cState;
            return !s.onGround && !s.transitioning && !s.dead && !s.hazardDeath && !s.hazardRespawning &&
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
            lastEdgeFrame = -1;
            sourceBounce = false;
            wasGrounded = hero != null && hero.cState != null && hero.cState.onGround;
            wasDashing = false;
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
            poseUntil = -1f;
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

        internal void InterruptByAction(bool cancelPassive = true)
        {
            if (engine.IsFrozen) { CancelHitStop(); return; }
            if (cancelPassive || engine.ManualWindow) engine.InterruptWindow();
            poseUntil = -1f;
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
            bool target = doubleJump && FindParryTarget().Found;
            if (!engine.TryStart(Time.time, nativeJump, doubleJump, target)) return true;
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
            mod.Effects?.ParryAura(mod.Visual, mod.ParryAura.Value);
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
            if (engine.IsFrozen) return;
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
            if (!state.bouncing) sourceBounce = false;
            bool grounded = state.onGround;
            bool dashing = state.dashing || state.shadowDashing;
            bool leftGround = !grounded && wasGrounded;
            bool endedDash = !grounded && wasDashing && !dashing;
            wasGrounded = grounded;
            wasDashing = dashing;

            if (grounded)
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
                if (state.recoiling || state.recoilFrozen || state.casting || state.focusing || engine.ManualWindow)
                    InterruptByAction();
                return;
            }

            engine.ObserveSugarBoundary(mod.Charms != null && mod.Charms.HasPSugar, leftGround, endedDash);
            if (!engine.CanCheckContact && !contacts.Any) return;
            var target = FindParryTarget();
            bool manual = engine.ManualWindow;
            var outcome = engine.ObserveContact(Time.time, target.Found);
            if (outcome == ParryOutcome.Miss)
            {
                mod.ParryLog("MISS");
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveParry(attemptId, "miss", phase, "", 0f);
#endif
                return;
            }
            if (outcome != ParryOutcome.Hit) return;
            if (!manual) BeginPose();
            if (target.Turret == null) contacts.Remember(target.Entity.GetInstanceID());
            ApplyParry(target);
        }

        private void ApplyParry(Target target)
        {
            string targetName = target.Entity.name;
            Vector3 targetOrigin = target.Entity.transform.position;
            Vector3 contactPoint = new Vector3(target.ContactPoint.x, target.ContactPoint.y, targetOrigin.z);
            bool whetstone = false;

            if (target.Turret != null)
            {
                CupheadAudioSystem.Play("sfx_player_weapon_crackshot_turret_parry");
                target.Turret.LaunchTurret(ModEntry.Aim(hero));
            }
            else if (target.Shroom == null)
            {
                bool axe = target.Kind == ParryTargetKind.Whetstone;
                slapHits.Clear();
                int damage = axe ? CupheadCharmSystem.WhetstoneDamage : 8;
                var hit = CupheadCombatSystem.CreateHit(hero, damage, AttackTypes.Nail, Vector2.up);
                hit.MagnitudeMultiplier = 1f;
                int previousHp = axe ? target.Enemy.hp : 0;
                bool dispatched;
                DispatchingParryDamage = true;
                try
                {
                    dispatched = CupheadCombatSystem.HitCupheadContact(hero, target.Collider,
                        contactPoint, mod.SuperContact, slapHits, hit, false);
                }
                finally { DispatchingParryDamage = false; }
                if (axe && dispatched)
                    whetstone = mod.Charms.ConsumeWhetstone(target.Enemy == null || target.Enemy.hp < previousHp);
                if (target.ConsumableProjectile && target.Entity != null) target.Entity.SetActive(false);
            }

            if (!engine.RecoveryPending || !Eligible())
            {
                CancelHitStop();
                return;
            }

            pendingShroom = target.Shroom;
            pendingKind = target.Kind;
            bool freezing = BeginHitStop(whetstone);
            CupheadAudioSystem.PlayVariation("sfx_player_parry_slap");

            // Contact is the only award point. Resumption owns animation, impulse and buffered inputs.
            ParryReward reward = whetstone ? default : mod.Charms.ClaimParryReward(hero, engine);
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

        private void CompleteBounce()
        {
            if (!engine.CompleteRecovery()) return;
            var shroom = pendingShroom;
            pendingShroom = null;
            hero.CancelHeroJump();
            if (shroom != null) shroom.BounceLarge(false);
            else hero.Bounce();
            sourceBounce = hero.cState.bouncing && shroom == null;
            // Keep the native mushroom trajectory for Hollow Knight's progression.
            if (motion != null && shroom == null)
            {
                // Prevent Hollow Knight's pogo clamp/cancellation from overriding Cuphead's 1620 px/s impulse
                hero.cState.bouncing = false;
                sourceBounce = false;
                motion.velocity = new Vector2(motion.velocity.x, ParryRules.BounceVelocity(mod.MotionScale));
            }
            hero.ResetAirMoves();
            var kind = pendingKind;
            pendingKind = ParryTargetKind.None;
            var reach = ParryGeometry.UsesVisualSpace(mod.ParryGeometryMode.Value, kind) ? VisualReach() : CompatibilityReach();
            mod.TraceParry("bounce", reach.Center, VisualFeet(), reach.Radius,
                motion != null ? motion.velocity.y : 0f, kind, default);
#if ATHENA_VERIFICATION
            bounceFixedTime = Time.fixedTime;
            bounceDeadline = Time.time + ParryRules.WindowSeconds;
            sampleBounce = true;
#endif
        }

        private Target FindParryTarget()
        {
            var profile = mod.ParryGeometryMode.Value;
            var visual = VisualReach();
            var native = CompatibilityReach();
            var query = profile == ParryGeometryProfile.Compatibility ? native : visual;
            if (profile == ParryGeometryProfile.OriginWithProgression)
            {
                // One broad-phase query encloses both circles. Each candidate still uses
                // its own exact reach and line of sight before ranking.
                query = new Reach(visual.Center, Mathf.Max(visual.Radius,
                    Vector2.Distance(visual.Center, native.Center) + native.Radius));
            }

            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(query.Center, query.Radius, ParryBuffer)) == ParryBuffer.Length)
                Array.Resize(ref ParryBuffer, ParryBuffer.Length * 2);

            Target best = default;
            float bestFraction = 1f;
            contacts.BeginScan();
            for (int i = 0; i < count; i++)
            {
                var col = ParryBuffer[i];
                if (CupheadCombatSystem.BelongsToHero(col, hero) || !col.isActiveAndEnabled) continue;
                var nonBouncer = col.GetComponentInParent<NonBouncer>();
                if (nonBouncer != null && nonBouncer.active) continue;

                var health = col.GetComponentInParent<HealthManager>();
                var shroom = col.GetComponentInParent<BounceShroom>();
                if (shroom != null && (!shroom.active || !shroom.isActiveAndEnabled)) continue;
                var hazard = col.GetComponentInParent<DamageHero>();
                bool pogoHazard = hazard != null && hazard.isActiveAndEnabled && hazard.damageDealt > 0 &&
                    (hazard.hazardType == (int)GlobalEnums.HazardType.SPIKES ||
                     hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD);
                var entity = health != null ? health.gameObject : shroom != null ? shroom.gameObject :
                    hazard != null ? hazard.gameObject : col.gameObject;
                bool marked = HasParryTag(col.gameObject) || (entity != col.gameObject && HasParryTag(entity));
                bool whetstone = shroom == null && mod.Charms.CanUseWhetstone(health != null) && IsHostileEnemy(health, hazard);
                var kind = shroom != null ? ParryTargetKind.NativeShroom :
                    marked ? ParryTargetKind.Marked :
                    whetstone ? ParryTargetKind.Whetstone :
                    health != null ? ParryTargetKind.NativeHealth :
                    pogoHazard ? ParryTargetKind.NativeHazard : ParryTargetKind.None;
                if (kind == ParryTargetKind.None) continue;

                var reach = ParryGeometry.UsesVisualSpace(profile, kind) ? visual : native;
                Vector2 point = col.ClosestPoint(reach.Center);
                float fraction = (point - reach.Center).sqrMagnitude / reach.LimitSquared;
                if (fraction >= 1f || contacts.See(entity.GetInstanceID())) continue;
                if (health != null && (health.isDead || health.IsInvincible || !health.isActiveAndEnabled)) continue;
                if (fraction >= bestFraction || !CupheadCombatSystem.HasLineOfSight(reach.Center, point)) continue;
                bestFraction = fraction;
                best = new Target
                {
                    Collider = col,
                    Entity = entity,
                    Shroom = shroom,
                    Enemy = health,
                    Kind = kind,
                    Reach = reach,
                    ContactPoint = point,
                    ConsumableProjectile = marked && health == null && pogoHazard &&
                                           hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD
                };
            }
            contacts.EndScan();

            var turretReach = ParryGeometry.UsesVisualSpace(profile, ParryTargetKind.Turret) ? visual : native;
            var turret = mod.Pool?.FindParryTurret(hero, turretReach.Center, turretReach.LimitSquared * bestFraction);
            return turret == null ? best : new Target
            {
                Entity = turret.gameObject,
                Turret = turret,
                Kind = ParryTargetKind.Turret,
                Reach = turretReach,
                ContactPoint = turret.TurretPosition
            };
        }

        private static bool HasParryTag(GameObject target)
        {
            string tag = target.tag;
            return tag == "Parry" || tag == "Parryable" || tag == "CupheadParry";
        }

        private static bool IsHostileEnemy(HealthManager health, DamageHero hazard)
        {
            // HealthManager is also used by walls and interactive scenery. Evidence of
            // enemy death behavior or attached contact damage qualifies for the axe.
            if (health == null) return false;
            if (health.GetComponent<EnemyDeathEffects>() != null) return true;
            if (hazard == null || !hazard.transform.IsChildOf(health.transform))
                hazard = health.GetComponentInChildren<DamageHero>();
            return hazard != null && hazard.isActiveAndEnabled && hazard.damageDealt > 0 &&
                   hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD;
        }
    }

    [HarmonyPatch(typeof(TimeController), "GenericTimeScale", MethodType.Setter)]
    internal static class ParryTimeFactorPatch
    {
        private static void Prefix() => ModEntry.Instance?.Parry?.OnExternalTimeFactorWrite();
    }

    [HarmonyPatch(typeof(GameManager), "FreezeMoment", typeof(int))]
    internal static class NativeParryImpactFreezePatch
    {
        // Native hit/kill presentation uses preset 1 during the same synchronous hit.
        // Its clock is replaced for this one slap while damage and FSM callbacks run unchanged.
        private static bool Prefix(int __0) =>
            __0 != 1 || ModEntry.Instance?.Parry?.DispatchingParryDamage != true;
    }

    [HarmonyPatch(typeof(HeroController), "FixedUpdate")]
    internal static class ParryBouncePatch
    {
        private static readonly AccessTools.FieldRef<HeroController, float> NativeVelocity =
            AccessTools.FieldRefAccess<HeroController, float>("BOUNCE_VELOCITY");

        private static void Prefix(HeroController __instance, out float? __state)
        {
            __state = null;
            if (!ModEntry.Applies(__instance)) return;
            var parry = ModEntry.Instance.Parry;
            if (parry == null || !parry.TryReadBounceVelocity(out float velocity)) return;
            __state = NativeVelocity(__instance);
            NativeVelocity(__instance) = velocity;
        }

        private static void Finalizer(HeroController __instance, float? __state)
        {
            if (__state.HasValue) NativeVelocity(__instance) = __state.Value;
        }
    }

}
