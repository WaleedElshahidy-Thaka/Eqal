using System.Collections.Generic;
using UnityEngine;

// FD-12 §6 "Drift": each cloud patch under this object (Map > Mist) slides slowly back and forth a few
// pixels, each with its own amplitude, period and phase so they never move together. Plain UI, no shader.
//
// Only active patches move (a released map's patch is off). A patch in Held is left alone - MapMarker's
// release reveal moves it then. The artist's placement is the rest position: the drift is an offset from
// where each patch sits in the scene.
public class MistDrift : MonoBehaviour
{
    [Tooltip("How far each patch slides either side, px (picked per patch in this range).")]
    [SerializeField] Vector2 amplitudePx = new Vector2(6f, 12f);
    [Tooltip("Seconds for one back-and-forth (picked per patch in this range).")]
    [SerializeField] Vector2 periodSeconds = new Vector2(4f, 7f);

    public static readonly HashSet<RectTransform> Held = new HashSet<RectTransform>();

    RectTransform[] patches;
    Vector2[] rest;
    float[] amplitude, speed, phase;

    void Awake()
    {
        int n = transform.childCount;
        patches = new RectTransform[n];
        rest = new Vector2[n];
        amplitude = new float[n];
        speed = new float[n];
        phase = new float[n];
        for (int i = 0; i < n; i++)
        {
            patches[i] = transform.GetChild(i) as RectTransform;
            if (patches[i] != null) rest[i] = patches[i].anchoredPosition;
            // Fixed per patch (not Random), so the motion looks the same every time the screen opens.
            var r = new System.Random(i * 7919 + 17);
            amplitude[i] = Mathf.Lerp(amplitudePx.x, amplitudePx.y, (float)r.NextDouble());
            speed[i] = 2f * Mathf.PI / Mathf.Max(0.1f, Mathf.Lerp(periodSeconds.x, periodSeconds.y, (float)r.NextDouble()));
            phase[i] = (float)r.NextDouble() * 2f * Mathf.PI;
        }
    }

    void Update()
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < patches.Length; i++)
        {
            var p = patches[i];
            if (p == null || !p.gameObject.activeSelf || Held.Contains(p)) continue;
            p.anchoredPosition = rest[i] + new Vector2(Mathf.Sin(t * speed[i] + phase[i]) * amplitude[i], 0f);
        }
    }

    void OnDisable()
    {
        if (patches == null) return;
        for (int i = 0; i < patches.Length; i++)
            if (patches[i] != null && !Held.Contains(patches[i])) patches[i].anchoredPosition = rest[i];
    }
}
