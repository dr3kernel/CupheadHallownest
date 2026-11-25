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
    internal sealed class AudioManager : IDisposable
    {
        private static AudioManager instance;
        internal static AudioManager Instance => instance;

        private readonly string audioDir;
        private readonly Dictionary<string, AudioClip> loadedClips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<AudioClip>> variationGroups = new Dictionary<string, List<AudioClip>>(StringComparer.OrdinalIgnoreCase);

        private GameObject audioHost;
        private AudioSource[] sfxSources;
        private AudioSource firingLoopSource;
        private AudioSource chargeLoopSource;
        private readonly AudioSource[] superSources = new AudioSource[2];
        private int sourceIndex = 0;
        private const int PoolSize = 14;

        private string currentFiringWeapon = null;
        private bool isChargeReadyPlayed = false;

        internal AudioManager(string rootDir)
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

            // Dedicated AudioSource for Charge weapon winding
            chargeLoopSource = audioHost.AddComponent<AudioSource>();
            chargeLoopSource.playOnAwake = false;
            chargeLoopSource.spatialBlend = 0f;
            chargeLoopSource.loop = true;
            chargeLoopSource.volume = 0.85f;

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
            if (!Directory.Exists(audioDir)) return;

            string[] files = Directory.GetFiles(audioDir, "*.wav");
            foreach (var file in files)
            {
                try
                {
                    string clipName = Path.GetFileNameWithoutExtension(file);
                    byte[] data = File.ReadAllBytes(file);
                    var clip = DecodeWav(data, clipName);
                    if (clip != null)
                    {
                        loadedClips[clipName] = clip;

                        // Group variations (e.g. sfx_player_weapon_boomerang_001 -> sfx_player_weapon_boomerang)
                        string groupKey = StripTrailingNumbers(clipName);
                        if (!variationGroups.TryGetValue(groupKey, out var list))
                        {
                            list = new List<AudioClip>();
                            variationGroups[groupKey] = list;
                        }
                        list.Add(clip);
                    }
                }
                catch { }
            }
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
            if (data == null || data.Length < 44) return null;
            if (data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F') return null;
            if (data[8] != 'W' || data[9] != 'A' || data[10] != 'V' || data[11] != 'E') return null;

            int pos = 12;
            int channels = 1;
            int frequency = 48000;
            byte[] pcmData = null;

            while (pos + 8 <= data.Length)
            {
                string chunkId = System.Text.Encoding.ASCII.GetString(data, pos, 4);
                int chunkSize = BitConverter.ToInt32(data, pos + 4);

                if (chunkId == "fmt ")
                {
                    channels = BitConverter.ToInt16(data, pos + 8 + 2);
                    frequency = BitConverter.ToInt32(data, pos + 8 + 4);
                }
                else if (chunkId == "data")
                {
                    pcmData = new byte[chunkSize];
                    Buffer.BlockCopy(data, pos + 8, pcmData, 0, Mathf.Min(chunkSize, data.Length - (pos + 8)));
                    break;
                }

                pos += 8 + chunkSize;
                if (chunkSize % 2 != 0) pos++;
            }

            if (pcmData == null) return null;

            int sampleCount = pcmData.Length / 2;
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                short val = BitConverter.ToInt16(pcmData, i * 2);
                samples[i] = val / 32768.0f;
            }

            AudioClip clip = AudioClip.Create(name, sampleCount / channels, channels, frequency, false);
            clip.SetData(samples, 0);
            return clip;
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

            if (loopClip != null)
            {
                instance.firingLoopSource.clip = loopClip;
                instance.firingLoopSource.Play();
            }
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
                case "Roundabout":
                    PlayVariation("sfx_player_weapon_boomerang");
                    break;
                case "Lobber":
                    PlayVariation("sfx_player_weapon_bouncer");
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
                    PlayVariation("sfx_player_weapon_exploder_fire");
                    break;
                case "Chaser":
                    Play("sfx_player_weapon_homing_fire_start_001");
                    break;
                case "Charge":
                    PlayVariation("sfx_player_weapon_charge_full_fireball");
                    break;
                case "Crackshot":
                    PlayVariation("sfx_player_weapon_crackshot_turret_shoot");
                    break;
                default:
                    PlayVariation("sfx_player_weapon_exploder_fire");
                    break;
            }
        }

        // ==========================================
        //  PROJECTILE IMPACT & ENEMY HIT AUDIO
        // ==========================================
        internal static void PlayImpact(string weapon, bool isEX = false)
        {
            if (instance == null) return;
            if (isEX)
            {
                if (weapon == "Peashooter") PlayVariation("sfx_player_weapon_peashoot_ex_impact");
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
        }

#if ATHENA_VERIFICATION
        internal static bool SuperAudioStopped => instance == null ||
            (!instance.superSources[0].isPlaying && !instance.superSources[1].isPlaying);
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
                src.pitch = UnityEngine.Random.Range(0.96f, 1.04f); // Subtle organic pitch variation
                src.PlayOneShot(clip, src.volume * volumeMultiplier);
            }
        }

        internal static void PlayVariation(string groupPrefix, float volumeMultiplier = 1f)
        {
            TryPlayVariation(groupPrefix, volumeMultiplier);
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
                src.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                src.PlayOneShot(clip, src.volume * volumeMultiplier);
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
            if (chargeLoopSource != null) chargeLoopSource.Stop();
            if (audioHost != null)
            {
                UnityEngine.Object.Destroy(audioHost);
                audioHost = null;
            }
            loadedClips.Clear();
            variationGroups.Clear();
            if (instance == this) instance = null;
        }
    }
}
