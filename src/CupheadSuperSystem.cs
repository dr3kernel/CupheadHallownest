using System;
using HarmonyLib;
using ProtectionScope = CupheadHallownest.OwnedHitScope<HeroController, object>;
using UnityEngine;

namespace CupheadHallownest
{
    public sealed class CupheadSuperSystem : MonoBehaviour
    {
        public enum SuperType { SuperI_EnergyBeam, SuperII_Invincibility, SuperIII_GiantGhost }

        private static RaycastHit2D[] BeamHits = new RaycastHit2D[16];
        private static Collider2D[] GhostHits = new Collider2D[16];
        private static readonly int CollisionMask = ~LayerMask.GetMask("Hero", "Ignore Raycast", "Hero Attack");
        private readonly ImpactHistory pulseHits = new ImpactHistory(16);

        private ModEntry mod;
        private HeroController hero;
        private SuperType currentSuper = SuperType.SuperI_EnergyBeam;
        private bool isExecutingSuper;
        private SuperType executingSuper;
        private CupheadAnimationSystem superVisual;
        private Vector2 beamDirection;
        private Vector2 ghostPosition;
        private const float BeamReach = 25f;
        internal const float BeamLengthPixels = 1532f;
        internal const float BeamHeightPixels = 460f;
        internal const float BeamIntroSeconds = 37f / 24f;
        internal const float GhostIntroSeconds = 63f / 24f;
        internal const float GhostFastSpinSeconds = 1.8f;
        private float elapsed;
        private int pulses;

        public float Meter => mod?.Meter.Value ?? 0f;
        public int Cards => mod?.Meter.Cards ?? 0;
        public SuperType ActiveSuper => currentSuper;
        public bool IsInvincible => isExecutingSuper && executingSuper == SuperType.SuperII_Invincibility &&
                                    ModEntry.Applies(hero) && HasLiveHero();
        public bool IsExecuting => isExecutingSuper;
        internal bool BlocksWeaponEmission => isExecutingSuper && superVisual != null;
        internal bool LocksHorizontalMovement => isExecutingSuper && executingSuper == SuperType.SuperI_EnergyBeam;

        internal void Init(ModEntry m, HeroController h)
        {
            CancelSuper();
            mod = m;
            hero = h;
            mod.Meter.Bind(h.playerData);
        }

        public void CycleSuper()
        {
            currentSuper = (SuperType)(((int)currentSuper + 1) % 3);
            CupheadAudioSystem.Play("sfx_player_weapon_swap");
            if (mod != null && mod.UI != null)
            {
                mod.UI.ShowNotification("SUPER: " + GetDisplayName().ToUpperInvariant());
            }
            if (mod != null && mod.EnableDiagnostics.Value) mod.LogSuper("CYCLED_SUPER: " + currentSuper);
        }

        internal void SelectSuper(SuperType selection) => currentSuper = selection;

        public string GetDisplayName()
        {
            switch (currentSuper)
            {
                case SuperType.SuperI_EnergyBeam: return "Super I: Energy Beam";
                case SuperType.SuperII_Invincibility: return "Super II: Invincibility";
                case SuperType.SuperIII_GiantGhost: return "Super III: Giant Ghost";
                default: return currentSuper.ToString();
            }
        }

        public void AddMeter(float amount)
        {
            if (isExecutingSuper) return;
            mod?.Meter.Add(amount);
        }

        public bool CanUseEX()
        {
            return ModEntry.Applies(hero) && !isExecutingSuper && mod.Parry?.IsFrozen != true &&
                   Meter >= SuperMeter.CardCost;
        }

        public bool ConsumeEXCard() => CanUseEX() && mod.Meter.Spend(SuperMeter.CardCost);

        public bool CanUseSuper()
        {
            return ModEntry.Applies(hero) && !isExecutingSuper && mod.Parry?.IsFrozen != true &&
                   Meter >= SuperMeter.Capacity;
        }

