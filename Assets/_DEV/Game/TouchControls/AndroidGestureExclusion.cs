using System.Collections.Generic;
using UnityEngine;

// FD-11 §4: suppress system back/navigation edge gestures over the controls for the round.
// Android 10+ (API 29) honours View.setSystemGestureExclusionRects; the system caps it at 200 dp of
// height per screen edge, so only the controls' own rects are passed. No-op elsewhere.
// The 3-button / hardware Back key is not affected; it arrives as Escape and opens the pause menu.
public static class AndroidGestureExclusion
{
    public static void Set(IReadOnlyList<Rect> screenRects)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                if (version.GetStatic<int>("SDK_INT") < 29) return;

            // Unity screen space is bottom-up; Android view space is top-down.
            int height = Screen.height;
            var rects = new List<Rect>(screenRects);
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        using (var list = new AndroidJavaObject("java.util.ArrayList"))
                        using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                        using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                        {
                            foreach (var r in rects)
                            {
                                var jr = new AndroidJavaObject("android.graphics.Rect",
                                    Mathf.FloorToInt(r.xMin), Mathf.FloorToInt(height - r.yMax),
                                    Mathf.CeilToInt(r.xMax), Mathf.CeilToInt(height - r.yMin));
                                list.Call<bool>("add", jr);
                            }
                            decor.Call("setSystemGestureExclusionRects", list);
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning("[AndroidGestureExclusion] " + e.Message);
                    }
                }));
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[AndroidGestureExclusion] " + e.Message);
        }
#endif
    }

    public static void Clear() => Set(System.Array.Empty<Rect>());
}
