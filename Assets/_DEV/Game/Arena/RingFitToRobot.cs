using UnityEngine;

// Sizes a lobby seat's glow ring to the robot standing in it: the ring's bright line goes around the robot's
// longest side plus a small margin. The robots differ a lot (RN is about 2 m long, Spark about 1 m), so it
// re-measures whenever the shown robot changes (RobotSwitcher turns one child of Robots Parent on).
//
// Measured in Robots Parent's own space, so the pop-in animation (which scales that object) never changes the
// result. Visual only: it touches nothing but this ring's scale.
// Put it on the ring (the object whose scale sizes the ring image).
public class RingFitToRobot : MonoBehaviour
{
    [Tooltip("Holds one child per robot; the active one is measured (the seat's Robots Parent).")]
    [SerializeField] Transform robotsParent;
    [Tooltip("The ring image.")]
    [SerializeField] RectTransform ringImage;
    [Tooltip("Ring line diameter = the robot's longest side x this.")]
    [SerializeField, Min(1f)] float margin = 1.5f;
    [Tooltip("How much of the image's width the bright ring line spans (Ring.png: 0.8).")]
    [SerializeField, Range(0.1f, 1f)] float lineFraction = 0.8f;

    Transform measuredRobot;
    Vector3 robotsRestScale = Vector3.one;

    void Awake()
    {
        // First activation: the pop-in has not scaled the robots yet, so this is their authored size.
        if (robotsParent != null) robotsRestScale = robotsParent.localScale;
    }

    void OnEnable() => measuredRobot = null; // re-measure after the seat comes back

    void LateUpdate()
    {
        if (robotsParent == null || ringImage == null) return;

        Transform robot = ActiveRobot();
        if (robot == null || robot == measuredRobot) return;
        if (TryFit(robot)) measuredRobot = robot;
    }

    Transform ActiveRobot()
    {
        for (int i = 0; i < robotsParent.childCount; i++)
        {
            Transform child = robotsParent.GetChild(i);
            // A robot has meshes; other children (the lobby light rig) are skipped.
            if (child.gameObject.activeSelf && child.GetComponentInChildren<Renderer>() != null) return child;
        }
        return null;
    }

    bool TryFit(Transform robot)
    {
        // The robot's footprint in Robots Parent's space (independent of its current, animated scale).
        Matrix4x4 toParent = robotsParent.worldToLocalMatrix;
        bool any = false;
        Bounds bounds = default;
        foreach (Renderer r in robot.GetComponentsInChildren<Renderer>())
        {
            Bounds local = r.localBounds;
            Matrix4x4 m = toParent * r.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
            }
        }
        if (!any) return false;

        // Back to world size at the robots' authored scale.
        Vector3 parentScale = robotsParent.parent != null ? robotsParent.parent.lossyScale : Vector3.one;
        float longest = Mathf.Max(bounds.size.x * robotsRestScale.x * parentScale.x,
                                  bounds.size.z * robotsRestScale.z * parentScale.z);

        // Ring line world diameter = image width x line fraction x this scale x everything above it.
        Transform ringParent = transform.parent;
        float aboveScale = ringParent != null ? ringParent.lossyScale.x : 1f;
        float imageWidth = ringImage.rect.width * ringImage.localScale.x;
        float perUnitScale = imageWidth * lineFraction * aboveScale;
        if (perUnitScale <= 0f) return false;

        float scale = longest * margin / perUnitScale;
        transform.localScale = new Vector3(scale, scale, scale);
        return true;
    }
}
