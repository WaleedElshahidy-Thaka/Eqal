using UnityEngine;

// Shows one set of objects on desktop and another on Android (InputPlatform.IsTouch), so a screen can carry
// both versions of a part. Used by the HOW TO PLAY Controls panel: the keyboard rows on Windows, the touch
// controls on Android. Runs in Awake, so the right version is up before the screen is first drawn.
public class PlatformVariant : MonoBehaviour
{
    [Tooltip("Shown on desktop (keyboard / gamepad), hidden on Android.")]
    [SerializeField] GameObject[] desktopOnly;
    [Tooltip("Shown on Android (touch), hidden on desktop.")]
    [SerializeField] GameObject[] touchOnly;

    void Awake()
    {
        bool touch = InputPlatform.IsTouch;
        SetAll(desktopOnly, !touch);
        SetAll(touchOnly, touch);
    }

    static void SetAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;
        foreach (var go in objects)
            if (go != null && go.activeSelf != active) go.SetActive(active);
    }
}