        public bool TriggerSuper()
        {
            if (!CanUseSuper() || !ModEntry.Applies(hero) || !HasLiveHero() ||
                mod.Inputs == null || !mod.Inputs.IsInputAllowed() || hero.cState.casting ||
                hero.cState.focusing || hero.cState.superDashing) return false;

            if (!mod.Meter.Spend(SuperMeter.Capacity)) return false;
            mod.Parry?.InterruptByAction();
            executingSuper = currentSuper;
            isExecutingSuper = true;
            superVisual = mod.Visual;
            elapsed = 0f;
            pulses = 0;
            try
            {
                switch (executingSuper)
                {
                    case SuperType.SuperI_EnergyBeam:
                        beamDirection = hero.cState.facingRight ? Vector2.right : Vector2.left;
                        CupheadAudioSystem.PlaySuper(0, "sfx_player_super_beam_start_01");
                        superVisual?.PlayCustomState("super_beam", false);
                        break;
                    case SuperType.SuperII_Invincibility:
                        CupheadAudioSystem.PlaySuper(0, "sfx_player_super_invincibility");
                        if (mod.Animations.HasClip("super_invincible"))
                            superVisual?.PlayCustomState("super_invincible", false);
                        break;
                    case SuperType.SuperIII_GiantGhost:
                        CupheadAudioSystem.PlaySuper(0, "sfx_player_super_ghost_base");
                        ghostPosition = mod.Visual != null ? mod.Visual.VisualFeet : mod.Host.Feet;
                        if (mod.Animations.HasClip("super_ghost_intro"))
                            superVisual?.PlayCustomState("super_ghost_intro", false);
                        else superVisual = null;
                        mod.Effects.BeginGhost(ghostPosition, PresentationScale, hero.cState.facingRight);
                        break;
                }
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveSuper("start", executingSuper, "");
#endif
                return true;
            }
            catch (Exception error)
            {
                CancelSuper("exception");
                mod.Fail(error);
                return false;
            }
        }

        private float PresentationScale => mod.Visual?.PixelScale ?? mod.VisualScale;

        private bool HasLiveHero()
        {
            var s = hero != null ? hero.cState : null;
            return s != null && !s.dead && !s.hazardDeath && !s.hazardRespawning && !s.transitioning;
        }

        private string CancellationReason()
        {
            var state = hero != null ? hero.cState : null;
            if (state == null) return "hero unavailable";
            if (state.dead || state.hazardDeath || state.hazardRespawning) return "death";
            if (state.transitioning) return "transition";
            return "hero unavailable";
        }

        private void Update()
        {
            if (isExecutingSuper && (!ModEntry.Applies(hero) || !HasLiveHero()))
                CancelSuper(CancellationReason());
        }

        private void FixedUpdate()
        {
            if (!isExecutingSuper) return;
            if (!ModEntry.Applies(hero) || !HasLiveHero())
            {
                CancelSuper(CancellationReason());
                return;
            }
            if (GameManager.instance == null || GameManager.instance.isPaused) return;

            try
            {
                switch (executingSuper)
                {
                    case SuperType.SuperI_EnergyBeam:
                        float beamScale = PresentationScale;
                        float beamAge = elapsed - BeamIntroSeconds;
                        Vector2 feet = mod.Visual != null ? mod.Visual.VisualFeet : mod.Host.Feet;
                        Vector2 origin = feet + new Vector2(beamDirection.x * 46f, 76f) * beamScale;
                        mod.Effects.UpdateBeam(origin, beamDirection.x, beamAge, beamScale);
                        if (beamAge < 0f) break;
                        if (pulses == 0)
                        {
                            CupheadAudioSystem.PlaySuper(1, "sfx_player_super_beam_firing_loop", true);
                            CupheadAudioSystem.TryPlayVariation("sfx_player_superbeam_milk_explosion");
                            if (mod.Animations.HasClip("super_beam_loop"))
                                superVisual?.PlayCustomState("super_beam_loop", true);
                        }
                        while (BallisticRules.SuperPulseDue(isExecutingSuper, pulses, BallisticRules.BeamPulseCount, beamAge, BallisticRules.BeamInterval))
                        {
                            int amount = BallisticRules.BeamPulseDamage(pulses++);
                            FireBeamTick(hero, origin, beamDirection, mod.SuperContact, pulseHits, this, amount, beamScale);
                        }
                        if (isExecutingSuper && beamAge >= BallisticRules.BeamDuration)
                        {
                            CancelSuper("completed");
                            CupheadAudioSystem.TryPlayVariation("sfx_player_super_beam_end_ground");
                            mod.Effects.FinishBeam(origin, beamDirection.x, beamScale);
                        }
                        break;
                    case SuperType.SuperII_Invincibility:
                        if (elapsed >= BallisticRules.InvincibilityDuration) CancelSuper("completed");
                        else if (elapsed >= BallisticRules.InvincibilityFxDuration && superVisual != null)
                        {
                            if (superVisual.HasCustomState) superVisual.RestoreDefaultState();
                            superVisual = null;
                        }
                        break;
                    case SuperType.SuperIII_GiantGhost:
                        float spinAge = elapsed - GhostIntroSeconds;
                        if (spinAge < 0f)
                        {
                            mod.Effects.UpdateGhost(ghostPosition, spinAge, 0f);
                            break;
                        }
                        if (pulses == 0)
                        {
                            CupheadAudioSystem.PlaySuper(1, "sfx_player_super_ghost_voice_01");
                            if (superVisual?.HasCustomState == true) superVisual.RestoreDefaultState();
                            superVisual = null;
                        }
                        AdvanceGhost(Time.fixedDeltaTime, spinAge);
                        while (BallisticRules.SuperPulseDue(isExecutingSuper, pulses, 16, spinAge, BallisticRules.GhostInterval))
                        {
                            int amount = BallisticRules.GhostPulseDamage(pulses++);
                            FireGhostTick(hero, ghostPosition, mod.SuperContact, pulseHits, this, amount, PresentationScale);
                        }
                        if (isExecutingSuper && spinAge >= 3.5f)
                        {
                            CancelSuper("completed");
                            mod.Effects.FinishGhost(ghostPosition);
                        }
                        break;
                }
                elapsed += Time.fixedDeltaTime;
            }
            catch (Exception error)
            {
                CancelSuper("exception");
                mod.Fail(error);
            }
        }

