using System;
#if !CUPHEAD_STATIC
using HarmonyLib;
#endif
using UnityEngine;

namespace CupheadHallownest
{
    internal static class MotionBridge
    {
#if CUPHEAD_STATIC
        private static readonly Func<HeroController, bool> WallLocked = h => h.wallLocked;
        private static bool DashingDown(HeroController h) => h.dashingDown;
#else
        private static readonly AccessTools.FieldRef<HeroController, bool> WallLocked =
            AccessTools.Field(typeof(HeroController), "wallLocked") != null
                ? AccessTools.FieldRefAccess<HeroController, bool>("wallLocked") : null;
        private static readonly AccessTools.FieldRef<HeroController, bool> DashingDown =
            AccessTools.FieldRefAccess<HeroController, bool>("dashingDown");
#endif

        internal static bool Eligible(HeroController h, bool requireSourceMovement = true)
        {
            if (!ModEntry.Applies(h) || (requireSourceMovement && !ModEntry.Instance.SourceMovement.Value) || !h.acceptingInput ||
                h.controlReqlinquished || h.cState == null || GameManager.instance == null || GameManager.instance.isPaused)
                return false;

            var s = h.cState;
            return !s.transitioning && !s.dead && !s.hazardDeath && !s.hazardRespawning && !s.inAcid &&
                   !s.swimming && !s.recoiling && !s.recoilFrozen && !s.recoilingLeft && !s.recoilingRight &&
                   !s.casting && !s.focusing && !s.superDashing && !s.backDashing && !s.bouncing && !s.shroomBouncing &&
                   !s.wallSliding && !WallJumpLocked(h);
        }

        internal static bool WallJumpLocked(HeroController hero) =>
            hero.cState.wallJumping || (WallLocked != null && WallLocked(hero));

