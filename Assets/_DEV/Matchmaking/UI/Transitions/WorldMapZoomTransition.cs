using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The World Map's exit and entrance (MatchMakingUI): the player "dives into the map" - one smooth motion,
// no cut and no black screen in between.
//
//   Out (FIND MATCH)  the map eases in towards Focus while it fades away, showing the lobby behind it;
//                     the pins fade first, the side panel glides off to the right and the title up.
//                     LobbyUI starts fading in part-way (its Fade In Delay From World Map), so the two
//                     overlap softly.
//   In (CANCEL, back to the menu): the same timeline played backwards - the map fades in while it eases
//                     back out, the panel and title glide back.
//
// The map layers all stretch over the screen, so zooming each of them about the same point keeps the
// art, clouds and pins lined up without regrouping them.
public class WorldMapZoomTransition : MonoBehaviour
{
    [Header("What moves")]
    [Tooltip("Zoomed together: Map, OverLay, Mist, MapMarkers.")]
    [SerializeField] RectTransform[] zoomLayers = new RectTransform[0];
    [Tooltip("Faded out before the rest (Map, OverLay): the map art goes first and the clouds last, so the " +
             "landmarks under the clouds never show through them while everything is half faded.")]
    [SerializeField] Graphic[] fadeFirst = new Graphic[0];
    [Tooltip("Faded out early in the dive (the pins' CanvasGroup).")]
    [SerializeField] CanvasGroup pins;
    [SerializeField] RectTransform sidePanel;
    [SerializeField] Vector2 sidePanelOffset = new Vector2(480f, 0f);
    [SerializeField] RectTransform title;
    [SerializeField] Vector2 titleOffset = new Vector2(0f, 180f);
    [Tooltip("Optional full-screen tint over this screen, darkened up to Shade Max during the dive. 0 = off.")]
    [SerializeField] Graphic shade;
    [SerializeField, Range(0f, 1f)] float shadeMax = 0f;

    [Header("Feel")]
    [SerializeField, Min(1f)] float zoom = 1.15f;
    [Tooltip("Point zoomed towards, 0..1 of the screen (the middle of the map, left of the side panel).")]
    [SerializeField] Vector2 focus = new Vector2(765f / 1920f, 0.5f);
    [Tooltip("The whole dive, start to finish.")]
    [SerializeField, Min(0.1f)] float duration = 0.9f;
    [Tooltip("Part of the dive (0..1) where the map starts fading away. Before it, the map only zooms.")]
    [SerializeField, Range(0f, 0.9f)] float fadeStart = 0.2f;
    [Tooltip("Part of the dive (0..1) by which the Fade First art is gone; the clouds fade from here to the end.")]
    [SerializeField, Range(0.1f, 1f)] float fadeFirstEnd = 0.7f;

    public float Duration => duration;

    // The rest pose, read from the scene. NonSerialized: Unity keeps private fields across script reloads
    // in the editor, and a stale rest pose would snap moved UI back to old positions.
    [System.NonSerialized] Vector2[] layerRest;
    [System.NonSerialized] float[] fadeFirstAlpha;
    [System.NonSerialized] Vector2 panelRest, titleRest;
    [System.NonSerialized] bool captured;

    void Awake() => Capture();

    void Capture()
    {
        if (captured) return;
        captured = true;
        layerRest = new Vector2[zoomLayers.Length];
        for (int i = 0; i < zoomLayers.Length; i++) if (zoomLayers[i] != null) layerRest[i] = zoomLayers[i].anchoredPosition;
        if (sidePanel != null) panelRest = sidePanel.anchoredPosition;
        if (title != null) titleRest = title.anchoredPosition;
        fadeFirstAlpha = new float[fadeFirst.Length];
        for (int i = 0; i < fadeFirst.Length; i++) if (fadeFirst[i] != null) fadeFirstAlpha[i] = fadeFirst[i].color.a;
    }

    // t = 0: the World Map at rest and fully shown. t = 1: fully dived and gone. Public for previewing.
    public void Pose(float t, CanvasGroup screen = null)
    {
        Capture();
        t = Mathf.Clamp01(t);

        float s = Mathf.Lerp(1f, zoom, EaseInOutCubic(t));
        for (int i = 0; i < zoomLayers.Length; i++)
        {
            var layer = zoomLayers[i];
            if (layer == null) continue;
            var parent = layer.parent as RectTransform;
            Vector2 size = parent != null ? parent.rect.size : new Vector2(1920f, 1080f);
            // Scale about the layer's centre, then shift so the focus point stays still.
            Vector2 f = new Vector2((focus.x - 0.5f) * size.x, (focus.y - 0.5f) * size.y);
            layer.localScale = new Vector3(s, s, 1f);
            layer.anchoredPosition = layerRest[i] + (1f - s) * f;
        }

        float slide = EaseInOutCubic(Mathf.Clamp01(t / 0.75f)); // UI clears out before the map is gone
        if (pins != null) pins.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / 0.4f);
        if (sidePanel != null) sidePanel.anchoredPosition = panelRest + sidePanelOffset * slide;
        if (title != null) title.anchoredPosition = titleRest + titleOffset * slide;
        if (shade != null)
        {
            float a = shadeMax * EaseInOutCubic(t);
            var c = shade.color; c.a = a; shade.color = c;
            shade.gameObject.SetActive(a > 0.001f);
        }
        float early = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeStart, fadeFirstEnd, t));
        for (int i = 0; i < fadeFirst.Length; i++)
        {
            if (fadeFirst[i] == null) continue;
            var c = fadeFirst[i].color; c.a = fadeFirstAlpha[i] * early; fadeFirst[i].color = c;
        }
        // Everything else (clouds, and whatever is left) fades out over the rest of the dive.
        if (screen != null) screen.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Lerp(fadeStart, fadeFirstEnd, 0.5f), 1f, t));
    }

    public void SetImmediate(CanvasGroup screen, bool shown)
    {
        StopAllCoroutines();
        Pose(0f);
        screen.alpha = shown ? 1f : 0f;
    }

    public IEnumerator PlayOut(CanvasGroup screen)
    {
        // Start from wherever the screen is now (a CANCEL that's still fading in reverses smoothly).
        float t = 1f - screen.alpha;
        t = fadeStart + t * (1f - fadeStart);
        if (screen.alpha >= 0.999f) t = 0f;
        for (; t < 1f; t += Time.unscaledDeltaTime / duration)
        {
            Pose(t, screen);
            yield return null;
        }
        Pose(1f, screen);
        Pose(0f); // back at rest (still invisible), ready for next time
        screen.alpha = 0f;
    }

    public IEnumerator PlayIn(CanvasGroup screen)
    {
        float t = screen.alpha <= 0.001f ? 1f : fadeStart + (1f - screen.alpha) * (1f - fadeStart);
        for (; t > 0f; t -= Time.unscaledDeltaTime / duration)
        {
            Pose(t, screen);
            yield return null;
        }
        Pose(0f, screen);
    }

    static float EaseInOutCubic(float x) =>
        x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
}
