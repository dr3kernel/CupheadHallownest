using System;
using System.Collections.Generic;
#if !CUPHEAD_STATIC
using HarmonyLib;
#endif
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using HitScope = CupheadHallownest.OwnedHitScope<object, UnityEngine.GameObject>;

namespace CupheadHallownest
{
    // Query-only carrier for native callbacks that read a Nail Attack and damages_enemy.
    internal sealed class AttackContact
    {
        internal readonly Collider2D Collider;
        internal readonly PlayMakerFSM Fsm;
        internal readonly FsmEventData DamageSender;
        internal int ProjectileId;
        internal string ProjectileWeapon;
        internal int OriginalMilliDamage;
        private HitInstance payload;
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
            DamageSender = new FsmEventData { SentByFsm = Fsm.Fsm, SentByGameObject = carrier };
            var variables = Fsm.FsmVariables;
            variables.FloatVariables = new[] { direction, magnitude };
            variables.IntVariables = new[] { attackType, damage, new FsmInt("Special Type") };
            variables.BoolVariables = new[] { ignore, new FsmBool("circleDirection"), new FsmBool("moveDirection") };
            // The native receivers read the variables. This carrier runs no state machine.
            Fsm.enabled = false;
        }

        internal void SetPayload(HitInstance hit)
        {
            payload = hit;
            direction.Value = hit.Direction;
            attackType.Value = (int)hit.AttackType;
            damage.Value = hit.DamageDealt;
            magnitude.Value = hit.MagnitudeMultiplier;
            ignore.Value = hit.IgnoreInvulnerable;
        }

