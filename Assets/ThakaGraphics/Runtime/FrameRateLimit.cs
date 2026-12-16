using UnityEngine;

namespace Thaka.Graphics
{
    // A frame-rate limit is stored as one int: a frame rate, or Unlimited (0). VSync is always off, so the limit alone
    // sets the pace. Older saved values below 0 (the removed VSync option) count as Unlimited.
    public static class FrameRateLimit
    {
        public const int Unlimited = 0;

        public static string Label(int limit) => limit <= 0 ? "Unlimited" : $"{limit} FPS";

        // Quality levels carry their own vSync setting, which would override the limit, so this has to run again after
        // every level change.
        public static void Apply(int limit)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = limit > 0 ? limit : -1;

            // Mobile runs at 30 fps when no target is set, so Unlimited means the display's rate there.
            if (Application.isMobilePlatform && limit <= 0)
            {
                int refreshRate = Mathf.CeilToInt((float)Screen.currentResolution.refreshRateRatio.value);
                Application.targetFrameRate = refreshRate > 0 ? refreshRate : 60;
            }
        }
    }

    // Shows an int frame-rate limit in the Inspector as "Unlimited" or a frame rate, instead of 0 or a number.
    public class FpsLimitAttribute : PropertyAttribute { }
}
