using System.Collections.Generic;
using UnityEngine;

namespace Thaka.Graphics
{
    // A safety net for a recommendation that turns out too high in real play: if the frame rate stays below
    // the target for several checks in a row, it lowers the quality one level and remembers that.
    [AddComponentMenu("")]
    class FrameRateWatcher : MonoBehaviour
    {
        static FrameRateWatcher instance;

        readonly List<float> frameSeconds = new();
        readonly FrameTiming[] timings = new FrameTiming[1];
        float checkElapsed;
        float watchedSeconds;
        int slowChecks;
        int levelsLowered;

        internal static void Begin()
        {
            if (instance != null)
                return;
            var host = new GameObject("Thaka Graphics Frame Rate Watcher");
            DontDestroyOnLoad(host);
            host.AddComponent<FrameRateWatcher>();
        }

        internal static void Stop()
        {
            if (instance != null)
                Destroy(instance.gameObject);
        }

        // Registered here rather than at creation, because a script reload in the editor clears statics and then re-enables components.
        void OnEnable() => instance = this;

        void OnDisable()
        {
            if (instance == this)
                instance = null;
        }

        void Update()
        {
            if (!Application.isFocused || CalibrationRunner.IsRunning)
                return;

            var settings = Recommender.Settings;
            frameSeconds.Add(BusyFrameSeconds());
            checkElapsed += Time.unscaledDeltaTime;
            watchedSeconds += Time.unscaledDeltaTime;
            if (checkElapsed < settings.checkSeconds)
                return;

            // The median ignores one-off hitches such as loading.
            frameSeconds.Sort();
            float fps = 1f / Mathf.Max(frameSeconds[frameSeconds.Count / 2], 0.0001f);
            frameSeconds.Clear();
            checkElapsed = 0f;

            slowChecks = fps < TargetFps(settings) * settings.slowFpsFraction ? slowChecks + 1 : 0;
            if (slowChecks >= settings.slowChecksToLower)
            {
                slowChecks = 0;
                if (!Recommender.LowerOneLevel() || ++levelsLowered >= settings.maxLevelsToLower)
                    Destroy(gameObject);
            }
            if (watchedSeconds >= settings.watchMinutes * 60f)
                Destroy(gameObject);
        }

        // Work time without waits, when the platform reports it; otherwise the plain frame time.
        float BusyFrameSeconds()
        {
            if (FrameTimingManager.IsFeatureEnabled())
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0)
                {
                    var t = timings[0];
                    double cpu = t.cpuMainThreadFrameTime - t.cpuMainThreadPresentWaitTime;
                    double busyMs = System.Math.Max(cpu, System.Math.Max(t.cpuRenderThreadFrameTime, t.gpuFrameTime));
                    return (float)(busyMs / 1000.0);
                }
            }
            return Time.unscaledDeltaTime;
        }

        // A player who caps the game at 30 fps isn't asking for 60, so the cap lowers the target.
        static float TargetFps(ThakaGraphicsSettings settings)
        {
            float target = settings.targetFps;
            if (QualitySettings.vSyncCount > 0)
                target = Mathf.Min(target, (float)Screen.currentResolution.refreshRateRatio.value / QualitySettings.vSyncCount);
            else if (Application.targetFrameRate > 0)
                target = Mathf.Min(target, Application.targetFrameRate);
            return target;
        }
    }
}