        internal readonly struct NativeScope : IDisposable
        {
            private readonly AttackContact contact;
            private readonly Vector3 localPosition;
            private readonly HitInstance previous;
            private readonly int projectileId;

            internal NativeScope(AttackContact contact, Vector2 point, HitInstance hit)
            {
                this.contact = contact;
                projectileId = contact.ProjectileId;
                previous = contact.payload;
                Transform carrier = contact.Collider.transform;
                localPosition = carrier.localPosition;
                carrier.position = new Vector3(point.x, point.y, carrier.position.z);
                contact.SetPayload(hit);
            }

            public void Dispose()
            {
                if (contact.ProjectileId != projectileId || contact.Collider == null) return;
                contact.Collider.transform.localPosition = localPosition;
                contact.SetPayload(previous);
            }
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

    internal static class CupheadCombatSystem
    {
#if CUPHEAD_STATIC
        private static readonly Func<Breakable, bool> BreakableIsBroken = b => b.isBroken;
#else
        private static readonly AccessTools.FieldRef<Breakable, bool> BreakableIsBroken =
            AccessTools.FieldRefAccess<Breakable, bool>("isBroken");
#endif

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

        internal static bool HasLineOfSight(Vector2 start, Collider2D target, bool projectile = false)
        {
            return HasLineOfSight(start, target.ClosestPoint(start), projectile);
        }

        internal static bool UnrestrictedCombat => ModEntry.Instance?.UnrestrictedCombat?.Value == true;

        internal static bool HasLineOfSight(Vector2 start, Vector2 point, bool projectile = false)
        {
            if (projectile && UnrestrictedCombat) return true;
            Vector2 offset = point - start;
            float distance = offset.magnitude;
            if (distance <= 0.02f) return true;
            Vector2 end = start + offset * ((distance - 0.01f) / distance);
            return Physics2D.Linecast(start, end, TerrainFilter, SightHit) == 0;
        }

        internal static Vector3 ClipMuzzle(Vector2 bodyCenter, Vector3 muzzle, out Collider2D obstruction)
        {
            obstruction = null;
            if (UnrestrictedCombat) return muzzle;
            if (Physics2D.Linecast(bodyCenter, (Vector2)muzzle, TerrainFilter, SightHit) == 0) return muzzle;
            var hit = SightHit[0];
            obstruction = hit.collider;
            return new Vector3(hit.point.x, hit.point.y, muzzle.z);
        }

        internal static bool TryTerrainRay(Vector2 start, Vector2 direction, float distance, out RaycastHit2D hit)
        {
            bool found = Physics2D.Raycast(start, direction, TerrainFilter, SightHit, distance) > 0;
            hit = found ? SightHit[0] : default;
            return found;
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

        internal static HealthManager FindEnemyBody(Collider2D col)
        {
            if (col == null || !col.isActiveAndEnabled) return null;
            var health = col.GetComponentInParent<HealthManager>();
            if (health == null && !IsSolid(col)) health = col.GetComponentInChildren<HealthManager>();
            return health != null && !health.isDead && health.isActiveAndEnabled ? health : null;
        }

        internal static bool HitCupheadContact(HeroController hero, Collider2D col, Vector2 position,
                                                AttackContact contact, ImpactHistory history, HitInstance hit, bool buildMeter,
                                                bool rapidProjectile = false, PeashooterExPulses pulses = null,
                                                float distance = 0f, float spacing = 0f, bool weaponDamage = false,
                                                CycloneHits cyclone = null, RoundaboutExHits rebound = null,
                                                bool offensiveRoll = false, HealthManager whetstoneTarget = null,
                                                Component rollReceiver = null)
        {
            try
            {
                return HitTarget(hero, col, position, contact, history, hit, buildMeter, rapidProjectile, pulses,
                    distance, spacing, weaponDamage, cyclone, rebound, offensiveRoll, whetstoneTarget, rollReceiver);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[CupheadHallownest] HitTarget presentation warning: {ex}");
                return false;
            }
        }

        internal static bool HitTarget(HeroController hero, Collider2D col, Vector2 contactPosition,
                                       AttackContact contact, ImpactHistory history, HitInstance hit, bool buildMeter,
                                       bool rapidProjectile = false, PeashooterExPulses pulses = null,
                                       float distance = 0f, float spacing = 0f, bool weaponDamage = false,
                                       CycloneHits cyclone = null, RoundaboutExHits rebound = null,
                                       bool offensiveRoll = false, HealthManager whetstoneTarget = null,
                                       Component rollReceiver = null)
        {
            if (BelongsToHero(col, hero) || !col.isActiveAndEnabled) return false;

            Component selected = null;
            if (offensiveRoll)
            {
                selected = rollReceiver ?? FindOffensiveRollReceiver(col, contact);
                if (selected == null) return false;
                if (selected is GeoRock rollRock) return HitGeoRockWithRoll(rollRock, contactPosition, contact, history, hit);
                if (selected is PlayMakerFSM machine)
                    return TriggerDamageFsm(col, contactPosition, contact, history, hit,
                        declaredNailOnly: true, selected: machine) != null;
                if (!(selected is IHitResponder))
                    return Trigger(selected as BreakableObject, col, contactPosition, contact, history, hit) ||
                        Trigger(selected as BreakablePoleSimple, col, contactPosition, contact, history, hit) ||
                        Trigger(selected as VinePlatformCut, col, contactPosition, contact, history, hit) ||
                        Trigger(selected as BreakableInfectedVine, col, contactPosition, contact, history, hit) ||
                        Trigger(selected as BridgeLever, col, contactPosition, contact, history, hit);
            }

            bool confirmParryDamage = offensiveRoll || whetstoneTarget != null;
            IHitResponder responder = (IHitResponder)whetstoneTarget ?? selected as IHitResponder;
            if (!confirmParryDamage)
            {
                responder = col.GetComponentInParent<IHitResponder>();
                if (responder == null && ((UnrestrictedCombat && weaponDamage) || !IsSolid(col))) responder = col.GetComponentInChildren<IHitResponder>();
            }
            var health = responder as HealthManager;
            if (!confirmParryDamage && health == null)
            {
                health = col.GetComponentInParent<HealthManager>();
                if (health == null && !IsSolid(col)) health = col.GetComponentInChildren<HealthManager>();
            }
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
                bool tracksPulse = health != null && (rebound != null || pulses != null || cyclone != null);
                if (!tracksPulse && !history.TryRemember(identity)) return false;
                bool hasHealth = health != null;
                int before = hasHealth ? health.hp : 0;
                var charms = health != null && weaponDamage ? ModEntry.Instance?.Charms : null;
                bool originalDamage = charms != null && !tracksPulse && contact.OriginalMilliDamage > 0;
                int remainder = 0;
                var mod = ModEntry.Instance;
                bool manualTrace = (breakable != null || health != null) && mod?.TryTraceContact() == true;
                bool traceInvincible = manualTrace && health != null && health.IsInvincible;
                string traceTarget = manualTrace ? targetComp.name : null;
#if ATHENA_VERIFICATION
                string tracedWeapon = contact.ProjectileWeapon;
                bool recordProjectile = hasHealth && tracedWeapon != null;
                bool wasInvincible = recordProjectile && health.IsInvincible;
                string hitName = recordProjectile ? health.name : null;
                bool observeBreakable = breakable != null;
                string breakableName = observeBreakable ? breakable.gameObject.name : null;
                UnityEngine.Bounds breakableBounds = observeBreakable ? col.bounds : default;
#endif

                int projectileId = contact.ProjectileId;
                bool accepted = false;
                bool parryAccepted = false;
                bool reserved = false;
                try
                {
                    if (tracksPulse)
                    {
                        int damage;
                        if (rebound != null) reserved = rebound.TryReserve(identity, Time.time, out damage);
                        else if (pulses != null) reserved = pulses.TryReserve(identity, distance, spacing, out damage, out firstContact);
                        else reserved = cyclone.TryReserve(identity, Time.time, out damage);
                        if (!reserved) return false;
                        hit.DamageDealt = damage;
                    }
                    if (originalDamage)
                        hit.DamageDealt = charms.PreviewOriginalDamage(contact.OriginalMilliDamage, out remainder);
                    else if (charms?.HasWeaponPenalty == true)
                        hit.DamageDealt = charms.WeaponDamage(hit.DamageDealt, out remainder);
                    using (new HitScope.Lease(targetComp, hit.Source, rapidProjectile && targetComp is HealthManager))
                    {
                        try
                        {
                            if (responder != null) responder.Hit(hit);
                            else health.Hit(hit);
                        }
                        catch (Exception error) when (hasHealth && (health == null || health.hp < before))
                        {
                            // Native callbacks can fail after taking HP. Settle that hit once.
                            UnityEngine.Debug.LogWarning($"[CupheadHallownest] Native callback failed after accepting damage: {error}");
                        }
                    }
                }
                finally
                {
                    if (reserved && contact.ProjectileId == projectileId)
                    {
                        // A refused hit releases its slot. Damage applied before a native exception still counts.
                        accepted = health == null || health.hp < before;
                        if (rebound != null) rebound.Complete(accepted);
                        else if (pulses != null) pulses.Complete(accepted);
                        else cyclone.Complete(accepted);
                    }
                    if (confirmParryDamage)
                    {
                        parryAccepted = hasHealth ? health == null || health.hp < before :
                            targetComp == null || col == null || !col.isActiveAndEnabled ||
                            (targetComp is Behaviour receiver && !receiver.isActiveAndEnabled) ||
                            (breakable != null && BreakableIsBroken != null && BreakableIsBroken(breakable));
                        if (!parryAccepted && !tracksPulse) history.Forget(identity);
                    }
                }
                if (tracksPulse) firstContact &= accepted;

                int after = health != null ? health.hp : 0;
                if (hasHealth && after < before)
                {
                    if (originalDamage) charms.CommitOriginalDamage(remainder);
                    else if (charms?.HasWeaponPenalty == true) charms.CommitWeaponDamage(remainder);
                    if (buildMeter) mod?.Super?.AddMeter(BallisticRules.MeterForWeaponDamage(before, after));
                }
                if (manualTrace)
                {
                    bool broken = breakable != null && BreakableIsBroken != null && BreakableIsBroken(breakable);
                    bool removed = col == null || !col.isActiveAndEnabled;
                    mod.Log($"ORIGIN_CONTACT frame={Time.frameCount} projectile={projectileId} target={identity} name={traceTarget} attack={hit.AttackType} hpBefore={before} hpAfter={after} invincibleBefore={traceInvincible} broken={broken} colliderRemoved={removed}");
                }
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveResponder(targetComp, hit.AttackType, before, after);
                if (observeBreakable)
                {
                    bool removed = col == null || !col.isActiveAndEnabled;
                    bool isBroken = breakable != null && BreakableIsBroken != null && BreakableIsBroken(breakable);
                    string evidence = isBroken ? "breakable.isBroken" : removed ? "collider.disabled" : "none";
                    AthenaProbe.ObserveBreakable("Breakable", breakableName, identity, breakableBounds,
                        hit.AttackType, contact.HasNativeContract(), evidence, wasBroken, isBroken || removed);
                }
                if (recordProjectile)
                    AthenaProbe.ObserveProjectileHit(tracedWeapon, projectileId, hitName, identity,
                        hit.AttackType, before, after, wasInvincible);
#endif
                return confirmParryDamage ? parryAccepted : firstContact;
            }

            if (Trigger(col.GetComponentInParent<BreakableObject>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<BreakablePoleSimple>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<VinePlatformCut>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<BreakableInfectedVine>(), col, contactPosition, contact, history, hit) ||
                Trigger(col.GetComponentInParent<BridgeLever>(), col, contactPosition, contact, history, hit))
                return true;

            var rock = col.GetComponentInParent<GeoRock>();
            if (rock == null)
                return TriggerDamageFsm(col, contactPosition, contact, history, hit) != null;
            int rockId = rock.GetInstanceID();
            if (history.Contains(rockId)) return false;
            return HitGeoRock(rock, contact, history) ||
                TriggerDamageFsm(col, contactPosition, contact, history, hit, rockId) is PlayMakerFSM;
        }

        private static bool HitGeoRock(GeoRock rock, AttackContact contact, ImpactHistory history)
        {
            if (!rock.isActiveAndEnabled) return false;
            var fsm = rock.GetComponent<PlayMakerFSM>();
            var state = fsm != null && fsm.isActiveAndEnabled ? fsm.Fsm.ActiveState : null;
            var hits = state != null ? fsm.FsmVariables.FindFsmInt("Hits") : null;
            if (hits == null || hits.Value <= 0) return false;

            // GeoRock reads Hits from its own FSM. Send one declared transition to that FSM only.
            foreach (var transition in state.Transitions)
            {
                if (transition.EventName != "HIT") continue;
                history.Add(rock.GetInstanceID());
                int before = hits.Value;
                fsm.SendEvent("HIT");
                var mod = ModEntry.Instance;
                if (mod?.TryTraceContact() == true)
                    mod.Log($"ORIGIN_GEO frame={Time.frameCount} projectile={contact.ProjectileId} hitsBefore={before} hitsAfter={hits.Value}");
                return true;
            }
            return false;
        }

        private static FsmEvent FindGeoNailEvent(GeoRock rock, out PlayMakerFSM fsm, out FsmInt hits)
        {
            fsm = rock.GetComponent<PlayMakerFSM>();
            var state = rock.isActiveAndEnabled && fsm != null && fsm.isActiveAndEnabled ? fsm.Fsm.ActiveState : null;
            hits = state != null ? fsm.FsmVariables.FindFsmInt("Hits") : null;
            if (hits == null || hits.Value <= 0) return null;
            FsmEvent hitEvent = null;
            foreach (var transition in state.Transitions)
            {
                if (transition.EventName == "TAKE DAMAGE") return transition.FsmEvent;
                if (transition.EventName == "HIT") hitEvent = transition.FsmEvent;
            }
            return hitEvent;
        }

        private static bool HitGeoRockWithRoll(GeoRock rock, Vector2 point, AttackContact contact,
                                               ImpactHistory history, HitInstance hit)
        {
            var damageEvent = FindGeoNailEvent(rock, out var fsm, out var hits);
            int identity = rock.GetInstanceID();
            if (damageEvent == null || !history.TryRemember(identity)) return false;

            int before = hits.Value;
            try
            {
                // The rock's Check If Nail state reads the sender FSM, not the
                // collider that happened to trigger the action.
                try
                {
                    using (new AttackContact.NativeScope(contact, point, hit))
                        fsm.Fsm.ProcessEvent(damageEvent, contact.DamageSender);
                }
                catch (Exception error) when (hits.Value < before)
                {
                    UnityEngine.Debug.LogWarning($"[CupheadHallownest] GeoRock callback failed after accepting damage: {error}");
                }
                var mod = ModEntry.Instance;
                if (mod?.TryTraceContact() == true)
                    mod.Log($"ORIGIN_GEO frame={Time.frameCount} projectile={contact.ProjectileId} hitsBefore={before} hitsAfter={hits.Value}");
                return hits.Value < before;
            }
            finally
            {
                if (hits.Value >= before) history.Forget(identity);
            }
        }

        internal static Component FindOffensiveRollReceiver(Collider2D collider, AttackContact contact)
        {
            var rock = collider.GetComponentInParent<GeoRock>();
            if (rock != null) return FindGeoNailEvent(rock, out _, out _) != null ? rock : null;
            return (Component)FindEnemyBody(collider) ??
                (Component)collider.GetComponentInParent<Breakable>() ??
                (Component)collider.GetComponentInParent<BreakablePole>() ??
                (Component)collider.GetComponentInParent<BreakableObject>() ??
                (Component)collider.GetComponentInParent<BreakablePoleSimple>() ??
                (Component)collider.GetComponentInParent<VinePlatformCut>() ??
                (Component)collider.GetComponentInParent<BreakableInfectedVine>() ??
                (Component)collider.GetComponentInParent<BridgeLever>() ??
                TriggerDamageFsm(collider, default, contact, null, default, probe: true);
        }

        private static PlayMakerFSM TriggerDamageFsm(Collider2D collider, Vector2 position, AttackContact contact,
                                             ImpactHistory history, HitInstance hit, int entityId = 0, bool probe = false,
                                             bool declaredNailOnly = false, PlayMakerFSM selected = null)
        {
            var machines = contact.CandidateFsms;
            try
            {
                for (var node = collider.transform; node != null; node = node.parent)
                {
                    node.GetComponents(machines);
                    foreach (var fsm in machines)
                    {
                        if (fsm == null || !fsm.isActiveAndEnabled || (selected != null && selected != fsm)) continue;
                        var state = fsm.Fsm.ActiveState;
                        int identity = entityId != 0 ? entityId : fsm.GetInstanceID();
                        if (state == null || (!probe && history.Contains(identity))) continue;

                        // Support for native breakables, jar/bottle controllers (e.g. Grub bottle in Crossroads)
                        string fsmName = fsm.FsmName;
                        if (fsmName == "Bottle Control" || fsmName == "Jar Control" || fsmName == "Spawn Jar Control")
                        {
                            string targetEvent = null;
                            foreach (var tr in state.Transitions)
                            {
                                string ev = tr.EventName;
                                if (ev == "NAIL HIT") { targetEvent = ev; break; }
                                if (ev == "HIT" && targetEvent == null) targetEvent = ev;
                                if (ev == "NAIL" && targetEvent == null) targetEvent = ev;
                            }
                            if (targetEvent != null)
                            {
                                if (probe || DispatchDamageFsm(fsm, state, collider, position, contact, history,
                                    hit, identity, declaredNailOnly, targetEvent)) return fsm;
                                if (selected != null) return null;
                            }
                        }

                        foreach (var action in state.Actions)
                        {
                            if (!action.Enabled) continue;

                            if (action is ReceivedDamage damage && damage.sendEvent != null)
                            {
                                var tag = damage.collideTag;
                                bool taggedNail = tag?.Value == "Nail Attack";
                                if (!taggedNail && tag != null && !tag.IsNone && !string.IsNullOrEmpty(tag.Value)) continue;
                                // These receivers read their Damager from the native action.
                                // A bare event leaves that value unset and fails the Nail check.
                                bool nativeReceiver = fsmName == "soul_totem";
                                if ((probe || declaredNailOnly) && !taggedNail && !nativeReceiver) continue;
                                if ((probe || declaredNailOnly) && damage.fsmName?.Value != "damages_enemy") continue;
                                if (probe || DispatchDamageFsm(fsm, state, collider, position, contact, history,
                                    hit, identity, declaredNailOnly, damage: damage)) return fsm;
                                if (selected != null) return null;
                            }

                            if (action is Trigger2dEvent trigger && trigger.sendEvent != null)
                            {
                                var tag = trigger.collideTag;
                                if (tag != null && !tag.IsNone && !string.IsNullOrEmpty(tag.Value) && tag.Value != "Nail Attack")
                                    continue;
                                if (probe)
                                {
                                    if (tag?.Value == "Nail Attack") return fsm;
                                    continue;
                                }
                                if (declaredNailOnly && (tag == null || tag.Value != "Nail Attack")) continue;
                                if (DispatchDamageFsm(fsm, state, collider, position, contact, history,
                                    hit, identity, declaredNailOnly, trigger: trigger)) return fsm;
                                if (selected != null) return null;
                            }
                        }

                        if (probe || declaredNailOnly) continue;
                        // Support for direct FSM attack events
                        foreach (var transition in state.Transitions)
                        {
                            string ev = transition.EventName;
                            if (ev == "NAIL HIT" || ev == "HIT" || ev == "NAIL" || ev == "TAKE DAMAGE")
                            {
                                history.Add(identity);
                                using (new AttackContact.NativeScope(contact, position, hit))
                                    fsm.SendEvent(ev);
                                return fsm;
                            }
                        }
                    }
                }
                return null;
            }
            finally { machines.Clear(); }
        }

        private static bool DispatchDamageFsm(PlayMakerFSM fsm, FsmState state, Collider2D collider,
                                              Vector2 position, AttackContact contact, ImpactHistory history,
                                              HitInstance hit, int identity, bool confirm, string targetEvent = null,
                                              ReceivedDamage damage = null, Trigger2dEvent trigger = null)
        {
            history.Add(identity);
            bool accepted = !confirm;
            var hits = confirm ? fsm.FsmVariables.FindFsmInt("Hits") : null;
            int before = hits?.Value ?? 0;
            try
            {
                using (new AttackContact.NativeScope(contact, position, hit))
                {
                    if (damage != null) damage.DoTriggerEnter2D(contact.Collider);
                    else if (trigger != null) trigger.DoTriggerEnter2D(contact.Collider);
                    else fsm.SendEvent(targetEvent);
                }
                accepted = !confirm || fsm == null || !fsm.isActiveAndEnabled || collider == null || !collider.isActiveAndEnabled ||
                    (hits != null ? hits.Value < before : fsm.Fsm.ActiveState != state);
                return accepted;
            }
            finally
            {
                if (!accepted) history.Forget(identity);
            }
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
            if (!history.TryRemember(identity)) return false;
            var mod = ModEntry.Instance;
            bool manualTrace = mod?.TryTraceContact() == true;
            string traceTarget = manualTrace ? target.name : null;
#if ATHENA_VERIFICATION
            var targetName = target.gameObject.name;
            var targetBounds = targetCollider.bounds;
#endif

            using (new AttackContact.NativeScope(contact, position, hit))
                NativeTrigger<T>.Invoke(target, contact.Collider);

            bool activated = target != null && NativeTrigger<T>.Activated(target);
            bool removed = targetCollider == null || !targetCollider.isActiveAndEnabled;
            if (manualTrace)
                mod.Log($"ORIGIN_OBSTACLE frame={Time.frameCount} projectile={contact.ProjectileId} target={identity} name={traceTarget} contract={typeof(T).Name} activated={activated} colliderRemoved={removed}");
#if ATHENA_VERIFICATION
            string evidence = activated ? "trigger.activated" : removed ? "collider.disabled" : "none";
            AthenaProbe.ObserveBreakable(typeof(T).Name, targetName, identity, targetBounds,
                hit.AttackType, contact.HasNativeContract(), evidence, false, activated || removed);
#endif
            if (target == null || activated || removed) return true;
            history.Forget(identity);
            return false;
        }

        private static class NativeTrigger<T> where T : MonoBehaviour
        {
            internal static readonly Action<T, Collider2D> Invoke;
#if CUPHEAD_STATIC
            internal static readonly Func<T, bool> Activated;
#else
            internal static readonly AccessTools.FieldRef<T, bool> Activated;
#endif

            internal static void Prepare() { }

            static NativeTrigger()
            {
#if CUPHEAD_STATIC
                Invoke = StaticTrigger<T>.Invoke;
                Activated = StaticTrigger<T>.Activated;
#else
                var trigger = AccessTools.DeclaredMethod(typeof(T), "OnTriggerEnter2D", new[] { typeof(Collider2D) });
                var activated = AccessTools.DeclaredField(typeof(T), "activated");
                if (trigger == null || activated == null || activated.FieldType != typeof(bool)) return;
                Invoke = (Action<T, Collider2D>)Delegate.CreateDelegate(typeof(Action<T, Collider2D>), trigger, false);
                Activated = AccessTools.FieldRefAccess<T, bool>(activated);
#endif
            }
        }
    }
}
