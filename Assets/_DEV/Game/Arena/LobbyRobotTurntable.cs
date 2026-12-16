using System.Collections.Generic;
using UnityEngine;

// Slowly turns a lobby stand-in's robot before the match (the Find Match screen and the lobby), so players see the
// equipped skin from every side. Only the robot model turns (the active child of Robots Parent); the ring, name tag
// and lobby lights stay put. When the match starts, the robot eases back to its authored front-facing pose.
// Visual only - no networking. Put it on a lobby seat (LobbyCars/LobbyPreviewCar...).
public class LobbyRobotTurntable : MonoBehaviour
{
    [Tooltip("Optional: found automatically. Turns while the phase is pre-match (Find Match screen and lobby).")]
    [SerializeField] MatchmakingFlowController flow;
    [Tooltip("The seat's robots (Bots).")]
    [SerializeField] Transform robotsParent;
    [Tooltip("Turning speed (degrees per second). 20 = one full turn every 18 s.")]
    [SerializeField] float degreesPerSecond = 20f;
    [Tooltip("Seconds to ease back to the front-facing pose when the match starts.")]
    [SerializeField, Min(0.01f)] float returnSeconds = 0.6f;

    readonly Dictionary<Transform, Quaternion> restRotations = new Dictionary<Transform, Quaternion>();
    Transform robot;
    float angle;

    void Awake()
    {
        if (flow == null) flow = FindFirstObjectByType<MatchmakingFlowController>();
    }

    void OnDisable()
    {
        if (robot != null) robot.localRotation = RestOf(robot);
        angle = 0f;
    }

    void LateUpdate()
    {
        Transform active = RobotBounds.ActiveRobot(robotsParent);
        if (active != robot)
        {
            if (robot != null) robot.localRotation = RestOf(robot); // the previous robot goes back to its pose
            robot = active;                                         // the new one keeps turning from the same angle
        }
        if (robot == null) return;

        // Capped: the first frame after loading can be seconds long and would jump the robot to a random angle.
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        bool turning = flow == null || flow.Phase.IsPreMatch();
        if (turning)
            angle = Mathf.Repeat(angle + degreesPerSecond * dt, 360f);
        else
            angle = Mathf.MoveTowardsAngle(angle, 0f, 180f / returnSeconds * dt);

        robot.localRotation = Quaternion.AngleAxis(angle, Vector3.up) * RestOf(robot);
    }

    Quaternion RestOf(Transform t)
    {
        if (!restRotations.TryGetValue(t, out Quaternion rest))
        {
            rest = t.localRotation;
            restRotations[t] = rest;
        }
        return rest;
    }
}
