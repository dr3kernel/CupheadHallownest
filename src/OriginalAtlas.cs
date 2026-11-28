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
        private static readonly string[] ProjectileWeapons =
        {
            "Peashooter", "Spread", "Chaser", "Roundabout", "Lobber", "Charge", "ChargeFull",
            "Crackshot", "Converge", "TwistUp", "RoundaboutReturn", "CrackshotHoming"
        };
        internal int Count => sprites.Count;

        internal OriginalAtlas(string root)
        {
            try
            {
                Load(root, "atlas_player");
                try { Load(root, "atlas_weaponcharms_dlc"); }
                catch (Exception e) { DlcError = e.Message; }
                try { Load(root, "atlas_playerfx"); }
                catch { }
                try { Load(root, "atlas_equip_icons"); }
                catch { }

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
                {
                    var sprite = list[i];
                    if (sprite == null || sprite.texture == null) continue;
                    string name = sprite.name.Replace("(Clone)", "");
                    if (!sprites.TryGetValue(name, out Sprite previous))
                        sprites.Add(name, sprite);
                    else if (name.StartsWith("cuphead_super_beam_", StringComparison.Ordinal) &&
                             IsBeamBodyPpu(sprite.pixelsPerUnit) && !IsBeamBodyPpu(previous.pixelsPerUnit))
                        sprites[name] = sprite;
                }
            }
        }

        // The atlas contains a second, wider sprite track with the same beam frame names.
        private static bool IsBeamBodyPpu(float ppu) => Math.Abs(ppu - 0.9142857f) < .00001f;

        internal Sprite TryExact(string name) => sprites.TryGetValue(name, out Sprite frame) ? frame : null;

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
            }
        }

        internal Sprite[] Projectile(string weapon, bool isEX) =>
            (isEX ? exProjectiles : normalProjectiles).TryGetValue(weapon, out var result) ? result : null;

        private Sprite[] LoadProjectile(string weapon)
        {
            switch (weapon)
            {
                case "Peashooter": return Sequence("weapon_peashot_main");
                case "PeashooterEX":
                    return TrySequence("weapon_peashot_EX_loop") ?? Sequence("weapon_peashot_main");

                case "Spread": return Sequence("spread_small_idle");
                case "SpreadEX":
                    return TrySequence("spread_ex_idle") ?? Sequence("spread_small_idle");

                case "Chaser": return Sequence("weapon_homing");
                case "ChaserEX":
                    return TrySequence("weapon_homing_ex") ?? Sequence("weapon_homing");

                case "Roundabout": return Sequence("roundabout_loopA");
                case "RoundaboutReturn": return Sequence("roundabout_loopB");
                case "RoundaboutEX":
                    return TrySequence("weapon_roundabout_EX_loop") ?? Sequence("roundabout_loopB");

                case "Lobber": return Sequence("weapon_lobber_loop");
                case "LobberEX":
                    return TrySequence("weapon_lobber_EX_loop") ?? Sequence("weapon_lobber_loop");

                case "Charge": return Sequence("weapon_charge_level1");
                case "ChargeFull": return Sequence("weapon_charge_large_loop");
                case "ChargeEX":
                    return TrySequence("weapons_charge_EX") ?? Sequence("weapon_charge_large_loop");

                case "Crackshot": return Sequence("crack_bullet_a");
                case "CrackshotHoming": return Sequence("crack_comet_a");
                case "CrackshotEX":
                    return TrySequence("crackshot_ex_idle") ?? Sequence("crack_bullet_a");

                case "Converge": return Sequence("weapon_wide_bullet_a");
                case "ConvergeEX":
                    return TrySequence("weapon_wide_EX") ?? Sequence("weapon_wide_bullet_a");

                case "TwistUp": return Sequence("weapon_upshot_bullet_a");
                case "TwistUpEX":
                    return TrySequence("weapon_upshot_EX") ?? Sequence("weapon_upshot_bullet_a");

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
                case "ChargeFull": return TrySequence("weapon_charge_spark");
                case "Crackshot": return TrySequence("crack_bullet_VFX_a");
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
                    case "Peashooter": return TrySequence("weapon_peashot_EX_death");
                    case "Spread": return TrySequence("spread_ex_death");
                    case "Chaser": return TrySequence("weapon_homing_ex_death");
                    case "Roundabout": return TrySequence("weapon_roundabout_EX_death");
                    case "Lobber": return TrySequence("weapon_lobber_EX_death");
                    case "Charge":
                    case "ChargeFull": return TrySequence("weapon_charge_large_death");
                    case "Crackshot": return TrySequence("crackshot_ex_disappearing");
                    case "Converge": return TrySequence("weapon_wide_ex_hitspark");
                    case "TwistUp": return TrySequence("weapon_upshot_EX_death");
                }
            }
            switch (weapon)
            {
                case "Peashooter": return TrySequence("weapon_peashot_hit") ?? TrySequence("weapon_peashot_death");
                case "Spread": return TrySequence("spread_small_death");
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
            return normalProjectiles.ContainsKey(weapon) &&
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
        }
    }
}
