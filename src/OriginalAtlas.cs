using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    internal sealed class OriginalAtlas : IDisposable
    {
        private readonly List<AssetBundle> bundles = new List<AssetBundle>();
        internal string DlcError { get; private set; }
        private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite[]> sequences = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
        private readonly Dictionary<Sprite[], Vector2> sequenceBounds = new Dictionary<Sprite[], Vector2>();
        private readonly HashSet<string> missingSequences = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite[]> normalProjectiles = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite[]> exProjectiles = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite[]> projectileTracks = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> beamSprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly string[] ProjectileWeapons =
        {
            "Peashooter", "Spread", "Chaser", "Roundabout", "Lobber", "Charge", "ChargeFull",
            "Crackshot", "Converge", "TwistUp", "RoundaboutReturn", "CrackshotHoming", "SpreadLarge", "CrackshotLaunch"
        };
        private static readonly string[] ConvergeTracks = { "weapon_wide_bullet_a", "weapon_wide_bullet_b", "weapon_wide_bullet_c" };
        private static readonly string[] TwistUpTracks = { "weapon_upshot_bullet_a", "weapon_upshot_bullet_b", "weapon_upshot_bullet_c" };
        private static readonly string[] LobberTrails = { "weapon_lobber_EX_trailA", "weapon_lobber_EX_trailB", "weapon_lobber_EX_trailC" };
        private static readonly string[] ExDustTracks = { "weapon_ex_dust_a", "weapon_ex_dust_b", "weapon_ex_dust_c" };
        private readonly Sprite[][] peaIntros = new Sprite[6][];
        private Sprite[] peaExDeath;
        internal int Count => sprites.Count;

        internal OriginalAtlas(string root)
        {
            try
            {
                Load(root, "atlas_player");
                try { Load(root, "atlas_weaponcharms_dlc"); }
                catch (Exception e) { DlcError = e.Message; }
                try { Load(root, "atlas_playerfx"); }
                catch (Exception e) { Debug.LogWarning("[CupheadHallownest] CH_ATLAS_OPTIONAL_FAILED atlas_playerfx: " + e.Message); }
                try { Load(root, "atlas_equip_icons"); }
                catch (Exception e) { Debug.LogWarning("[CupheadHallownest] CH_ATLAS_OPTIONAL_FAILED atlas_equip_icons: " + e.Message); }

                // Pre-cache key sequences
                foreach (string prefix in new[] {
                    "cuphead_idle", "cuphead_run", "cuphead_run_shoot", "cuphead_run_shoot_diagonal_up",
                    "cuphead_jump", "cuphead_dash", "cuphead_dash_air", "cuphead_hit", "cuphead_hit_air",
                    "cuphead_duck_idle", "cuphead_duck_shoot", "cuphead_shoot_straight", "cuphead_shoot_diagonal_up",
                    "cuphead_shoot_diagonal_down", "cuphead_shoot_up", "cuphead_shoot_down", "cuphead_aim_up",
                    "cuphead_aim_straight", "cuphead_aim_down", "cuphead_aim_diagonal_up", "cuphead_aim_diagonal_down",
                    "cuphead_intro_a", "player_ch_powerup",
                    "cuphead_ghost", "cuphead_super_beam", "weapon_peashot_main", "spread_small_idle", "weapon_homing"
                })
                {
                    TrySequence(prefix);
                }
                WarmProjectiles();
            }
            catch { Dispose(); throw; }
        }

#if CUPHEAD_STATIC
        private void Load(string root, string fileName)
        {
            string resourcePath = root + "/" + fileName;
            foreach (var sprite in Resources.LoadAll<Sprite>(resourcePath))
                Register(sprite);
            foreach (var atlas in Resources.LoadAll<UnityEngine.U2D.SpriteAtlas>(resourcePath))
            {
                var frames = new Sprite[atlas.spriteCount];
                int count = atlas.GetSprites(frames);
                for (int i = 0; i < count; i++) Register(frames[i]);
            }
            if (fileName == "atlas_player" && Count == 0)
                throw new InvalidDataException("Missing Cuphead player sprites in Resources/" + resourcePath);
        }
#else
        private void Load(string root, string fileName)
        {
            string path = Path.Combine(root, fileName);
            if (!File.Exists(path)) return;

            using (var f = File.OpenRead(path))
            {
                byte[] header = new byte[7];
                if (f.Read(header, 0, 7) != 7 || System.Text.Encoding.ASCII.GetString(header) != "UnityFS")
                    throw new InvalidDataException("Expected UnityFS atlas: " + fileName);
            }
            var bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null) throw new InvalidDataException("Cannot load atlas: " + fileName);
            bundles.Add(bundle);
            foreach (var obj in bundle.LoadAllAssets())
            {
                if (obj == null || obj.GetType().FullName != "UnityEngine.U2D.SpriteAtlas") continue;
                var type = obj.GetType();
                int count = (int)type.GetProperty("spriteCount").GetValue(obj, null);
                if (count < 1 || count > 10000) continue;
                var list = new Sprite[count];
                int actual = (int)type.GetMethod("GetSprites", new[] { typeof(Sprite[]) }).Invoke(obj, new object[] { list });
                for (int i = 0; i < Math.Min(actual, list.Length); i++)
                    Register(list[i]);
            }
        }
