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
        private float previousGravity;
        private ParryTimeScope parryTime;
        private bool writingClock;

        private static readonly AccessTools.FieldRef<HeroController, bool> AttackQueued =
            AccessTools.FieldRefAccess<HeroController, bool>("attackQueuing");
        private static readonly Func<HeroController, bool> NativeCanAttack =
            (Func<HeroController, bool>)Delegate.CreateDelegate(typeof(Func<HeroController, bool>),
                AccessTools.Method(typeof(HeroController), "CanAttack", Type.EmptyTypes));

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

        internal bool CanAttack(HeroController owner) => owner == hero && NativeCanAttack(owner);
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

        internal void CompletePhysicsStep()
        {
            var state = hero.cState;
            bool comparisonGravity = mod.OriginGravity.Value;
#if ATHENA_VERIFICATION
            comparisonGravity |= AthenaProbe.ComparisonGravity;
#endif
            bool useOrigin = body != null && comparisonGravity && MotionBridge.Eligible(hero) &&
                             !state.onGround && !state.dashing && !state.shadowDashing && !state.jumping &&
                             !state.doubleJumping && body.gravityScale > 0f;

            if (useOrigin)
            {
                previousGravity = body.gravityScale;
                ownsGravity = true;
                body.gravityScale = 0f;
                Vector2 velocity = body.velocity;
                velocity.y = CupheadMotor.StepFreeAir(velocity.y, mod.MotionScale, Time.fixedDeltaTime);
                body.velocity = velocity;
            }
#if ATHENA_VERIFICATION
            if (body != null && state != null) AthenaProbe.ObserveOriginMotion(hero, body, useOrigin);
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
        private static void Prefix(HeroController __instance)
        {
            if (ModEntry.Applies(__instance)) ModEntry.Instance.Host.RestoreGravity();
        }

        private static void Postfix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance)) return;
            try { ModEntry.Instance.Host.CompletePhysicsStep(); }
            catch (Exception error) { ModEntry.Instance.Fail(error); }
        }

        private static void Finalizer(HeroController __instance, Exception __exception)
        {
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
            mod.Host.RestoreGravity();
            mod.Parry.CancelHitStop();
            mod.Parry.InterruptByAction();
            mod.Weapons.Suspend();
            if (__instance.cState != null && !__instance.cState.dead && __instance.playerData != null)
                CupheadAudioSystem.PlayDamage(__instance.playerData.health);
        }
    }
}
