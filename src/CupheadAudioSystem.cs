using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Authentic audio manager for CupheadHallownest.
    /// Handles firing loops, charge start/ready/fire stages, sound variations,
    /// impact effects, EX shots, and Super Arts without machine-gun spam.
    /// </summary>
    internal sealed class CupheadAudioSystem : IDisposable
    {
        private static CupheadAudioSystem instance;
        internal static CupheadAudioSystem Instance => instance;

        private readonly string audioDir;
        private readonly Dictionary<string, AudioClip> loadedClips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<AudioClip>> variationGroups = new Dictionary<string, List<AudioClip>>(StringComparer.OrdinalIgnoreCase);

        private GameObject audioHost;
        private AudioSource[] sfxSources;
        private AudioSource firingLoopSource;
        private readonly AudioSource turretLoopSource;
        private readonly AudioSource lobberExplosionSource;
        private int weaponCueIndex;
        private int turretLoopOwner;
        private readonly AudioSource[] superSources = new AudioSource[3];
        private int sourceIndex = 0;
        private const int PoolSize = 14;

        private string currentFiringWeapon = null;
        private bool isChargeReadyPlayed = false;

        internal CupheadAudioSystem(string rootDir)
        {
            instance = this;
            audioDir = Path.Combine(rootDir, "audio");
            audioHost = new GameObject("CH_AudioManager");
            UnityEngine.Object.DontDestroyOnLoad(audioHost);

            // Pool of AudioSources for multi-layered combat audio
            sfxSources = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var src = audioHost.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f; // 2D Stereo
                src.volume = 0.85f;
                sfxSources[i] = src;
            }

            // Dedicated looping AudioSource for continuous weapons (Peashooter, Spread, Chaser, TwistUp)
            firingLoopSource = audioHost.AddComponent<AudioSource>();
            firingLoopSource.playOnAwake = false;
            firingLoopSource.spatialBlend = 0f;
            firingLoopSource.loop = true;
            firingLoopSource.volume = 0.80f;
            turretLoopSource = audioHost.AddComponent<AudioSource>();
            turretLoopSource.playOnAwake = false;
            turretLoopSource.loop = true;
            turretLoopSource.spatialBlend = 0f;
            turretLoopSource.volume = .3f;
            lobberExplosionSource = audioHost.AddComponent<AudioSource>();
            lobberExplosionSource.playOnAwake = false;
            lobberExplosionSource.spatialBlend = 0f;
            lobberExplosionSource.volume = .85f;
            lobberExplosionSource.pitch = 1.15f;

            for (int i = 0; i < superSources.Length; i++)
            {
                var source = audioHost.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0.85f;
                superSources[i] = source;
            }

            PreloadAllAudio();
        }

        private void PreloadAllAudio()
        {
#if CUPHEAD_STATIC
            var clips = Resources.LoadAll<AudioClip>(audioDir.Replace('\\', '/'));
            Array.Sort(clips, (left, right) => StringComparer.Ordinal.Compare(left.name, right.name));
            foreach (var clip in clips) RegisterClip(clip.name, clip);
#else
            if (!Directory.Exists(audioDir)) return;

            string[] files = Directory.GetFiles(audioDir, "*.wav");
            int rejected = 0;
            foreach (var file in files)
            {
                try
                {
                    string clipName = Path.GetFileNameWithoutExtension(file);
                    byte[] data = File.ReadAllBytes(file);
                    var clip = DecodeWav(data, clipName);
                    if (clip != null) RegisterClip(clipName, clip);
                    else rejected++;
                }
                catch (IOException) { rejected++; }
                catch (UnauthorizedAccessException) { rejected++; }
                catch (ArgumentException) { rejected++; }
                catch (UnityException) { rejected++; }
            }
            if (rejected != 0) Debug.LogWarning($"[CupheadHallownest] WAVs ignored: {rejected} of {files.Length}");
#endif
        }

        private void RegisterClip(string name, AudioClip clip)
        {
            loadedClips[name] = clip;
            string key = StripTrailingNumbers(name);
            if (!variationGroups.TryGetValue(key, out var list))
            {
                list = new List<AudioClip>();
                variationGroups[key] = list;
            }
            list.Add(clip);
        }

        private static string StripTrailingNumbers(string name)
        {
            int lastUnderscore = name.LastIndexOf('_');
            if (lastUnderscore > 0 && lastUnderscore < name.Length - 1)
            {
                string suffix = name.Substring(lastUnderscore + 1);
                if (suffix.All(char.IsDigit))
                {
                    return name.Substring(0, lastUnderscore);
                }
            }
            return name;
        }

        private static AudioClip DecodeWav(byte[] data, string name)
        {
            if (!WavPcm16.TryRead(data, out int channels, out int rate, out int offset, out int sampleCount))
                return null;

            var samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
                samples[i] = BitConverter.ToInt16(data, offset + i * 2) / 32768f;

            AudioClip clip = AudioClip.Create(name, sampleCount / channels, channels, rate, false);
            if (clip == null || clip.SetData(samples, 0)) return clip;
            UnityEngine.Object.Destroy(clip);
            return null;
        }

        // ==========================================
        //  FIRING LOOP CONTROLS (Peashooter, Spread, Chaser, TwistUp)
        // ==========================================
        internal static void StartFiringLoop(string weapon)
        {
            if (instance == null || instance.firingLoopSource == null) return;
            if (instance.currentFiringWeapon == weapon && instance.firingLoopSource.isPlaying) return;

            instance.currentFiringWeapon = weapon;
            AudioClip loopClip = null;

            switch (weapon)
            {
                case "Peashooter":
                    loopClip = instance.GetClip("sfx_player_default_fire_loop_01") ?? instance.GetClip("sfx_player_default_fire_loop_02");
                    break;
                case "Spread":
                    loopClip = instance.GetClip("sfx_player_spreadshot_fire_loop");
                    break;
                case "Chaser":
                    loopClip = instance.GetClip("sfx_player_weapon_homing_loop_001");
                    break;
                case "TwistUp":
                    loopClip = instance.GetClip("sfx_player_weapon_upshot_loop_01");
                    break;
            }

            if (loopClip == null)
            {
                PlayWeaponFire(weapon);
                return;
            }
            instance.firingLoopSource.clip = loopClip;
            instance.firingLoopSource.Play();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveOriginAudio("fire-loop", loopClip, instance.firingLoopSource.pitch);
#endif
        }

        internal static void StopFiringLoop()
        {
            if (instance == null || instance.firingLoopSource == null) return;
            if (instance.firingLoopSource.isPlaying)
            {
                instance.firingLoopSource.Stop();
            }
            instance.currentFiringWeapon = null;
        }

        // ==========================================
        //  CHARGE WEAPON AUDIO (Start, Ready chime, Fireball release)
        // ==========================================
        internal static void StartCharge()
        {
            if (instance == null) return;
            instance.isChargeReadyPlayed = false;
            PlayVariation("sfx_player_weapon_charge_start");
        }

        internal static void ChargeReady()
        {
            if (instance == null || instance.isChargeReadyPlayed) return;
            instance.isChargeReadyPlayed = true;
            Play("sfx_player_weapon_charge_ready");
        }

        internal static void ReleaseCharge(bool isFull)
        {
            if (instance == null) return;
            instance.isChargeReadyPlayed = false;
            if (isFull)
            {
                PlayVariation("sfx_player_weapon_charge_full_fireball");
            }
            else
            {
                PlayVariation("sfx_player_weapon_charge_fire_small");
            }
        }

        // ==========================================
        //  DISCRETE WEAPON FIRE (Roundabout, Lobber, Crackshot, Converge)
        // ==========================================
        internal static void PlayWeaponFire(string weapon)
        {
            if (instance == null) return;
            switch (weapon)
            {
                case "Peashooter":
                    Play("sfx_player_weapon_peashot_001");
                    break;
                case "Spread":
                    Play("sfx_player_weapon_spread_001");
                    break;
                case "Chaser":
                    Play("sfx_player_weapon_homing_fire_start_001");
                    break;
                case "Roundabout":
                    PlayVariation("sfx_player_weapon_boomerang");
                    break;
                case "Lobber":
                    if (!TryPlayVariation("sfx_player_weapon_bouncer"))
                        PlayVariation("sfx_player_weapon_exploder_fire");
                    break;
                case "Crackshot":
                    PlayVariation("sfx_player_weapon_crackshot_shoot");
                    break;
                case "Converge":
                    PlayVariation("sfx_player_weapon_wideshot_shoot");
                    break;
            }
        }

        // ==========================================
        //  EX ATTACKS & SUPER ARTS AUDIO
        // ==========================================
        internal static void PlayEX(string weapon)
        {
            if (instance == null) return;
            switch (weapon)
            {
                case "Peashooter":
                    PlayVariation("sfx_player_weapon_peashoot_ex_fire");
                    break;
                case "Spread":
                    instance.PlaySerializedWeaponCue("sfx_player_weapon_exploder_fire", .5f);
                    break;
                case "Chaser":
                    Play("sfx_player_weapon_homing_fire_start_001");
                    break;
                case "Charge":
                    PlayVariation("sfx_player_weapon_charge_full_fireball");
                    break;
                case "Crackshot":
                    break;
                default:
                    PlayVariation("sfx_player_weapon_exploder_fire");
                    break;
            }
        }

        internal static void StartTurretLoop(int projectileId)
        {
            var audio = instance;
            if (audio == null) return;
            Play("sfx_player_weapon_crackshot_turret_loop_start");
            var clip = audio.GetClip("sfx_player_weapon_crackshot_turret_loop");
            if (clip == null) return;
            audio.turretLoopOwner = projectileId;
            audio.turretLoopSource.clip = clip;
            audio.turretLoopSource.Play();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveOriginAudio("turret-loop", clip, audio.turretLoopSource.pitch);
#endif
        }

        internal static void StopTurretLoop(int projectileId)
        {
            var audio = instance;
            if (audio == null || projectileId == 0 || projectileId != audio.turretLoopOwner) return;
            audio.turretLoopSource.Stop();
            audio.turretLoopSource.clip = null;
            audio.turretLoopOwner = 0;
        }

        // ==========================================
        //  PROJECTILE IMPACT & ENEMY HIT AUDIO
        // ==========================================
        internal static void PlayImpact(string weapon, bool isEX = false)
        {
            if (instance == null) return;
            if (isEX)
            {
                if (weapon == "Peashooter" || weapon == "Chaser" || weapon == "Roundabout" || weapon == "TwistUp")
                    instance.PlaySerializedWeaponCue("sfx_player_weapon_peashoot_ex_impact", .6f);
                if (weapon == "Lobber")
                    instance.PlaySerializedWeaponCue("sfx_player_plane_shmup_bomb_explode", .25f, instance.lobberExplosionSource);
                if (weapon == "CrackshotLaunch") Play("sfx_player_weapon_crackshot_turret_parryexplode");
                return;
            }

            switch (weapon)
            {
                case "Peashooter":
                    Play("sfx_player_weapon_peashot_death_001");
                    break;
                case "Spread":
                    Play("sfx_player_weapon_spread_death_001");
                    break;
                case "Chaser":
                    PlayVariation("sfx_player_weapon_homing_impact");
                    break;
                case "Crackshot":
                case "CrackshotHoming":
                    PlayVariation("sfx_player_weapon_crackshot_impact");
                    break;
                case "Charge":
                case "ChargeFull":
                    PlayVariation("sfx_player_weapon_charge_full_impact");
                    break;
            }
        }

        private void PlaySerializedWeaponCue(string group, float gain, AudioSource source = null)
        {
            if (GameManager.instance != null && GameManager.instance.isPaused) return;
            if (!variationGroups.TryGetValue(group, out var clips) || clips.Count == 0) return;
            var clip = clips[(int)((uint)weaponCueIndex++ % (uint)clips.Count)];
            if (source == null)
            {
                source = sfxSources[sourceIndex];
                sourceIndex = (sourceIndex + 1) % PoolSize;
            }
            source.PlayOneShot(clip, gain);
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveOriginAudio("one-shot", clip, source.pitch);
#endif
        }

        // ==========================================
        //  ONE-SHOT AUDIO PLAYBACK & VARIATIONS
        // ==========================================
        internal static void PlaySuper(int channel, string clipName, bool loop = false)
        {
            if (instance == null) return;
            var clip = instance.GetClip(clipName);
            if (clip == null) return;
            var source = instance.superSources[channel];
            source.clip = clip;
            source.loop = loop;
            source.Play();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveOriginAudio(loop ? "super-loop" : "super", clip, source.pitch);
#endif
        }

