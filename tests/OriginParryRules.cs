using System;
using System.IO;
using System.Text.Json;
using CupheadHallownest;

static partial class AthenaRules
{
    static JsonDocument Reference(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name)));

    static void TestParryReference()
    {
        using var map = Reference("PARRY_SPRITE_MAPPING.json");
        var spritePairs = map.RootElement.GetProperty("cuphead_parry_mapping");
        int i = 0;
        foreach (var entry in spritePairs.EnumerateArray())
        {
            Require(entry.GetProperty("frame_index").GetInt32() == i + 1 &&
                    entry.GetProperty("base_sprite").GetString() == ParryArt.FrameName(ParryArt.PosePrefix, i) &&
                    entry.GetProperty("pink_sprite").GetString() == ParryArt.FrameName(ParryArt.PinkPrefix, i),
                    "documented normal/pink sprite pair " + (i + 1));
            i++;
        }
        Require(i == ParryArt.PoseFrames, "Cuphead loads all eight documented pose indices");
        var axe = map.RootElement.GetProperty("whetstone_axe_sprites");
        Require(axe.GetArrayLength() == 8 && axe.GetArrayLength() == ParryArt.PoseFrames &&
                ParryArt.ActionFramesPerSecond == 30, "Whetstone has eight body frames at 30 FPS");
        for (int index = 0; index < axe.GetArrayLength(); index++)
            Require(axe[index].GetString() == ParryArt.FrameName(ParryArt.WhetstonePosePrefix, index),
                    "documented Whetstone body frame " + (index + 1));

        using var timing = Reference("PARRY_ANIMATION_TIMELINE.json");
        var clips = timing.RootElement.GetProperty("animation_clips");
        foreach (var entry in new[]{
            ("player_parry_action", ParryArt.PoseFrames), ("player_parry_flash", ParryArt.AuraFrames),
            ("parry_target_spark", ParryArt.SlapFrames), ("whetstone_contact_spark", ParryArt.AxeFrames)})
        {
            var clip = clips.GetProperty(entry.Item1);
            bool action = entry.Item1 == "player_parry_action";
            Require(clip.GetProperty("frame_count").GetInt32() == entry.Item2 &&
                    clip.GetProperty("native_sample_rate").GetDouble() ==
                        (action ? ParryArt.ActionFramesPerSecond : ParryArt.FramesPerSecond) &&
                    Near(clip.GetProperty("total_duration_seconds").GetSingle(),
                        action ? ParryArt.ActionDuration(entry.Item2) : ParryArt.Duration(entry.Item2)),
                    "source duration for " + entry.Item1);
        }

        using var effects = Reference("PARRY_EFFECTS_REFERENCE.json");
        var visual = effects.RootElement.GetProperty("visual_effects");
        VerifyEffect(visual.GetProperty("pink_target_spark"), ParryArt.SlapPrefix, ParryArt.SlapFrames);
        VerifyEffect(visual.GetProperty("whetstone_impact_spark"), ParryArt.AxePrefix, ParryArt.AxeFrames);
        var aura = visual.GetProperty("parry_body_aura").GetProperty("sprites");
        Require(aura.GetArrayLength() == 2 * ParryArt.AuraFrames &&
                aura[0].GetString() == ParryArt.FrameName(ParryArt.AuraA, 0) &&
                aura[1].GetString() == ParryArt.FrameName(ParryArt.AuraA, 1) &&
                aura[2].GetString() == ParryArt.FrameName(ParryArt.AuraB, 0) &&
                aura[3].GetString() == ParryArt.FrameName(ParryArt.AuraB, 1) &&
                ParryArt.CanComposeAura(ParryAuraVariant.Composite, 2, 2, 2), "aura preserves two synchronized layers of two frames");
        Require(!ParryArt.CanComposeAura(ParryAuraVariant.Disabled, 2, 2, 8) &&
                !ParryArt.CanComposeAura(ParryAuraVariant.Composite, 2, 1, 8) &&
                !ParryArt.CanComposeAura(ParryAuraVariant.Composite, 2, 2, 1) &&
                ParryArt.CanComposeAura(ParryAuraVariant.A, 2, 2, 8) &&
                ParryArt.CanComposeAura(ParryAuraVariant.B, 2, 2, 8),
                "composition is atomic and honors the prior aura config values");

        using var prefab = Reference("PARRY_PREFAB_REFERENCE.json");
        var root = prefab.RootElement;
        Require(Near(root.GetProperty("cuphead_normal_prefab").GetProperty("circle_collider_2d")
                    .GetProperty("radius_pixels").GetSingle(), ParryGeometry.RadiusPixels) &&
                Near(root.GetProperty("spatial_alignment_and_reference_anchor").GetProperty("cuphead_air_collider_center")
                    .GetProperty("y").GetSingle(), ParryGeometry.CenterPixels),
                "Cuphead uses the sourced 70 px ring and 50 px feet-relative center");
    }

    static void VerifyEffect(JsonElement effect, string prefix, int count)
    {
        var names = effect.GetProperty("sprites");
        Require(names.GetArrayLength() == count && effect.GetProperty("frame_rate_fps").GetDouble() == 24,
                "exact effect length " + prefix);
        for (int i = 0; i < count; i++)
            if (names[i].GetString() != ParryArt.FrameName(prefix, i)) throw new InvalidOperationException(prefix);
    }

    static void TestParryPresentation()
    {
        var latch = new ParryFrameLatch();
        var normal = new[] { "start", "contact", "last" };
        var pink = new[] { "start-pink", "contact-pink", null };
        latch.Hold(1, true);
        Require(latch.Select(normal[0], pink, normal) == "contact-pink" &&
                latch.Select("idle", pink, normal) == "contact-pink" &&
                latch.Select("death-sample", pink, normal) == "contact-pink",
                "frozen pink survives competing render samples");
        latch.Hold(2, false);
        Require(latch.FrozenIndex == 1 && latch.FacingRight, "hit-stop cannot relatch a new index or facing");
        latch.Release();
        Require(!latch.Frozen && latch.Select(normal[1], pink, normal) == "contact" &&
                latch.Select("dash", pink, normal) == "dash", "release resumes normal animation at the same index");
        latch.Hold(2, false);
        Require(!latch.FacingRight && latch.Select("idle", pink, normal) == "last",
                "missing pink frame holds its matching normal frame without substitution");
        latch.Release();
        latch.Release();
        Require(latch.Select("fall", pink, normal) == "fall", "visual cleanup is idempotent");
        Require(!ParryArt.RendererFlipX(true, false) && ParryArt.RendererFlipX(true, true) &&
                ParryArt.RendererFlipX(false, false) && !ParryArt.RendererFlipX(false, true),
                "sprite mirroring handles both native parent signs");
        Require(ParryArt.CompatiblePair(512, 512, 256, 194.56f, 0.9142857f, 512, 512, 256, 194.56f, 0.9142857f) &&
                !ParryArt.CompatiblePair(512, 512, 256, 194.56f, 1, 512, 512, 256, 193, 1) &&
                !ParryArt.CompatiblePair(512, 512, 256, 194.56f, 1, 512, 512, 256, 194.56f, 2),
                "pink sprite must match actual source rect, pivot and PPU");
        Require(ParryArt.CompatibleImportedPair(120, 141, 60, 53.58f, .9142857f, 111, 119, 55.5f, 45.22f, .9142857f) &&
                !ParryArt.CompatibleImportedPair(120, 141, 60, 53.58f, .9142857f, 111, 119, 55.5f, 44.22f, .9142857f) &&
                !ParryArt.CompatibleImportedPair(120, 141, 60, 53.58f, .9142857f, 111, 119, 55.5f, 45.22f, 1f),
                "standalone PNG crops accept matching normalized pivots and reject altered pivots or PPU");
    }

    static void TestParryGeometry()
    {
        float visual = 0.01168014f, feet = 4f, visualY = 0.15f;
        Require(Near(ParryGeometry.Radius(visual), 0.8176098f) &&
                Near(feet + visualY + ParryGeometry.CenterHeight(visual), 4.734007f),
                "original reach scales from the rendered feet including vertical offset");
        Require(Near(ParryGeometry.CenterHeight(visual * 2), 1.168014f) &&
                Near(ParryGeometry.Radius(visual * 2), 1.6352196f) &&
                Near(ParryRules.BounceVelocity(Scale), 29.454545f),
                "size multiplier changes visual geometry independently of bounce velocity");
        var hybrid = ParryGeometryProfile.OriginWithProgression;
        Require(ParryGeometry.WithOffensiveRoll(ParryTargetKind.None, true, true) == ParryTargetKind.OffensiveRoll &&
                ParryGeometry.WithOffensiveRoll(ParryTargetKind.None, false, true) == ParryTargetKind.None &&
                ParryGeometry.WithOffensiveRoll(ParryTargetKind.Marked, true, true) == ParryTargetKind.Marked &&
                ParryGeometry.WithOffensiveRoll(ParryTargetKind.NativeHazard, true, true) == ParryTargetKind.NativeHazard &&
                ParryGeometry.WithOffensiveRoll(ParryTargetKind.NativeShroom, true, true) == ParryTargetKind.NativeShroom &&
                ParryGeometry.WithOffensiveRoll(ParryTargetKind.Whetstone, true, true) == ParryTargetKind.Whetstone &&
                ParryGeometry.RewardMultiplier(ParryTargetKind.OffensiveRoll) == 0f &&
                !ParryGeometry.UsesVisualSpace(hybrid, ParryTargetKind.OffensiveRoll) &&
                !ParryGeometry.UsesVisualSpace(ParryGeometryProfile.Original, ParryTargetKind.OffensiveRoll) &&
                Near(ParryGeometry.OffensiveRollRadius, 1.60f),
                "manual offensive roll uses physical reach across profiles and preserves other contacts");
        Require(ParryGeometry.UsesVisualSpace(hybrid, ParryTargetKind.Marked) &&
                ParryGeometry.UsesVisualSpace(hybrid, ParryTargetKind.Turret) &&
                ParryGeometry.UsesVisualSpace(hybrid, ParryTargetKind.Whetstone) &&
                !ParryGeometry.UsesVisualSpace(hybrid, ParryTargetKind.NativeShroom) &&
                !ParryGeometry.UsesVisualSpace(hybrid, ParryTargetKind.NativeHealth) &&
                !ParryGeometry.UsesVisualSpace(hybrid, ParryTargetKind.NativeHazard),
                "hybrid protects progression contacts and uses visual reach for original actions");
        Require(ParryGeometry.UsesVisualSpace(ParryGeometryProfile.Compatibility, ParryTargetKind.Marked) &&
                ParryGeometry.UsesVisualSpace(ParryGeometryProfile.Compatibility, ParryTargetKind.Whetstone) &&
                !ParryGeometry.UsesVisualSpace(ParryGeometryProfile.Compatibility, ParryTargetKind.NativeShroom) &&
                ParryGeometry.UsesVisualSpace(ParryGeometryProfile.Original, ParryTargetKind.NativeShroom) &&
                Near(ParryGeometry.LegacyRadius(1.82f), 1.82f) && Near(ParryGeometry.LegacyRadius(float.NaN), 1.60f) &&
                Near(ParryGeometry.LegacyRadius(9f), 5f), "legacy radius only widens progression contacts");
        Require(ParryGeometry.Classify(false, false, false, false, false, false, true, true) == ParryTargetKind.None &&
                ParryGeometry.Classify(false, false, false, false, true, false, false, false) == ParryTargetKind.None &&
                ParryGeometry.Classify(false, false, false, false, true, false, true, false) == ParryTargetKind.Whetstone &&
                ParryGeometry.Classify(false, false, false, false, true, true, false, true) == ParryTargetKind.NativeHealth,
                "scenery is excluded and an immune enemy only accepts a downward progression pogo");
        Require(ParryGeometry.Classify(false, false, false, true, false, false, false, false) == ParryTargetKind.None &&
                ParryGeometry.Classify(false, false, false, true, false, false, false, true) == ParryTargetKind.NativeHazard &&
                ParryGeometry.RewardMultiplier(ParryTargetKind.NativeHazard) == 0f &&
                ParryGeometry.RewardMultiplier(ParryTargetKind.Marked) == 0f &&
                ParryGeometry.RewardMultiplier(ParryTargetKind.MarkedProjectile) == 1f &&
                ParryGeometry.RewardMultiplier(ParryTargetKind.Turret) == .1f,
                "spikes require downward pogo and only projectile parries award meter");
    }

    static void TestParryContactReward()
    {
        var engine = new CupheadParryEngine();
        var heartRing = new HeartRingParries();
        Require(!engine.TryClaimContactReward(), "idle and misses cannot claim Parry rewards");
        for (int n = 1; n <= 7; n++)
        {
            Require(engine.TryStart(n, false, false, true) &&
                    engine.ObserveContact(n + 0.1f, true) == ParryOutcome.Hit &&
                    engine.TryClaimContactReward() && !engine.TryClaimContactReward(),
                    "one award on Heart Ring Parry " + n);
            var reward = heartRing.Decide(true);
            bool healing = n == 1 || n == 3 || n == 6;
            Require(reward.Heal == healing && reward.SuppressNormalSpark == healing &&
                    reward.Meter == (n == 7 ? 20 : 0) &&
                    heartRing.BonusHealth == (n >= 6 ? 3 : n >= 3 ? 2 : 1),
                    "Heart Ring milestone, meter and spark for Parry " + n);
            bool axe = (n & 1) == 0;
            double start = n * 5d;
            double duration = axe ? ParryRules.WhetstoneHitStopSeconds : ParryRules.HitStopSeconds;
            if (!engine.TryBeginFreeze(start, axe) ||
                engine.AdvanceFreeze(start + duration - 0.130, ParryInput.Jump | ParryInput.Shoot | ParryInput.Dash) ||
                !engine.AdvanceFreeze(start + duration + 0.00001, ParryInput.None) ||
                engine.TryClaimContactReward() || !engine.CompleteRecovery() || engine.TryClaimContactReward())
                throw new InvalidOperationException("exactly one award across freeze and resume");
        }
        heartRing.Reset();
        Require(heartRing.BonusHealth == 0 && heartRing.Decide(false, .1f).Meter == 2 && heartRing.Count == 0 &&
                heartRing.Decide(true).Heal && heartRing.Count == 1, "normal contacts do not consume Heart Ring milestones");

        engine.Reset();
        Require(engine.TryStart(9, false, false, false) &&
                engine.ObserveContact(9.21f, false) == ParryOutcome.Miss && !engine.TryClaimContactReward(),
                "a failed attempt never awards Heart Ring or meter");
        engine.Reset();
        var visual = new ParryFrameLatch();
        var clock = new ParryTimeScope();
        if (!engine.TryStart(10, false, false, true) || engine.ObserveContact(10, true) != ParryOutcome.Hit ||
            !engine.TryBeginFreeze(20, true)) throw new InvalidOperationException("cancel fixture setup");
        clock.Acquire(0.5f);
        visual.Hold(0, false);
        engine.AdvanceFreeze(20.05, ParryInput.Shoot);
        engine.CancelRecovery();
        visual.Release();
        Require(clock.TryRelease(0, out float restored) && Near(restored, 0.5f) && !visual.Frozen &&
                !engine.CompleteRecovery() && !engine.TakeInput(ParryInput.Shoot) && !engine.TryClaimContactReward(),
                "cancellation restores owned clock, drops frozen art and discards rewards and buffered replay");
    }
}
