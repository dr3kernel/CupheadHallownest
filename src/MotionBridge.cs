using System;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    internal static class MotionBridge
    {
        private static readonly AccessTools.FieldRef<HeroController, bool> WallLocked =
            AccessTools.Field(typeof(HeroController), "wallLocked") != null
                ? AccessTools.FieldRefAccess<HeroController, bool>("wallLocked") : null;

        internal static bool Eligible(HeroController h)
        {
            if (!ModEntry.Applies(h) || !ModEntry.Instance.SourceMovement.Value || !h.acceptingInput ||
                h.controlReqlinquished || h.cState == null || GameManager.instance == null || GameManager.instance.isPaused)
                return false;

            var s = h.cState;
            return !s.transitioning && !s.dead && !s.hazardDeath && !s.hazardRespawning && !s.inAcid &&
                   !s.swimming && !s.recoiling && !s.recoilFrozen && !s.recoilingLeft && !s.recoilingRight &&
                   !s.casting && !s.focusing && !s.superDashing && !s.backDashing && !s.bouncing && !s.shroomBouncing &&
                   !s.wallSliding && !s.wallJumping && (WallLocked == null || !WallLocked(h));
        }

        internal static float Scale => ModEntry.Instance.MotionScale;
    }

    [HarmonyPatch(typeof(HeroController), "Move")]
    internal static class SourceRunPatch
    {
        private struct Saved { internal float Speed; internal bool Active; }
        private static bool logged;

        private static void Prefix(HeroController __instance, out Saved __state)
        {
            __state = default;
            if (!MotionBridge.Eligible(__instance) || __instance.cState.inWalkZone) return;

            __state = new Saved { Active = true, Speed = __instance.RUN_SPEED };

            // If player is holding Aim Lock (Shift), immobilize movement to allow pure 8-direction aiming
            if (ModEntry.Instance != null && ModEntry.Instance.IsAimLocked)
            {
                __instance.RUN_SPEED = 0f;
                return;
            }

            // Original Cuphead moveSpeed = 490 px/s (LevelPlayerMotor.cs, line 23)
            // With StandardMotionScale = 1/55 (0.01818182): 490 * (1/55) = 8.909091 un/s (vs HK Knight 8.3 un/s)
            __instance.RUN_SPEED = 490f * MotionBridge.Scale;
            if (!logged)
            {
                logged = true;
                ModEntry.Instance.MotionLog("RUN baseline=" + __state.Speed + " sourceScaled=" + __instance.RUN_SPEED + " (moveSpeed=490 px/s)");
            }
        }

        private static Exception Finalizer(HeroController __instance, Saved __state, Exception __exception)
        {
            if (__state.Active) __instance.RUN_SPEED = __state.Speed;
            return __exception;
        }
    }

    [HarmonyPatch(typeof(HeroController), "HeroDash")]
    internal static class SourceHeroDashPatch
    {
        private static void Prefix(HeroController __instance)
        {
            if (!MotionBridge.Eligible(__instance) || (__instance.cState != null && __instance.cState.shadowDashing)) return;

            // Authentic Cuphead dash sound (triggered once at dash start)
            AudioManager.Play("sfx_player_dash_01");
        }
    }

    [HarmonyPatch(typeof(HeroController), "Dash")]
    internal static class SourceDashPatch
    {
        private struct Saved { internal float Speed, Duration; internal bool Active; }
        private static bool logged;

        private static void Prefix(HeroController __instance, out Saved __state)
        {
            __state = default;
            if (!MotionBridge.Eligible(__instance) || __instance.cState.shadowDashing) return;

            __state = new Saved { Active = true, Speed = __instance.DASH_SPEED, Duration = __instance.DASH_TIME };
            // Original Cuphead dashSpeed = 1100 px/s, dashTime = 0.30s (LevelPlayerMotor.cs, lines 42 & 46)
            // With StandardMotionScale = 1/55 (0.01818182): 1100 * (1/55) = 20.00 un/s (vs HK Knight 20.0 un/s, 0.25s)
            __instance.DASH_SPEED = 1100f * MotionBridge.Scale;
            __instance.DASH_TIME = 0.30f;

            if (!logged)
            {
                logged = true;
                ModEntry.Instance.MotionLog("DASH baseline=" + __state.Speed + "/" + __state.Duration +
                    " sourceScaled=" + __instance.DASH_SPEED + "/" + __instance.DASH_TIME + " (dashSpeed=1100 px/s, dashTime=0.30s)");
            }
        }

        private static Exception Finalizer(HeroController __instance, Saved __state, Exception __exception)
        {
            if (__state.Active)
            {
                __instance.DASH_SPEED = __state.Speed;
                __instance.DASH_TIME = __state.Duration;
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(HeroController), "Jump")]
    internal static class SourceJumpPatch
    {
        private struct Saved { internal float Speed; internal int Steps; internal bool Active; }
        private static bool logged;

        private static void Prefix(HeroController __instance, out Saved __state)
        {
            __state = default;
            if (!MotionBridge.Eligible(__instance)) return;

            __state = new Saved { Active = true, Speed = __instance.JUMP_SPEED, Steps = __instance.JUMP_STEPS };
            __instance.JUMP_SPEED = 0.755f * 1620f * MotionBridge.Scale;

            if (ModEntry.Instance.SourceJumpHold.Value)
            {
                __instance.JUMP_STEPS = Mathf.Max(0, Mathf.CeilToInt(0.16f / Mathf.Max(0.001f, Time.fixedDeltaTime)) - 1);
            }

            if (!logged)
            {
                logged = true;
                ModEntry.Instance.MotionLog("JUMP baseline=" + __state.Speed + " sourceInitial=" + __instance.JUMP_SPEED);
            }
        }

        private static Exception Finalizer(HeroController __instance, Saved __state, Exception __exception)
        {
            if (__state.Active)
            {
                __instance.JUMP_SPEED = __state.Speed;
                __instance.JUMP_STEPS = __state.Steps;
            }
            return __exception;
        }
    }
    [HarmonyPatch(typeof(HeroAudioController), "PlaySound", typeof(GlobalEnums.HeroSounds))]
    internal static class CupheadJumpAudioPatch
    {
        private static bool Prefix(HeroAudioController __instance, GlobalEnums.HeroSounds __0)
        {
            if (__0 != GlobalEnums.HeroSounds.JUMP && __0 != GlobalEnums.HeroSounds.WALLJUMP) return true;
            var hero = HeroController.SilentInstance;
            if (!ModEntry.Applies(hero) || !__instance.transform.IsChildOf(hero.transform)) return true;
            return !AudioManager.TryPlayVariation("sfx_player_jump");
        }
    }
}
