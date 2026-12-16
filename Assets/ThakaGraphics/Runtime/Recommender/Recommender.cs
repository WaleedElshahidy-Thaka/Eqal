using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Thaka.Graphics
{
    // Picks one of the project's quality levels for this machine. The GPU test runs once per hardware setup and is saved,
    // so later launches only rescore, which also picks up new cutoffs shipped in an update.
    // GraphicsOptions uses it for the Auto preset; most projects never need to call it directly.
    public static class Recommender
    {
        const string Prefix = "Thaka.Graphics.";
        const string FingerprintKey = Prefix + "Fingerprint";
        const string GpuTestKey = Prefix + "GpuTestPasses";
        const string LoweredToKey = Prefix + "LoweredTo";

        static Recommendation current;

        // Raised when the frame-rate watcher lowers the quality level.
        public static event Action<Recommendation> LevelLowered;

        public static ThakaGraphicsSettings Settings => ThakaGraphicsSettings.Load();

        // Dedicated servers and batch mode draw nothing, so there is nothing to recommend.
        public static bool IsSupported => !Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public static Recommendation Current => current ??= Detect(false);

        public static int RecommendedLevel => IsSupported ? Current.Level : QualitySettings.GetQualityLevel();

        public static GraphicsPreset RecommendedPreset => GraphicsPresets.PresetOf(RecommendedLevel);

        public static Recommendation Detect(bool rerunGpuTest)
        {
            var hardware = HardwareProfile.Read();
            var settings = Settings;

            if (PlayerPrefs.GetString(FingerprintKey, "") != hardware.Fingerprint())
            {
                PlayerPrefs.DeleteKey(GpuTestKey);
                PlayerPrefs.DeleteKey(LoweredToKey);
                PlayerPrefs.SetString(FingerprintKey, hardware.Fingerprint());
            }
            if (settings.runGpuTest && IsSupported && (rerunGpuTest || !PlayerPrefs.HasKey(GpuTestKey)))
                PlayerPrefs.SetFloat(GpuTestKey, GpuTest.Run());
            PlayerPrefs.Save();

            int levels = QualitySettings.names.Length;
            if (settings.levelCutoffs.Count > 0 && settings.levelCutoffs.Count != levels - 1)
                Debug.LogWarning($"[Thaka Graphics] {settings.levelCutoffs.Count} cutoffs for {levels} quality levels (needs {levels - 1}); the score is split evenly.");

            float passes = settings.runGpuTest ? PlayerPrefs.GetFloat(GpuTestKey, 0f) : 0f;
            current = Build(hardware, passes);
            return current;
        }

        // Sets the recommended level and, when the settings ask for it, watches that the game keeps up.
        public static void Apply()
        {
            if (!IsSupported)
                return;
            if (QualitySettings.GetQualityLevel() != Current.Level)
                QualitySettings.SetQualityLevel(Current.Level, true);
            Debug.Log($"[Thaka Graphics] {Current.Hardware} -> {Current}");
            if (Settings.watchFrameRate)
                FrameRateWatcher.Begin();
        }

        public static void StopWatching() => FrameRateWatcher.Stop();

        // As on a fresh install: the GPU test runs again and any lowering for frame rate is forgotten.
        public static void ForgetSavedResults()
        {
            foreach (var key in new[] { FingerprintKey, GpuTestKey, LoweredToKey })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            current = null;
        }

        internal static bool LowerOneLevel()
        {
            int level = QualitySettings.GetQualityLevel();
            if (level <= 0)
                return false;

            level--;
            PlayerPrefs.SetString(LoweredToKey, QualitySettings.names[level]);
            PlayerPrefs.Save();
            current = Build(Current.Hardware, Current.GpuTestPasses);
            QualitySettings.SetQualityLevel(level, true);
            Debug.Log($"[Thaka Graphics] the frame rate stayed low, lowered to {current.LevelName}");
            LevelLowered?.Invoke(current);
            return true;
        }

        static Recommendation Build(HardwareProfile hardware, float gpuTestPasses)
        {
            var settings = Settings;
            float score = Scoring.Score(hardware, gpuTestPasses, settings, out string limitedBy);
            int level = Scoring.LevelForScore(score, settings.levelCutoffs, QualitySettings.names.Length);

            // Saved by name, so adding or reordering quality levels can't point it at the wrong one.
            int loweredTo = Array.IndexOf(QualitySettings.names, PlayerPrefs.GetString(LoweredToKey, ""));
            bool lowered = loweredTo >= 0 && loweredTo < level;
            if (lowered)
            {
                level = loweredTo;
                limitedBy = "a low frame rate in play";
            }
            return new Recommendation(hardware, gpuTestPasses, score, limitedBy, level, lowered);
        }

        // Clears state left from the last play session when the editor skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => current = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OnGameStart()
        {
            if (IsSupported)
                CalibrationRunner.StartFromCommandLine();
        }
    }
}
