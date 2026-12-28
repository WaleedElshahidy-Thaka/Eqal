using UnityEngine;

// Measuring helpers for the car's robot (the active child of View/Bots). The robots differ in height
// (RN about 0.97 m, Cyclone about 1.34 m), so anything sitting above a robot - the held crown, the name tag -
// measures it here instead of using a fixed height. Read-only: it never moves anything.
public static class RobotBounds
{
    /// <summary>The robot shown: the first active child of <paramref name="robotsParent"/> that has meshes
    /// (other children, like a light rig, are skipped). Null when none.</summary>
    public static Transform ActiveRobot(Transform robotsParent)
    {
        if (robotsParent == null) return null;
        for (int i = 0; i < robotsParent.childCount; i++)
        {
            Transform child = robotsParent.GetChild(i);
            if (child.gameObject.activeSelf && child.GetComponentInChildren<Renderer>() != null) return child;
        }
        return null;
    }

    /// <summary>Highest point of the robot's meshes, in <paramref name="space"/>'s local coordinates.</summary>
    public static bool TryGetTop(Transform robot, Transform space, out float top)
    {
        top = float.MinValue;
        if (robot == null || space == null) return false;
        bool any = false;
        foreach (Renderer r in robot.GetComponentsInChildren<Renderer>())
            foreach (Vector3 c in Corners(r.localBounds))
            {
                top = Mathf.Max(top, space.InverseTransformPoint(r.transform.TransformPoint(c)).y);
                any = true;
            }
        return any;
    }

    /// <summary>Lowest point of a renderer, in <paramref name="space"/>'s own unscaled coordinates.</summary>
    public static bool TryGetBottom(Renderer renderer, Transform space, out float bottom)
    {
        bottom = float.MaxValue;
        if (renderer == null || space == null) return false;
        Matrix4x4 toSpace = Matrix4x4.TRS(space.position, space.rotation, Vector3.one).inverse * renderer.localToWorldMatrix;
        foreach (Vector3 c in Corners(renderer.localBounds)) bottom = Mathf.Min(bottom, toSpace.MultiplyPoint3x4(c).y);
        return bottom < float.MaxValue;
    }

    static Vector3[] Corners(Bounds b)
    {
        var e = b.extents;
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = b.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
        return corners;
    }
}
