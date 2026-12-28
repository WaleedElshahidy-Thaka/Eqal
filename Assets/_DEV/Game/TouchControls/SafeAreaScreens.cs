using System.Collections.Generic;
using UnityEngine;

// FD-11: keeps every screen's panels clear of the camera cutout while the game still fills the whole display
// (Player Settings > Android > Render outside safe area is on, so there is no status bar gap and no black bar).
//
// Installed by TouchHudLayout on touch devices only. Each full-screen screen of the canvas (LobbyUI, InGameUI, ...)
// gets "SafeArea" children fitted to the device safe area, and that screen's panels - everything not stretched over
// the whole screen - move into them, one container per run of panels so the draw order is kept. Backgrounds stay full screen. Panels keep their own anchors and positions, so
// their slide animations (UITransition) and serialized references work as before.
//
// The fit is checked every LateUpdate: the cutout swaps sides when the phone turns over, and RtlMirror (Arabic)
// flips the new container's anchors like any other rect - the next check puts them back.
public class SafeAreaScreens : MonoBehaviour
{
    const string AreaName = "SafeArea (runtime)";

    readonly List<RectTransform> areas = new List<RectTransform>();

    /// <summary>Adds the safe-area containers to every full-screen child of <paramref name="canvasRoot"/> except
    /// <paramref name="skip"/> (the touch controls, which fit themselves).</summary>
    public static void Install(RectTransform canvasRoot, Transform skip)
    {
        if (canvasRoot == null || canvasRoot.GetComponent<SafeAreaScreens>() != null) return;
        var installer = canvasRoot.gameObject.AddComponent<SafeAreaScreens>();

        var screens = new List<RectTransform>();
        foreach (Transform child in canvasRoot)
            if (child != skip && child is RectTransform rt && IsFullScreen(rt)) screens.Add(rt);

        foreach (var screen in screens) installer.Wrap(screen);
        installer.Fit();
    }

    static bool IsFullScreen(RectTransform rt) => rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one;

    // One container per run of panels between full-screen layers, so the draw order stays as designed.
    // The World Map needs this: its title and side panel come after the full-screen map, fog and pins;
    // a single container at the first panel's place would put them under the map.
    void Wrap(RectTransform screen)
    {
        var runs = new List<List<Transform>>();
        List<Transform> run = null;
        foreach (Transform child in screen)
        {
            if (child is RectTransform rt && !IsFullScreen(rt))
            {
                if (run == null) runs.Add(run = new List<Transform>());
                run.Add(child);
            }
            else run = null; // a full-screen layer ends the run
        }

        foreach (var panels in runs)
        {
            var go = new GameObject(AreaName, typeof(RectTransform));
            go.layer = screen.gameObject.layer;
            var area = (RectTransform)go.transform;
            area.SetParent(screen, false);
            area.SetSiblingIndex(panels[0].GetSiblingIndex());
            foreach (var panel in panels) panel.SetParent(area, false);
            areas.Add(area);
        }
    }

    void LateUpdate() => Fit();

    void Fit()
    {
        int w = UnityEngine.Device.Screen.width, h = UnityEngine.Device.Screen.height;
        if (w <= 0 || h <= 0) return;
        Rect safe = UnityEngine.Device.Screen.safeArea;
        var min = new Vector2(safe.xMin / w, safe.yMin / h);
        var max = new Vector2(safe.xMax / w, safe.yMax / h);

        foreach (var area in areas)
        {
            if (area == null) continue;
            if (area.anchorMin == min && area.anchorMax == max && area.offsetMin == Vector2.zero && area.offsetMax == Vector2.zero) continue;
            area.anchorMin = min;
            area.anchorMax = max;
            area.pivot = new Vector2(0.5f, 0.5f);
            area.offsetMin = Vector2.zero;
            area.offsetMax = Vector2.zero;
        }
    }
}