#endif

        private void Register(Sprite sprite)
        {
        if (sprite == null || sprite.texture == null) return;
        string name = sprite.name.Replace("(Clone)", "");
        if (name.StartsWith("cuphead_super_beam_", StringComparison.Ordinal) &&
            Math.Abs(sprite.pixelsPerUnit - .667391f) < .00001f)
            beamSprites[name] = sprite;
        if (!sprites.TryGetValue(name, out Sprite previous))
            sprites.Add(name, sprite);
        else if (name.StartsWith("cuphead_super_beam_", StringComparison.Ordinal) &&
                 IsBeamBodyPpu(sprite.pixelsPerUnit) && !IsBeamBodyPpu(previous.pixelsPerUnit))
            sprites[name] = sprite;
        }

        // The atlas contains a second, wider sprite track with the same beam frame names.
        private static bool IsBeamBodyPpu(float ppu) => Math.Abs(ppu - 0.9142857f) < .00001f;

        internal Sprite TryExact(string name) => sprites.TryGetValue(name, out Sprite frame) ? frame : null;

        internal Sprite[] BeamFrames(int first, int count)
        {
            var result = new Sprite[count];
            for (int i = 0; i < count; i++)
                if (!beamSprites.TryGetValue(ParryArt.FrameName("cuphead_super_beam_", first + i - 1), out result[i])) return null;
            MeasureSequence(result);
            return result;
        }

        internal Sprite[] ReadParryFrames(string prefix, int count, List<string> missing)
        {
            var frames = new Sprite[count];
            bool complete = true;
            for (int index = 0; index < count; index++)
            {
                string name = ParryArt.FrameName(prefix, index);
                frames[index] = TryExact(name);
                if (frames[index] != null) continue;
                complete = false;
                missing.Add(name);
            }
            if (!complete) return null;
            MeasureSequence(frames);
            return frames;
        }

        internal Sprite Exact(string name)
        {
            if (sprites.TryGetValue(name, out var result) && result != null) return result;
            // Fallback to closest match if exact number differs
            var fallback = sprites.Keys.FirstOrDefault(k => k.StartsWith(name, StringComparison.OrdinalIgnoreCase));
            if (fallback != null) return sprites[fallback];
            throw new InvalidDataException("Missing exact original keyframe: " + name);
        }

        internal Sprite[] Sequence(string prefix)
        {
            var result = TrySequence(prefix);
            if (result == null) throw new InvalidDataException("Missing original sprite sequence: " + prefix);
            return result;
        }

        internal Sprite[] TrySequence(string prefix)
        {
            if (sequences.TryGetValue(prefix, out var result)) return result;
            if (missingSequences.Contains(prefix)) return null;
            string start = prefix + "_";
            result = sprites.Where(p => p.Key.StartsWith(start, StringComparison.Ordinal) && p.Key.Substring(start.Length).All(char.IsDigit) && p.Key.Length > start.Length)
                .OrderBy(p => int.Parse(p.Key.Substring(start.Length))).Select(p => p.Value).ToArray();

            if (result.Length == 0)
            {
                // Fallback for non-strictly-digit prefixes (e.g. roundabout_loopA)
                result = sprites.Where(p => p.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p.Key).Select(p => p.Value).ToArray();
            }

            if (result.Length == 0)
            {
                missingSequences.Add(prefix);
                return null;
            }

            sequences.Add(prefix, result);
            MeasureSequence(result);
            return result;
        }

        private void MeasureSequence(Sprite[] frames)
        {
            Vector2 bounds = new Vector2(0.01f, 0.01f);
            foreach (var frame in frames)
            {
                if (frame != null) bounds = Vector2.Max(bounds, (Vector2)frame.bounds.size);
            }
            sequenceBounds.Add(frames, bounds);
        }

        internal float SequenceExtent(Sprite[] frames)
        {
            var bounds = sequenceBounds[frames];
            return Mathf.Max(bounds.x, bounds.y);
        }

        internal float ScaleSequence(Sprite[] frames, float worldSize) => worldSize / SequenceExtent(frames);

        internal float ScaleSequenceWidth(Sprite[] frames, float worldWidth) => worldWidth / sequenceBounds[frames].x;

        private void WarmProjectiles()
        {
            var peaA = NamedTrack("weapon_peashot_intro_a");
            var peaB = NamedTrack("weapon_peashot_intro_b");
            if (peaA?.Length == 3 && peaB?.Length == 3)
            {
                for (int i = 0; i < peaIntros.Length; i++)
                    peaIntros[i] = new[] { peaA[i % 3], peaB[(i % 3 + i / 3) % 3] };
            }
            // The original stops on frame 9 and switches capitalization halfway through the clip.
            var peaDeath = new Sprite[9];
            for (int i = 0; i < peaDeath.Length; i++)
                peaDeath[i] = TryExact(ParryArt.FrameName(i < 5 ? "weapon_peashot_ex_death_" : "weapon_peashot_EX_death_", i));
            if (peaDeath.All(frame => frame != null))
            {
                MeasureSequence(peaDeath);
                peaExDeath = peaDeath;
            }
            foreach (string weapon in ProjectileWeapons)
            {
                try { normalProjectiles.Add(weapon, LoadProjectile(weapon)); }
                catch (InvalidDataException) { }
                try
                {
                    string key = weapon == "ChargeFull" ? "ChargeEX" : weapon + "EX";
                    exProjectiles.Add(weapon, LoadProjectile(key));
                }
                catch (InvalidDataException) { }

                MuzzleFlash(weapon);
                ImpactEffect(weapon);
                ImpactEffect(weapon, true);
                ProjectileIntro(weapon, false);
                ProjectileIntro(weapon, true);
                ProjectileTrail(weapon, false);
                ProjectileTrail(weapon, true);
            }
            LobberBounce(true);
            LobberBounce(false);
            foreach (string track in ConvergeTracks) NamedTrack(track);
            foreach (string track in TwistUpTracks) NamedTrack(track);
            foreach (string track in LobberTrails) NamedTrack(track);
            foreach (string track in ExDustTracks) NamedTrack(track);
            CrackshotSplitEffect();
            SharedExContactEffect();
            CycloneContactEffect();
            SpreadContactEffect(false);
            SpreadContactEffect(true);
        }

        private Sprite[] NamedTrack(string name)
        {
            if (projectileTracks.TryGetValue(name, out var frames)) return frames;
            string prefix = name + "_";
            frames = sprites.Where(pair => pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                         pair.Key.Length > prefix.Length && pair.Key.Skip(prefix.Length).All(char.IsDigit))
                .OrderBy(pair => int.Parse(pair.Key.Substring(prefix.Length))).Select(pair => pair.Value).ToArray();
            if (frames.Length == 0) frames = null;
            else MeasureSequence(frames);
            projectileTracks.Add(name, frames);
            return frames;
        }

        internal Sprite[] ProjectileIntro(string weapon, bool ex, int variant = 0)
        {
            if (ex && weapon == "Peashooter") return NamedTrack("weapon_peashot_EX_intro");
            if (!ex && weapon == "Peashooter") return peaIntros[variant];
            if (ex && weapon == "Spread") return NamedTrack("spread_ex_intro");
            if (ex && weapon == "Roundabout") return NamedTrack("weapon_roundabout_EX_intro");
            if (!ex && weapon == "ChargeFull") return NamedTrack("weapon_charge_large_intro");
            if (!ex && weapon == "CrackshotHoming") return NamedTrack("crack_comet_a_intro");
            if (!ex && weapon == "RoundaboutReturn") return NamedTrack("roundabout_trans");
            return null;
        }

        internal Sprite[] ProjectileTrail(string weapon, bool ex, int variant = 0)
        {
            if (weapon == "Chaser") return NamedTrack(ex ? "weapon_homing_ex_trail" : "homing_weapon_trail");
            if (weapon == "Lobber" && ex) return NamedTrack(LobberTrails[variant]);
            if (weapon == "Spread" && ex) return NamedTrack("spread_ex_smoke_trail");
            if (weapon == "CrackshotLaunch" && ex) return NamedTrack("crackshot_ex_parry_vfx");
            return null;
        }

        internal Sprite[] LobberBounce(bool first) => NamedTrack(first ? "weapon_lobber_bounceA" : "weapon_lobber_bounceB");
        internal Sprite[] WeaponExDust(int variant) => NamedTrack(ExDustTracks[variant]);
        internal Sprite[] CrackshotSplitEffect() => NamedTrack("crack_bullet_VFX_a");
        internal Sprite[] SharedExContactEffect() => NamedTrack("shmup_ex_bullet_spark");
        internal Sprite[] CycloneContactEffect() => NamedTrack("weapon_upshot_EX_hit_spark");
        internal Sprite[] SpreadContactEffect(bool large) => NamedTrack(large ? "spread_large_hit" : "spread_small_hit");

        internal Sprite[] Projectile(string weapon, bool isEX, int variant = 0)
        {
            if (!isEX && variant != 0)
            {
                Sprite[] alternate = weapon == "Converge" ? NamedTrack(ConvergeTracks[variant]) :
                    weapon == "TwistUp" ? NamedTrack(TwistUpTracks[variant]) : null;
                if (alternate != null) return alternate;
            }
            return (isEX ? exProjectiles : normalProjectiles).TryGetValue(weapon, out var result) ? result : null;
        }

        private Sprite[] LoadProjectile(string weapon)
        {
            switch (weapon)
            {
                case "Peashooter": return Sequence("weapon_peashot_main");
                case "PeashooterEX": return NamedTrack("weapon_peashot_EX_loop");

                case "Spread": return Sequence("spread_small_idle");
                case "SpreadLarge": return NamedTrack("spread_large_idle");
                case "SpreadEX": return NamedTrack("spread_ex_idle");

                case "Chaser": return Sequence("weapon_homing");
                case "ChaserEX": return NamedTrack("weapon_homing_ex");

                case "Roundabout": return Sequence("roundabout_loopA");
                case "RoundaboutReturn": return Sequence("roundabout_loopB");
                case "RoundaboutEX": return NamedTrack("weapon_roundabout_EX_loop");

                case "Lobber":
                    var raw = Sequence("weapon_lobber_loop");
                    if (raw.Length != 11) return raw;
                    // anim_bouncer_basic_a uses a short cycle with a reversed second half.
                    var loop = new[] { raw[0], raw[1], raw[2], raw[3], raw[4], raw[3], raw[2], raw[1] };
                    MeasureSequence(loop);
                    return loop;
                case "LobberEX": return NamedTrack("weapon_lobber_EX_loop");

                case "Charge": return NamedTrack("weapon_charge_loop");
                case "ChargeFull": return Sequence("weapon_charge_large_loop");
                case "ChargeEX": return NamedTrack("weapons_charge_EX");

                case "Crackshot": return Sequence("crack_bullet_a");
                case "CrackshotHoming": return Sequence("crack_comet_a");
                case "CrackshotEX": return NamedTrack("crackshot_ex_idle");
                case "CrackshotLaunchEX": return NamedTrack("crackshot_ex_launch");

                case "Converge": return Sequence("weapon_wide_bullet_a");
                case "ConvergeEX": return NamedTrack("weapon_wide_EX");

                case "TwistUp": return Sequence("weapon_upshot_bullet_a");
                case "TwistUpEX": return NamedTrack("weapon_upshot_EX");

                default: throw new InvalidDataException("Unknown projectile: " + weapon);
            }
        }

        internal Sprite[] MuzzleFlash(string weapon)
        {
            switch (weapon)
            {
                case "Peashooter": return TrySequence("weapon_peashot_muzzle") ?? TrySequence("weapon_peashot_spark");
                case "Spread": return TrySequence("weapon_spread_spark");
                case "Chaser": return TrySequence("weapon_homing_spark");
                case "Roundabout": return TrySequence("weapon_roundabout_spark");
                case "Lobber": return TrySequence("weapon_lobber_spark");
                case "Charge":
                    return TrySequence("weapon_charge_spark");
                case "ChargeFull": return NamedTrack("weapon_charge_large_fx");
                case "Crackshot": return NamedTrack("weapon_crackshot_spark");
                case "Converge": return TrySequence("weapon_wide_spark");
                case "TwistUp": return TrySequence("weapon_upshot_spark");
                default: return null;
            }
        }

        internal Sprite[] ImpactEffect(string weapon, bool isEX = false)
        {
            if (isEX)
            {
                switch (weapon)
                {
                    case "Peashooter": return peaExDeath;
                    case "Spread": return TrySequence("spread_ex_death");
                    case "Chaser": return TrySequence("weapon_homing_ex_death");
                    case "Roundabout": return TrySequence("weapon_roundabout_EX_death");
                    case "Lobber": return TrySequence("weapon_lobber_EX_death");
                    case "Charge":
                    case "ChargeFull": return null;
                    case "Crackshot": return TrySequence("crackshot_ex_disappearing");
                    case "CrackshotLaunch": return NamedTrack("crackshot_ex_parry_explode");
                    case "Converge": return TrySequence("weapon_wide_ex_hitspark");
                    case "TwistUp": return NamedTrack("weapon_upshot_EX_death");
                }
            }
            switch (weapon)
            {
                case "Peashooter": return TrySequence("weapon_peashot_hit") ?? TrySequence("weapon_peashot_death");
                case "Spread": return TrySequence("spread_small_death");
                case "SpreadLarge": return NamedTrack("spread_large_death");
                case "Chaser": return TrySequence("weapon_homing_death");
                case "Roundabout": return TrySequence("roundabout_death");
                case "Lobber": return TrySequence("weapon_lobber_death");
                case "Charge": return TrySequence("weapon_charge_death");
                case "ChargeFull": return TrySequence("weapon_charge_large_death") ?? TrySequence("weapon_charge_death");
                case "Crackshot": return TrySequence("crack_bullet_death_a");
                case "CrackshotHoming": return TrySequence("crack_comet_death_a") ?? TrySequence("crack_bullet_death_a");
                case "Converge": return TrySequence("weapon_wide_hitspark");
                case "TwistUp": return TrySequence("weapon_upshot_death");
                default: return null;
            }
        }

        internal bool HasWeapon(string weapon)
        {
            return Projectile(weapon, false) != null &&
                   (weapon != "Charge" || normalProjectiles.ContainsKey("ChargeFull")) &&
                   (weapon != "Crackshot" || normalProjectiles.ContainsKey("CrackshotHoming")) &&
                   (weapon != "Roundabout" || normalProjectiles.ContainsKey("RoundaboutReturn"));
        }

        public void Dispose()
        {
            foreach (var b in bundles)
            {
                if (b != null) b.Unload(true);
            }
            bundles.Clear();
            sprites.Clear();
            sequences.Clear();
            sequenceBounds.Clear();
            missingSequences.Clear();
            normalProjectiles.Clear();
            exProjectiles.Clear();
            projectileTracks.Clear();
            beamSprites.Clear();
            Array.Clear(peaIntros, 0, peaIntros.Length);
            peaExDeath = null;
        }
    }
}
