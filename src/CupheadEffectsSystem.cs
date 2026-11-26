using UnityEngine;

namespace CupheadHallownest
{
    internal sealed class CupheadEffectsSystem : System.IDisposable
    {
        private readonly OriginalAtlas atlas;
        private readonly VisualFXPool pool;
        private readonly Sprite[] slap, axe, jumpDust, dashDust, ghost;
        private readonly SpriteRenderer ghostRenderer;

        internal CupheadEffectsSystem(OriginalAtlas atlas, VisualFXPool pool)
        {
            this.atlas = atlas;
            this.pool = pool;
            slap = atlas.TrySequence("player_parry_slap_spark") ?? atlas.TrySequence("cuphead_slap_spark");
            axe = atlas.TrySequence("player_parry_axe_spark") ?? atlas.TrySequence("ch_charm_parry_attack_spark")
                ?? atlas.TrySequence("mm_charm_parry_attack_spark");
            jumpDust = atlas.TrySequence("player_jump_dust");
            dashDust = atlas.TrySequence("player_dash_dust");
            ghost = atlas.TrySequence("ch_superIII") ?? atlas.TrySequence("cuphead_ghost");
            if (ghost == null) return;

            var go = new GameObject("CH_OriginGhost");
            Object.DontDestroyOnLoad(go);
            ghostRenderer = go.AddComponent<SpriteRenderer>();
            ghostRenderer.sortingLayerName = "Actors";
            ghostRenderer.sortingOrder = 8;
            go.transform.localScale = Vector3.one * atlas.ScaleSequence(ghost, 1.5f);
            go.SetActive(false);
        }

        internal string MissingParryAssets =>
            (slap == null ? "slap " : "") + (axe == null ? "axe" : "");

        internal void Parry(Vector3 point, bool whetstone)
        {
            Spawn(point, whetstone ? axe ?? slap : slap, 0f, ScaleSystem.ImpactSparkWorldSize, true, true, "parry");
        }

        internal void GroundJump(Vector3 point)
        {
            Spawn(point, jumpDust, 0f, ScaleSystem.MuzzleFlashWorldSize, false, false, "jump");
        }

        internal void GroundDash(Vector3 point)
        {
            Spawn(point, dashDust, 0f, ScaleSystem.MuzzleFlashWorldSize, false, false, "dash");
        }

        internal void BeginGhost(Vector2 point)
        {
            if (ghostRenderer == null) return;
            UpdateGhost(point, 0f, 0f);
            ghostRenderer.gameObject.SetActive(true);
        }

        internal void UpdateGhost(Vector2 point, float age, float horizontal)
        {
            if (ghostRenderer == null) return;
            ghostRenderer.transform.position = new Vector3(point.x, point.y, 0f);
            ghostRenderer.sprite = ghost[(int)(age * 24f) % ghost.Length];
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
