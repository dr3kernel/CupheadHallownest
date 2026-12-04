using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CupheadHallownest
{
    internal sealed class AnimationBank
    {
        internal sealed class Clip
        {
            internal readonly Sprite[] Frames;
            internal readonly float[] Times;
            internal readonly float Duration;
            internal readonly bool Loop;

            internal Clip(Sprite[] frames, float[] times, float duration, bool loop)
            {
                Frames = frames;
                Times = times;
                Duration = duration;
                Loop = loop;
            }

            internal int SampleIndex(float t)
            {
                if (Frames.Length == 1) return 0;
                int i = Array.BinarySearch(Times, t);
                return Mathf.Clamp(i < 0 ? ~i - 1 : i, 0, Frames.Length - 1);
            }

            internal Sprite Sample(float t) => Frames[SampleIndex(t)];
        }

        private readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>(StringComparer.Ordinal);
        internal int Count => clips.Count;
        internal Sprite[] PinkParryFrames { get; private set; }
        internal string ParrySpriteDiagnostic { get; private set; }
        internal bool HasWhetstonePose => clips.ContainsKey("parry_axe");

        internal AnimationBank(OriginalAtlas atlas)
        {
            // IDLE (24 FPS, authentic Studio MDHR 11-keyframe, 12-frame duration cycle: 0.5s loop)
            Add(atlas, "idle", 0.5000f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f, 0.4583f },
                new string[] { "cuphead_idle_0001", "cuphead_idle_0002", "cuphead_idle_0003", "cuphead_idle_0004", "cuphead_idle_0005", "cuphead_idle_0005", "cuphead_idle_0004", "cuphead_idle_0003", "cuphead_idle_0002", "cuphead_idle_0001", "cuphead_idle_0001" });

            // RUN (24 FPS, authentic 16-frame cycle)
            Add(atlas, "run", 0.6667f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f, 0.4583f, 0.5f, 0.5417f, 0.5833f, 0.625f },
                new string[] { "cuphead_run_0014", "cuphead_run_0015", "cuphead_run_0016", "cuphead_run_0001", "cuphead_run_0002", "cuphead_run_0003", "cuphead_run_0004", "cuphead_run_0005", "cuphead_run_0006", "cuphead_run_0007", "cuphead_run_0008", "cuphead_run_0009", "cuphead_run_0010", "cuphead_run_0011", "cuphead_run_0012", "cuphead_run_0013" });

            // RUN SHOOT FORWARD
            Add(atlas, "run_shoot_forward", 0.6667f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f, 0.4583f, 0.5f, 0.5417f, 0.5833f, 0.625f },
                new string[] { "cuphead_run_shoot_0014", "cuphead_run_shoot_0015", "cuphead_run_shoot_0016", "cuphead_run_shoot_0001", "cuphead_run_shoot_0002", "cuphead_run_shoot_0003", "cuphead_run_shoot_0004", "cuphead_run_shoot_0005", "cuphead_run_shoot_0006", "cuphead_run_shoot_0007", "cuphead_run_shoot_0008", "cuphead_run_shoot_0009", "cuphead_run_shoot_0010", "cuphead_run_shoot_0011", "cuphead_run_shoot_0012", "cuphead_run_shoot_0013" });

            // RUN SHOOT DIAGONAL UP
            Add(atlas, "run_shoot_diagonal_up", 0.6667f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f, 0.4583f, 0.5f, 0.5417f, 0.5833f, 0.625f },
                new string[] { "cuphead_run_shoot_diagonal_up_0014", "cuphead_run_shoot_diagonal_up_0015", "cuphead_run_shoot_diagonal_up_0016", "cuphead_run_shoot_diagonal_up_0001", "cuphead_run_shoot_diagonal_up_0002", "cuphead_run_shoot_diagonal_up_0003", "cuphead_run_shoot_diagonal_up_0004", "cuphead_run_shoot_diagonal_up_0005", "cuphead_run_shoot_diagonal_up_0006", "cuphead_run_shoot_diagonal_up_0007", "cuphead_run_shoot_diagonal_up_0008", "cuphead_run_shoot_diagonal_up_0009", "cuphead_run_shoot_diagonal_up_0010", "cuphead_run_shoot_diagonal_up_0011", "cuphead_run_shoot_diagonal_up_0012", "cuphead_run_shoot_diagonal_up_0013" });

            // JUMP (30 FPS, 8 frames sphere ball)
            Add(atlas, "jump", 0.2667f, true,
                new float[] { 0.0f, 0.0333f, 0.0667f, 0.1f, 0.1333f, 0.1667f, 0.2f, 0.2333f },
                new string[] { "cuphead_jump_0001", "cuphead_jump_0002", "cuphead_jump_0003", "cuphead_jump_0004", "cuphead_jump_0005", "cuphead_jump_0006", "cuphead_jump_0007", "cuphead_jump_0008" });

            // JUMP DESCEND / FALL (30 FPS)
            Add(atlas, "jump_descend", 0.2667f, true,
                new float[] { 0.0f, 0.0333f, 0.0667f, 0.1f, 0.1333f, 0.1667f, 0.2f, 0.2333f },
                new string[] { "cuphead_jump_0005", "cuphead_jump_0006", "cuphead_jump_0007", "cuphead_jump_0008", "cuphead_jump_0001", "cuphead_jump_0002", "cuphead_jump_0003", "cuphead_jump_0004" });

            // DUCK
            Add(atlas, "duck_idle", 0.5f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f },
                new string[] { "cuphead_duck_idle_0001", "cuphead_duck_idle_0002", "cuphead_duck_idle_0003", "cuphead_duck_idle_0004", "cuphead_duck_idle_0005", "cuphead_duck_idle_0005", "cuphead_duck_idle_0004", "cuphead_duck_idle_0003", "cuphead_duck_idle_0002", "cuphead_duck_idle_0001", "cuphead_duck_idle_0001" });

            Add(atlas, "duck_transition_in", 0.2917f, false,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f },
                new string[] { "cuphead_duck_0001", "cuphead_duck_0002", "cuphead_duck_0004", "cuphead_duck_0005", "cuphead_duck_0006", "cuphead_duck_0007", "cuphead_duck_0008" });

            Add(atlas, "duck_transition_out", 0.0417f, false,
                new float[] { 0.0f },
                new string[] { "cuphead_duck_0001" });

            Add(atlas, "duck_shooting_hold", 0.125f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_duck_shoot_boil_0001", "cuphead_duck_shoot_boil_0002", "cuphead_duck_shoot_boil_0003" });

            Add(atlas, "duck_shooting_fire", 0.125f, false,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_duck_shoot_0001", "cuphead_duck_shoot_0003", "cuphead_duck_shoot_0002" });

            // Cuphead body tracks from ground clip 123 and air clip 121.
            var dashTimes = new[] { 0f, 1f / 24f, 2f / 24f, 3f / 24f, 4f / 24f, 5f / 24f };
            Add(atlas, "dash_ground", CupheadMotor.DashSeconds, false, dashTimes,
                new string[] { "cuphead_dash_0001", "cuphead_dash_0002", "cuphead_dash_0003", "cuphead_dash_0004", "cuphead_dash_0005", "cuphead_dash_0006" });

            Add(atlas, "dash_air", CupheadMotor.DashSeconds, false, dashTimes,
                new string[] { "cuphead_dash_air_0001", "cuphead_dash_air_0002", "cuphead_dash_air_0003", "cuphead_dash_air_0004", "cuphead_dash_air_0005", "cuphead_dash_air_0006" });

            // HIT / DAMAGE
            Add(atlas, "hit_ground", 0.4167f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f },
                new string[] { "cuphead_hit_0001", "cuphead_hit_0002", "cuphead_hit_0003", "cuphead_hit_0004", "cuphead_hit_0003", "cuphead_hit_0004", "cuphead_hit_0003", "cuphead_hit_0004", "cuphead_hit_0005", "cuphead_hit_0006" });

            Add(atlas, "hit_air", 0.4167f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f },
                new string[] { "cuphead_hit_air_0001", "cuphead_hit_air_0002", "cuphead_hit_air_0003", "cuphead_hit_air_0004", "cuphead_hit_air_0003", "cuphead_hit_air_0004", "cuphead_hit_air_0003", "cuphead_hit_air_0004", "cuphead_hit_air_0005", "cuphead_hit_air_0006" });

            // SHOOTING DIRECTIONAL
            Add(atlas, "shoot_forward_hold", 0.125f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_straight_boil_0001", "cuphead_shoot_straight_boil_0002", "cuphead_shoot_straight_boil_0003" });

            Add(atlas, "shoot_forward_fire", 0.125f, false,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_straight_0001", "cuphead_shoot_straight_0003", "cuphead_shoot_straight_0002" });

            Add(atlas, "shoot_up_hold", 0.125f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_up_boil_0001", "cuphead_shoot_up_boil_0002", "cuphead_shoot_up_boil_0003" });

            Add(atlas, "shoot_up_fire", 0.125f, false,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_up_0001", "cuphead_shoot_up_0002", "cuphead_shoot_up_0003" });

            Add(atlas, "shoot_down_hold", 0.125f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_down_boil_0001", "cuphead_shoot_down_boil_0002", "cuphead_shoot_down_boil_0003" });

            Add(atlas, "shoot_down_fire", 0.125f, false,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_down_0001", "cuphead_shoot_down_0002", "cuphead_shoot_down_0003" });

            Add(atlas, "shoot_diagonal_up_hold", 0.125f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_diagonal_up_boil_0001", "cuphead_shoot_diagonal_up_boil_0002", "cuphead_shoot_diagonal_up_boil_0003" });

            Add(atlas, "shoot_diagonal_up_fire", 0.125f, false,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_diagonal_up_0001", "cuphead_shoot_diagonal_up_0002", "cuphead_shoot_diagonal_up_0003" });

            Add(atlas, "shoot_diagonal_down_hold", 0.125f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_diagonal_down_boil_0001", "cuphead_shoot_diagonal_down_boil_0002", "cuphead_shoot_diagonal_down_boil_0003" });

            Add(atlas, "shoot_diagonal_down_fire", 0.125f, false,
                new float[] { 0.0f, 0.0417f, 0.0833f },
                new string[] { "cuphead_shoot_diagonal_down_0001", "cuphead_shoot_diagonal_down_0002", "cuphead_shoot_diagonal_down_0003" });

            // LOCKED AIM (when standing still aiming in 8 directions)
            Add(atlas, "locked_straight", 0.5f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f },
                new string[] { "cuphead_aim_straight_0001", "cuphead_aim_straight_0002", "cuphead_aim_straight_0003", "cuphead_aim_straight_0004", "cuphead_aim_straight_0005", "cuphead_aim_straight_0005", "cuphead_aim_straight_0004", "cuphead_aim_straight_0003", "cuphead_aim_straight_0002", "cuphead_aim_straight_0001", "cuphead_aim_straight_0001" });

            Add(atlas, "locked_forward", 0.5f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f },
                new string[] { "cuphead_aim_straight_0001", "cuphead_aim_straight_0002", "cuphead_aim_straight_0003", "cuphead_aim_straight_0004", "cuphead_aim_straight_0005", "cuphead_aim_straight_0005", "cuphead_aim_straight_0004", "cuphead_aim_straight_0003", "cuphead_aim_straight_0002", "cuphead_aim_straight_0001", "cuphead_aim_straight_0001" });

            Add(atlas, "locked_up", 0.5f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f },
                new string[] { "cuphead_aim_up_0001", "cuphead_aim_up_0002", "cuphead_aim_up_0003", "cuphead_aim_up_0004", "cuphead_aim_up_0005", "cuphead_aim_up_0005", "cuphead_aim_up_0004", "cuphead_aim_up_0003", "cuphead_aim_up_0002", "cuphead_aim_up_0001", "cuphead_aim_up_0001" });

            Add(atlas, "locked_down", 0.5f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f },
                new string[] { "cuphead_aim_down_0001", "cuphead_aim_down_0002", "cuphead_aim_down_0003", "cuphead_aim_down_0004", "cuphead_aim_down_0005", "cuphead_aim_down_0005", "cuphead_aim_down_0004", "cuphead_aim_down_0003", "cuphead_aim_down_0002", "cuphead_aim_down_0001", "cuphead_aim_down_0001" });

            Add(atlas, "locked_diagonal_up", 0.5f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f },
                new string[] { "cuphead_aim_diagonal_up_0001", "cuphead_aim_diagonal_up_0002", "cuphead_aim_diagonal_up_0003", "cuphead_aim_diagonal_up_0004", "cuphead_aim_diagonal_up_0005", "cuphead_aim_diagonal_up_0005", "cuphead_aim_diagonal_up_0004", "cuphead_aim_diagonal_up_0003", "cuphead_aim_diagonal_up_0002", "cuphead_aim_diagonal_up_0001", "cuphead_aim_diagonal_up_0001" });

            Add(atlas, "locked_diagonal_down", 0.5f, true,
                new float[] { 0.0f, 0.0417f, 0.0833f, 0.125f, 0.1667f, 0.2083f, 0.25f, 0.2917f, 0.3333f, 0.375f, 0.4167f },
                new string[] { "cuphead_aim_diagonal_down_0001", "cuphead_aim_diagonal_down_0002", "cuphead_aim_diagonal_down_0003", "cuphead_aim_diagonal_down_0004", "cuphead_aim_diagonal_down_0005", "cuphead_aim_diagonal_down_0005", "cuphead_aim_diagonal_down_0004", "cuphead_aim_diagonal_down_0003", "cuphead_aim_diagonal_down_0002", "cuphead_aim_diagonal_down_0001", "cuphead_aim_diagonal_down_0001" });

            AddParry(atlas);
            clips.Add("bench_sit", clips["duck_transition_in"]);
            clips.Add("bench_rest", clips["duck_idle"]);
            clips.Add("bench_recovery", clips["bench_sit"]);

            var beamBody = atlas.ReadParryFrames("cuphead_super_beam_", 23, new List<string>());
            if (beamBody != null)
            {
                var beamTimes = new float[beamBody.Length];
                for (int i = 0; i < beamTimes.Length; i++) beamTimes[i] = i / 24f;
                clips.Add("super_beam", new Clip(beamBody, beamTimes, CupheadSuperSystem.BeamIntroSeconds, false));
                clips.Add("super_beam_loop", new Clip(new[] { beamBody[20], beamBody[21], beamBody[22] },
                    new[] { 0f, 1f / 24f, 2f / 24f }, 3f / 24f, true));
            }

            // Cuphead track of anim_super_invincible_start (335), through EndPlayerAnimation at frame 32.
            var invincibleNames = new[] { "0001", "0002", "0003", "0004", "0005", "0006", "0007", "0008",
                "0009", "0010", "0011", "0012_flash", "0013", "0014_flash", "0015a", "0015b", "0015c",
                "0015d", "0015e", "0016", "0017", "0018" };
            var invincibleFrames = Array.ConvertAll(invincibleNames, name => atlas.TryExact("ch_superIII_" + name));
            if (Array.TrueForAll(invincibleFrames, sprite => sprite != null))
            {
                var times = new float[invincibleFrames.Length];
                for (int i = 0; i < times.Length; i++) times[i] = (i < 19 ? i : i + 10) / 24f;
                clips.Add("super_invincible", new Clip(invincibleFrames, times, 32f / 24f, false));
            }

            // Cuphead body track in anim_super_ghost_start (334). The final
            // exposure holds through the EndPlayerAnimation event.
            var ghostBody = atlas.TrySequence("player_ch_superII_bodyfloat");
            if (ghostBody != null)
            {
                var times = new float[ghostBody.Length];
                for (int i = 0; i < times.Length; i++) times[i] = i / 24f;
                clips.Add("super_ghost_intro", new Clip(ghostBody, times, CupheadSuperSystem.GhostIntroSeconds, false));
            }

            // The existing host hard-landing presentation shares the intro artwork.
            try
            {
                var introSeq = atlas.Sequence("cuphead_intro_a");
                var introTimes = new float[introSeq.Length];
                for (int i = 0; i < introTimes.Length; i++) introTimes[i] = i / 24f;
                clips.Add("intro", new Clip(introSeq, introTimes, introSeq.Length / 24f, false));
                clips.Add("hard_land", new Clip(introSeq, introTimes, introSeq.Length / 24f, false));
            }
            catch (Exception e) { Debug.LogWarning("[CupheadHallownest] CH_ANIM_OPTIONAL_FAILED intro/hard_land: " + e.Message); }

            // POWERUP / ABILITY ACQUIRED (24 FPS, 40 frames)
            try
            {
                var powerSeq = atlas.Sequence("player_ch_powerup");
                var powerTimes = new float[powerSeq.Length];
                for (int i = 0; i < powerTimes.Length; i++) powerTimes[i] = i / 24f;
                clips.Add("powerup", new Clip(powerSeq, powerTimes, powerSeq.Length / 24f, false));
            }
            catch (Exception e) { Debug.LogWarning("[CupheadHallownest] CH_ANIM_OPTIONAL_FAILED powerup: " + e.Message); }

            // sharedassets8.assets 56 and 51, in serialized playback order.
            var death = new[] { "cuphead_hit_air_0001", "cuphead_hit_air_0002", "cuphead_hit_air_0003",
                "cuphead_hit_air_0004", "cuphead_hit_air_0003", "cuphead_hit_air_0004", "cuphead_hit_air_0003",
                "cuphead_hit_air_0004", "cuphead_hit_air_0003", "cuphead_hit_air_0004", "cuphead_death_body_0001" };
            var body = Array.ConvertAll(death, atlas.TryExact);
            if (Array.TrueForAll(body, sprite => sprite != null))
                clips.Add("death_start", UniformClip(body, 24f, false));
            var ghost = atlas.ReadParryFrames("cuphead_ghost_", 24, new List<string>());
            if (ghost != null) clips.Add("death_ghost", UniformClip(ghost, 24f, true));
        }

        internal bool HasClip(string name) => clips.ContainsKey(name);

        private static Clip UniformClip(Sprite[] frames, float rate, bool loop)
        {
            var times = new float[frames.Length];
            for (int i = 0; i < times.Length; i++) times[i] = i / rate;
            return new Clip(frames, times, frames.Length / rate, loop);
        }

        private void AddParry(OriginalAtlas atlas)
        {
            var frames = new Sprite[ParryArt.PoseFrames];
            var pink = new Sprite[frames.Length];
            var times = new float[frames.Length];
            var issues = new List<string>();
            for (int index = 0; index < frames.Length; index++)
            {
                string baseName = ParryArt.FrameName(ParryArt.PosePrefix, index);
                string pinkName = ParryArt.FrameName(ParryArt.PinkPrefix, index);
                var normal = frames[index] = atlas.Exact(baseName);
                var variant = atlas.TryExact(pinkName);
                if (variant == null) issues.Add(pinkName + " missing");
                else if (CompatibleParrySprites(normal, variant))
                    pink[index] = variant;
                else issues.Add(pinkName + " incompatible rect, pivot or PPU");
                times[index] = ParryArt.ActionDuration(index);
            }
            clips.Add("parry", new Clip(frames, times, ParryArt.ActionDuration(frames.Length), false));
            var axeFrames = atlas.ReadParryFrames(ParryArt.WhetstonePosePrefix, ParryArt.PoseFrames, issues);
            if (axeFrames != null)
            {
                clips.Add("parry_axe", new Clip(axeFrames, times, ParryArt.ActionDuration(axeFrames.Length), false));
            }
            PinkParryFrames = pink;
            ParrySpriteDiagnostic = string.Join(", ", issues);
        }

        private static bool CompatibleParrySprites(Sprite normal, Sprite variant)
        {
#if CUPHEAD_STATIC && UNITY_WEBGL
            if (!normal.packed && !variant.packed && normal.rect.size == new Vector2(normal.texture.width, normal.texture.height) &&
                variant.rect.size == new Vector2(variant.texture.width, variant.texture.height))
                return ParryArt.CompatibleImportedPair(normal.rect.width, normal.rect.height, normal.pivot.x, normal.pivot.y,
                                                      normal.pixelsPerUnit, variant.rect.width, variant.rect.height,
                                                      variant.pivot.x, variant.pivot.y, variant.pixelsPerUnit);
#endif
            return ParryArt.CompatiblePair(normal.rect.width, normal.rect.height, normal.pivot.x, normal.pivot.y,
                                           normal.pixelsPerUnit, variant.rect.width, variant.rect.height,
                                           variant.pivot.x, variant.pivot.y, variant.pixelsPerUnit);
        }

        private void Add(OriginalAtlas atlas, string name, float duration, bool loop, float[] times, string[] names)
        {
            var frames = new Sprite[names.Length];
            for (int i = 0; i < names.Length; i++) frames[i] = atlas.Exact(names[i]);
            clips.Add(name, new Clip(frames, times, duration, loop));
        }

        internal Clip Get(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            return clips["idle"];
        }
    }
}
