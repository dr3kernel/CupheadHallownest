using System;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    internal sealed class ParryBridge
    {
        private readonly HeroController hero;
        private readonly ModEntry mod;
        private readonly Collider2D body;
        private readonly Rigidbody2D motion;
        private readonly ImpactHistory used = new ImpactHistory(4);
        private readonly ImpactHistory slapHits = new ImpactHistory(4);
        private ParryAttempt attempt;
        private float poseUntil = -1f, lastParryTime = -1f;
        private int aerialParryCount;
        private int lastEdgeFrame = -1;
        private bool sugarUsedThisAirborne;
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

        private struct Target
        {
            internal Collider2D Collider;
            internal CupheadBullet Turret;
            internal bool Found => Collider != null || Turret != null;
            internal GameObject Entity;
            internal BounceShroom Shroom;
            internal bool ConsumableProjectile;
        }

        internal ParryBridge(HeroController h, ModEntry m)
        {
            hero = h;
            mod = m;
            body = h.GetComponent<Collider2D>();
            motion = h.GetComponent<Rigidbody2D>();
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
                   !s.superDashing && !s.backDashing && !s.wallSliding && !s.recoiling && !s.recoilFrozen &&
                   !s.bouncing && !s.shroomBouncing;
        }

        internal void ResetScene()
        {
            used.Clear();
            aerialParryCount = 0;
            attempt.Cancel();
            poseUntil = lastParryTime = -1f;
            lastEdgeFrame = -1;
            sugarUsedThisAirborne = false;
            mod.Charms?.ResetAirborneParryState();
#if ATHENA_VERIFICATION
            sampleBounce = false;
#endif
        }

        internal bool FilterJumpEdge(bool pressed)
        {
            if (pressed)
            {
                if (lastEdgeFrame == Time.frameCount) return false;
                lastEdgeFrame = Time.frameCount;
            }
            bool parry = TryStart(pressed);
            return pressed && !parry;
        }

        private bool TryStart(bool pressed)
        {
            bool sugar = mod.Charms != null && mod.Charms.HasPSugar && !sugarUsedThisAirborne;
            if ((!pressed && !sugar) || !Eligible() ||
                attempt.Active || PoseActive || Time.time - lastParryTime < ParryRules.CooldownSeconds ||
                CanWallJump == null || CanJump == null || CanDoubleJump == null)
                return false;

            bool nativeJump = CanWallJump(hero) || CanJump(hero);
            bool doubleJump = !nativeJump && pressed && CanDoubleJump(hero);
            bool target = !nativeJump && (!pressed || doubleJump) && FindParryTarget().Found;
            if (!ParryRules.ShouldStart(pressed, sugar, target, nativeJump, doubleJump)) return false;

            attempt.Open(Time.time);
            poseUntil = Time.time + mod.Animations.Get("parry").Duration;
            phase = motion != null && motion.velocity.y > 0f ? "rising" : "falling";
            JumpQueue(hero) = false;
            DoubleQueue(hero) = false;
            mod.ParryLog("START window=0.20s " + phase);
#if ATHENA_VERIFICATION
            attemptId = ++nextAttemptId;
            sampleBounce = false;
            AthenaProbe.ObserveParry(attemptId, "start", phase, "", 0f);
#endif
            return true;
        }

        internal void Tick()
        {
            if (hero == null || hero.cState == null) return;
#if ATHENA_VERIFICATION
            if (sampleBounce)
            {
                var state = hero.cState;
                if (Time.time > bounceDeadline || state.onGround || state.dead || state.transitioning)
                    sampleBounce = false;
                else if (motion != null && Time.fixedTime > bounceFixedTime &&
                         (state.bouncing || state.shroomBouncing) && motion.velocity.y > 0f)
                {
                    AthenaProbe.ObserveParry(attemptId, "bounce", phase, "", motion.velocity.y);
                    sampleBounce = false;
                }
            }
#endif
            if (hero.cState.onGround || hero.cState.wallSliding)
            {
                used.Clear();
                aerialParryCount = 0;
                attempt.Cancel();
                poseUntil = -1f;
                sugarUsedThisAirborne = false;
                mod.Charms?.ResetAirborneParryState();
                return;
            }

            if (!attempt.Active && mod.Charms != null && mod.Charms.HasPSugar && !sugarUsedThisAirborne)
            {
                if (Eligible() && FindParryTarget().Found)
                {
                    TryStart(false);
                }
            }

            if (!attempt.Active) return;
            if (!Eligible())
            {
                attempt.Cancel();
                poseUntil = -1f;
                return;
            }
            var target = FindParryTarget();
            var outcome = attempt.Poll(Time.time, target.Found);
            if (outcome == ParryOutcome.Miss)
            {
                mod.ParryLog("MISS");
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveParry(attemptId, "miss", phase, "", 0f);
#endif
                return;
            }

            if (outcome != ParryOutcome.Hit) return;
            used.Add(target.Entity.GetInstanceID());
            lastParryTime = Time.time;
            aerialParryCount++;
            sugarUsedThisAirborne = true;

            hero.CancelHeroJump();
            if (target.Shroom != null) target.Shroom.BounceLarge(false);
            else hero.Bounce();

            // Authentic Cuphead vertical impulse: parryPower = -1.0f -> 1620 px/s * MotionScale
            float bounceVy = ParryRules.BounceVelocity(MotionBridge.Scale);
            if (motion != null)
            {
                motion.velocity = new Vector2(motion.velocity.x, bounceVy);
            }

            // Authentic aerial recovery: restore double jump and air dash
            hero.ResetAirMoves();

            GameManager.instance.FreezeMoment(4);

            float before = mod.Super != null ? mod.Super.Meter : 0f;
            mod.Super?.AddMeter(ParryRules.MeterPerContact);
            AudioManager.Play("sfx_player_parry_slap_01");
            if (mod.Super != null && mod.Super.Meter >= 100f)
            {
                AudioManager.Play("sfx_player_parry_power_up_full");
            }
            else
            {
                AudioManager.Play("sfx_player_parry_power_increment_p1");
            }

            string targetName = target.Entity.name;
            if (target.Turret != null)
            {
                AudioManager.Play("sfx_player_weapon_crackshot_turret_parry");
                target.Turret.LaunchTurret(ModEntry.Aim(hero));
            }
            else if (target.Shroom == null)
            {
                slapHits.Clear();
                int damage = mod.Charms != null ? mod.Charms.ParryDamage : 8;
                var hit = InteractionBridge.CreateHit(hero, damage, AttackTypes.Nail, Vector2.up);
                hit.MagnitudeMultiplier = 1f;
                InteractionBridge.HitCupheadContact(hero, target.Collider, target.Collider.ClosestPoint(body.bounds.center),
                    mod.SuperContact, slapHits, hit, false);
                if (target.ConsumableProjectile && target.Entity != null) target.Entity.SetActive(false);
            }
            mod.Charms?.OnParrySuccess(hero);
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParry(attemptId, "hit", phase, targetName, (mod.Super?.Meter ?? 0f) - before);
            bounceFixedTime = Time.fixedTime;
            bounceDeadline = Time.time + ParryRules.WindowSeconds;
            sampleBounce = true;
#endif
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
                if (used.Contains(entity.GetInstanceID()) || distance >= bestDist ||
                    !InteractionBridge.HasLineOfSight(center, col)) continue;
                bestDist = distance;
                best = new Target
                {
                    Collider = col,
                    Entity = entity,
                    Shroom = shroom,
                    ConsumableProjectile = marked && health == null && pogoHazard &&
                                           hazard.hazardType == (int)GlobalEnums.HazardType.NON_HAZARD
                };
            }
            var turret = mod.Pool?.FindParryTurret(hero, center, bestDist);
            return turret == null ? best : new Target { Entity = turret.gameObject, Turret = turret };
        }
    }
}
