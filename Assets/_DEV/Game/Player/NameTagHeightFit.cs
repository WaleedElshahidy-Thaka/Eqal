using UnityEngine;

// Keeps a car's name tag (name, level and the pointer triangle) a fixed distance above that car's robot.
// The robots differ in height (RN about 0.97 m, Cyclone about 1.34 m), so a fixed tag height floats high over
// short robots and crowds tall ones. It measures the active robot and re-measures only when the robot changes
// (RobotSwitcher), so it costs nothing per frame. Only the height is changed; PlayerNameTag still turns it to
// face the camera. Visual only - no networking.
// Put it on the car's name tag (PlayerCar/View/NameTag), a child of the same View as Robots Parent.
public class NameTagHeightFit : MonoBehaviour
{
    [Tooltip("The car's robots (View/Bots).")]
    [SerializeField] Transform robotsParent;
    [Tooltip("Height of the tag above the robot's top (metres). Leaves room for the held crown: the crown reaches " +
             "about 0.47 m above the robot and the tag's pointer hangs about 0.36 m below the tag, so 0.95 keeps ~12 cm clear.")]
    [SerializeField, Min(0f)] float gapAboveRobot = 0.95f;

    [System.Serializable]
    struct RobotAdjustment
    {
        [Tooltip("The robot's name, exactly as under View/Bots (e.g. RN).")]
        public string robot;
        [Tooltip("Added to the gap for this robot only (metres). Negative = closer to the robot.")]
        public float offset;
    }

    [Tooltip("Optional per-robot fine-tuning, for robots whose shape makes the same gap look too far or too close.")]
    [SerializeField] RobotAdjustment[] perRobot = new RobotAdjustment[0];

    Transform measuredRobot;

    void OnEnable() => measuredRobot = null;

    void LateUpdate()
    {
        Transform robot = RobotBounds.ActiveRobot(robotsParent);
        if (robot == null || robot == measuredRobot) return;

        Transform space = transform.parent;
        if (space == null || !RobotBounds.TryGetTop(robot, space, out float robotTop)) return;

        Vector3 p = transform.localPosition;
        p.y = robotTop + gapAboveRobot + OffsetFor(robot.name);
        transform.localPosition = p;
        measuredRobot = robot;
    }

    float OffsetFor(string robotName)
    {
        foreach (var a in perRobot)
            if (a.robot == robotName) return a.offset;
        return 0f;
    }
}
