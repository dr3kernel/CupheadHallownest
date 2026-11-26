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

        private float ParryRadius => Mathf.Clamp(mod.ParryRadiusWorld.Value, 0.05f, 5f);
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
                   !s.superDashing && !s.backDashing && !s.wallSliding && !s.recoiling && !s.recoilFrozen;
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
            pendingShroom = null;
            mod.Visual?.SetParryPinkFlash(false);
            mod.Host?.RestoreClock();
        }

        internal void OnExternalTimeFactorWrite()
        {
            if (mod.Host?.ExternalClockWrite == true) CancelHitStop();
        }

        internal void AdvanceHitStop()
        {
            if (!engine.IsFrozen && !engine.HasReplay) return;
            if (!CanKeepHitStop() || UnitySceneManager.GetActiveScene().handle != hitStopScene)
            {
                CancelHitStop();
                return;
            }
            if (!engine.IsFrozen) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!engine.AdvanceFreeze(now, mod.Inputs?.ReadParryInput() ?? ParryInput.None)) return;

            mod.Visual?.SetParryPinkFlash(false);
            mod.Host?.RestoreClock();
            CompleteBounce();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParryFreeze(attemptId, "end", phase, (float)(now - hitStopStarted), engine.ReplayMask);
#endif
        }

        internal bool TakeBufferedInput(ParryInput input) => engine.TakeInput(input);

#if ATHENA_VERIFICATION
        private double hitStopStarted;
#endif
        private void BeginHitStop(bool whetstone)
        {
            // Host/native pause and scene ownership outrank a Cuphead hit-stop.
            double now = Time.realtimeSinceStartupAsDouble;
            if (!mod.Host.CanFreeze || !CanKeepHitStop() || !engine.TryBeginFreeze(now, whetstone))
            {
                if (CanKeepHitStop()) CompleteBounce();
                else CancelHitStop();
                return;
            }

            hitStopScene = UnitySceneManager.GetActiveScene().handle;
            mod.Visual?.SetParryPinkFlash(true);
            mod.Host.Freeze();
#if ATHENA_VERIFICATION
            hitStopStarted = now;
            AthenaProbe.ObserveParryFreeze(attemptId, "start", phase,
                (float)(whetstone ? ParryRules.WhetstoneHitStopSeconds : ParryRules.HitStopSeconds), ParryInput.None);
#endif
        }

        internal void InterruptByAction(bool cancelPassive = true)
        {
            if (cancelPassive || engine.ManualWindow) engine.InterruptWindow();
            poseUntil = -1f;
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
            poseUntil = Time.time + mod.Animations.Get("parry").Duration;
            mod.Visual?.RestartParryPose();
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
                return;
            }
            if (engine.IsFrozen) return;
            var state = hero.cState;
#if ATHENA_VERIFICATION
            if (sampleBounce)
            {
                if (Time.time > bounceDeadline || state.onGround) sampleBounce = false;
                else if (motion != null && Time.fixedTime > bounceFixedTime &&
                         (state.bouncing || state.shroomBouncing) && motion.velocity.y > 0f)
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
            bool whetstone = false;
            Vector2 parryCenter = ParryCenter;
            Vector3 contactPoint = target.Collider != null ? (Vector3)target.Collider.ClosestPoint(parryCenter) :
                                   (target.Entity != null ? target.Entity.transform.position : (Vector3)parryCenter);

            if (target.Turret != null)
            {
                CupheadAudioSystem.Play("sfx_player_weapon_crackshot_turret_parry");
                target.Turret.LaunchTurret(ModEntry.Aim(hero));
            }
            else if (target.Shroom == null)
            {
                bool axe = mod.Charms != null && mod.Charms.CanUseWhetstone(target.Enemy != null);
                slapHits.Clear();
                int damage = axe ? mod.Charms.WhetstoneDamage : 8;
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

            pendingShroom = target.Shroom;
            mod.Effects.Parry(contactPoint, whetstone);
            CupheadAudioSystem.PlayVariation("sfx_player_parry_slap");
            if (whetstone) CupheadAudioSystem.PlayVariation("sfx_player_parry_axe");
            float before = mod.Super != null ? mod.Super.Meter : 0f;
            mod.Super?.AddMeter(ParryRules.MeterPerContact);
            float after = mod.Super != null ? mod.Super.Meter : 0f;
            if (after > before) CupheadAudioSystem.PlayParryMeter(after >= 100f);
            mod.Charms?.OnParrySuccess(hero);
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParry(attemptId, "hit", phase, targetName, after - before);
#endif
            mod.TraceParry(whetstone ? "whetstone" : "contact", parryCenter,
                mod.Visual != null ? mod.Visual.VisualFeet : hero.transform.position, ParryRadius,
                motion != null ? motion.velocity.y : 0f, target.Shroom != null);
            BeginHitStop(whetstone);
            mod.ParryLog("SUCCESS_HIT target=" + targetName);
        }

        private Vector2 ParryCenter =>
            (Vector2)hero.transform.position + new Vector2(0f, 50f * mod.MotionScale);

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
            mod.TraceParry("bounce", ParryCenter, mod.Visual != null ? mod.Visual.VisualFeet : hero.transform.position,
                ParryRadius, motion != null ? motion.velocity.y : 0f, shroom != null);
#if ATHENA_VERIFICATION
            bounceFixedTime = Time.fixedTime;
            bounceDeadline = Time.time + ParryRules.WindowSeconds;
            sampleBounce = true;
#endif
        }

        private Target FindParryTarget()
        {
            Vector2 center = ParryCenter;
            float radius = ParryRadius;
            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(center, radius, ParryBuffer)) == ParryBuffer.Length)
                Array.Resize(ref ParryBuffer, ParryBuffer.Length * 2);
            Target best = default;
            float limit = radius * radius;
            float bestDist = limit;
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
                bool marked = col.tag == "Parryable" || col.tag == "CupheadParry";
                bool pogoHazard = hazard != null && hazard.isActiveAndEnabled && hazard.damageDealt > 0 &&
                    (hazard.hazardType == (int)GlobalEnums.HazardType.SPIKES ||
                     hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD);
                if (!marked && health == null && shroom == null && !pogoHazard) continue;

                GameObject entity = health != null ? health.gameObject : shroom != null ? shroom.gameObject :
                    hazard != null ? hazard.gameObject : col.gameObject;
                float distance = (col.ClosestPoint(center) - center).sqrMagnitude;
                if (distance >= limit || contacts.See(entity.GetInstanceID())) continue;
                if (health != null && (health.isDead || health.IsInvincible || !health.isActiveAndEnabled)) continue;
                if (distance >= bestDist || !CupheadCombatSystem.HasLineOfSight(center, col)) continue;
                bestDist = distance;
                best = new Target
                {
                    Collider = col,
                    Entity = entity,
                    Shroom = shroom,
                    Enemy = health,
                    ConsumableProjectile = marked && health == null && pogoHazard &&
                                           hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD
                };
            }
            contacts.EndScan();
            var turret = mod.Pool?.FindParryTurret(hero, center, bestDist);
            return turret == null ? best : new Target { Entity = turret.gameObject, Turret = turret };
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
