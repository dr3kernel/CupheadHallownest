using System;
#if !CUPHEAD_STATIC
using System.Reflection;
#endif
#if !CUPHEAD_STATIC
using HarmonyLib;
#endif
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
        private bool nativeWallAscent;
        private float previousGravity;
        private ParryTimeScope parryTime;
        private bool writingClock;

#if CUPHEAD_STATIC
        private static ref bool AttackQueued(HeroController h) => ref h.attackQueuing;
        internal static InputHandler ReadInputHandler(HeroController h) => h.inputHandler;
#else
        private static readonly AccessTools.FieldRef<HeroController, bool> AttackQueued =
            AccessTools.FieldRefAccess<HeroController, bool>("attackQueuing");

        private static readonly FieldInfo InputHandlerField = AccessTools.Field(typeof(HeroController), "inputHandler");
        internal static InputHandler ReadInputHandler(HeroController h) => InputHandlerField?.GetValue(h) as InputHandler;
#endif
        internal Collider2D BodyCollider { get; }
        internal Rigidbody2D Body => body;
        internal bool ExternalClockWrite => parryTime.Active && !writingClock;
        internal string VerticalGravityOwner { get; private set; } = "native";
        internal bool IsHybridDescending => false;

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

        internal bool NativeWallAscent => nativeWallAscent && hero.cState.jumping;

        internal void BeginNativeWallAscent()
        {
            sourceAscent = false;
            nativeWallAscent = true;
            RestoreGravity();
        }

        internal void EndNativeWallAscent() => nativeWallAscent = false;

        internal bool TryGetSourceAscent(out Rigidbody2D ascentBody)
        {
            ascentBody = body;
            if (sourceAscent && mod.UsesCupheadVerticalPhysics && !NativeWallAscent &&
                body != null && body.velocity.y > 0f && MotionBridge.Eligible(hero) &&
                !hero.cState.onGround && !hero.cState.doubleJumping &&
                !hero.cState.dashing && !hero.cState.shadowDashing) return true;
            sourceAscent = false;
            return false;
        }

        internal bool CanUseSourceGravity()
        {
            bool useOrigin = mod.UsesCupheadVerticalPhysics;
#if ATHENA_VERIFICATION
            useOrigin |= AthenaProbe.ComparisonGravity;
#endif
            if (body == null || !useOrigin || !MotionBridge.Eligible(hero) || NativeWallAscent || body.gravityScale <= 0f)
                return false;
            var state = hero.cState;
            return !state.onGround && !state.dashing && !state.shadowDashing && !state.doubleJumping &&
                   (!state.jumping || mod.UsesCupheadVerticalPhysics);
        }

        internal void CompletePhysicsStep()
        {
            if (!NativeWallAscent) EndNativeWallAscent();
            TryGetSourceAscent(out _);
            if (body != null && mod.Super?.SuspendsGravity == true)
            {
                if (!ownsGravity) previousGravity = body.gravityScale;
                ownsGravity = true;
                body.gravityScale = 0f;
                body.velocity = Vector2.zero;
                VerticalGravityOwner = "super";
                return;
            }
            bool useOrigin = CanUseSourceGravity();
            VerticalGravityOwner = useOrigin ? "origin" : "native";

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
            if (body != null && hero.cState != null) AthenaProbe.ObserveOriginMotion(hero, body, VerticalGravityOwner);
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

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "FixedUpdate")]
#endif
    internal static class OriginPhysicsPatch
    {
        internal static void Prefix(HeroController __instance, out float? __state)
        {
            __state = null;
            if (!ModEntry.Applies(__instance)) return;
            var mod = ModEntry.Instance;
            mod.Host.RestoreGravity();
            if (!mod.Host.CanUseSourceGravity()) return;
            __state = __instance.MAX_FALL_VELOCITY;
            __instance.MAX_FALL_VELOCITY = CupheadMotor.VerticalLimitPixelsPerSecond * mod.MotionScale;
        }

        internal static void Postfix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance)) return;
            try { ModEntry.Instance.Host.CompletePhysicsStep(); }
            catch (Exception error) { ModEntry.Instance.Fail(error); }
        }

        internal static void Finalizer(HeroController __instance, float? __state, Exception __exception)
        {
            if (__state.HasValue) __instance.MAX_FALL_VELOCITY = __state.Value;
            if (__exception == null || !ModEntry.Applies(__instance)) return;
            ModEntry.Instance.Host.RestoreGravity();
            ModEntry.Instance.Parry?.CancelHitStop();
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "AffectedByGravity", typeof(bool))]
#endif
    internal static class NativeGravityRequestPatch
    {
        internal static void Prefix(HeroController __instance)
        {
            if (ModEntry.Applies(__instance)) ModEntry.Instance.Host.RestoreGravity();
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(CameraController), "LateUpdate")]
#endif
    internal static class CameraFollowPatch
    {
#if CUPHEAD_STATIC
        private static ref float MaxVelocityCurrent(CameraController c) => ref c.maxVelocityCurrent;
#else
        private static readonly AccessTools.FieldRef<CameraController, float> MaxVelocityCurrent =
            AccessTools.FieldRefAccess<CameraController, float>("maxVelocityCurrent");
#endif

        internal struct Saved
        {
            internal bool Active;
            internal float MaxVelocityCurrent;
            internal float MaxVelocityFalling;
            internal float DampTimeY;
        }

#if !CUPHEAD_STATIC
        private static readonly FieldInfo CamTargetField = AccessTools.Field(typeof(CameraController), "camTarget");
        private static readonly FieldInfo CamField = AccessTools.Field(typeof(CameraController), "cam");
        private static readonly FieldInfo YLimitField = AccessTools.Field(typeof(CameraController), "yLimit");
        private static readonly FieldInfo YLockMaxField = AccessTools.Field(typeof(CameraController), "yLockMax");
        private static readonly FieldInfo AtSceneBoundsField = AccessTools.Field(typeof(CameraController), "atSceneBounds");
#endif

        internal static bool IsUpperCeilingClamped(float heroY, float camY, CameraController.CameraMode mode,
                                                   float yLimit, float yLockMax, out float ceiling)
        {
            ceiling = float.NaN;
            if (yLimit > 0f) ceiling = yLimit;
            if (mode == CameraController.CameraMode.LOCKED && yLockMax > 0f)
                ceiling = float.IsNaN(ceiling) ? yLockMax : Mathf.Min(ceiling, yLockMax);
            return !float.IsNaN(ceiling) && heroY > ceiling + 0.05f && camY >= ceiling - 0.10f;
        }

#if !CUPHEAD_STATIC
        private static float ReadFloatField(FieldInfo field, object target)
        {
            if (field == null || target == null) return float.NaN;
            try { return field.GetValue(target) is float v ? v : float.NaN; }
            catch { return float.NaN; }
        }
#endif

        internal static void Prefix(CameraController __instance, out Saved __state)
        {
            __state = default;
            var hero = HeroController.SilentInstance;
            if (!ModEntry.Applies(hero) || hero.cState == null) return;
            var s = hero.cState;
            if (s.dead || s.hazardDeath || s.hazardRespawning) return;
            if (__instance.mode != CameraController.CameraMode.FOLLOWING &&
                __instance.mode != CameraController.CameraMode.LOCKED) return;

            var body = ModEntry.Instance.Host?.Body;
            if (body == null) return;

#if CUPHEAD_STATIC
            float yLimit = __instance.yLimit;
            float yLockMax = __instance.yLockMax;
#else
            float yLimit = ReadFloatField(YLimitField, __instance);
            float yLockMax = ReadFloatField(YLockMaxField, __instance);
#endif
            bool ceilingClamped = IsUpperCeilingClamped(
                hero.transform.position.y, __instance.transform.position.y, __instance.mode,
                yLimit, yLockMax, out _);

            Vector2 vel = body.velocity;
            float speedX = Mathf.Abs(vel.x);
            float speedY = Mathf.Abs(vel.y);
            bool topGateDrop = hero.transitionState == GlobalEnums.HeroTransitionState.DROPPING_DOWN ||
                (hero.transitionState == GlobalEnums.HeroTransitionState.ENTERING_SCENE &&
                 hero.gatePosition == GlobalEnums.GatePosition.top);
            bool fastFall = vel.y < -10f || topGateDrop;
            float neededVelocity = Mathf.Min(40f, Mathf.Max(speedX, speedY) + 6f);
            float currentCap = MaxVelocityCurrent(__instance);

            if (ceilingClamped)
            {
                LogCameraDiag(__instance, hero, yLimit, yLockMax, ceilingClamped: true);
                return;
            }
            if (!fastFall && neededVelocity <= currentCap) return;

            __state = new Saved
            {
                Active = true,
                MaxVelocityCurrent = currentCap,
                MaxVelocityFalling = __instance.maxVelocityFalling,
                DampTimeY = __instance.dampTimeY
            };

            if (neededVelocity > currentCap) MaxVelocityCurrent(__instance) = neededVelocity;
            if (fastFall && neededVelocity > __instance.maxVelocityFalling)
                __instance.maxVelocityFalling = neededVelocity;
            if ((topGateDrop || vel.y < -15f) && __instance.dampTimeFalling > 0f && __instance.dampTimeY > __instance.dampTimeFalling)
                __instance.dampTimeY = __instance.dampTimeFalling;
        }

        private static float nextCamDiagAt;
        private static int camDiagRemaining = 64;

        private static void LogCameraDiag(CameraController instance, HeroController hero, float yLimit, float yLockMax, bool ceilingClamped)
        {
            try
            {
                var mod = ModEntry.Instance;
                if (mod == null || !mod.EnableDiagnostics.Value || hero == null ||
                    camDiagRemaining <= 0 || Time.unscaledTime < nextCamDiagAt) return;
                camDiagRemaining--;
                nextCamDiagAt = Time.unscaledTime + 0.25f;
                var hp = hero.transform.position;
                var cp = instance.transform.position;
#if CUPHEAD_STATIC
                var targetObj = instance.camTarget;
                string targetStr = targetObj != null
                    ? FormattableString.Invariant($"({targetObj.transform.position.x:F2},{targetObj.transform.position.y:F2})")
                    : "UNAVAILABLE";
                string viewportStr = "UNAVAILABLE";
                if (instance.cam != null)
                {
                    Vector3 v = instance.cam.WorldToViewportPoint(hp);
                    viewportStr = FormattableString.Invariant($"({v.x:F2},{v.y:F2})");
                }
#else
                var targetObj = CamTargetField?.GetValue(instance) as Component;
                string targetStr = targetObj != null
                    ? FormattableString.Invariant($"({targetObj.transform.position.x:F2},{targetObj.transform.position.y:F2})")
                    : "UNAVAILABLE";
                string viewportStr = "UNAVAILABLE";
                var camObj = CamField?.GetValue(instance);
                if (camObj != null)
                {
                    var toVp = AccessTools.Method(camObj.GetType(), "WorldToViewportPoint", new[] { typeof(Vector3) });
                    if (toVp != null && toVp.Invoke(camObj, new object[] { hp }) is Vector3 v)
                        viewportStr = FormattableString.Invariant($"({v.x:F2},{v.y:F2})");
                }
#endif
                string yLimitStr = float.IsNaN(yLimit) ? "UNAVAILABLE" : FormattableString.Invariant($"{yLimit:F2}");
                string yLockStr = float.IsNaN(yLockMax) ? "UNAVAILABLE" : FormattableString.Invariant($"{yLockMax:F2}");
#if CUPHEAD_STATIC
                bool atBounds = instance.atSceneBounds;
#else
                bool atBounds = AtSceneBoundsField != null && AtSceneBoundsField.GetValue(instance) is bool b && b;
#endif
                mod.Log(FormattableString.Invariant(
                    $"CH_CAMERA_DIAG hero=({hp.x:F2},{hp.y:F2}) target={targetStr} cam=({cp.x:F2},{cp.y:F2}) viewport={viewportStr} mode={instance.mode} yLimit={yLimitStr} yLockMax={yLockStr} atBounds={atBounds} ceilingClamped={ceilingClamped}"));
            }
            catch (Exception diagError)
            {
                ModEntry.Instance?.Log("CH_CAMERA_DIAG_ERROR " + diagError.Message);
            }
        }

        internal static Exception Finalizer(CameraController __instance, Saved __state, Exception __exception)
        {
            if (__state.Active)
            {
                MaxVelocityCurrent(__instance) = __state.MaxVelocityCurrent;
                __instance.maxVelocityFalling = __state.MaxVelocityFalling;
                __instance.dampTimeY = __state.DampTimeY;
                LogCameraDiag(__instance, HeroController.SilentInstance,
#if CUPHEAD_STATIC
                    __instance.yLimit, __instance.yLockMax, ceilingClamped: false);
#else
                    ReadFloatField(YLimitField, __instance), ReadFloatField(YLockMaxField, __instance), ceilingClamped: false);
#endif
            }
            return __exception;
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "TakeDamage")]
#endif
    internal static class OriginHeroDamagePatch
    {
        private static int Masks(HeroController hero) =>
            hero.playerData == null ? 0 : hero.playerData.health + hero.playerData.healthBlue;

        internal static void Prefix(HeroController __instance, out int __state)
        {
            __state = ModEntry.Applies(__instance) ? Masks(__instance) : 0;
        }

        internal static void Postfix(HeroController __instance, int __state)
        {
            if (!ModEntry.Applies(__instance) || Masks(__instance) >= __state) return;
            var mod = ModEntry.Instance;
            mod.Host.RestoreGravity();
            mod.Parry?.CancelHitStop();
            mod.Parry?.InterruptByAction();
            mod.Weapons.Suspend();
            if (__instance.cState != null && !__instance.cState.dead && __instance.playerData != null)
                CupheadAudioSystem.PlayDamage(__instance.playerData.health);
        }
    }
}
