using NUnit.Framework;

namespace Thaka.Graphics.Tests
{
    public class GraphicsPresetsTests
    {
        static readonly string[] Generated = { "Very Low", "Low", "Medium", "High" };
        static readonly string[] UnityDefaults = { "Very Low", "Low", "Medium", "High", "Very High", "Ultra" };
        static readonly string[] Template = { "Mobile", "PC" };
        static readonly string[] OlderVersion = { "Low", "Medium", "High" };

        [Test]
        public void GeneratedLevelsMapByName()
        {
            Assert.AreEqual(0, GraphicsPresets.LevelOf(GraphicsPreset.VeryLow, Generated));
            Assert.AreEqual(1, GraphicsPresets.LevelOf(GraphicsPreset.Low, Generated));
            Assert.AreEqual(2, GraphicsPresets.LevelOf(GraphicsPreset.Medium, Generated));
            Assert.AreEqual(3, GraphicsPresets.LevelOf(GraphicsPreset.High, Generated));
            Assert.AreEqual(GraphicsPreset.Low, GraphicsPresets.PresetOf(1, Generated));
            Assert.AreEqual(GraphicsPreset.High, GraphicsPresets.PresetOf(3, Generated));
            Assert.AreEqual("Very Low", GraphicsPresets.NameOf(GraphicsPreset.VeryLow));
            Assert.IsTrue(GraphicsPresets.AreGeneratedIn(Generated));
            Assert.IsFalse(GraphicsPresets.AreGeneratedIn(OlderVersion));
        }

        [Test]
        public void LevelsWithMatchingNamesAreUsedEvenAmongOthers()
        {
            Assert.AreEqual(0, GraphicsPresets.LevelOf(GraphicsPreset.VeryLow, UnityDefaults));
            Assert.AreEqual(3, GraphicsPresets.LevelOf(GraphicsPreset.High, UnityDefaults));
            Assert.AreEqual(GraphicsPreset.Medium, GraphicsPresets.PresetOf(2, UnityDefaults));
            Assert.IsFalse(GraphicsPresets.AreGeneratedIn(UnityDefaults));
        }

        [Test]
        public void UngeneratedLevelsAreSpreadFromLowestToHighest()
        {
            Assert.AreEqual(0, GraphicsPresets.LevelOf(GraphicsPreset.VeryLow, Template));
            Assert.AreEqual(0, GraphicsPresets.LevelOf(GraphicsPreset.Low, Template));
            Assert.AreEqual(1, GraphicsPresets.LevelOf(GraphicsPreset.Medium, Template));
            Assert.AreEqual(1, GraphicsPresets.LevelOf(GraphicsPreset.High, Template));
            Assert.AreEqual(GraphicsPreset.VeryLow, GraphicsPresets.PresetOf(0, Template));
            Assert.AreEqual(GraphicsPreset.High, GraphicsPresets.PresetOf(1, Template));
            Assert.AreEqual(0, GraphicsPresets.LevelOf(GraphicsPreset.High, new[] { "Only" }));
            Assert.AreEqual(GraphicsPreset.VeryLow, GraphicsPresets.PresetOf(0, new[] { "Only" }));
        }

        [Test]
        public void ThreeCutoffsSplitScoresIntoFourPresets()
        {
            var cutoffs = new[] { 0.2f, 0.4f, 0.7f };
            Assert.AreEqual(0, Scoring.LevelForScore(0.1f, cutoffs, 4));
            Assert.AreEqual(1, Scoring.LevelForScore(0.2f, cutoffs, 4));
            Assert.AreEqual(2, Scoring.LevelForScore(0.5f, cutoffs, 4));
            Assert.AreEqual(3, Scoring.LevelForScore(0.9f, cutoffs, 4));
            // Cutoffs for a different number of levels are ignored: the score is split evenly.
            Assert.AreEqual(2, Scoring.LevelForScore(0.6f, new[] { 0.35f, 0.65f }, 4));
        }

        [Test]
        public void FrameRateLimitLabels()
        {
            Assert.AreEqual("Unlimited", FrameRateLimit.Label(-1)); // the removed VSync option, from older saves
            Assert.AreEqual("Unlimited", FrameRateLimit.Label(FrameRateLimit.Unlimited));
            Assert.AreEqual("144 FPS", FrameRateLimit.Label(144));
        }

        [Test]
        public void PendingChangesCanBeDiscarded()
        {
            GraphicsOptions.DiscardChanges();
            var original = GraphicsOptions.Preset;
            GraphicsOptions.Preset = original == GraphicsPreset.High ? GraphicsPreset.VeryLow : GraphicsPreset.High;
            Assert.IsTrue(GraphicsOptions.HasUnappliedChanges);
            GraphicsOptions.DiscardChanges();
            Assert.IsFalse(GraphicsOptions.HasUnappliedChanges);
            Assert.AreEqual(original, GraphicsOptions.Preset);
        }
    }
}
