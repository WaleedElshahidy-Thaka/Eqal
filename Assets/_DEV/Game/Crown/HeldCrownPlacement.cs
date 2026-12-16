using UnityEngine;

// Seats the held crown (the gold 3D crown shown on the Crown holder's car) on top of that car's robot.
// The robots differ in height (RN about 0.97 m, Cyclone about 1.34 m), so it measures the active robot - the
// child of Robots Parent that has meshes - and re-measures whenever the robot changes (RobotSwitcher).
//
// CrownHolderVisual turns this object on for the holder only. Purely visual - no networking, no gameplay.
// Put it on the held-crown object, as a child of the car's smoothed View (the same parent as Robots Parent).
public class HeldCrownPlacement : MonoBehaviour
{
    [Tooltip("The car's robots (View/Bots).")]
    [SerializeField] Transform robotsParent;
    [Tooltip("The crown model, to find its bottom.")]
    [SerializeField] Renderer crownRenderer;
    [Tooltip("Gap between the robot's top and the crown's bottom (metres).")]
    [SerializeField] float headGap = 0.03f;

    Transform measuredRobot;

    void OnEnable() => measuredRobot = null; // re-measure every time this robot becomes the holder

    void LateUpdate()
    {
        if (robotsParent == null || crownRenderer == null) return;
        Transform robot = RobotBounds.ActiveRobot(robotsParent);
        if (robot == null || robot == measuredRobot) return;
        if (TryPlace(robot)) measuredRobot = robot;
    }

    bool TryPlace(Transform robot)
    {
        Transform space = transform.parent;
        if (space == null) return false;

        if (!RobotBounds.TryGetTop(robot, space, out float robotTop)) return false;
        // The crown's bottom relative to this object's own origin (independent of where it is now). The crown bobs
        // (CrownIdleMotion) around its rest position; this measures the current one, close enough.
        if (!RobotBounds.TryGetBottom(crownRenderer, transform, out float crownBottom)) return false;

        Vector3 p = transform.localPosition;
        p.y = robotTop - crownBottom + headGap; // View is unscaled, so both are in metres
        transform.localPosition = p;
        return true;
    }
}
