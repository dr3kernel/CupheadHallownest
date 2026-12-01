using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    internal enum ParryEffectKind { None, Spark, Aura, Preview, Healing }

    internal sealed class CupheadEffectsSystem : System.IDisposable
    {
        private readonly OriginalAtlas atlas;
        private readonly VisualFXPool pool;
        private readonly Sprite[] slap, axe, auraA, auraB, jumpDust, dashDust;
        private readonly Sprite[] ghost, ghostFast, ghostIntro, ghostFx, ghostEnd, ghostLightning;
        private readonly Sprite[] beamIntro, beam, beamEnd, beamImpact, healerSpark, healerParticle;
        private readonly SpriteRenderer ghostRenderer, ghostLayer, beamRenderer;
        private float ghostPixelScale;
        private bool ghostLeft;

        internal CupheadEffectsSystem(OriginalAtlas atlas, VisualFXPool pool)
        {
            this.atlas = atlas;
            this.pool = pool;
            var missing = new List<string>();
            slap = atlas.ReadParryFrames(ParryArt.SlapPrefix, ParryArt.SlapFrames, missing);
            axe = atlas.ReadParryFrames(ParryArt.AxePrefix, ParryArt.AxeFrames, missing);
            auraA = atlas.ReadParryFrames(ParryArt.AuraA, ParryArt.AuraFrames, missing);
            auraB = atlas.ReadParryFrames(ParryArt.AuraB, ParryArt.AuraFrames, missing);
            healerSpark = atlas.ReadParryFrames("healer_charm_spark_", 23, missing);
            healerParticle = atlas.ReadParryFrames("healer_charm_particle_", 6, missing);
            MissingParryAssets = string.Join(", ", missing);
            jumpDust = atlas.TrySequence("player_jump_dust");
            dashDust = atlas.TrySequence("player_dash_dust");
            // Slow lariat track of anim_super_ghost_spin_slow (333).
            ghost = atlas.ReadParryFrames("player_ch_superII_ghost_lariat_", 16, missing);
            ghostFast = atlas.TrySequence("player_ch_superII_ghost_lariat");
            ghostIntro = atlas.TrySequence("player_ch_superII_ghost_intro");
            ghostFx = atlas.TrySequence("superII_intro_fx");
            ghostEnd = atlas.TrySequence("superII_ghost_explode");
            ghostLightning = atlas.TrySequence("superII_pink_lightning");
            beamIntro = atlas.BeamFrames(1, 6);
            beam = atlas.BeamFrames(7, 8);
            beamEnd = atlas.BeamFrames(15, 6);
            beamImpact = atlas.TrySequence("cuphead_super_beam_fx_a");
            if (ghost != null || ghostIntro != null) ghostRenderer = CreateRenderer("CH_OriginGhost", 8);
            if (ghostFx != null) ghostLayer = CreateRenderer("CH_OriginGhostSummon", 7);
            if (beam != null) beamRenderer = CreateRenderer("CH_OriginBeam", 7);
        }

        private static SpriteRenderer CreateRenderer(string name, int order)
        {
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingLayerName = "Actors";
            renderer.sortingOrder = order;
            go.SetActive(false);
            return renderer;
        }

        internal string MissingParryAssets { get; }

        internal void ParrySpark(Vector3 targetOrigin, Vector3 contactPoint, bool whetstone, bool suppressSlap)
        {
            Sprite[] frames = whetstone ? axe : suppressSlap ? null : slap;
            if (frames == null) return;
            float size = ScaleSystem.ImpactSparkWorldSize;
            pool.Spawn(whetstone ? contactPoint : targetOrigin, frames, 0f, atlas.ScaleSequence(frames, size),
                size, true, true, whetstone ? "parry-axe" : "parry-slap", ParryEffectKind.Spark);
        }

        private int auraSkipLogsRemaining = 16;

        internal void ParryAura(CupheadAnimationSystem visual, ParryAuraVariant variant)
        {
            if (visual == null || !visual.HasRenderer) return;
            pool.DespawnParry(auraOnly: true);
            if (!ParryArt.CanComposeAura(variant, auraA?.Length ?? 0, auraB?.Length ?? 0, pool.AvailableCount))
            {
                if (variant != ParryAuraVariant.Disabled && auraSkipLogsRemaining > 0)
                {
                    auraSkipLogsRemaining--;
                    ModEntry.Instance?.ParryLog($"AURA_SKIPPED variant={variant} a={auraA?.Length ?? 0} b={auraB?.Length ?? 0} avail={pool.AvailableCount}");
                }
                return;
            }

            // Unity's Time.time is constant across these activations in the same host frame.
            if (!SpawnAuraLayer(visual, auraA, 1, "parry-aura-a") ||
                !SpawnAuraLayer(visual, auraB, 2, "parry-aura-b"))
                pool.DespawnParry(auraOnly: true);
        }

        internal void PreviewParryTarget(Vector2 point, CupheadAnimationSystem visual)
        {
            if (visual == null || auraA == null) return;
            float scale = visual.PixelScale * auraA[0].pixelsPerUnit;
            pool.Spawn(point, auraA, 0f, scale, atlas.SequenceExtent(auraA) * scale,
                false, false, "parry-target", ParryEffectKind.Preview);
        }

        private bool SpawnAuraLayer(CupheadAnimationSystem visual, Sprite[] frames, int order, string origin)
        {
            float scale = visual.PixelScale * frames[0].pixelsPerUnit;
            return pool.Spawn(visual.ParryVisualCenter, frames, 0f, scale, atlas.SequenceExtent(frames) * scale,
                false, false, origin, ParryEffectKind.Aura, visual, order);
        }

        internal void CancelParryEffects(bool auraOnly = false) => pool.DespawnParry(auraOnly);

        internal void GroundJump(Vector3 point)
        {
            Spawn(point, jumpDust, 0f, ScaleSystem.MuzzleFlashWorldSize, false, false, "jump");
        }

        internal void GroundDash(Vector3 point)
        {
            Spawn(point, dashDust, 0f, ScaleSystem.MuzzleFlashWorldSize, false, false, "dash");
        }

        internal void BeginGhost(Vector2 point, float pixelScale, bool facingRight)
        {
            ghostPixelScale = pixelScale;
            ghostLeft = !facingRight;
            UpdateGhost(point, -CupheadSuperSystem.GhostIntroSeconds, 0f);
        }

        internal void UpdateGhost(Vector2 point, float age, float horizontal)
        {
            if (horizontal != 0f) ghostLeft = horizontal < 0f;
            if (age < 0f)
            {
                int part = (int)((age + CupheadSuperSystem.GhostIntroSeconds) * 24f);
                SetLayer(ghostRenderer, ghostIntro != null ? ghostIntro[Mathf.Clamp(part, 0, ghostIntro.Length - 1)] : null,
                    point, ghostPixelScale, ghostLeft);
                int accent = ghostFx != null ? ghostFx.Length + (int)(age * 24f) - 1 : -1;
                SetLayer(ghostLayer, accent >= 0 ? ghostFx[accent] : null, point, ghostPixelScale, ghostLeft);
                return;
            }
            EndLayer(ghostLayer);
            Sprite frame = null;
            if (age >= CupheadSuperSystem.GhostFastSpinSeconds && ghostFast?.Length == 24)
                frame = ghostFast[16 + (int)((age - CupheadSuperSystem.GhostFastSpinSeconds) * 24f) % 8];
            else if (ghost != null) frame = ghost[(int)(age * 24f) % ghost.Length];
            SetLayer(ghostRenderer, frame, point, ghostPixelScale, ghostLeft);
        }

        internal void EndGhost()
        {
            EndLayer(ghostRenderer);
            EndLayer(ghostLayer);
        }

        internal void FinishGhost(Vector2 point)
        {
            SpawnOriginal(point, ghostEnd, ghostPixelScale, "ghost-release");
            SpawnOriginal(point, ghostLightning, ghostPixelScale, "ghost-lightning");
        }

        internal void UpdateBeam(Vector2 point, float direction, float age, float scale)
        {
            if (beam == null) return;
            if (age < 0f)
            {
                int frame = beamIntro == null ? -1 : (int)((age + beamIntro.Length / 24f) * 24f);
                bool active = beamIntro != null && age >= -beamIntro.Length / 24f;
                SetLayer(beamRenderer, active ? beamIntro[Mathf.Clamp(frame, 0, beamIntro.Length - 1)] : null,
                    point, scale, direction < 0f);
                return;
            }
            SetLayer(beamRenderer, beam[(int)(age * 24f) % beam.Length], point, scale, direction < 0f);
        }

        internal void EndBeam() => EndLayer(beamRenderer);

        internal void FinishBeam(Vector2 point, float direction, float scale) =>
            SpawnOriginal(point, beamEnd, scale, "beam-end", angle: direction < 0f ? 180f : 0f);

        internal void BeamImpact(Vector2 point) =>
            Spawn(point, beamImpact, 0f, ScaleSystem.ImpactSparkWorldSize, true, origin: "beam-impact");

        private static readonly Vector2[] HealerDirections =
        {
            new Vector2(-.26f, -.93f), new Vector2(.77f, -.28f), new Vector2(.65f, .74f),
            new Vector2(-.4f, .93f), new Vector2(-1f, .07f)
        };

        internal void HeartRing(Vector3 point, float scale)
        {
            SpawnOriginal(point, healerSpark, scale, "heart-ring", parry: ParryEffectKind.Healing);
            foreach (var direction in HealerDirections)
            {
                Vector2 drift = direction * (400f * scale);
                SpawnOriginal(point + (Vector3)(drift * .04f), healerParticle, scale, "heart-ring-particle",
                    parry: ParryEffectKind.Healing, frameRate: 15f, drift: drift);
            }
        }

        private void SpawnOriginal(Vector3 point, Sprite[] frames, float pixelScale, string origin, float angle = 0f,
                                   ParryEffectKind parry = ParryEffectKind.None, float frameRate = 24f, Vector2 drift = default)
        {
            if (frames == null) return;
            float scale = pixelScale * frames[0].pixelsPerUnit;
            pool.Spawn(point, frames, angle, scale, atlas.SequenceExtent(frames) * scale,
                false, false, origin, parry, frameRate: frameRate, drift: drift);
        }

        private static void SetLayer(SpriteRenderer renderer, Sprite frame, Vector2 point, float scale, bool flip)
        {
            if (renderer == null) return;
            if (frame == null) { EndLayer(renderer); return; }
            renderer.transform.position = point;
            renderer.flipX = flip;
            if (renderer.sprite != frame || !renderer.gameObject.activeSelf)
            {
                renderer.sprite = frame;
                renderer.transform.localScale = Vector3.one * (scale * frame.pixelsPerUnit);
                renderer.gameObject.SetActive(true);
            }
        }

        private static void EndLayer(SpriteRenderer renderer)
        {
            if (renderer == null) return;
            renderer.gameObject.SetActive(false);
            renderer.sprite = null;
        }

        public void Dispose()
        {
            if (ghostRenderer != null) Object.Destroy(ghostRenderer.gameObject);
            if (ghostLayer != null) Object.Destroy(ghostLayer.gameObject);
            if (beamRenderer != null) Object.Destroy(beamRenderer.gameObject);
        }

        internal void Spawn(Vector3 point, Sprite[] frames, float angle, float extent, bool impact, bool unscaled = false,
                            string origin = "projectile", float frameRate = 24f)
        {
            if (frames == null || frames.Length == 0) return;
            pool.Spawn(point, frames, angle, atlas.ScaleSequence(frames, extent), extent, impact, unscaled, origin, frameRate: frameRate);
        }
    }
}
