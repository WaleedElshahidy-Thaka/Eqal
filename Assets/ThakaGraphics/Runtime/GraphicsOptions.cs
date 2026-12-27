using System;
using System.Collections.Generic;
using UnityEngine;

namespace Thaka.Graphics
{
    // Everything a graphics settings menu needs: preset, resolution, display mode and frame-rate limit.
    // The menu edits pending values; Apply() puts them into effect and saves them, DiscardChanges() goes back to the applied ones.
    // Each setting is offered as a value, an index and a list of labels, so any dropdown (uGUI, TextMeshPro, UI Toolkit) binds in a line.
    // The saved settings are applied before the first scene loads, so a project needs no startup code.
    public static class GraphicsOptions
    {
        const string SaveKey = "Thaka.Graphics.Options";
        // 2: Very Low was added below Low, so saved presets from Low up moved one index.
        const int SaveVersion = 2;
        const string PresetArgument = "--graphics=";

        [Serializable]
        struct Values : IEquatable<Values>
        {
            public int version;
            public GraphicsPreset preset;
            // 0 = the screen's own resolution.
            public int width;
            public int height;
            public FullScreenMode fullScreenMode;
            public int fpsLimit;

            public bool Equals(Values other) =>
                preset == other.preset && width == other.width && height == other.height &&
                fullScreenMode == other.fullScreenMode && fpsLimit == other.fpsLimit;
        }

        static readonly GraphicsPreset[] presets =
            { GraphicsPreset.Auto, GraphicsPreset.VeryLow, GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High };

        static bool loaded;
        static Values applied;
        static Values pending;
        static FullScreenMode startupFullScreenMode;
        static List<Vector2Int> resolutions;

        // Raised when a pending or applied value changes, and when the active preset changes (e.g. Auto lowered for frame rate).
        public static event Action Changed;

        static ThakaGraphicsSettings Settings => ThakaGraphicsSettings.Load();

        // ---------------------------------------------------------------- Preset

        public static IReadOnlyList<GraphicsPreset> Presets => presets;

        // "Auto (Medium)", "Very Low", "Low", "Medium", "High".
        public static List<string> PresetLabels
        {
            get
            {
                var labels = new List<string>(presets.Length);
                foreach (var preset in presets)
                    labels.Add(PresetLabel(preset));
                return labels;
            }
        }

        public static string PresetLabel(GraphicsPreset preset) =>
            preset == GraphicsPreset.Auto ? $"Auto ({GraphicsPresets.NameOf(Recommender.RecommendedPreset)})" : GraphicsPresets.NameOf(preset);

        public static GraphicsPreset Preset
        {
            get { EnsureLoaded(); return pending.preset; }
            set { EnsureLoaded(); if (pending.preset != value) { pending.preset = value; Changed?.Invoke(); } }
        }

        public static int PresetIndex
        {
            get => Array.IndexOf(presets, Preset);
            set => Preset = presets[Mathf.Clamp(value, 0, presets.Length - 1)];
        }

        // The preset running right now. With Auto, the one the recommender picked.
        public static GraphicsPreset ActivePreset => GraphicsPresets.PresetOf(QualitySettings.GetQualityLevel());

        // ---------------------------------------------------------------- Resolution and display mode

        // Only desktop players (and the editor, for testing menus) let a game choose its resolution. Hide those rows elsewhere.
        public static bool IsResolutionSupported => Application.platform is
            RuntimePlatform.WindowsPlayer or RuntimePlatform.OSXPlayer or RuntimePlatform.LinuxPlayer or
            RuntimePlatform.WindowsEditor or RuntimePlatform.OSXEditor or RuntimePlatform.LinuxEditor;

        // Largest first, without duplicates for different refresh rates.
        public static IReadOnlyList<Vector2Int> Resolutions
        {
            get
            {
                EnsureLoaded();
                return resolutions ??= FindResolutions();
            }
        }

        public static List<string> ResolutionLabels
        {
            get
            {
                var labels = new List<string>();
                foreach (var r in Resolutions)
                    labels.Add($"{r.x} × {r.y}");
                return labels;
            }
        }

        public static Vector2Int Resolution
        {
            get { EnsureLoaded(); return ResolutionOf(pending); }
            set
            {
                EnsureLoaded();
                if (value == ResolutionOf(pending))
                    return;
                pending.width = value.x;
                pending.height = value.y;
                Changed?.Invoke();
            }
        }

        public static int ResolutionIndex
        {
            get => IndexOf(Resolutions, Resolution);
            set
            {
                var list = Resolutions;
                if (list.Count > 0)
                    Resolution = list[Mathf.Clamp(value, 0, list.Count - 1)];
            }
        }

