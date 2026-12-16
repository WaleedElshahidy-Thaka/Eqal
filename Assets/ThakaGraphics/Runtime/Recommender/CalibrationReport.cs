using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Thaka.Graphics
{
    // What one test machine measured. It keeps raw hardware and fps rather than a verdict, so the editor can
    // rescore old reports after the scoring settings or target frame rate change.
    [Serializable]
    public class CalibrationReport
    {
        [Serializable]
        public class LevelResult
        {
            public string name;
            public float averageFps;
            // The frame rate the slowest 1% of frames stayed above.
            public float lowFps;
        }

        public string createdAt;
        public string product;
        public string productVersion;
        public string unityVersion;
        public HardwareProfile hardware;
        public float gpuTestPasses;
        public float scoreWhenRun;
        public List<LevelResult> levels = new();

        public static string Folder => Path.Combine(Application.persistentDataPath, "ThakaGraphics", "Calibration");
    }
}
