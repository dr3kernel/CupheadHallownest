using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    // The adapter owns transient writes to the attached host. Native movement
    // methods still decide when a state is legal and execute its world callbacks.
    internal sealed class HollowKnightHostAdapter
    {
        private readonly ModEntry mod;
        private readonly HeroController hero;
        private readonly Rigidbody2D body;
        private bool ownsGravity;
        private bool sourceAscent;
        private bool parryAscent;
        private bool parryLaunchStep;
        private bool nativeWallAscent;
        private float previousGravity;
        private ParryTimeScope parryTime;
        private bool writingClock;

        private static readonly AccessTools.FieldRef<HeroController, bool> AttackQueued =
            AccessTools.FieldRefAccess<HeroController, bool>("attackQueuing");

        internal static readonly FieldInfo InputHandlerField = AccessTools.Field(typeof(HeroController), "inputHandler");
        internal Collider2D BodyCollider { get; }
        internal Rigidbody2D Body => body;
        internal bool ExternalClockWrite => parryTime.Active && !writingClock;

        internal HollowKnightHostAdapter(ModEntry mod, HeroController hero)
        {
            this.mod = mod;
            this.hero = hero;
            body = hero.GetComponent<Rigidbody2D>();
            BodyCollider = hero.GetComponent<Collider2D>();
        }

        internal void ClearAttackQueue(HeroController owner)
        {
            if (owner == hero) AttackQueued(owner) = false;
        }

        internal bool CanFreeze => Time.timeScale > 0f && GameManager.instance != null && !GameManager.instance.isPaused;

        internal void Freeze()
        {
            parryTime.Acquire(TimeController.GenericTimeScale);
            WriteClock(0f);
        }

        internal void RestoreClock()
        {
            if (parryTime.TryRelease(TimeController.GenericTimeScale, out float restored))
                WriteClock(restored);
        }

        private void WriteClock(float value)
        {
            writingClock = true;
            try { TimeController.GenericTimeScale = value; }
            finally { writingClock = false; }
        }

        internal void RestoreGravity()
        {
            if (!ownsGravity) return;
            ownsGravity = false;
            if (body != null && body.gravityScale == 0f) body.gravityScale = previousGravity;
        }

        internal void BeginSourceAscent() => sourceAscent = true;

        internal void BeginParryAscent()
        {
            sourceAscent = true;
            parryAscent = true;
            parryLaunchStep = true;
        }

        internal void EndParryAscent()
        {
            parryAscent = false;
            parryLaunchStep = false;
        }

        internal bool NativeWallAscent => nativeWallAscent && hero.cState.jumping;

        internal void BeginNativeWallAscent()
        {
            sourceAscent = false;
            parryAscent = false;
            parryLaunchStep = false;
            nativeWallAscent = true;
            RestoreGravity();
        }

        internal void EndNativeWallAscent() => nativeWallAscent = false;

        internal bool TryGetParryAscent(out Rigidbody2D ascentBody)
        {
            ascentBody = body;
            if (parryAscent && !NativeWallAscent && body != null && body.velocity.y > 0f &&
                MotionBridge.Eligible(hero, requireSourceMovement: false) &&
                !hero.cState.onGround && !hero.cState.doubleJumping &&
                !hero.cState.dashing && !hero.cState.shadowDashing) return true;
            parryAscent = false;
            parryLaunchStep = false;
            return false;
        }

        internal bool TryGetSourceAscent(out Rigidbody2D ascentBody)
        {
            ascentBody = body;
            if (sourceAscent && !NativeWallAscent && body != null && body.velocity.y > 0f && MotionBridge.Eligible(hero) &&
                !hero.cState.onGround && !hero.cState.doubleJumping &&
                !hero.cState.dashing && !hero.cState.shadowDashing) return true;
            sourceAscent = false;
            return false;
        }

        internal bool CanUseSourceGravity()
        {
            bool useOrigin = mod.OriginGravity.Value;
#if ATHENA_VERIFICATION
            useOrigin |= AthenaProbe.ComparisonGravity;
#endif
            if (body == null || !useOrigin || !MotionBridge.Eligible(hero) || NativeWallAscent || body.gravityScale <= 0f)
                return false;
            var state = hero.cState;
            return !state.onGround && !state.dashing && !state.shadowDashing && !state.doubleJumping &&
                   (!state.jumping || mod.SourceJumpHold.Value);
        }

        internal void CompletePhysicsStep()
        {
            if (!NativeWallAscent) EndNativeWallAscent();
            bool inParryAscent = TryGetParryAscent(out _);
            TryGetSourceAscent(out _);
            bool useOrigin = CanUseSourceGravity();

            if (useOrigin)
            {
                previousGravity = body.gravityScale;
                ownsGravity = true;
                body.gravityScale = 0f;
                if (inParryAscent && parryLaunchStep)
                {
                    parryLaunchStep = false;
                }
                else
                {
                    Vector2 velocity = body.velocity;
                    velocity.y = inParryAscent
                        ? CupheadMotor.StepParryAscent(velocity.y, mod.MotionScale, Time.fixedDeltaTime)
                        : CupheadMotor.StepFreeAir(velocity.y, mod.MotionScale, Time.fixedDeltaTime);
                    body.velocity = velocity;
                }
            }
#if ATHENA_VERIFICATION
            if (body != null && hero.cState != null) AthenaProbe.ObserveOriginMotion(hero, body, useOrigin);
#endif
        }

        internal Vector3 Feet
        {
            get
            {
                if (BodyCollider == null) return hero.transform.position;
                var bounds = BodyCollider.bounds;
                return new Vector3(bounds.center.x, bounds.min.y, hero.transform.position.z);
            }
        }
    }

    [HarmonyPatch(typeof(HeroController), "FixedUpdate")]
    internal static class OriginPhysicsPatch
    {
        private static void Prefix(HeroController __instance, out float? __state)
        {
            __state = null;
            if (!ModEntry.Applies(__instance)) return;
            var mod = ModEntry.Instance;
            mod.Host.RestoreGravity();
            if (!mod.Host.CanUseSourceGravity()) return;
            __state = __instance.MAX_FALL_VELOCITY;
            __instance.MAX_FALL_VELOCITY = CupheadMotor.VerticalLimitPixelsPerSecond * mod.MotionScale;
        }

        private static void Postfix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance)) return;
            try { ModEntry.Instance.Host.CompletePhysicsStep(); }
            catch (Exception error) { ModEntry.Instance.Fail(error); }
        }

        private static void Finalizer(HeroController __instance, float? __state, Exception __exception)
        {
            if (__state.HasValue) __instance.MAX_FALL_VELOCITY = __state.Value;
            if (__exception == null || !ModEntry.Applies(__instance)) return;
            ModEntry.Instance.Host.RestoreGravity();
            ModEntry.Instance.Parry.CancelHitStop();
        }
    }

    [HarmonyPatch(typeof(HeroController), "AffectedByGravity", typeof(bool))]
    internal static class NativeGravityRequestPatch
    {
        private static void Prefix(HeroController __instance)
        {
            if (ModEntry.Applies(__instance)) ModEntry.Instance.Host.RestoreGravity();
        }
    }

    [HarmonyPatch(typeof(HeroController), "TakeDamage")]
    internal static class OriginHeroDamagePatch
    {
        private static int Masks(HeroController hero) =>
            hero.playerData == null ? 0 : hero.playerData.health + hero.playerData.healthBlue;

        private static void Prefix(HeroController __instance, out int __state)
        {
            __state = ModEntry.Applies(__instance) ? Masks(__instance) : 0;
        }

        private static void Postfix(HeroController __instance, int __state)
        {
            if (!ModEntry.Applies(__instance) || Masks(__instance) >= __state) return;
            var mod = ModEntry.Instance;
            mod.Host.EndParryAscent();
            mod.Host.RestoreGravity();
            mod.Parry.CancelHitStop();
            mod.Parry.InterruptByAction();
            mod.Weapons.Suspend();
            if (__instance.cState != null && !__instance.cState.dead && __instance.playerData != null)
                CupheadAudioSystem.PlayDamage(__instance.playerData.health);
        }
    }
}
