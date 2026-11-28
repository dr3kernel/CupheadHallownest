using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    internal enum ParryEffectKind { None, Spark, Aura, Preview }

    internal sealed class CupheadEffectsSystem : System.IDisposable
    {
        private readonly OriginalAtlas atlas;
        private readonly VisualFXPool pool;
        private readonly Sprite[] slap, axe, auraA, auraB, jumpDust, dashDust, ghost;
        private readonly SpriteRenderer ghostRenderer;
        private float ghostPixelScale;

        internal CupheadEffectsSystem(OriginalAtlas atlas, VisualFXPool pool)
        {
            this.atlas = atlas;
            this.pool = pool;
            var missing = new List<string>();
            slap = atlas.ReadParryFrames(ParryArt.SlapPrefix, ParryArt.SlapFrames, missing);
            axe = atlas.ReadParryFrames(ParryArt.AxePrefix, ParryArt.AxeFrames, missing);
            auraA = atlas.ReadParryFrames(ParryArt.AuraA, ParryArt.AuraFrames, missing);
            auraB = atlas.ReadParryFrames(ParryArt.AuraB, ParryArt.AuraFrames, missing);
            MissingParryAssets = string.Join(", ", missing);
            jumpDust = atlas.TrySequence("player_jump_dust");
            dashDust = atlas.TrySequence("player_dash_dust");
            // Slow lariat track of anim_super_ghost_spin_slow (333).
            ghost = atlas.ReadParryFrames("player_ch_superII_ghost_lariat_", 16, missing);
            if (ghost == null) return;

            var go = new GameObject("CH_OriginGhost");
            Object.DontDestroyOnLoad(go);
            ghostRenderer = go.AddComponent<SpriteRenderer>();
            ghostRenderer.sortingLayerName = "Actors";
            ghostRenderer.sortingOrder = 8;
            go.SetActive(false);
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

        internal void ParryAura(CupheadAnimationSystem visual, ParryAuraVariant variant)
        {
            if (visual == null || !visual.HasRenderer) return;
            pool.DespawnParry(auraOnly: true);
            if (!ParryArt.CanComposeAura(variant, auraA?.Length ?? 0, auraB?.Length ?? 0, pool.AvailableCount)) return;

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

        internal void BeginGhost(Vector2 point, float pixelScale)
        {
            if (ghostRenderer == null) return;
            ghostPixelScale = pixelScale;
            UpdateGhost(point, 0f, 0f);
            ghostRenderer.gameObject.SetActive(true);
        }

        internal void UpdateGhost(Vector2 point, float age, float horizontal)
        {
            if (ghostRenderer == null) return;
            ghostRenderer.transform.position = new Vector3(point.x, point.y, 0f);
            var frame = ghost[(int)(age * 24f) % ghost.Length];
            if (ghostRenderer.sprite != frame)
            {
                ghostRenderer.sprite = frame;
                ghostRenderer.transform.localScale = Vector3.one *
                    ScaleSystem.SpriteScale(ghostPixelScale, frame.pixelsPerUnit, 1f);
            }
            if (horizontal != 0f) ghostRenderer.flipX = horizontal < 0f;
        }

        internal void EndGhost()
        {
            if (ghostRenderer == null) return;
            ghostRenderer.gameObject.SetActive(false);
            ghostRenderer.sprite = null;
            ghostRenderer.flipX = false;
        }

        public void Dispose()
        {
            if (ghostRenderer != null) Object.Destroy(ghostRenderer.gameObject);
        }

        internal void Spawn(Vector3 point, Sprite[] frames, float angle, float extent, bool impact, bool unscaled = false, string origin = "projectile")
        {
            if (frames == null || frames.Length == 0) return;
            pool.Spawn(point, frames, angle, atlas.ScaleSequence(frames, extent), extent, impact, unscaled, origin);
        }
    }
}
