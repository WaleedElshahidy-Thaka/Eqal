using System;
using System.Collections.Generic;
using UnityEngine;

namespace Thaka.Graphics
{
    // Turns measured hardware into one score from 0 (weakest) to 1 (strongest), then into a quality level.
    // Pure functions, so the editor can rescore calibration reports with the current settings.
    public static class Scoring
    {
        public static float Score(HardwareProfile hardware, float gpuTestPasses, ThakaGraphicsSettings settings, out string limitedBy)
        {
            if (hardware.IsSoftwareRenderer())
            {
                limitedBy = "software renderer";
                return 0f;
            }

            float score = GpuScore(hardware, gpuTestPasses, settings, out limitedBy);

            // Integrated GPUs use system memory, which the next cap already covers.
            if (!hardware.IsIntegratedGpu() && hardware.videoMemoryMB > 0)
                Cap(ref score, ref limitedBy, LogScale(hardware.videoMemoryMB, settings.videoMemoryForZeroMB, settings.videoMemoryForFullMB), "video memory");
            if (hardware.systemMemoryMB > 0)
                Cap(ref score, ref limitedBy, SystemMemoryScore(hardware, settings), "system memory");
            if (hardware.cpuThreads > 0)
                Cap(ref score, ref limitedBy, LinearScale(hardware.cpuThreads, settings.cpuThreadsForZero, settings.cpuThreadsForFull), "CPU threads");

            if (hardware.onBattery && !hardware.isMobile && settings.onBatteryPenalty > 0f)
            {
                score = Mathf.Max(0f, score - settings.onBatteryPenalty);
                limitedBy += ", on battery";
            }
            return score;
        }

        public static int LevelForScore(float score, IList<float> cutoffs, int levelCount)
        {
            if (levelCount <= 1)
                return 0;
            if (cutoffs != null && cutoffs.Count == levelCount - 1)
            {
                int level = 0;
                while (level < cutoffs.Count && score >= cutoffs[level])
                    level++;
                return level;
            }
            return Mathf.Min(levelCount - 1, Mathf.FloorToInt(score * levelCount));
        }

        public static List<float> EvenCutoffs(int levelCount)
        {
            var cutoffs = new List<float>();
            for (int level = 1; level < levelCount; level++)
                cutoffs.Add((float)level / levelCount);
            return cutoffs;
        }

        static float GpuScore(HardwareProfile hardware, float gpuTestPasses, ThakaGraphicsSettings settings, out string limitedBy)
        {
            foreach (var gpuOverride in settings.gpuOverrides)
            {
                if (!string.IsNullOrEmpty(gpuOverride.namePart) && hardware.gpuName != null &&
                    hardware.gpuName.IndexOf(gpuOverride.namePart, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    limitedBy = $"GPU override \"{gpuOverride.namePart}\"";
                    return gpuOverride.score;
                }
            }

            if (gpuTestPasses > 0f)
            {
                limitedBy = "GPU speed";
                return hardware.isMobile
                    ? LogScale(gpuTestPasses, settings.mobilePassesForZero, settings.mobilePassesForFull)
                    : LogScale(gpuTestPasses, settings.passesForZero, settings.passesForFull);
            }

            // A phone's video memory number says nothing about its GPU, but the memory a phone ships with follows its class.
            if (hardware.isMobile)
            {
                limitedBy = "phone GPU (from memory)";
                return SystemMemoryScore(hardware, settings);
            }

            // Without the test, video memory is the best single hint of GPU speed, nudged by what the GPU supports.
            float score = LogScale(hardware.videoMemoryMB, settings.videoMemoryForZeroMB, settings.videoMemoryForFullWithoutTestMB);
            limitedBy = "GPU (from video memory)";
            if (hardware.supportsRayTracing && score < settings.rayTracingMinScore)
            {
                score = settings.rayTracingMinScore;
                limitedBy = "GPU (from ray tracing support)";
            }
            if (hardware.IsIntegratedGpu() && score > settings.integratedGpuMaxScore)
            {
                score = settings.integratedGpuMaxScore;
                limitedBy = "integrated GPU";
            }
            return score;
        }

        static float SystemMemoryScore(HardwareProfile hardware, ThakaGraphicsSettings settings) => hardware.isMobile
            ? LogScale(hardware.systemMemoryMB, settings.mobileSystemMemoryForZeroMB, settings.mobileSystemMemoryForFullMB)
            : LogScale(hardware.systemMemoryMB, settings.systemMemoryForZeroMB, settings.systemMemoryForFullMB);

        static void Cap(ref float score, ref string limitedBy, float cap, string reason)
        {
            if (cap >= score)
                return;
            score = cap;
            limitedBy = reason;
        }

        // Doubling a resource matters about as much at the low end as at the high end.
        static float LogScale(float value, float zero, float full)
        {
            if (value <= 0f || zero <= 0f || full <= zero)
                return 0f;
            return Mathf.Clamp01(Mathf.InverseLerp(Mathf.Log(zero), Mathf.Log(full), Mathf.Log(value)));
        }

        static float LinearScale(float value, float zero, float full) => full <= zero ? 1f : Mathf.Clamp01(Mathf.InverseLerp(zero, full, value));
    }
}
