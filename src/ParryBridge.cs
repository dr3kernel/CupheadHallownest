using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    internal sealed class ParryBridge
    {
        private readonly HeroController hero;
        private readonly ModEntry mod;
        private readonly Collider2D body;
        private readonly HashSet<int> used = new HashSet<int>();
        private float windowUntil = -1f, poseUntil = -1f;

        private static readonly MethodInfo CanWall = AccessTools.Method(typeof(HeroController), "CanWallJump", Type.EmptyTypes);
        private static readonly MethodInfo CanDouble = AccessTools.Method(typeof(HeroController), "CanDoubleJump", Type.EmptyTypes);
        private static readonly MethodInfo CancelJump = AccessTools.Method(typeof(HeroController), "CancelJump", Type.EmptyTypes);
        private static readonly FieldInfo Ledge = AccessTools.Field(typeof(HeroController), "ledgeBufferSteps");
        private static readonly FieldInfo JumpQueue = AccessTools.Field(typeof(HeroController), "jumpQueuing");
        private static readonly FieldInfo DoubleQueue = AccessTools.Field(typeof(HeroController), "doubleJumpQueuing");

        private const float ParryRadius = 1.6f;
        private static Collider2D[] ParryBuffer = new Collider2D[16];
        private int aerialParryCount = 0;
        private float lastParryTime = -1f;

        internal bool PoseActive => Time.time < poseUntil;

        internal ParryBridge(HeroController h, ModEntry m)
        {
            hero = h;
            mod = m;
            body = h.GetComponent<Collider2D>();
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
            windowUntil = poseUntil = lastParryTime = -1f;
        }

        internal bool TryStart()
        {
            if (aerialParryCount >= 3) return false;
            if (Time.time - lastParryTime < 0.30f) return false; // authentic dashParryCooldownTime
            bool pSugar = mod.Charms != null && mod.Charms.HasPSugar && FindParryTarget(ParryRadius) != null;
            if (!Eligible() || (!mod.JumpPressed(hero) && !pSugar) || Time.time < windowUntil || Time.time < poseUntil)
                return false;

            if (CanWall == null || CanDouble == null || Ledge == null || CancelJump == null || JumpQueue == null || DoubleQueue == null)
                return false;

            // Preserve wall jump and coyote-time jump
            if ((bool)CanWall.Invoke(hero, null) || (!hero.cState.jumping && (int)Ledge.GetValue(hero) > 0))
                return false;

            // If HK double jump is available, let double jump trigger unless an explicit parry target is in reach
            if ((bool)CanDouble.Invoke(hero, null) && FindParryTarget(ParryRadius) == null)
                return false;

            windowUntil = Time.time + 0.20f; // LevelPlayerParryController.DURATION (0.2s)
            poseUntil = Time.time + mod.Animations.Get("parry").Duration;
            JumpQueue.SetValue(hero, false);
            DoubleQueue.SetValue(hero, false);
            AudioManager.Play("sfx_player_parry_axe_01");
            mod.ParryLog("START window=0.20s");
            return true;
        }

        internal void Tick()
        {
            if (hero == null || hero.cState == null) return;

            if (hero.cState.onGround || hero.cState.wallSliding)
            {
                used.Clear();
                aerialParryCount = 0;
                windowUntil = poseUntil = -1f;
                return;
            }

            if (windowUntil < 0f) return;
            if (!Eligible()) { windowUntil = -1f; return; }

            if (Time.time > windowUntil)
            {
                windowUntil = -1f;
                mod.ParryLog("MISS");
                return;
            }

            var target = FindParryTarget(ParryRadius);
            if (target == null) return;

            used.Add(target.GetInstanceID());
            windowUntil = -1f;
            lastParryTime = Time.time;
            aerialParryCount++;

            // Execute authentic Cuphead Parry bounce & rewards
            CancelJump.Invoke(hero, null);
            hero.Bounce(); // Resets double jump, air dash, and launches upward
            GameManager.instance.FreezeMoment(4); // Authentic freeze frame

            if (mod.Super != null)
            {
                mod.Super.AddMeter(20f); // 1 full card added to Super Meter!
            }

            // Authentic audio feedback
            AudioManager.Play("sfx_player_parry_slap_01");
            AudioManager.Play("sfx_player_parry_power_increment_p1");

            // Apply slap impact to target
            ApplyParryImpact(target);

            // Notify Charms (Whetstone damage, Heart Ring healing)
            if (mod.Charms != null)
            {
                mod.Charms.OnParrySuccess(hero, target);
            }

            mod.ParryLog("SUCCESS_HIT target=" + target.name + " meterCharged=+20");
        }

        private GameObject FindParryTarget(float radius)
        {
            if (body == null) return null;
            Vector2 center = body.bounds.center;
            int count = Physics2D.OverlapCircleNonAlloc(center, radius, ParryBuffer);
            if (count >= ParryBuffer.Length && ParryBuffer.Length < 64)
            {
                ParryBuffer = new Collider2D[ParryBuffer.Length * 2];
                count = Physics2D.OverlapCircleNonAlloc(center, radius, ParryBuffer);
            }

            GameObject best = null;
            float bestDist = radius * radius + 0.1f;

            for (int i = 0; i < count; i++)
            {
                var col = ParryBuffer[i];
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                if (col.transform.IsChildOf(hero.transform)) continue;

                // 1. Check for Enemy (HealthManager or DamageHero)
                var hm = col.GetComponentInParent<HealthManager>();
                var dh = col.GetComponentInParent<DamageHero>();
                var breakable = col.GetComponentInParent<Breakable>();

                bool isEnemy = hm != null;
                bool isProjectileOrHazard = dh != null;
                bool isBreakableOrLever = breakable != null || col.CompareTag("Untagged") == false;

                if (!isEnemy && !isProjectileOrHazard && !isBreakableOrLever)
                {
                    int layer = col.gameObject.layer;
                    if (layer != 11 && layer != 14 && layer != 19 && layer != 20) continue;
                }

                GameObject root = hm != null ? hm.gameObject : (dh != null ? dh.gameObject : col.gameObject);
                if (used.Contains(root.GetInstanceID())) continue;

                float dist = (col.ClosestPoint(center) - center).sqrMagnitude;
                if (dist < bestDist)
                {
                    best = root;
                    bestDist = dist;
                }
            }

            return best;
        }

        private void ApplyParryImpact(GameObject target)
        {
            try
            {
                // Deal hit to enemies or breakables
                var hitInstance = new HitInstance
                {
                    Source = hero.gameObject,
                    AttackType = AttackTypes.Nail,
                    DamageDealt = 8,
                    Direction = 90f, // Upward bounce slap
                    CircleDirection = false,
                    IgnoreInvulnerable = true,
                    MagnitudeMultiplier = 1f,
                    Multiplier = 1f
                };

                HitTaker.Hit(target, hitInstance);
                FSMUtility.SendEventToGameObject(target, "HIT");
                FSMUtility.SendEventToGameObject(target, "TAKE DAMAGE");
                FSMUtility.SendEventToGameObject(target, "SLASH");

                var breakable = target.GetComponentInParent<Breakable>();
                if (breakable != null) breakable.BreakSelf();

                // If it was an enemy projectile with DamageHero, neutralize it
                var dh = target.GetComponent<DamageHero>();
                if (dh != null && target.GetComponent<HealthManager>() == null)
                {
                    target.SetActive(false);
                }
            }
            catch (Exception e)
            {
                mod.ParryLog("IMPACT_EX: " + e.Message);
            }
        }
    }
}