        private void AdvanceGhost(float step, float spinAge)
        {
            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(ghostPosition, BeamReach, GhostHits, CollisionMask)) == GhostHits.Length)
                Array.Resize(ref GhostHits, GhostHits.Length * 2);

            float nearest = BeamReach * BeamReach;
            Vector2 target = ghostPosition;
            for (int i = 0; i < count; i++)
            {
                var collider = GhostHits[i];
                if (CupheadCombatSystem.BelongsToHero(collider, hero) || !collider.isActiveAndEnabled) continue;
                var enemy = collider.GetComponentInParent<HealthManager>();
                if (enemy == null || enemy.isDead || enemy.IsInvincible) continue;
                Vector2 point = collider.ClosestPoint(ghostPosition);
                float distance = (point - ghostPosition).sqrMagnitude;
                if (distance >= nearest || !CupheadCombatSystem.HasLineOfSight(ghostPosition, point)) continue;
                target = point;
                nearest = distance;
            }

            if (target.x == ghostPosition.x && target.y == ghostPosition.y && hero != null)
            {
                Vector2 steer = new Vector2(hero.move_input, hero.vertical_input);
                if (steer.sqrMagnitude < 0.01f && hero.cState != null)
                {
                    steer = hero.cState.facingRight ? Vector2.right : Vector2.left;
                }
                target = ghostPosition + steer.normalized * BeamReach;
            }

