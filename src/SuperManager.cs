using System;
using HarmonyLib;
using UnityEngine;

namespace CupheadHallownest
{
    public sealed class SuperManager : MonoBehaviour
    {
        public enum SuperType { SuperI_EnergyBeam, SuperII_Invincibility, SuperIII_GiantGhost }

        private static RaycastHit2D[] BeamHits = new RaycastHit2D[16];
        private static Collider2D[] GhostHits = new Collider2D[16];
        private static readonly int CollisionMask = ~LayerMask.GetMask("Hero", "Ignore Raycast", "Hero Attack");
        private readonly ImpactHistory pulseHits = new ImpactHistory(16);

        private ModEntry mod;
        private HeroController hero;
        private float superMeter = 0f; // 0 to 100 (5 cards of 20 each)
        private SuperType currentSuper = SuperType.SuperI_EnergyBeam;
        private bool isExecutingSuper;
        private SuperType executingSuper;
        private VisualBridge superVisual;
        private Vector2 beamDirection;
        private float elapsed;
        private int pulses;

        public float Meter => superMeter;
        public int Cards => Mathf.FloorToInt(superMeter / 20f);
        public SuperType ActiveSuper => currentSuper;
        public bool IsInvincible => isExecutingSuper && executingSuper == SuperType.SuperII_Invincibility &&
                                    ModEntry.Applies(hero) && HasLiveHero();
        public bool IsExecuting => isExecutingSuper;

        internal void Init(ModEntry m, HeroController h)
        {
            CancelSuper();
            mod = m;
            hero = h;
            superMeter = 40f;
        }

        public void CycleSuper()
        {
            currentSuper = (SuperType)(((int)currentSuper + 1) % 3);
            AudioManager.Play("sfx_player_weapon_swap");
            if (mod != null && mod.UI != null)
            {
                mod.UI.ShowNotification("SUPER: " + GetDisplayName().ToUpperInvariant());
            }
            if (mod != null && mod.EnableDiagnostics.Value) mod.LogSuper("CYCLED_SUPER: " + currentSuper);
        }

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
            superMeter = Mathf.Clamp(superMeter + amount, 0f, 100f);
        }

        public bool CanUseEX()
        {
            return !isExecutingSuper && superMeter >= 20f;
        }

        public bool ConsumeEXCard()
        {
            if (CanUseEX())
            {
                superMeter -= 20f;
                return true;
            }
            return false;
        }

        public bool CanUseSuper()
        {
            return !isExecutingSuper && superMeter >= 100f;
        }

