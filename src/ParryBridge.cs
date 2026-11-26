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
        private readonly CupheadParryController controller = new CupheadParryController();
        private ParryAttempt attempt;
        private ParryHitStop hitStop;
        private ParryInput replay;
        private float poseUntil = -1f;
        private ParryTimeScope timeScope;
        private bool writingTimeFactor;
        private int hitStopScene;
        private bool wasGrounded, wasDashing;
        private int previousContact;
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

        private const float ParryRadius = 1.6f;
        private static Collider2D[] ParryBuffer = new Collider2D[16];

        internal bool PoseActive => Time.time < poseUntil;
        internal bool IsFrozen => hitStop.Active;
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
            body = h.GetComponent<Collider2D>();
            motion = h.GetComponent<Rigidbody2D>();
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
            controller.Initialize();
            attempt.Reset();
            previousContact = 0;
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

        private void SetTimeFactor(float value)
        {
            writingTimeFactor = true;
            try { TimeController.GenericTimeScale = value; }
            finally { writingTimeFactor = false; }
        }

        private void RestoreTimeFactor()
        {
            if (timeScope.TryRelease(TimeController.GenericTimeScale, out float restoredFactor))
                SetTimeFactor(restoredFactor);
        }

        internal void CancelHitStop()
        {
            hitStop.Cancel();
            replay = ParryInput.None;
            mod.Visual?.SetParryPinkFlash(false);
            RestoreTimeFactor();
        }

        internal void OnExternalTimeFactorWrite()
        {
            if (timeScope.Active && !writingTimeFactor) CancelHitStop();
        }

        internal void AdvanceHitStop()
        {
            if (!hitStop.Active && replay == ParryInput.None) return;
            if (!CanKeepHitStop() || UnitySceneManager.GetActiveScene().handle != hitStopScene)
            {
                CancelHitStop();
                return;
            }
            if (!hitStop.Active) return;

            double now = Time.realtimeSinceStartupAsDouble;
            hitStop.Capture(now, mod.Inputs?.ReadParryInput() ?? ParryInput.None);
            if (!hitStop.TryFinish(now, out ParryInput commands)) return;
            mod.Visual?.SetParryPinkFlash(false);
            RestoreTimeFactor();
            replay |= commands;
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParryFreeze(attemptId, "end", phase, (float)(now - hitStopStarted), replay);
#endif
        }

        internal bool TakeBufferedInput(ParryInput input)
        {
            bool captured = (replay & input) != 0;
            replay &= ~input;
            return captured;
        }

#if ATHENA_VERIFICATION
        private double hitStopStarted;
