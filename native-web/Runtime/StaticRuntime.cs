using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CupheadHallownest
{
    internal static class StaticBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (ModEntry.Instance != null) return;
            var root = new GameObject("CupheadHallownest");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<ModEntry>();
        }
    }

    internal static class PluginVersion
    {
        internal const string Value = "1.0.0-static";
    }

    internal sealed class StaticLog
    {
        internal void LogInfo(object message) => Debug.Log(message);
        internal void LogWarning(object message) => Debug.LogWarning(message);
        internal void LogError(object message) => Debug.LogError(message);
    }

    internal sealed class ConfigEntry<T>
    {
        internal T Value { get; set; }
    }

    internal sealed class ConfigFile
    {
        [Serializable]
        private sealed class Setting
        {
            public string key;
            public string value;
        }

        [Serializable]
        private sealed class Settings
        {
            public Setting[] settings;
        }

        private readonly string prefix;
        private readonly List<Action> writers = new List<Action>();
        private readonly Dictionary<string, string> defaults;

        internal ConfigFile(string prefix = null)
        {
            this.prefix = prefix;
            if (prefix != null) return;
            defaults = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        internal void LoadDefaults()
        {
            var asset = Resources.Load<TextAsset>("CupheadHallownest/Settings");
            if (asset == null) return;
            var settings = JsonUtility.FromJson<Settings>(asset.text)?.settings;
            if (settings == null) return;
            foreach (var setting in settings)
                if (setting != null && !string.IsNullOrEmpty(setting.key))
                    defaults[setting.key] = setting.value;
        }

        internal ConfigEntry<T> Bind<T>(string section, string name, T fallback, string description = null)
        {
            var entry = new ConfigEntry<T> { Value = fallback };
            string option = section + "." + name;
            string key = prefix + "." + option;
            string stored;
            if (prefix == null) defaults.TryGetValue(option, out stored);
            else stored = PlayerPrefs.GetString(key, "");
            if (stored != null)
            {
                if (typeof(T).IsEnum)
                {
                    try
                    {
                        var value = Enum.Parse(typeof(T), stored, false);
                        if (Enum.IsDefined(typeof(T), value)) entry.Value = (T)value;
                    }
                    catch (ArgumentException) { }
                    catch (OverflowException) { }
                }
                else if (typeof(T) == typeof(bool) && bool.TryParse(stored, out bool flag))
                    entry.Value = (T)(object)flag;
                else if (typeof(T) == typeof(string))
                    entry.Value = (T)(object)stored;
                else if (typeof(T) == typeof(float) &&
                    float.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) &&
                    !float.IsNaN(number) && !float.IsInfinity(number))
                    entry.Value = (T)(object)number;
            }
            if (prefix == null) return entry;
            writers.Add(() => PlayerPrefs.SetString(key, Convert.ToString(entry.Value, CultureInfo.InvariantCulture)));
            return entry;
        }

        internal void Save()
        {
            foreach (var write in writers) write();
            PlayerPrefs.Save();
        }
    }

    internal delegate ref TValue NativeField<TOwner, TValue>(TOwner owner);

    internal static class StaticTrigger<T> where T : MonoBehaviour
    {
        internal static readonly Action<T, Collider2D> Invoke;
        internal static readonly Func<T, bool> Activated;

        static StaticTrigger()
        {
            Bind<BreakableObject>((t, c) => t.OnTriggerEnter2D(c), t => t.activated, ref Invoke, ref Activated);
            Bind<BreakablePoleSimple>((t, c) => t.OnTriggerEnter2D(c), t => t.activated, ref Invoke, ref Activated);
            Bind<VinePlatformCut>((t, c) => t.OnTriggerEnter2D(c), t => t.activated, ref Invoke, ref Activated);
            Bind<BreakableInfectedVine>((t, c) => t.OnTriggerEnter2D(c), t => t.activated, ref Invoke, ref Activated);
            Bind<BridgeLever>((t, c) => t.OnTriggerEnter2D(c), t => t.activated, ref Invoke, ref Activated);
        }

        private static void Bind<TTarget>(Action<TTarget, Collider2D> trigger, Func<TTarget, bool> activated,
            ref Action<T, Collider2D> destination, ref Func<T, bool> state) where TTarget : MonoBehaviour
        {
            if (typeof(T) != typeof(TTarget)) return;
            destination = (Action<T, Collider2D>)(object)trigger;
            state = (Func<T, bool>)(object)activated;
        }
    }
}
