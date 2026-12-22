using UnityEngine;

// FD-11 hold button (DRIFT, BRAKE, POWER-UP). Owned by one finger at a time; TouchControls assigns it.
//   Press:   touch-down inside the drawn hit circle (hitRadius).
//   Release: touch-up / cancel, or the finger leaving hitRadius + slop (a thumb roll keeps it held).
// A finger that lands elsewhere and slides on never presses it. Purely input - no gameplay logic.
public class TouchButton : MonoBehaviour
{
    [Tooltip("The circle that takes touches. Empty = this object's RectTransform.")]
    [SerializeField] RectTransform hitArea;
    [Tooltip("Canvas units from the centre of the hit area. Match the drawn button, not its decorative ring.")]
    [SerializeField, Min(1f)] float hitRadius = 100f;
    [Tooltip("FD-11 button touch slop: how far past the radius a held finger may drift before it lets go.")]
    [SerializeField, Min(0f)] float slop = 20f;

    [Header("Visuals (optional)")]
    [Tooltip("Shown while held, e.g. the highlight sprite.")]
    [SerializeField] GameObject pressedVisual;

    int fingerId = -1;
    bool pressLatched;

    public bool IsHeld => fingerId >= 0;
    public int FingerId => fingerId;
    public float HitRadius { get => hitRadius; set => hitRadius = Mathf.Max(1f, value); }
    public float Slop { get => slop; set => slop = Mathf.Max(0f, value); }

    // Raised on every press and release, for cosmetic listeners.
    public event System.Action<bool> HeldChanged;

    void Awake()
    {
        if (hitArea == null) hitArea = (RectTransform)transform;
        SetVisual(false);
    }

    void OnDisable() => Release();

    public bool HitTest(Vector2 screenPosition, bool withSlop)
    {
        if (hitArea == null || !isActiveAndEnabled) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hitArea, screenPosition, null, out Vector2 local))
            return false;

        // Measure in canvas units: undo any scale between this rect and the canvas.
        Vector2 offset = local - hitArea.rect.center;
        offset.Scale(hitArea.lossyScale);
        float canvasScale = CanvasScaleOf(hitArea);
        float distance = offset.magnitude / Mathf.Max(0.0001f, canvasScale);
        return distance <= hitRadius + (withSlop ? slop : 0f);
    }

    public void Press(int touchId)
    {
        if (fingerId == touchId) return;
        fingerId = touchId;
        pressLatched = true;
        SetVisual(true);
        HeldChanged?.Invoke(true);
    }

    public void Release()
    {
        if (fingerId < 0) return;
        fingerId = -1;
        SetVisual(false);
        HeldChanged?.Invoke(false);
    }

    // Held now, or pressed since the last sample. Fusion samples once per tick, so without the latch a
    // tap that starts and ends between two ticks would never reach the simulation.
    public bool SampleHeld()
    {
        bool value = IsHeld || pressLatched;
        pressLatched = false;
        return value;
    }

    void SetVisual(bool on)
    {
        if (pressedVisual != null && pressedVisual.activeSelf != on) pressedVisual.SetActive(on);
    }

    static float CanvasScaleOf(RectTransform rt)
    {
        var canvas = rt.GetComponentInParent<Canvas>();
        return canvas != null ? canvas.rootCanvas.transform.lossyScale.x : 1f;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        var area = hitArea != null ? hitArea : transform as RectTransform;
        if (area == null) return;
        float s = CanvasScaleOf(area);
        Vector3 c = area.TransformPoint(area.rect.center);
        UnityEditor.Handles.color = Color.green;
        UnityEditor.Handles.DrawWireDisc(c, Vector3.forward, hitRadius * s);
        UnityEditor.Handles.color = Color.yellow;
        UnityEditor.Handles.DrawWireDisc(c, Vector3.forward, (hitRadius + slop) * s);
    }
#endif
}