            Vector2 next = Vector2.MoveTowards(ghostPosition, target, BallisticRules.GhostSpeed(spinAge, mod.MotionScale) * step);
            mod.Effects.UpdateGhost(next, spinAge, next.x - ghostPosition.x);
            ghostPosition = next;
        }

        internal static bool FireBeamTick(HeroController hero, Vector2 start, Vector2 direction,
                                          AttackContact contact, ImpactHistory impacts, CupheadSuperSystem execution,
                                          int amount = 14, float scale = ScaleSystem.BaseVisualScale)
        {
            float length = BeamLengthPixels * scale;
            var size = new Vector2(scale, BeamHeightPixels * scale);
            float angle = direction.x >= 0f ? 0f : 180f;
            Vector2 origin = start + direction * (.5f * scale);
            int count;
            while ((count = Physics2D.BoxCastNonAlloc(origin, size, angle, direction, BeamHits, length - scale, CollisionMask)) == BeamHits.Length)
                Array.Resize(ref BeamHits, BeamHits.Length * 2);
            CupheadCombatSystem.SortHits(BeamHits, count);
            bool hasCenterWall = CupheadCombatSystem.TryTerrainRay(start, direction, length, out var centerWall) &&
                CupheadCombatSystem.IsSolid(centerWall.collider);
            impacts.Clear();
            var damage = CupheadCombatSystem.CreateHit(hero, amount, AttackTypes.Spell, direction);

            for (int i = 0; i < count && (execution == null || execution.isExecutingSuper); i++)
            {
                var hit = BeamHits[i];
                var col = hit.collider;
                if (CupheadCombatSystem.BelongsToHero(col, hero)) continue;
                if (hasCenterWall && hit.distance > centerWall.distance) break;
                bool solid = CupheadCombatSystem.IsSolid(col);
                if (solid && hit.distance <= .005f && (!hasCenterWall || centerWall.collider != col) &&
                    Mathf.Abs(col.ClosestPoint(start).y - start.y) > .005f) continue;
                bool accepted = CupheadCombatSystem.HitTarget(hero, col, hit.point, contact, impacts, damage, false);
                if (accepted && execution != null && execution.isExecutingSuper)
                    execution.mod.Effects.BeamImpact(hit.point);
                if (solid)
                {
#if ATHENA_VERIFICATION
                    if (execution != null) AthenaProbe.ObserveSuper("terrain", execution.executingSuper, col.name);
#endif
                    return true;
                }
            }
            return hasCenterWall;
        }

        internal static void FireGhostTick(HeroController hero, Vector2 start,
                                           AttackContact contact, ImpactHistory impacts, CupheadSuperSystem execution,
                                           int amount = 6, float scale = ScaleSystem.BaseVisualScale)
        {
            Vector2 center = start + new Vector2(0f, 175f * scale);
            var size = new Vector2(200f, 300f) * scale;
            int count;
            while ((count = Physics2D.OverlapBoxNonAlloc(center, size, 0f, GhostHits, CollisionMask)) == GhostHits.Length)
                Array.Resize(ref GhostHits, GhostHits.Length * 2);
            impacts.Clear();
            var damage = CupheadCombatSystem.CreateHit(hero, amount, AttackTypes.Spell, Vector2.up);
            for (int i = 0; i < count && (execution == null || execution.isExecutingSuper); i++)
            {
                var col = GhostHits[i];
                if (CupheadCombatSystem.BelongsToHero(col, hero) || !col.isActiveAndEnabled ||
                    !CupheadCombatSystem.HasLineOfSight(center, col)) continue;
                CupheadCombatSystem.HitTarget(hero, col, col.ClosestPoint(center), contact, impacts, damage, false);
            }
        }

#if ATHENA_VERIFICATION
        internal void SetVerificationSuper(SuperType art, float meter)
        {
            currentSuper = art;
            mod.Meter.Set(meter);
        }
#endif
        public void CancelSuper() { CancelSuper("cancelled"); }

        internal void CancelSuper(string reason)
        {
            if (!isExecutingSuper) return;
            isExecutingSuper = false;
            CupheadAudioSystem.StopSuper();
            mod?.Effects?.EndGhost();
            mod?.Effects?.EndBeam();
            if (superVisual?.HasCustomState == true) superVisual.RestoreDefaultState();
            superVisual = null;
            pulseHits.Clear();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveSuper("stop", executingSuper, reason,
                !IsInvincible && (mod?.Visual == null || !mod.Visual.HasCustomState) && CupheadAudioSystem.SuperAudioStopped);
#endif
        }

        private void OnDisable() { CancelSuper("hero disabled"); }
        private void OnDestroy() { CancelSuper("hero destroyed"); }
    }

    [HarmonyPatch(typeof(HeroController), "TakeDamage", typeof(GameObject), typeof(GlobalEnums.CollisionSide), typeof(int), typeof(int))]
    internal static class CupheadProtectionScopePatch
    {
        private static void Prefix(HeroController __instance, int __3, out ProtectionScope.Lease __state)
        {
            bool eligible = CharmHealthRules.ProtectsContact(ModEntry.Applies(__instance),
                __3 != (int)GlobalEnums.HazardType.NON_HAZARD);
            __state = new ProtectionScope.Lease(eligible ? __instance : null, null, false);
        }

        private static void Finalizer(ProtectionScope.Lease __state) => __state.Dispose();
    }

    [HarmonyPatch(typeof(HeroController), "CanTakeDamage")]
    internal static class CupheadProtectionPatch
    {
        private static bool Prefix(HeroController __instance, ref bool __result)
        {
            if (!ModEntry.Applies(__instance) || !ProtectionScope.Matches(__instance, null)) return true;
            var mod = ModEntry.Instance;
            if (mod.Charms?.ProtectsDash(__instance) != true && mod.Super?.IsInvincible != true) return true;
            __result = false;
            return false;
        }
    }
}