        internal static float Scale => ModEntry.Instance.MotionScale;
        internal static bool IsDownDash(HeroController hero) => DashingDown(hero);
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "Move")]
#endif
    internal static class SourceRunPatch
    {
        internal struct Saved { internal CupheadMotor.RunSpeeds Speeds; internal bool Active; }
        private static bool logged;

        internal static void Prefix(HeroController __instance, ref float __0, out Saved __state)
        {
            __state = default;
            if (!ModEntry.Applies(__instance)) return;
            var mod = ModEntry.Instance;
            var state = __instance.cState;
            bool locked = (state.onGround && mod.IsAimLocked) || mod.Super?.LocksHorizontalMovement == true;
            if (!MotionBridge.Eligible(__instance, requireSourceMovement: !locked) ||
                (state.inWalkZone && !locked)) return;
            locked |= CupheadMotor.Crouches(state.onGround, __0, __instance.vertical_input, mod.IsAimLocked);
            if (!locked) __0 = CupheadMotor.RunDirection(__0, __instance.vertical_input);

            __state = new Saved
            {
                Active = true,
                Speeds = new CupheadMotor.RunSpeeds(__instance.RUN_SPEED, __instance.RUN_SPEED_CH,
                    __instance.RUN_SPEED_CH_COMBO, __instance.WALK_SPEED)
            };
            Apply(__instance, __state.Speeds.ForMove(MotionBridge.Scale, locked));
            if (!logged)
            {
                logged = true;
                mod.MotionLog("RUN baseline=" + __state.Speeds.Standard + " sourceScaled=" + __instance.RUN_SPEED);
            }
        }

        private static void Apply(HeroController hero, CupheadMotor.RunSpeeds speeds)
        {
            hero.RUN_SPEED = speeds.Standard;
            hero.RUN_SPEED_CH = speeds.Charmed;
            hero.RUN_SPEED_CH_COMBO = speeds.Combined;
            hero.WALK_SPEED = speeds.Walk;
        }

        internal static Exception Finalizer(HeroController __instance, Saved __state, Exception __exception)
        {
            if (__state.Active) Apply(__instance, __state.Speeds);
            return __exception;
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "CanDash")]
#endif
    internal static class SourceCanDashPatch
    {
        internal static void Prefix(HeroController __instance, out bool __state)
        {
            __state = false;
            if (ModEntry.Applies(__instance) && __instance.playerData != null && !__instance.playerData.canDash)
            {
                __instance.playerData.canDash = true;
                __state = true;
            }
        }

        internal static Exception Finalizer(HeroController __instance, bool __state, Exception __exception)
        {
            if (__state && __instance.playerData != null)
            {
                __instance.playerData.canDash = false;
            }
            return __exception;
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "HeroDash")]
#endif
    internal static class SourceHeroDashPatch
    {
#if CUPHEAD_STATIC
        private static ref float DashCooldownTimer(HeroController h) => ref h.dashCooldownTimer;
#else
        private static readonly AccessTools.FieldRef<HeroController, float> DashCooldownTimer =
            AccessTools.FieldRefAccess<HeroController, float>("dashCooldownTimer");
#endif

        internal static void Postfix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance) || __instance.cState?.dashing != true) return;
            var mod = ModEntry.Instance;
            mod.Parry?.InterruptByAction();
            if (!MotionBridge.Eligible(__instance) || __instance.cState.shadowDashing) return;
            CupheadAudioSystem.PlayVariation("sfx_player_dash");
            if (!__instance.cState.onGround) return;
            if (!MotionBridge.IsDownDash(__instance) && !__instance.playerData.equippedCharm_31)
                DashCooldownTimer(__instance) = CupheadMotor.DashSeconds + CupheadMotor.GroundDashCooldownSeconds;
            mod.Effects.GroundDash(mod.Host.Feet);
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "HeroJump")]
#endif
    internal static class SourceHeroJumpEffectsPatch
    {
        internal static void Prefix(HeroController __instance, out bool __state)
        {
            __state = MotionBridge.Eligible(__instance) && __instance.cState.onGround;
        }

        internal static void Postfix(HeroController __instance, bool __state)
        {
            if (__state && ModEntry.Applies(__instance) && __instance.cState.jumping)
                ModEntry.Instance.Effects.GroundJump(ModEntry.Instance.Host.Feet);
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "Dash")]
#endif
    internal static class SourceDashPatch
    {
        internal struct Saved { internal float Speed, Duration; internal bool Active; }
        private static bool logged;

        internal static void Prefix(HeroController __instance, out Saved __state)
        {
            __state = default;
            if (!MotionBridge.Eligible(__instance) || __instance.cState.shadowDashing || MotionBridge.IsDownDash(__instance)) return;

            __state = new Saved { Active = true, Speed = __instance.DASH_SPEED, Duration = __instance.DASH_TIME };
            // Original Cuphead dashSpeed = 1100 px/s, dashTime = 0.30s (LevelPlayerMotor.cs, lines 42 & 46)
            // With StandardMotionScale = 1/55 (0.01818182): 1100 * (1/55) = 20.00 un/s (vs HK Knight 20.0 un/s, 0.25s)
            __instance.DASH_SPEED = CupheadMotor.DashSpeed(MotionBridge.Scale);
            __instance.DASH_TIME = CupheadMotor.NativeDashCutoff;

            if (!logged)
            {
                logged = true;
                ModEntry.Instance.MotionLog("DASH baseline=" + __state.Speed + "/" + __state.Duration +
                    " sourceScaled=" + __instance.DASH_SPEED + "/" + __instance.DASH_TIME + " (dashSpeed=1100 px/s, dashTime=0.30s)");
            }
        }

        internal static Exception Finalizer(HeroController __instance, Saved __state, Exception __exception)
        {
            if (__state.Active)
            {
                __instance.DASH_SPEED = __state.Speed;
                __instance.DASH_TIME = __state.Duration;
            }
            return __exception;
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "DoWallJump")]
#endif
    internal static class NativeWallJumpStartPatch
    {
        internal static void Postfix(HeroController __instance)
        {
            if (!ModEntry.Applies(__instance)) return;
            var mod = ModEntry.Instance;
            mod.Host.BeginNativeWallAscent();
            mod.Parry?.InterruptByAction();
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "CancelJump")]
#endif
    internal static class NativeWallJumpEndPatch
    {
        internal static void Postfix(HeroController __instance)
        {
            if (ModEntry.Applies(__instance)) ModEntry.Instance.Host.EndNativeWallAscent();
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "Jump")]
#endif
    internal static class SourceJumpPatch
    {
        internal struct Saved { internal float Speed; internal int Steps; internal bool Active; }
        private static bool logged;

        internal static void Prefix(HeroController __instance, out Saved __state)
        {
            __state = default;
            var mod = ModEntry.Instance;
            if (!MotionBridge.Eligible(__instance) || mod.Host.NativeWallAscent) return;
            bool cuphead = mod.UsesCupheadVerticalPhysics;
            bool hybrid = mod.UsesHybridVerticalPhysics;
            if (!cuphead && !hybrid) return;

            __state = new Saved { Active = true, Speed = __instance.JUMP_SPEED, Steps = __instance.JUMP_STEPS };
            if (cuphead)
            {
                __instance.JUMP_SPEED = CupheadMotor.JumpSpeed(MotionBridge.Scale);
                __instance.JUMP_STEPS = CupheadMotor.JumpHoldSteps(Time.fixedDeltaTime);
                mod.Host.BeginSourceAscent();
            }
            else
            {
                __instance.JUMP_SPEED = __state.Speed * CupheadMotor.HybridJumpSpeedMultiplier;
            }

            if (!logged)
            {
                logged = true;
                mod.MotionLog("JUMP baseline=" + __state.Speed + " active=" + __instance.JUMP_SPEED);
            }
        }

        internal static Exception Finalizer(HeroController __instance, Saved __state, Exception __exception)
        {
            if (__state.Active)
            {
                __instance.JUMP_SPEED = __state.Speed;
                __instance.JUMP_STEPS = __state.Steps;
            }
            return __exception;
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "JumpReleased")]
#endif
    internal static class SourceJumpReleasePatch
    {
        internal struct Saved { internal Rigidbody2D Body; internal float Speed; internal int MinSteps; }

        internal static void Prefix(HeroController __instance, out Saved __state)
        {
            __state = default;
            if (!ModEntry.Applies(__instance) || !ModEntry.Instance.UsesCupheadVerticalPhysics ||
                !ModEntry.Instance.Host.TryGetSourceAscent(out var body)) return;
            __state = new Saved { Body = body, Speed = body.velocity.y, MinSteps = __instance.JUMP_STEPS_MIN };
            __instance.JUMP_STEPS_MIN = CupheadMotor.JumpMinimumHoldSteps(Time.fixedDeltaTime);
        }

        internal static Exception Finalizer(HeroController __instance, Saved __state, Exception __exception)
        {
            if (__state.Body == null) return __exception;
            __instance.JUMP_STEPS_MIN = __state.MinSteps;
            if (__exception == null && __state.Body.velocity.y == 0f)
                __state.Body.velocity = new Vector2(__state.Body.velocity.x, __state.Speed);
            return __exception;
        }
    }
#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroAudioController), "PlaySound", typeof(GlobalEnums.HeroSounds))]
#endif
    internal static class CupheadHeroAudioPatch
    {
        internal static bool Prefix(HeroAudioController __instance, GlobalEnums.HeroSounds __0)
        {
            var hero = HeroController.SilentInstance;
            if (!ModEntry.Applies(hero) || !__instance.transform.IsChildOf(hero.transform)) return true;
            if (__0 == GlobalEnums.HeroSounds.JUMP || __0 == GlobalEnums.HeroSounds.WALLJUMP)
            {
                return !CupheadAudioSystem.TryPlayVariation("sfx_player_jump");
            }
            if (__0 == GlobalEnums.HeroSounds.DASH || __0 == GlobalEnums.HeroSounds.TAKE_HIT)
            {
                return false;
            }
            return true;
        }
    }
}
