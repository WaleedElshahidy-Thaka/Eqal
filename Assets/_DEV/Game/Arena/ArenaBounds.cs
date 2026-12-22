using UnityEngine;

// Arena dimensions, editable in the inspector, set per map (each arena scene has its own). The arena
// is a rectangle: X and Z are sized separately, so non-square maps fit. GameSceneSetup builds the
// placeholder floor and walls from these. When the real arena arrives this component moves onto it.
public class ArenaBounds : MonoBehaviour
{
    [Tooltip("Distance from arena centre to the walls, in metres: X = east/west walls, Y = north/south walls (world Z).")]
    [SerializeField] Vector2 halfExtents = new Vector2(45f, 45f);

    [Tooltip("Wall height in metres.")]
    [SerializeField] float wallHeight = 3f;

    [Tooltip("Wall thickness in metres.")]
    [SerializeField] float wallThickness = 1f;

    public Vector2 HalfExtents => halfExtents;
    public float WallHeight => wallHeight;
    public float WallThickness => wallThickness;

    // Full floor size: x = width along world X, y = depth along world Z.
    public Vector2 FloorSize => halfExtents * 2f;

    // Design target (FD-06): crossable in about 4-6 s at top speed. Measured along the longer side.
    // Reported, not enforced.
    public float CrossingSeconds(float topSpeed) =>
        topSpeed > 0f ? Mathf.Max(FloorSize.x, FloorSize.y) / topSpeed : 0f;

    void OnValidate()
    {
        halfExtents.x = Mathf.Max(1f, halfExtents.x);
        halfExtents.y = Mathf.Max(1f, halfExtents.y);
    }
}