        public bool TriggerSuper()
        {
            if (!CanUseSuper() || !ModEntry.Applies(hero) || !HasLiveHero() ||
                mod.Inputs == null || !mod.Inputs.IsInputAllowed() || hero.cState.casting ||
                hero.cState.focusing || hero.cState.superDashing) return false;

            superMeter = 0f;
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
                        AudioManager.PlaySuper(0, "sfx_player_super_beam_start_01");
                        AudioManager.PlaySuper(1, "sfx_player_super_beam_firing_loop", true);
                        superVisual?.PlayCustomState("super_beam", false);
                        break;
                    case SuperType.SuperII_Invincibility:
                        AudioManager.PlaySuper(0, "sfx_player_super_invincibility");
                        superVisual?.PlayCustomState("super_invincible", true);
                        break;
                    case SuperType.SuperIII_GiantGhost:
                        AudioManager.PlaySuper(0, "sfx_player_super_ghost_base");
                        AudioManager.PlaySuper(1, "sfx_player_super_ghost_voice_01");
                        superVisual?.PlayCustomState("super_ghost", true);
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
                        while (BallisticRules.SuperPulseDue(isExecutingSuper, pulses, BallisticRules.BeamPulseCount, elapsed, BallisticRules.BeamInterval))
                        {
                            int amount = BallisticRules.BeamPulseDamage(pulses++);
                            Vector2 origin = hero.transform.position + new Vector3(beamDirection.x * 0.5f, 0.2f, 0f);
                            FireBeamTick(hero, origin, beamDirection, mod.SuperContact, pulseHits, this, amount);
                        }
                        if (isExecutingSuper && elapsed >= BallisticRules.BeamDuration)
                        {
                            CancelSuper("completed");
                            AudioManager.Play("sfx_player_superbeam_milk_explosion_01");
                        }
                        break;
                    case SuperType.SuperII_Invincibility:
                        if (elapsed >= BallisticRules.InvincibilityDuration) CancelSuper("completed");
                        else if (elapsed >= BallisticRules.InvincibilityFxDuration && superVisual != null)
                        {
                            superVisual.RestoreDefaultState();
                            superVisual = null;
                        }
                        break;
                    case SuperType.SuperIII_GiantGhost:
                        while (BallisticRules.SuperPulseDue(isExecutingSuper, pulses, 16, elapsed, BallisticRules.GhostInterval))
                        {
                            int amount = BallisticRules.GhostPulseDamage(pulses++);
                            FireGhostTick(hero, hero.transform.position, mod.SuperContact, pulseHits, this, amount);
                        }
                        if (isExecutingSuper && elapsed >= 3.5f) CancelSuper("completed");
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

        internal static bool FireBeamTick(HeroController hero, Vector2 start, Vector2 direction,
                                          AttackContact contact, ImpactHistory impacts, SuperManager execution, int amount = 14)
        {
            int count;
            while ((count = Physics2D.RaycastNonAlloc(start, direction, BeamHits, 25f, CollisionMask)) == BeamHits.Length)
                Array.Resize(ref BeamHits, BeamHits.Length * 2);
            InteractionBridge.SortHits(BeamHits, count);
            impacts.Clear();
            var damage = InteractionBridge.CreateHit(hero, amount, AttackTypes.Spell, direction);

            for (int i = 0; i < count && (execution == null || execution.isExecutingSuper); i++)
            {
                var hit = BeamHits[i];
                var col = hit.collider;
                if (InteractionBridge.BelongsToHero(col, hero)) continue;
                InteractionBridge.HitTarget(hero, col, hit.point, contact, impacts, damage, false);
                if (InteractionBridge.IsSolid(col))
                {
#if ATHENA_VERIFICATION
                    if (execution != null) AthenaProbe.ObserveSuper("terrain", execution.executingSuper, col.name);
#endif
                    return true;
                }
            }
            return false;
        }

        internal static void FireGhostTick(HeroController hero, Vector2 start,
                                           AttackContact contact, ImpactHistory impacts, SuperManager execution, int amount = 6)
        {
            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(start, 3.2f, GhostHits, CollisionMask)) == GhostHits.Length)
                Array.Resize(ref GhostHits, GhostHits.Length * 2);
            impacts.Clear();
            var damage = InteractionBridge.CreateHit(hero, amount, AttackTypes.Spell, Vector2.up);
            for (int i = 0; i < count && (execution == null || execution.isExecutingSuper); i++)
            {
                var col = GhostHits[i];
                if (InteractionBridge.BelongsToHero(col, hero) || !col.isActiveAndEnabled ||
                    !InteractionBridge.HasLineOfSight(start, col)) continue;
                InteractionBridge.HitTarget(hero, col, col.ClosestPoint(start), contact, impacts, damage, false);
            }
        }

#if ATHENA_VERIFICATION
        internal void SetVerificationSuper(SuperType art, float meter)
        {
            currentSuper = art;
            superMeter = meter;
        }
#endif
        public void CancelSuper() { CancelSuper("cancelled"); }

        internal void CancelSuper(string reason)
        {
            if (!isExecutingSuper) return;
            isExecutingSuper = false;
            AudioManager.StopSuper();
            superVisual?.RestoreDefaultState();
            superVisual = null;
            pulseHits.Clear();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveSuper("stop", executingSuper, reason,
                !IsInvincible && (mod?.Visual == null || !mod.Visual.HasCustomState) && AudioManager.SuperAudioStopped);
#endif
        }

        private void OnDisable() { CancelSuper("hero disabled"); }
        private void OnDestroy() { CancelSuper("hero destroyed"); }
    }

    [HarmonyPatch(typeof(HeroController), "CanTakeDamage")]
    internal static class CupheadProtectionPatch
    {
        private static bool Prefix(HeroController __instance, ref bool __result)
        {
            if (!ModEntry.Applies(__instance)) return true;
            var mod = ModEntry.Instance;
            bool smokeBomb = mod.Charms != null && mod.Charms.HasSmokeBomb && __instance.cState != null &&
                             __instance.cState.dashing;
            if (!smokeBomb && (mod.Super == null || !mod.Super.IsInvincible)) return true;
            __result = false;
            return false;
        }
    }
}
