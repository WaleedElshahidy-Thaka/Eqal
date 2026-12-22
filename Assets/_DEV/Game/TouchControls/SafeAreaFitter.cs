using UnityEngine;

// Fits this RectTransform to the device safe area (camera cutout, gesture bar), re-checked when the
// screen changes. UnityEngine.Device.Screen also reports the Device Simulator's fake safe area.
// FD-11's 44-unit inset is applied by the controls' own offsets inside this rect.
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    Rect lastSafeArea;
    Vector2Int lastScreen;

    void OnEnable() => Apply(force: true);
    void Update() => Apply(force: false);

    void Apply(bool force)
    {
        Rect safe = UnityEngine.Device.Screen.safeArea;
        var screen = new Vector2Int(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height);
        if (!force && safe == lastSafeArea && screen == lastScreen) return;
        if (screen.x <= 0 || screen.y <= 0) return;
        lastSafeArea = safe;
        lastScreen = screen;

        var rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
        rt.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
