using System;
using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Centralized interaction bridge translating Cuphead weapon impacts into
    /// legitimate Hollow Knight progression, collision, and combat contracts.
    /// Preserves full compatibility with breakables, levers, geo rocks, and FSM-driven barriers
    /// without duplicate damage, invisible knight slashes, or solid wall destruction.
    /// </summary>
    internal static class InteractionBridge
    {
        internal static bool HitTarget(CupheadBullet bullet, HeroController owner, Collider2D col, Vector2 hitPoint, Vector2 hitNormal)
        {
            if (bullet == null || col == null || !col.isActiveAndEnabled) return false;
            if (owner != null && (col.transform == owner.transform || col.transform.IsChildOf(owner.transform)))
                return false;

            GameObject targetGo = col.gameObject;
            int layer = targetGo.layer;
            bool hitRegistered = false;

            // 1. IHitResponder Contract (HealthManager, Breakable, BreakablePole, BreakableObject, etc.)
            var responder = col.GetComponentInParent<IHitResponder>();
            if (responder != null)
            {
                var hit = new HitInstance
                {
                    Source = owner != null ? owner.gameObject : bullet.gameObject,
                    AttackType = bullet.IsEX ? AttackTypes.Spell : AttackTypes.Nail,
                    CircleDirection = false,
                    DamageDealt = bullet.Damage,
                    Direction = bullet.Angle,
                    IgnoreInvulnerable = bullet.IsEX,
                    MagnitudeMultiplier = 0.35f,
                    MoveDirection = false,
                    Multiplier = 1f,
                    IsExtraDamage = false
                };

                HitTaker.Hit(col.gameObject, hit);
                hitRegistered = true;

                // Super Meter accumulation (1.5% per normal projectile hit against active enemies)
                var hm = col.GetComponentInParent<HealthManager>();
                if (hm != null && !hm.isDead && !bullet.IsEX && ModEntry.Instance != null && ModEntry.Instance.Super != null)
                {
                    ModEntry.Instance.Super.AddMeter(1.5f);
                }
            }
            else
            {
                // 2. PlayMaker FSM & Native Interactive Elements (Geo rocks, Toll machines, Bridge Levers)
                var lever = col.GetComponentInParent<BridgeLever>();
                var geo = col.GetComponentInParent<GeoRock>();
                var breakableObj = col.GetComponentInParent<BreakableObject>();
                var breakableVine = col.GetComponentInParent<BreakableInfectedVine>();

                bool isInteractive = lever != null || geo != null || breakableObj != null || breakableVine != null ||
                                     targetGo.CompareTag("Untagged") == false;

                if (isInteractive)
                {
                    FSMUtility.SendEventToGameObject(targetGo, "HIT");
                    FSMUtility.SendEventToGameObject(targetGo, "TAKE DAMAGE");
                    hitRegistered = true;
                }
            }

            return hitRegistered;
        }

        internal static void HitFromSuper(HeroController hero, Collider2D col, int damage, AttackTypes attackType, Vector2 dir)
        {
            if (col == null || hero == null) return;
            if (col.transform.IsChildOf(hero.transform)) return;

            var responder = col.GetComponentInParent<IHitResponder>();
            if (responder != null)
            {
                var hitInstance = new HitInstance
                {
                    Source = hero.gameObject,
                    AttackType = attackType,
                    DamageDealt = damage,
                    Direction = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg,
                    CircleDirection = false,
                    IgnoreInvulnerable = true,
                    MagnitudeMultiplier = 0.35f,
                    Multiplier = 1f
                };

                HitTaker.Hit(col.gameObject, hitInstance);
            }
            else
            {
                FSMUtility.SendEventToGameObject(col.gameObject, "HIT");
                FSMUtility.SendEventToGameObject(col.gameObject, "TAKE DAMAGE");
            }
        }
    }
}
