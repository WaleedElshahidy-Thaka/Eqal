using System;
using System.Collections.Generic;
using UnityEngine;

namespace Thaka.Graphics
{
    // A project tunes the package with one of these named ThakaGraphicsSettings in any Resources folder
    // (Tools > Thaka Graphics creates it). Without one, the defaults below are used.
    public class ThakaGraphicsSettings : ScriptableObject
    {
        public const string ResourceName = "ThakaGraphicsSettings";

        [Serializable]
        public class GpuOverride
        {
            [Tooltip("Part of the GPU name, e.g. \"GTX 1050\".")]
            public string namePart;
            [Range(0f, 1f)] public float score;
        }

        [Header("Menu")]
        [Tooltip("Apply saved settings before the first scene. Off = call GraphicsOptions.ApplySaved() yourself.")]
        public bool applyOnStartup = true;
        [Tooltip("Offered in this order.")]
        [FpsLimit] public List<int> fpsLimits = new() { 30, 60, 120, 144, FrameRateLimit.Unlimited };
        [Tooltip("Until the player picks one.")]
        [FpsLimit] public int defaultFpsLimit = 60;
        [Tooltip("Native is always offered.")]
        public int minimumResolutionHeight = 720;

        [Header("Recommendation")]
        [Tooltip("The score each quality level starts at, from the second level up (Low, Medium, High): one fewer than the levels. Empty = even split.")]
        public List<float> levelCutoffs = new();

        [Header("GPU test")]
        public bool runGpuTest = true;
        [Tooltip("Passes per frame that score 0 (Intel UHD 620: ~0.3).")]
        public float passesForZero = 0.25f;
        [Tooltip("Passes per frame that score 1 (RTX 3060 Laptop: ~7, RTX 4090: ~25).")]
        public float passesForFull = 25f;

        [Header("Hardware limits")]
        [Tooltip("Fixed GPU scores by name.")]
        public List<GpuOverride> gpuOverrides = new();
        public int videoMemoryForZeroMB = 512;
        public int videoMemoryForFullMB = 6144;
        [Tooltip("Used when the GPU test can't run.")]
        public int videoMemoryForFullWithoutTestMB = 12288;
        [Tooltip("Used when the GPU test can't run.")]
        [Range(0f, 1f)] public float integratedGpuMaxScore = 0.2f;
        [Tooltip("Used when the GPU test can't run.")]
        [Range(0f, 1f)] public float rayTracingMinScore = 0.5f;
        public int systemMemoryForZeroMB = 2048;
        public int systemMemoryForFullMB = 12288;
        public int cpuThreadsForZero = 1;
        public int cpuThreadsForFull = 8;
        [Tooltip("Laptops only: phones and tablets are always on battery.")]
        [Range(0f, 1f)] public float onBatteryPenalty = 0.1f;

        [Header("Phones and tablets")]
        [Tooltip("GPU test passes per frame that score 0 on a phone or tablet, whose GPUs are far slower than a PC's.")]
        public float mobilePassesForZero = 0.03f;
        [Tooltip("GPU test passes per frame that score 1 on a phone or tablet.")]
        public float mobilePassesForFull = 3f;
        [Tooltip("Phones report a bit less than they're sold with (8 GB shows as about 7.5).")]
        public int mobileSystemMemoryForZeroMB = 2048;
        public int mobileSystemMemoryForFullMB = 8192;

        [Header("Frame-rate watcher (Auto only)")]
        [Tooltip("Lower the preset when the game runs too slowly.")]
        public bool watchFrameRate = true;
        [Tooltip("Also the calibration target. A lower player limit lowers it.")]
        public float targetFps = 60f;
        public float watchMinutes = 10f;
        public float checkSeconds = 5f;
        [Tooltip("Slow checks in a row before lowering.")]
        public int slowChecksToLower = 3;
        [Tooltip("Slow = below this fraction of the target.")]
        [Range(0.5f, 1f)] public float slowFpsFraction = 0.85f;
        public int maxLevelsToLower = 1;

        [Header("Calibration")]
        public float calibrationWarmupSeconds = 3f;
        public float calibrationSecondsPerLevel = 10f;

        static ThakaGraphicsSettings defaults;

        public static ThakaGraphicsSettings Load()
        {
            var asset = Resources.Load<ThakaGraphicsSettings>(ResourceName);
            if (asset != null)
                return asset;
            if (defaults == null)
            {
                defaults = CreateInstance<ThakaGraphicsSettings>();
                defaults.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaults;
        }
    }
}
