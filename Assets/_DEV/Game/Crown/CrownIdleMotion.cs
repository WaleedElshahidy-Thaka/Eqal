using UnityEngine;

// A small "alive" motion for the crown model: a slow turn around its up axis and a gentle float up and down.
// Purely local and visual (no networking, no gameplay): it only moves this model inside its parent, so the
// networked crown object, its collider and the pickup logic are untouched.
// Put it on the crown model (not on the networked root).
public class CrownIdleMotion : MonoBehaviour
{
    [Tooltip("Degrees per second around the up axis.")]
    [SerializeField] float spinDegreesPerSecond = 45f;
    [Tooltip("How far it floats up and down (metres, half of the full travel).")]
    [SerializeField, Min(0f)] float bobHeight = 0.05f;
    [Tooltip("Float cycles per second.")]
    [SerializeField, Min(0f)] float bobCyclesPerSecond = 0.6f;

    Vector3 restLocalPosition;
    Quaternion restLocalRotation;

    void Awake()
    {
        restLocalPosition = transform.localPosition;
        restLocalRotation = transform.localRotation;
    }

    void OnDisable()
    {
        // Back to rest, so it reappears where it was authored.
        transform.localPosition = restLocalPosition;
        transform.localRotation = restLocalRotation;
    }

    void Update()
    {
        float t = Time.time;
        transform.localRotation = Quaternion.AngleAxis(spinDegreesPerSecond * t, Vector3.up) * restLocalRotation;
        transform.localPosition = restLocalPosition + Vector3.up * (bobHeight * Mathf.Sin(t * bobCyclesPerSecond * 2f * Mathf.PI));
    }
}
