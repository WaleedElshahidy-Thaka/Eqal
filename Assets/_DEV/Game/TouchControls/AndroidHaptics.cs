using UnityEngine;

// FD-11 haptics: one short pulse per boost stage. Handheld.Vibrate is too long for that, so this calls
// Android's Vibrator directly: VibrationEffect.createOneShot on API 26+, the legacy vibrate(ms) on 25.
// Elsewhere (Editor, Windows) it does nothing. Handheld.Vibrate is referenced as the last fallback,
// which also makes Unity add the VIBRATE permission to the Android manifest.
public static class AndroidHaptics
{
    public static bool Enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject vibrator;
    static int sdkInt;
    static bool initialized, available;

    static void Init()
    {
        initialized = true;
        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                sdkInt = version.GetStatic<int>("SDK_INT");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            available = vibrator != null && vibrator.Call<bool>("hasVibrator");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[AndroidHaptics] Vibrator unavailable: " + e.Message);
            available = false;
        }
    }
#endif

    // milliseconds: pulse length. amplitude: 1..255 (API 26+ only; older devices use their default).
    public static void Pulse(int milliseconds, int amplitude)
    {
        if (!Enabled || milliseconds <= 0) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!initialized) Init();
        if (!available)
        {
            Handheld.Vibrate();
            return;
        }
        try
        {
            if (sdkInt >= 26)
            {
                using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot",
                           (long)milliseconds, Mathf.Clamp(amplitude, 1, 255)))
                    vibrator.Call("vibrate", effect);
            }
            else
            {
                vibrator.Call("vibrate", (long)milliseconds);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[AndroidHaptics] Pulse failed: " + e.Message);
        }
#endif
    }
}
