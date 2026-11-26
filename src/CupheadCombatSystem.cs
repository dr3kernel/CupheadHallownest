using System;
using System.Collections.Generic;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace CupheadHallownest
{
    // Query-only carrier for native callbacks that read a Nail Attack and damages_enemy.
    internal sealed class AttackContact
    {
        internal readonly Collider2D Collider;
        internal readonly PlayMakerFSM Fsm;
#if ATHENA_VERIFICATION
        internal int ProjectileId;
        internal string ProjectileWeapon;
#endif
        internal readonly List<PlayMakerFSM> CandidateFsms = new List<PlayMakerFSM>(4);
        private readonly FsmFloat direction = new FsmFloat("direction");
        private readonly FsmInt attackType = new FsmInt("attackType");
        private readonly FsmInt damage = new FsmInt("damageDealt");
        private readonly FsmFloat magnitude = new FsmFloat("magnitudeMult");
        private readonly FsmBool ignore = new FsmBool("Ignore Invuln");

        internal AttackContact(GameObject carrier)
        {
            carrier.tag = "Nail Attack";
            carrier.layer = 17;
            Collider = carrier.AddComponent<CircleCollider2D>();
            Collider.isTrigger = true;
            Collider.enabled = false;

            Fsm = carrier.AddComponent<PlayMakerFSM>();
            Fsm.FsmName = "damages_enemy";
            var variables = Fsm.FsmVariables;
            variables.FloatVariables = new[] { direction, magnitude };
            variables.IntVariables = new[] { attackType, damage, new FsmInt("Special Type") };
            variables.BoolVariables = new[] { ignore, new FsmBool("circleDirection"), new FsmBool("moveDirection") };
            // The native receivers read the variables. This carrier runs no state machine.
            Fsm.enabled = false;
        }

        internal void SetPayload(HitInstance hit)
        {
            direction.Value = hit.Direction;
            attackType.Value = (int)hit.AttackType;
            damage.Value = hit.DamageDealt;
            magnitude.Value = hit.MagnitudeMultiplier;
            ignore.Value = hit.IgnoreInvulnerable;
        }

        internal bool HasNativeContract()
        {
            var found = PlayMakerFSM.FindFsmOnGameObject(Collider.gameObject, "damages_enemy");
            return found == Fsm && found.FsmVariables.FindFsmFloat("direction") == direction &&
                   found.FsmVariables.FindFsmInt("attackType") == attackType &&
                   found.FsmVariables.FindFsmInt("damageDealt") == damage &&
                   found.FsmVariables.FindFsmFloat("magnitudeMult") == magnitude &&
                   found.FsmVariables.FindFsmBool("Ignore Invuln") == ignore;
        }
    }

    internal sealed class ImpactHistory
    {
        private int[] identities;
        private int count;

        internal ImpactHistory(int capacity) { identities = new int[capacity]; }

        internal void Clear() { count = 0; }

        internal bool Contains(int identity)
        {
            for (int i = 0; i < count; i++)
                if (identities[i] == identity) return true;
            return false;
        }

        internal void Add(int identity)
        {
            if (count == identities.Length) Array.Resize(ref identities, count * 2);
            identities[count++] = identity;
        }
    }

    internal static class CupheadCombatSystem
    {
        private static readonly AccessTools.FieldRef<Breakable, bool> BreakableIsBroken =
            AccessTools.FieldRefAccess<Breakable, bool>("isBroken");

        internal const int TerrainMask = (1 << 8) | (1 << 25);
        private static readonly RaycastHit2D[] SightHit = new RaycastHit2D[1];
        private static readonly ContactFilter2D TerrainFilter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = TerrainMask,
            useTriggers = false
        };

        private sealed class HitDistanceComparer : IComparer<RaycastHit2D>
        {
            public int Compare(RaycastHit2D a, RaycastHit2D b)
            {
                int distance = a.distance.CompareTo(b.distance);
                return distance != 0 ? distance : IsSolid(b.collider).CompareTo(IsSolid(a.collider));
            }
        }

        internal static void SortHits(RaycastHit2D[] hits, int count)
        {
            if (count > 1) Array.Sort(hits, 0, count, HitDistanceOrder);
        }

        private static readonly IComparer<RaycastHit2D> HitDistanceOrder = new HitDistanceComparer();

        internal static bool IsSolid(Collider2D collider)
        {
            return collider != null && collider.isActiveAndEnabled && !collider.isTrigger &&
                   (TerrainMask & (1 << collider.gameObject.layer)) != 0;
        }

        internal static bool BelongsToHero(Collider2D collider, HeroController hero)
        {
            return collider == null || collider.transform.IsChildOf(hero.transform);
        }

        internal static bool HasLineOfSight(Vector2 start, Collider2D target)
        {
            return HasLineOfSight(start, target.ClosestPoint(start));
        }

        internal static bool HasLineOfSight(Vector2 start, Vector2 point)
        {
            Vector2 offset = point - start;
            float distance = offset.magnitude;
            if (distance <= 0.02f) return true;
            Vector2 end = start + offset * ((distance - 0.01f) / distance);
            return Physics2D.Linecast(start, end, TerrainFilter, SightHit) == 0;
        }

        internal static HitInstance CreateHit(HeroController hero, int damage, AttackTypes type, Vector2 direction)
        {
            return new HitInstance
            {
                Source = hero.gameObject,
                AttackType = type,
                CircleDirection = false,
                DamageDealt = damage,
                Direction = Mathf.Repeat(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, 360f),
                MagnitudeMultiplier = 0.35f,
                Multiplier = 1f,
                IgnoreInvulnerable = false
            };
        }

        internal static bool HitCupheadContact(HeroController hero, Collider2D col, Vector2 position,
                                                AttackContact contact, ImpactHistory history, HitInstance hit, bool buildMeter,
                                                bool rapidProjectile = false, PeashooterExPulses pulses = null,
                                                float distance = 0f, float spacing = 0f, bool weaponDamage = false, CycloneHits cyclone = null)
        {
            bool previousPresentation = ProjectileHitPresentation.Active;
            var previousRapid = ProjectileHitPresentation.RapidReceiver;
            try
            {
                ProjectileHitPresentation.Active = true;
                ProjectileHitPresentation.RapidReceiver = null;
                return HitTarget(hero, col, position, contact, history, hit, buildMeter, rapidProjectile, pulses, distance, spacing, weaponDamage, cyclone);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[CupheadHallownest] HitTarget presentation warning: {ex}");
                return false;
            }
            finally
            {
                ProjectileHitPresentation.RapidReceiver = previousRapid;
                ProjectileHitPresentation.Active = previousPresentation;
            }
        }

        internal static bool HitTarget(HeroController hero, Collider2D col, Vector2 contactPosition,
                                       AttackContact contact, ImpactHistory history, HitInstance hit, bool buildMeter,
                                       bool rapidProjectile = false, PeashooterExPulses pulses = null,
                                       float distance = 0f, float spacing = 0f, bool weaponDamage = false, CycloneHits cyclone = null)
        {
            if (BelongsToHero(col, hero) || !col.isActiveAndEnabled) return false;

            // Check for IHitResponder or HealthManager anywhere in hierarchy (parent, self, children)
            var responder = col.GetComponentInParent<IHitResponder>();
            if (responder == null && !IsSolid(col)) responder = col.GetComponentInChildren<IHitResponder>();
            var health = (responder as HealthManager) ?? col.GetComponentInParent<HealthManager>();
            if (health == null && !IsSolid(col)) health = col.GetComponentInChildren<HealthManager>();
            if (responder != null || health != null)
            {
                if (health != null && health.isDead) return false;
                Component targetComp = (Component)responder ?? (Component)health;
                if (targetComp is Behaviour b && !b.isActiveAndEnabled) return false;

                var breakable = targetComp as Breakable;
                bool wasBroken = breakable != null && BreakableIsBroken != null && BreakableIsBroken(breakable);
                if (wasBroken) return false;

                int identity = health != null ? health.GetInstanceID() : targetComp.GetInstanceID();
                bool firstContact = true;
                if (pulses != null && health != null)
                {
                    if (!pulses.TryTake(identity, distance, spacing, out int pulseDamage, out firstContact)) return false;
                    hit.DamageDealt = pulseDamage;
                }
                else if (cyclone != null && health != null)
                {
                    if (!cyclone.TryTake(identity, Time.time, out int cycloneDamage)) return false;
                    hit.DamageDealt = cycloneDamage;
                }
                else
                {
                    if (history.Contains(identity)) return false;
                    history.Add(identity);
                }
                int before = health != null ? health.hp : 0;
                var charms = health != null && weaponDamage ? ModEntry.Instance?.Charms : null;
                int remainder = 0;
                if (charms?.HasWeaponPenalty == true)
                    hit.DamageDealt = charms.WeaponDamage(hit.DamageDealt, out remainder);
#if ATHENA_VERIFICATION
                bool recordProjectile = health != null && contact.ProjectileWeapon != null;
                bool wasInvincible = recordProjectile && health.IsInvincible;
                string hitName = recordProjectile ? health.name : null;
                bool observeBreakable = breakable != null;
                string breakableName = observeBreakable ? breakable.gameObject.name : null;
                UnityEngine.Bounds breakableBounds = observeBreakable ? col.bounds : default;
#endif

                if (rapidProjectile)
                    ProjectileHitPresentation.RapidReceiver = targetComp as HealthManager;

                if (responder != null) responder.Hit(hit);
                else health.Hit(hit);

                if (health != null && health.hp < before)
                {
                    if (charms?.HasWeaponPenalty == true) charms.CommitWeaponDamage(remainder);
                    if (buildMeter) ModEntry.Instance?.Super?.AddMeter(BallisticRules.MeterForWeaponDamage(before, health.hp));
                }
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveResponder(targetComp, hit.AttackType, before, health != null ? health.hp : before);
                if (observeBreakable)
                {
                    bool removed = col == null || !col.isActiveAndEnabled;
                    bool isBroken = breakable != null && BreakableIsBroken != null && BreakableIsBroken(breakable);
                    string evidence = isBroken ? "breakable.isBroken" : removed ? "collider.disabled" : "none";
                    AthenaProbe.ObserveBreakable("Breakable", breakableName, identity, breakableBounds,
                        hit.AttackType, contact.HasNativeContract(), evidence, wasBroken, isBroken || removed);
                }
                if (recordProjectile)
                    AthenaProbe.ObserveProjectileHit(contact.ProjectileWeapon, contact.ProjectileId, hitName, identity,
                        hit.AttackType, before, health.hp, wasInvincible);
#endif
                return firstContact;
            }

            if (Trigger(col.GetComponentInParent<BreakableObject>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<BreakablePoleSimple>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<VinePlatformCut>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<BreakableInfectedVine>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<BridgeLever>(), col, contactPosition, contact, history, hit))
                return true;

            if (TriggerDamageFsm(col, contactPosition, contact, history, hit)) return true;

            var rock = col.GetComponentInParent<GeoRock>();
            if (rock == null || !rock.isActiveAndEnabled || history.Contains(rock.GetInstanceID())) return false;
            var fsm = rock.GetComponent<PlayMakerFSM>();
            var state = fsm != null && fsm.isActiveAndEnabled ? fsm.Fsm.ActiveState : null;
            var hits = state != null ? fsm.FsmVariables.FindFsmInt("Hits") : null;
            if (hits == null || hits.Value <= 0) return false;

            // GeoRock reads Hits from its own FSM. Send one declared transition to that FSM only.
            foreach (var transition in state.Transitions)
            {
                if (transition.EventName != "HIT") continue;
                history.Add(rock.GetInstanceID());
                fsm.SendEvent("HIT");
                return true;
            }
            return false;
        }

        private static bool TriggerDamageFsm(Collider2D collider, Vector2 position, AttackContact contact,
                                             ImpactHistory history, HitInstance hit)
        {
            var machines = contact.CandidateFsms;
            try
            {
                for (var node = collider.transform; node != null; node = node.parent)
                {
                    node.GetComponents(machines);
                    foreach (var fsm in machines)
                    {
                        if (fsm == null || !fsm.isActiveAndEnabled) continue;
                        var state = fsm.Fsm.ActiveState;
                        if (state == null || history.Contains(fsm.GetInstanceID())) continue;
                        foreach (var action in state.Actions)
                        {
                            if (!(action is ReceivedDamage damage) || !damage.Enabled || damage.sendEvent == null ||
                                damage.fsmName?.Value != "damages_enemy") continue;
                            var tag = damage.collideTag;
                            if (tag != null && !tag.IsNone && !string.IsNullOrEmpty(tag.Value) && tag.Value != "Nail Attack")
                                continue;
                            history.Add(fsm.GetInstanceID());
                            var carrier = contact.Collider.transform;
                            var original = carrier.position;
                            try
                            {
                                carrier.position = new Vector3(position.x, position.y, original.z);
                                contact.SetPayload(hit);
                                damage.DoTriggerEnter2D(contact.Collider);
                            }
                            finally
                            {
                                if (carrier != null) carrier.position = original;
                            }
                            return true;
                        }
                    }
                }
                return false;
            }
            finally { machines.Clear(); }
        }

        internal static void PrepareNativeContracts()
        {
            NativeTrigger<BreakableObject>.Prepare();
            NativeTrigger<BreakablePoleSimple>.Prepare();
            NativeTrigger<VinePlatformCut>.Prepare();
            NativeTrigger<BreakableInfectedVine>.Prepare();
            NativeTrigger<BridgeLever>.Prepare();
        }

        private static bool Trigger<T>(T target, Collider2D targetCollider, Vector2 position,
                                       AttackContact contact, ImpactHistory history, HitInstance hit) where T : MonoBehaviour
        {
            if (target == null || !target.isActiveAndEnabled || NativeTrigger<T>.Invoke == null ||
                NativeTrigger<T>.Activated == null || NativeTrigger<T>.Activated(target)) return false;
            int identity = target.GetInstanceID();
            if (history.Contains(identity)) return false;
#if ATHENA_VERIFICATION
            var targetName = target.gameObject.name;
            var targetBounds = targetCollider.bounds;
#endif

            var carrier = contact.Collider.transform;
            var original = carrier.position;
            try
            {
                carrier.position = new Vector3(position.x, position.y, original.z);
                contact.SetPayload(hit);
                NativeTrigger<T>.Invoke(target, contact.Collider);
            }
            finally
            {
                if (carrier != null) carrier.position = original;
            }

            bool activated = target != null && NativeTrigger<T>.Activated(target);
#if ATHENA_VERIFICATION
            bool removed = targetCollider == null || !targetCollider.isActiveAndEnabled;
            string evidence = activated ? "trigger.activated" : removed ? "collider.disabled" : "none";
            AthenaProbe.ObserveBreakable(typeof(T).Name, targetName, identity, targetBounds,
                hit.AttackType, contact.HasNativeContract(), evidence, false, activated || removed);
#endif
            if (target != null && !activated) return false;
            history.Add(identity);
            return true;
        }

        private static class NativeTrigger<T> where T : MonoBehaviour
        {
            internal static readonly Action<T, Collider2D> Invoke;
            internal static readonly AccessTools.FieldRef<T, bool> Activated;

            internal static void Prepare() { }

            static NativeTrigger()
            {
                var trigger = AccessTools.DeclaredMethod(typeof(T), "OnTriggerEnter2D", new[] { typeof(Collider2D) });
                var activated = AccessTools.DeclaredField(typeof(T), "activated");
                if (trigger == null || activated == null || activated.FieldType != typeof(bool)) return;
                Invoke = (Action<T, Collider2D>)Delegate.CreateDelegate(typeof(Action<T, Collider2D>), trigger, false);
                Activated = AccessTools.FieldRefAccess<T, bool>(activated);
            }
        }
    }
}
