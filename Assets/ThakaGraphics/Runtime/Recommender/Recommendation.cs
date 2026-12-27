using UnityEngine;

namespace Thaka.Graphics
{
    public class Recommendation
    {
        public HardwareProfile Hardware { get; }
        // Zero when the GPU test didn't run.
        public float GpuTestPasses { get; }
        public float Score { get; }
        public string LimitedBy { get; }
        public int Level { get; }
        public bool LoweredForFrameRate { get; }

        public string LevelName => Level < QualitySettings.names.Length ? QualitySettings.names[Level] : "";

        public GraphicsPreset Preset => GraphicsPresets.PresetOf(Level);

        public Recommendation(HardwareProfile hardware, float gpuTestPasses, float score, string limitedBy, int level, bool loweredForFrameRate)
        {
            Hardware = hardware;
            GpuTestPasses = gpuTestPasses;
            Score = score;
            LimitedBy = limitedBy;
            Level = level;
            LoweredForFrameRate = loweredForFrameRate;
        }

        public override string ToString() =>
            $"{LevelName} (score {Score:0.00}, limited by {LimitedBy}, GPU test {(GpuTestPasses > 0f ? $"{GpuTestPasses:0.00} passes" : "didn't run")})";
    }
}
