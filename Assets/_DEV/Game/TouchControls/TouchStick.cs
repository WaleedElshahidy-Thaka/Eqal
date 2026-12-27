using UnityEngine;
using UnityEngine.UI;

// FD-11 floating drive stick. It rests where the layout puts it; a new touch in the stick zone moves
// the base under the thumb, and on release it returns to rest. Left/right writes the -1..1 steer axis
// the A/D keys do; up/down writes the -1..1 throttle the W/S keys do (up drives forward, down reverses).
// Let go and both read 0, so the car coasts to a stop.
public class TouchStick : MonoBehaviour
{
    [Tooltip("The pad that jumps to the thumb. Its parent is the area it must stay inside (the safe area).")]
    [SerializeField] RectTransform stickBase;
    [Tooltip("Child of the base; slides anywhere inside the travel circle.")]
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
    public float Throttle { get; private set; }
    public float TravelRadius { get => travelRadius; set => travelRadius = Mathf.Max(1f, value); }
    public float DeadZone { get => deadZone; set => deadZone = Mathf.Clamp(value, 0f, 0.5f); }

    void Awake()
    {
        CaptureRest();
        SetKnob(Vector2.zero, false);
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

        Vector2 offset = Vector2.ClampMagnitude(local - stickBase.rect.center, travelRadius);
        Steer = Axis(offset.x / travelRadius);
        Throttle = Axis(offset.y / travelRadius);
        SetKnob(offset, true);
    }

    // -1..1 with the dead zone cut out of the middle, per axis, so a sideways push doesn't creep forward.
    float Axis(float raw)
    {
        float magnitude = Mathf.Abs(raw);
        if (magnitude <= deadZone) return 0f;
        return Mathf.Clamp(Mathf.Sign(raw) * (magnitude - deadZone) / (1f - deadZone), -1f, 1f);
    }

    public void Release()
    {
        fingerId = -1;
        Steer = 0f;
        Throttle = 0f;
        if (stickBase != null && restCaptured) stickBase.localPosition = restLocalPosition;
        SetKnob(Vector2.zero, false);
    }

    void SetKnob(Vector2 offset, bool active)
    {
        if (knob != null) knob.anchoredPosition = offset;
        if (knobImage != null)
        {
            Sprite s = active && knobActive != null ? knobActive : knobDefault;
            if (s != null && knobImage.sprite != s) knobImage.sprite = s;
        }
    }
}
