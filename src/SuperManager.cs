using System;
using System.Collections;
using UnityEngine;

namespace CupheadHallownest
{
    public sealed class SuperManager : MonoBehaviour
    {
        public enum SuperType { SuperI_EnergyBeam, SuperII_Invincibility, SuperIII_GiantGhost }

        private static RaycastHit2D[] BeamHits = new RaycastHit2D[16];
        private static Collider2D[] GhostHits = new Collider2D[16];

        private ModEntry mod;
        private HeroController hero;
        private float superMeter = 0f; // 0 to 100 (5 cards of 20 each)
        private SuperType currentSuper = SuperType.SuperI_EnergyBeam;
        private bool isExecutingSuper = false;
        private float invincibilityUntil = -1f;
        private bool superIIGrantedInvuln = false;

        public float Meter => superMeter;
        public int Cards => Mathf.FloorToInt(superMeter / 20f);
        public SuperType ActiveSuper => currentSuper;
        public bool IsInvincible => Time.time < invincibilityUntil;
        public bool IsExecuting => isExecutingSuper;

        internal void Init(ModEntry m, HeroController h)
        {
            mod = m;
            hero = h;
            superMeter = 40f; // Start with 2 cards for testing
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
            if (!CanUseSuper()) return false;
            superMeter = 0f;
            StartCoroutine(ExecuteSuperCoroutine());
            return true;
        }

        private IEnumerator ExecuteSuperCoroutine()
        {
            isExecutingSuper = true;

            try
            {
                if (currentSuper == SuperType.SuperI_EnergyBeam)
                {
                    // Super I: Energy Beam (1.2s, 12 continuous damage ticks)
                    AudioManager.Play("sfx_player_super_beam_start_01");
                    AudioManager.Play("sfx_player_super_beam_firing_loop");
                    if (mod.Visual != null) mod.Visual.PlayCustomState("super_beam", false);

                    float duration = 1.2f;
                    float elapsed = 0f;
                    float tickInterval = 0.10f; // 10 ticks per second
                    float nextTick = 0f;
                    Vector2 beamDir = hero.cState.facingRight ? Vector2.right : Vector2.left;

                    while (elapsed < duration)
                    {
                        if (hero == null || hero.cState == null || hero.cState.dead) break;

                        if (elapsed >= nextTick)
                        {
                            nextTick = elapsed + tickInterval;
                            FireBeamTick(beamDir);
                        }
                        elapsed += Time.deltaTime;
                        yield return null;
                    }
                    AudioManager.Play("sfx_player_superbeam_milk_explosion_01");
                }
                else if (currentSuper == SuperType.SuperII_Invincibility)
                {
                    // Super II: Golden Invincibility (4.8s)
                    superIIGrantedInvuln = true;
                    AudioManager.Play("sfx_player_super_invincibility");
                    invincibilityUntil = Time.time + 4.8f;
                    if (mod.Visual != null) mod.Visual.PlayCustomState("super_invincible", true);

                    float duration = 4.8f;
                    float elapsed = 0f;
                    while (elapsed < duration)
                    {
                        if (hero == null || hero.cState == null || hero.cState.dead) break;
                        hero.cState.invulnerable = true;
                        elapsed += Time.deltaTime;
                        yield return null;
                    }
                }
                else if (currentSuper == SuperType.SuperIII_GiantGhost)
                {
                    // Super III: Giant Ghost (3.5s)
                    AudioManager.Play("sfx_player_super_ghost_base");
                    AudioManager.Play("sfx_player_super_ghost_voice_01");
                    if (mod.Visual != null) mod.Visual.PlayCustomState("super_ghost", true);

                    float duration = 3.5f;
                    float elapsed = 0f;
                    while (elapsed < duration)
                    {
                        if (hero == null || hero.cState == null || hero.cState.dead) break;

                        // Non-allocating OverlapCircle with dynamic buffer expansion
                        int count = Physics2D.OverlapCircleNonAlloc(hero.transform.position, 3.2f, GhostHits);
                        if (count >= GhostHits.Length && GhostHits.Length < 64)
                        {
                            GhostHits = new Collider2D[GhostHits.Length * 2];
                            count = Physics2D.OverlapCircleNonAlloc(hero.transform.position, 3.2f, GhostHits);
                        }
                        for (int i = 0; i < count; i++)
                        {
                            var c = GhostHits[i];
                            if (c == null || c.transform.IsChildOf(hero.transform)) continue;

                            InteractionBridge.HitFromSuper(hero, c, 6, AttackTypes.Spell, Vector2.up);
                        }
                        elapsed += 0.25f;
                        yield return new WaitForSeconds(0.25f);
                    }
                }
            }
            finally
            {
                isExecutingSuper = false;
                invincibilityUntil = -1f;
                if (superIIGrantedInvuln && hero != null && hero.cState != null)
                {
                    superIIGrantedInvuln = false;
                    bool otherInvulnActive = hero.cState.hazardRespawning ||
                                             hero.cState.hazardDeath ||
                                             hero.cState.recoiling ||
                                             hero.cState.recoilFrozen ||
                                             hero.cState.transitioning ||
                                             (hero.playerData != null && hero.playerData.isInvincible);

                    if (!otherInvulnActive)
                    {
                        hero.cState.invulnerable = false;
                    }
                }
                if (mod.Visual != null)
                {
                    mod.Visual.RestoreDefaultState();
                }
            }
        }

        private void FireBeamTick(Vector2 dir)
        {
            Vector3 start = hero.transform.position + new Vector3(dir.x * 0.5f, 0.2f, 0f);
            int layerMask = ~LayerMask.GetMask("Hero", "Ignore Raycast");
            int count = Physics2D.RaycastNonAlloc(start, dir, BeamHits, 25f, layerMask);
            if (count >= BeamHits.Length && BeamHits.Length < 64)
            {
                BeamHits = new RaycastHit2D[BeamHits.Length * 2];
                count = Physics2D.RaycastNonAlloc(start, dir, BeamHits, 25f, layerMask);
            }

            for (int i = 0; i < count; i++)
            {
                var hit = BeamHits[i];
                var col = hit.collider;
                if (col == null || col.transform.IsChildOf(hero.transform)) continue;

                InteractionBridge.HitFromSuper(hero, col, 14, AttackTypes.Spell, dir);
            }
        }

        public void CancelSuper()
        {
            StopAllCoroutines();
            isExecutingSuper = false;
            invincibilityUntil = -1f;
            if (superIIGrantedInvuln && hero != null && hero.cState != null)
            {
                superIIGrantedInvuln = false;
                if (!hero.cState.hazardRespawning && !hero.cState.recoiling && !hero.cState.recoilFrozen && !hero.cState.transitioning)
                {
                    hero.cState.invulnerable = false;
                }
            }
            if (mod != null && mod.Visual != null) mod.Visual.RestoreDefaultState();
        }
    }
}