#endif
        private void BeginHitStop(bool whetstone)
        {
            // The native controller composes this factor with pause, background and slow motion.
            if (Time.timeScale <= 0f || !CanKeepHitStop()) return;
            timeScope.Acquire(TimeController.GenericTimeScale);
            hitStopScene = UnitySceneManager.GetActiveScene().handle;
            double now = Time.realtimeSinceStartupAsDouble;
            hitStop.Begin(now, whetstone);
            mod.Visual?.SetParryPinkFlash(true);
            SetTimeFactor(0f);
#if ATHENA_VERIFICATION
            hitStopStarted = now;
            AthenaProbe.ObserveParryFreeze(attemptId, "start", phase,
                (float)(whetstone ? ParryRules.WhetstoneHitStopSeconds : ParryRules.HitStopSeconds), ParryInput.None);
#endif
        }

        internal bool FilterJumpEdge(bool pressed)
        {
            if (!pressed) return false;
            if (lastEdgeFrame == Time.frameCount) return false;
            lastEdgeFrame = Time.frameCount;
            if (!Eligible() || attempt.Active || attempt.Locked || CanWallJump == null || CanJump == null || CanDoubleJump == null)
                return true;

            bool nativeJump = CanWallJump(hero) || CanJump(hero);
            bool doubleJump = !nativeJump && CanDoubleJump(hero);
            bool target = doubleJump && FindParryTarget().Found;
            if (!ParryRules.ShouldStart(true, target, nativeJump, doubleJump)) return true;

            attempt.Open(Time.time);
            BeginPose();
            JumpQueue(hero) = false;
            DoubleQueue(hero) = false;
            return false;
        }

        private void BeginPose()
        {
            controller.StartParry();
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
            if (hitStop.Active) return;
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
                controller.OnGround();
                attempt.Reset();
                previousContact = 0;
                poseUntil = -1f;
                mod.Charms?.ResetAirborneParryState();
                return;
            }

            controller.Tick(Time.deltaTime);
            attempt.ObserveSugarBoundary(mod.Charms != null && mod.Charms.HasPSugar, leftGround, endedDash);
            if (!Eligible())
            {
                attempt.CancelManual();
                controller.Cancel();
                poseUntil = -1f;
                return;
            }
            if (!attempt.Active && !attempt.SugarArmed && previousContact == 0) return;

            var target = FindParryTarget();
            bool manual = attempt.Active;
            var outcome = attempt.Poll(Time.time, target.Found);
            if (outcome == ParryOutcome.Miss)
            {
                controller.Cancel();
                mod.ParryLog("MISS");
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveParry(attemptId, "miss", phase, "", 0f);
#endif
                return;
            }
            if (outcome != ParryOutcome.Hit) return;
            if (!manual) BeginPose();
            previousContact = target.Entity.GetInstanceID();
            ApplyParry(target);
        }

        private void ApplyParry(Target target)
        {
            string targetName = target.Entity.name;
            bool whetstone = false;
            Vector3 contactPoint = target.Collider != null ? (Vector3)target.Collider.ClosestPoint(body.bounds.center) :
                                   (target.Entity != null ? target.Entity.transform.position : hero.transform.position);

            if (target.Turret != null)
            {
                AudioManager.Play("sfx_player_weapon_crackshot_turret_parry");
                target.Turret.LaunchTurret(ModEntry.Aim(hero));
            }
            else if (target.Shroom == null)
            {
                bool axe = mod.Charms != null && mod.Charms.CanUseWhetstone(target.Enemy != null);
                slapHits.Clear();
                int damage = axe ? mod.Charms.WhetstoneDamage : 8;
                var hit = InteractionBridge.CreateHit(hero, damage, AttackTypes.Nail, Vector2.up);
                hit.MagnitudeMultiplier = 1f;
                int previousHp = axe ? target.Enemy.hp : 0;
                bool dispatched;
                DispatchingParryDamage = true;
                try
                {
                    dispatched = InteractionBridge.HitCupheadContact(hero, target.Collider,
                        contactPoint, mod.SuperContact, slapHits, hit, false);
                }
                finally { DispatchingParryDamage = false; }
                if (axe && dispatched)
                    whetstone = mod.Charms.ConsumeWhetstone(target.Enemy == null || target.Enemy.hp < previousHp);
                if (target.ConsumableProjectile && target.Entity != null) target.Entity.SetActive(false);
            }

            hero.CancelHeroJump();
            if (target.Shroom != null) target.Shroom.BounceLarge(false);
            else hero.Bounce();
            sourceBounce = hero.cState.bouncing && target.Shroom == null;

            if (motion != null)
                motion.velocity = new Vector2(motion.velocity.x, ParryRules.BounceVelocity(mod.MotionScale));
            hero.ResetAirMoves();

            if (whetstone)
            {
                CupheadParrySpark.SpawnWhetstoneSpark(contactPoint, mod.Atlas, mod.MotionScale);
            }
            else
            {
                CupheadParrySpark.SpawnSlapSpark(contactPoint, mod.Atlas, mod.MotionScale);
            }

            controller.CompleteWindow();
            AudioManager.Play("sfx_player_parry_slap_01");
            if (whetstone) AudioManager.Play("sfx_player_parry_axe_01");
            float before = mod.Super != null ? mod.Super.Meter : 0f;
            mod.Super?.AddMeter(ParryRules.MeterPerContact);
            float after = mod.Super != null ? mod.Super.Meter : 0f;
            if (after > before) AudioManager.PlayParryMeter(after >= 100f);
            mod.Charms?.OnParrySuccess(hero);
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParry(attemptId, "hit", phase, targetName, after - before);
            bounceFixedTime = Time.fixedTime;
            bounceDeadline = Time.time + ParryRules.WindowSeconds;
            sampleBounce = true;
#endif
            BeginHitStop(whetstone);
            mod.ParryLog("SUCCESS_HIT target=" + targetName);
        }

        private Target FindParryTarget()
        {
            Vector2 center = body.bounds.center;
            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(center, ParryRadius, ParryBuffer)) == ParryBuffer.Length)
                Array.Resize(ref ParryBuffer, ParryBuffer.Length * 2);
            Target best = default;
            float bestDist = ParryRadius * ParryRadius;
            bool previousStillTouching = false;
            for (int i = 0; i < count; i++)
            {
                var col = ParryBuffer[i];
                if (InteractionBridge.BelongsToHero(col, hero) || !col.isActiveAndEnabled) continue;
                var nonBouncer = col.GetComponentInParent<NonBouncer>();
                if (nonBouncer != null && nonBouncer.active) continue;

                var health = col.GetComponentInParent<HealthManager>();
                if (health != null && (health.isDead || health.IsInvincible || !health.isActiveAndEnabled)) continue;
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
                if (entity.GetInstanceID() == previousContact && distance < ParryRadius * ParryRadius)
                {
                    previousStillTouching = true;
                    continue;
                }
                if (distance >= bestDist || !InteractionBridge.HasLineOfSight(center, col)) continue;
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
            if (!previousStillTouching) previousContact = 0;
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
