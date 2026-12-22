using UnityEngine;
using UnityEngine.UI;

// FD-11 floating steering stick, horizontal only. It rests where the layout puts it; a new touch in
// the stick zone moves the base under the thumb, and on release it returns to rest. Writes the same
// -1..1 steer axis the A/D keys do, never throttle.
public class TouchStick : MonoBehaviour
{
    [Tooltip("The pad that jumps to the thumb. Its parent is the area it must stay inside (the safe area).")]
    [SerializeField] RectTransform stickBase;
    [Tooltip("Child of the base; slides left/right only.")]
    [SerializeField] RectTransform knob;
    [SerializeField] Image knobImage;
    [SerializeField] Sprite knobDefault;
    [SerializeField] Sprite knobActive;

    [Header("FD-11 values (canvas units)")]
    [Tooltip("Travel to full lock.")]
    [SerializeField, Min(1f)] float travelRadius = 130f;
    [Tooltip("Fraction of the travel radius that reads as 0.")]
    [SerializeField, Range(0f, 0.5f)] float deadZone = 0.08f;

    int fingerId = -1;
    Vector3 restLocalPosition;
    bool restCaptured;

    public bool IsHeld => fingerId >= 0;
    public int FingerId => fingerId;
    public float Steer { get; private set; }
    public float TravelRadius { get => travelRadius; set => travelRadius = Mathf.Max(1f, value); }
    public float DeadZone { get => deadZone; set => deadZone = Mathf.Clamp(value, 0f, 0.5f); }

    void Awake()
    {
        CaptureRest();
        SetKnob(0f, false);
    }

    void OnDisable() => Release();

    // The layout may move the stick after Awake (safe area); call this to take its spot as the rest.
    public void CaptureRest()
    {
        if (stickBase == null) return;
        restLocalPosition = stickBase.localPosition;
        restCaptured = true;
    }

    public void Begin(int touchId, Vector2 screenPosition)
    {
        if (stickBase == null) return;
        if (!restCaptured) CaptureRest();
        fingerId = touchId;

        // Re-centre: the base goes under the thumb, kept fully inside its parent.
        var parent = stickBase.parent as RectTransform;
        if (parent != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, null, out Vector2 local))
        {
            Rect area = parent.rect;
            Vector2 half = stickBase.rect.size * 0.5f;
            local.x = Mathf.Clamp(local.x, area.xMin + half.x, Mathf.Max(area.xMin + half.x, area.xMax - half.x));
            local.y = Mathf.Clamp(local.y, area.yMin + half.y, Mathf.Max(area.yMin + half.y, area.yMax - half.y));
            stickBase.localPosition = new Vector3(local.x, local.y, restLocalPosition.z);
        }
        Drag(screenPosition);
    }

    public void Drag(Vector2 screenPosition)
    {
        if (!IsHeld || stickBase == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(stickBase, screenPosition, null, out Vector2 local))
            return;

        float x = Mathf.Clamp(local.x - stickBase.rect.center.x, -travelRadius, travelRadius);
        float raw = x / travelRadius;                       // -1..1
        float magnitude = Mathf.Abs(raw);
        float steer = magnitude <= deadZone ? 0f : Mathf.Sign(raw) * (magnitude - deadZone) / (1f - deadZone);
        Steer = Mathf.Clamp(steer, -1f, 1f);
        SetKnob(x, true);
    }

    public void Release()
    {
        fingerId = -1;
        Steer = 0f;
        if (stickBase != null && restCaptured) stickBase.localPosition = restLocalPosition;
        SetKnob(0f, false);
    }

    void SetKnob(float x, bool active)
    {
        if (knob != null) knob.anchoredPosition = new Vector2(x, 0f);
        if (knobImage != null)
        {
            Sprite s = active && knobActive != null ? knobActive : knobDefault;
            if (s != null && knobImage.sprite != s) knobImage.sprite = s;
        }
    }
}
