using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Thaka.Graphics
{
    // On a test machine: runs the GPU test, plays every quality level uncapped for a few seconds each and saves a report.
    // Started with the -graphics-calibrate command-line argument, or from code or the editor window.
    [AddComponentMenu("")]
    public class CalibrationRunner : MonoBehaviour
    {
        const string CalibrateArgument = "-graphics-calibrate";
        const string DelayArgument = "-graphics-calibrate-delay";
        const string QuitArgument = "-graphics-calibrate-quit";
        const float DefaultCommandLineDelay = 30f;

        static CalibrationRunner instance;

        public static bool IsRunning => instance != null;

        // The report and the file it was saved to.
        public static event Action<CalibrationReport, string> Finished;

        public static void Run(float delaySeconds = 0f, bool quitWhenDone = false)
        {
            if (instance != null || !Recommender.IsSupported)
                return;
            // Measured now, before the delay, so the GPU is as idle as on a player's first launch.
            var recommendation = Recommender.Detect(true);
            var host = new GameObject("Thaka Graphics Calibration");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<CalibrationRunner>();
            runner.StartCoroutine(runner.Calibrate(recommendation, delaySeconds, quitWhenDone));
        }

        // Registered here rather than at creation, because a script reload in the editor clears statics and then re-enables components.
        void OnEnable() => instance = this;

        void OnDisable()
        {
            if (instance == this)
                instance = null;
        }

        internal static void StartFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, CalibrateArgument) < 0)
                return;

            float delay = DefaultCommandLineDelay;
            int delayIndex = Array.IndexOf(args, DelayArgument);
            if (delayIndex >= 0 && delayIndex + 1 < args.Length)
                float.TryParse(args[delayIndex + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out delay);
            Run(delay, Array.IndexOf(args, QuitArgument) >= 0);
        }

        IEnumerator Calibrate(Recommendation recommendation, float delaySeconds, bool quitWhenDone)
        {
            var settings = Recommender.Settings;
            // Calibration runs unattended; without this, a window that opens or goes behind another one pauses it forever.
            bool originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            if (delaySeconds > 0f)
            {
                Debug.Log($"[Thaka Graphics] calibration starts in {delaySeconds:0} s; get into typical gameplay");
                yield return new WaitForSecondsRealtime(delaySeconds);
            }

            int originalLevel = QualitySettings.GetQualityLevel();
            int originalVSync = QualitySettings.vSyncCount;
            int originalFrameRate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            var report = new CalibrationReport
            {
                createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                product = Application.productName,
                productVersion = Application.version,
                unityVersion = Application.unityVersion,
                hardware = recommendation.Hardware,
                gpuTestPasses = recommendation.GpuTestPasses,
                scoreWhenRun = recommendation.Score,
            };

            var frameSeconds = new List<float>();
            string[] names = QualitySettings.names;
            for (int level = 0; level < names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, true);
                yield return new WaitForSecondsRealtime(settings.calibrationWarmupSeconds);

                frameSeconds.Clear();
                float elapsed = 0f;
                while (elapsed < settings.calibrationSecondsPerLevel)
                {
                    yield return null;
                    frameSeconds.Add(Time.unscaledDeltaTime);
                    elapsed += Time.unscaledDeltaTime;
                }

                frameSeconds.Sort();
                var result = new CalibrationReport.LevelResult
                {
                    name = names[level],
                    averageFps = frameSeconds.Count / elapsed,
                    lowFps = 1f / Mathf.Max(frameSeconds[Mathf.Min(frameSeconds.Count - 1, (int)(frameSeconds.Count * 0.99f))], 0.0001f),
                };
                report.levels.Add(result);
                Debug.Log($"[Thaka Graphics] {result.name} {result.averageFps:0} fps average, {result.lowFps:0} fps 1% low");
            }

            QualitySettings.SetQualityLevel(originalLevel, true);
            QualitySettings.vSyncCount = originalVSync;
            Application.targetFrameRate = originalFrameRate;
            Application.runInBackground = originalRunInBackground;

            string path = Save(report);
            Debug.Log($"[Thaka Graphics] calibration saved to {path}");
            Destroy(gameObject);
            Finished?.Invoke(report, path);
            if (quitWhenDone)
                Application.Quit();
        }

        static string Save(CalibrationReport report)
        {
            Directory.CreateDirectory(CalibrationReport.Folder);
            string gpu = Regex.Replace(report.hardware.gpuName ?? "gpu", "[^A-Za-z0-9]+", "-").Trim('-');
            string file = $"{gpu}_{DateTime.Now:yyyyMMdd-HHmmss}.json";
            string path = Path.Combine(CalibrationReport.Folder, file);
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            return path;
        }
    }
}