        // The screen's own resolution: the monitor's current mode, which in windowed mode is the desktop's.
        public static Vector2Int NativeResolution => new(Screen.currentResolution.width, Screen.currentResolution.height);

        // Exclusive fullscreen exists only on Windows.
        public static IReadOnlyList<FullScreenMode> FullScreenModes { get; } =
            Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor
                ? new[] { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed }
                : new[] { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };

        public static List<string> FullScreenModeLabels
        {
            get
            {
                var labels = new List<string>();
                foreach (var mode in FullScreenModes)
                    labels.Add(FullScreenModeLabel(mode));
                return labels;
            }
        }

        public static string FullScreenModeLabel(FullScreenMode mode) => mode switch
        {
            FullScreenMode.ExclusiveFullScreen => "Fullscreen",
            FullScreenMode.FullScreenWindow => "Borderless",
            FullScreenMode.MaximizedWindow => "Maximized window",
            _ => "Windowed",
        };

        public static FullScreenMode FullScreenMode
        {
            get { EnsureLoaded(); return pending.fullScreenMode; }
            set { EnsureLoaded(); if (pending.fullScreenMode != value) { pending.fullScreenMode = value; Changed?.Invoke(); } }
        }

        public static int FullScreenModeIndex
        {
            get => IndexOf(FullScreenModes, FullScreenMode);
            set => FullScreenMode = FullScreenModes[Mathf.Clamp(value, 0, FullScreenModes.Count - 1)];
        }

        // ---------------------------------------------------------------- Frame-rate limit

        public static IReadOnlyList<int> FpsLimits => Settings.fpsLimits;

        public static List<string> FpsLimitLabels
        {
            get
            {
                var labels = new List<string>();
                foreach (int limit in FpsLimits)
                    labels.Add(FrameRateLimit.Label(limit));
                return labels;
            }
        }

        // A frame rate, or FrameRateLimit.Unlimited (0).
        public static int FpsLimit
        {
            get { EnsureLoaded(); return pending.fpsLimit; }
            set { EnsureLoaded(); if (pending.fpsLimit != value) { pending.fpsLimit = value; Changed?.Invoke(); } }
        }

        public static int FpsLimitIndex
        {
            get => IndexOf(FpsLimits, FpsLimit);
            set
            {
                var list = FpsLimits;
                if (list.Count > 0)
                    FpsLimit = list[Mathf.Clamp(value, 0, list.Count - 1)];
            }
        }

        // ---------------------------------------------------------------- Apply, discard, reset

        public static bool HasUnappliedChanges
        {
            get { EnsureLoaded(); return !pending.Equals(applied); }
        }

        // Puts the pending values into effect and saves them.
        public static void Apply()
        {
            EnsureLoaded();
            var previous = applied;
            applied = pending;
            ApplyValues(applied, previous, startup: false);
            Save();
            Changed?.Invoke();
        }

        public static void DiscardChanges()
        {
            EnsureLoaded();
            if (pending.Equals(applied))
                return;
            pending = applied;
            Changed?.Invoke();
        }

        // Sets the pending values to the defaults (Auto preset, the screen's resolution, the default frame-rate limit). Apply() commits them.
        public static void ResetToDefaults()
        {
            EnsureLoaded();
            pending = Defaults();
            Changed?.Invoke();
        }

        // Applies the saved settings, or the defaults on first launch. Runs by itself at startup unless the settings asset turns that off.
        public static void ApplySaved()
        {
            EnsureLoaded();
            pending = applied;
            ApplyValues(applied, applied, startup: true);
            Changed?.Invoke();
        }

        // Forgets the player's saved choices, as on a fresh install. Takes effect on the next ApplySaved() or launch.
        public static void ClearSaved()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            loaded = false;
            resolutions = null;
        }

        // ---------------------------------------------------------------- Internals

        static void ApplyValues(Values values, Values previous, bool startup)
        {
            if (startup || values.preset != previous.preset)
            {
                if (values.preset == GraphicsPreset.Auto)
                {
                    Recommender.Apply();
                }
                else
                {
                    Recommender.StopWatching();
                    int level = GraphicsPresets.LevelOf(values.preset);
                    if (QualitySettings.GetQualityLevel() != level)
                        QualitySettings.SetQualityLevel(level, true);
                }
            }

            // Also after the preset, because each quality level carries its own vSync setting, which the limit turns off.
            FrameRateLimit.Apply(values.fpsLimit);

            bool screenChanged = ResolutionOf(values) != ResolutionOf(previous) || values.fullScreenMode != previous.fullScreenMode;
            bool savedScreen = values.width > 0 || values.fullScreenMode != startupFullScreenMode;
            if (IsResolutionSupported && (startup ? savedScreen : screenChanged))
            {
                var r = ResolutionOf(values);
                Screen.SetResolution(r.x, r.y, values.fullScreenMode);
            }
        }

