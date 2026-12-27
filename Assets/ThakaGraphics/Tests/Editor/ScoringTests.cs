using NUnit.Framework;
using UnityEngine;

namespace Thaka.Graphics.Tests
{
    public class ScoringTests
    {
        static readonly float[] EvenCutoffs = { 0.25f, 0.5f, 0.75f };

        ThakaGraphicsSettings settings;

        [SetUp]
        public void CreateSettings() => settings = ScriptableObject.CreateInstance<ThakaGraphicsSettings>();

        [TearDown]
        public void DestroySettings() => Object.DestroyImmediate(settings);

        static HardwareProfile Phone(int memoryMB) => new()
        {
            gpuName = "Adreno (TM) 710",
            videoMemoryMB = 512,
            cpuThreads = 8,
            systemMemoryMB = memoryMB,
            onBattery = true,
            isMobile = true,
        };

        int Level(HardwareProfile hardware, float passes, out string limitedBy) =>
            Scoring.LevelForScore(Scoring.Score(hardware, passes, settings, out limitedBy), EvenCutoffs, 4);

        [Test]
        public void MidRangePhoneGetsMediumFromItsGpuNotVideoMemoryOrBattery()
        {
            Assert.AreEqual(2, Level(Phone(7500), 0.4f, out string limitedBy));
            Assert.AreEqual("GPU speed", limitedBy);
        }

        [Test]
        public void LowerMidRangePhoneGetsLow()
        {
            Assert.AreEqual(1, Level(Phone(5600), 0.15f, out _));
        }

        [Test]
        public void FlagshipPhoneGetsHigh()
        {
            Assert.AreEqual(3, Level(Phone(11500), 3f, out _));
        }

        [Test]
        public void PhoneWithFourGigabytesStaysAtLow()
        {
            Assert.AreEqual(1, Level(Phone(3700), 3f, out string limitedBy));
            Assert.AreEqual("system memory", limitedBy);
        }

        [Test]
        public void PhoneWithoutGpuTestIsRatedByMemory()
        {
            Assert.AreEqual(2, Level(Phone(5600), 0f, out string limitedBy));
            Assert.AreEqual("phone GPU (from memory)", limitedBy);
        }

        [Test]
        public void PcKeepsItsOwnScale()
        {
            var pc = Phone(16384);
            pc.isMobile = false;
            pc.onBattery = false;
            pc.gpuName = "NVIDIA GeForce GTX 1050";
            pc.videoMemoryMB = 4096;
            Assert.AreEqual(0, Level(pc, 0.4f, out _));
        }
    }
}
