using System;
using UnityEngine;

namespace Thaka.Graphics
{
    public enum GraphicsPreset
    {
        // The recommender's pick for this machine.
        Auto = -1,
        VeryLow = 0,
        Low = 1,
        Medium = 2,
        High = 3,
    }

    // Maps presets to the project's quality levels. Tools > Thaka Graphics generates levels named exactly Very Low, Low,
    // Medium and High; a project without them still works, with the presets spread evenly from its lowest to its highest level.
    public static class GraphicsPresets
    {
        public static readonly string[] LevelNames = { "Very Low", "Low", "Medium", "High" };

        public static bool AreGenerated => AreGeneratedIn(QualitySettings.names);

        public static bool AreGeneratedIn(string[] levelNames) =>
            levelNames.Length == LevelNames.Length && Array.TrueForAll(LevelNames, n => Array.IndexOf(levelNames, n) >= 0);

        public static string NameOf(GraphicsPreset preset) => preset == GraphicsPreset.Auto ? "Auto" : LevelNames[(int)preset];

        // The quality level a preset selects. Auto is the recommended level.
        public static int LevelOf(GraphicsPreset preset) =>
            preset == GraphicsPreset.Auto ? Recommender.RecommendedLevel : LevelOf(preset, QualitySettings.names);

        public static int LevelOf(GraphicsPreset preset, string[] levelNames)
        {
            if (preset == GraphicsPreset.Auto)
                throw new ArgumentException("Auto has no fixed level; use the recommender.", nameof(preset));
            int index = Array.IndexOf(levelNames, LevelNames[(int)preset]);
            if (index >= 0)
                return index;
            int last = Mathf.Max(0, levelNames.Length - 1);
            return Mathf.RoundToInt((float)preset * last / Highest);
        }

        public static GraphicsPreset PresetOf(int level) => PresetOf(level, QualitySettings.names);

        public static GraphicsPreset PresetOf(int level, string[] levelNames)
        {
            if (level >= 0 && level < levelNames.Length)
            {
                int named = Array.IndexOf(LevelNames, levelNames[level]);
                if (named >= 0)
                    return (GraphicsPreset)named;
            }
            int last = levelNames.Length - 1;
            if (last <= 0)
                return GraphicsPreset.VeryLow;
            return (GraphicsPreset)Mathf.Clamp(Mathf.RoundToInt((float)level * Highest / last), 0, Highest);
        }

        const int Highest = (int)GraphicsPreset.High;
    }
}