#if ATHENA_VERIFICATION
        internal static bool SuperAudioStopped => instance == null ||
            Array.TrueForAll(instance.superSources, source => !source.isPlaying);
#endif
        internal static void StopSuper()
        {
            if (instance == null) return;
            foreach (var source in instance.superSources)
            {
                if (source == null) continue;
                source.Stop();
                source.clip = null;
                source.loop = false;
            }
        }

        private static readonly string[] DamageClips =
        {
            "sfx_player_damage_crack_level1",
            "sfx_player_damage_crack_level2",
            "sfx_player_damage_crack_level3",
            "sfx_player_damage_crack_level4"
        };

        internal static void PlayDamage(int remainingMasks)
        {
            Play(DamageClips[Mathf.Clamp(remainingMasks, 1, DamageClips.Length) - 1]);
        }

        internal string MissingParryClips()
        {
            string[] expected =
            {
                "sfx_player_parry_slap_01", "sfx_player_parry_slap_02",
                "sfx_player_parry_axe_01", "sfx_player_parry_axe_02", "sfx_player_parry_axe_03",
                "sfx_player_parry_power_increment_p1", "sfx_player_parry_power_up_hit_01",
                "sfx_player_parry_power_up_hit_02", "sfx_player_parry_power_up_full", "sfx_player_health_up"
            };
            return string.Join(", ", expected.Where(name => !loadedClips.ContainsKey(name)));
        }

        internal static void PlayParryMeter(bool full)
        {
            if (full && TryPlayVariation("sfx_player_parry_power_up_full")) return;
            if (!TryPlayVariation("sfx_player_parry_power_increment_p1"))
                PlayVariation("sfx_player_parry_power_up_hit");
        }

        internal static void Play(string clipName, float volumeMultiplier = 1f)
        {
            if (instance == null || instance.sfxSources == null) return;
            if (GameManager.instance != null && GameManager.instance.isPaused) return;

            clipName = clipName.Replace(".wav", "");
            var clip = instance.GetClip(clipName);
            if (clip != null)
            {
                var src = instance.sfxSources[instance.sourceIndex];
                instance.sourceIndex = (instance.sourceIndex + 1) % PoolSize;
                src.pitch = 1.0f; // Authentic Cuphead pitch (no artificial variation)
                src.PlayOneShot(clip, src.volume * volumeMultiplier);
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveOriginAudio("one-shot", clip, src.pitch);
#endif
            }
        }

        private static float nextVariationDiagAt;
        private static int variationDiagRemaining = 32;

        internal static void PlayVariation(string groupPrefix, float volumeMultiplier = 1f)
        {
            if (TryPlayVariation(groupPrefix, volumeMultiplier)) return;
            var mod = ModEntry.Instance;
            if (mod == null || !mod.EnableDiagnostics.Value || variationDiagRemaining <= 0 || Time.unscaledTime < nextVariationDiagAt)
                return;
            variationDiagRemaining--;
            nextVariationDiagAt = Time.unscaledTime + 2f;
            string reason = instance == null || instance.sfxSources == null ? "audio_uninitialized" :
                GameManager.instance != null && GameManager.instance.isPaused ? "paused" : "clip_missing";
            mod.Log($"CH_AUDIO_VARIATION_SKIPPED group={groupPrefix} reason={reason}");
        }

        internal static bool TryPlayVariation(string groupPrefix, float volumeMultiplier = 1f)
        {
            if (instance == null || instance.sfxSources == null) return false;
            if (GameManager.instance != null && GameManager.instance.isPaused) return false;

            groupPrefix = groupPrefix.Replace(".wav", "");
            AudioClip clip = null;

            if (instance.variationGroups.TryGetValue(groupPrefix, out var list) && list.Count > 0)
            {
                clip = list[UnityEngine.Random.Range(0, list.Count)];
            }
            else
            {
                clip = instance.GetClip(groupPrefix);
            }

            if (clip != null)
            {
                var src = instance.sfxSources[instance.sourceIndex];
                instance.sourceIndex = (instance.sourceIndex + 1) % PoolSize;
                src.pitch = 1.0f; // Authentic Cuphead pitch (no artificial variation)
                src.PlayOneShot(clip, src.volume * volumeMultiplier);
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveOriginAudio("one-shot", clip, src.pitch);
#endif
                return true;
            }
            return false;
        }

        private AudioClip GetClip(string name)
        {
            if (loadedClips.TryGetValue(name, out var clip)) return clip;
            foreach (var kvp in loadedClips)
            {
                if (kvp.Key.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                {
                    loadedClips[name] = kvp.Value;
                    return kvp.Value;
                }
            }
            return null;
        }

        public void Dispose()
        {
            StopSuper();
            StopFiringLoop();
            if (audioHost != null)
            {
                UnityEngine.Object.Destroy(audioHost);
                audioHost = null;
            }
#if !CUPHEAD_STATIC
            // Groups own the clips. loadedClips can hold multiple name aliases for a clip.
            foreach (var group in variationGroups.Values)
                foreach (var clip in group)
                    if (clip != null) UnityEngine.Object.Destroy(clip);
#endif
            loadedClips.Clear();
            variationGroups.Clear();
            if (instance == this) instance = null;
        }
    }
}