        static void EnsureLoaded()
        {
            if (loaded)
                return;
            loaded = true;
            startupFullScreenMode = Screen.fullScreenMode;
            applied = Defaults();

            string json = PlayerPrefs.GetString(SaveKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var saved = JsonUtility.FromJson<Values>(json);
                    // The old Low is today's Very Low (index 0, unchanged); Medium and High moved up one.
                    if (saved.version < 2 && saved.preset > GraphicsPreset.VeryLow)
                        saved.preset++;
                    if (Enum.IsDefined(typeof(GraphicsPreset), saved.preset))
                        applied.preset = saved.preset;
                    if (saved.width > 0 && saved.height > 0)
                    {
                        applied.width = saved.width;
                        applied.height = saved.height;
                    }
                    if (IndexOf(FullScreenModes, saved.fullScreenMode) >= 0)
                        applied.fullScreenMode = saved.fullScreenMode;
                    // A limit removed from the list in an update falls back to the default.
                    if (IndexOf(FpsLimits, saved.fpsLimit) >= 0)
                        applied.fpsLimit = saved.fpsLimit;
                }
                catch (ArgumentException e)
                {
                    Debug.LogWarning($"[Thaka Graphics] Ignored unreadable saved settings: {e.Message}");
                }
            }
            if (TryReadPresetArgument(out var preset) && preset != applied.preset)
            {
                applied.preset = preset;
                Save();
            }
            pending = applied;
        }

        // A launcher can pick the preset with --graphics=Auto|VeryLow|Low|Medium|High, which becomes the player's choice.
        // Any other value keeps the saved one.
        static bool TryReadPresetArgument(out GraphicsPreset preset)
        {
            preset = default;
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (!arg.StartsWith(PresetArgument, StringComparison.OrdinalIgnoreCase))
                    continue;
                string name = arg.Substring(PresetArgument.Length);
                // Enum.TryParse also takes numbers, which aren't part of the argument.
                return !int.TryParse(name, out _) && Enum.TryParse(name, true, out preset) && Enum.IsDefined(typeof(GraphicsPreset), preset);
            }
            return false;
        }

        static Values Defaults() => new()
        {
            version = SaveVersion,
            preset = GraphicsPreset.Auto,
            fullScreenMode = IndexOf(FullScreenModes, startupFullScreenMode) >= 0 ? startupFullScreenMode : FullScreenModes[0],
            fpsLimit = Settings.defaultFpsLimit,
        };

        static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(applied));
            PlayerPrefs.Save();
        }

        static Vector2Int ResolutionOf(Values values) => values.width > 0 ? new Vector2Int(values.width, values.height) : NativeResolution;

        static List<Vector2Int> FindResolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (r.height >= Settings.minimumResolutionHeight && !list.Contains(size))
                    list.Add(size);
            }
            // The screen's own and the saved resolution are always offered, so the menu can show what's in use.
            foreach (var size in new[] { NativeResolution, ResolutionOf(applied) })
            {
                if (size.x > 0 && !list.Contains(size))
                    list.Add(size);
            }
            list.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
            return list;
        }

        static int IndexOf<T>(IReadOnlyList<T> list, T value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (EqualityComparer<T>.Default.Equals(list[i], value))
                    return i;
            }
            return -1;
        }

        // The player's limit has to survive every quality level change, including the frame-rate watcher's.
        static void OnQualityLevelChanged(int previous, int current)
        {
            // Calibration measures every level uncapped and restores the limit itself.
            if (loaded && !CalibrationRunner.IsRunning)
                FrameRateLimit.Apply(applied.fpsLimit);
            Changed?.Invoke();
        }

        // Clears state left from the last play session when the editor skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            loaded = false;
            resolutions = null;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OnGameStart()
        {
            if (!Recommender.IsSupported)
                return;
            // Removed first so a second subscription can't pile up when the editor skips domain reloads.
            QualitySettings.activeQualityLevelChanged -= OnQualityLevelChanged;
            QualitySettings.activeQualityLevelChanged += OnQualityLevelChanged;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            if (Settings.applyOnStartup)
                ApplySaved();
        }

        // Without this, an editor that skips domain reloads would keep reacting to quality changes after Play mode.
        static void OnQuitting()
        {
            QualitySettings.activeQualityLevelChanged -= OnQualityLevelChanged;
            Application.quitting -= OnQuitting;
        }
    }
}
