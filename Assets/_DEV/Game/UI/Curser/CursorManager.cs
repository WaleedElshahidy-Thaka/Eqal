using UnityEngine;

/// <summary>
/// Persistent singleton that owns all custom cursor state.
/// Lives in the bootstrap scene with DontDestroyOnLoad, so every
/// other scene can call CursorManager.Instance from anywhere.
/// </summary>
public class CursorManager : MonoBehaviour
{
    public static CursorManager Instance { get; private set; }

    [Header("Cursor Textures")]
    [SerializeField] private Texture2D normalCursor;
    [SerializeField] private Texture2D trueHighlightCursor;
    [SerializeField] private Texture2D falseHighlightCursor;

    [Header("Hotspot (usually top-left corner: 0,0)")]
    [SerializeField] private Vector2 hotspot = Vector2.zero;

    private enum CursorState { Normal, TrueHighlight, FalseHighlight }
    private CursorState currentState = CursorState.Normal;

    private void Awake()
    {
        // Standard singleton guard: if one already exists, destroy the duplicate.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        ShowNormal(); // set default cursor immediately on boot
    }

    /// <summary>
    /// Call when hovering over an interactable/non-interactable Selectable.
    /// </summary>
    public void ShowHover(bool interactable)
    {
        var target = interactable ? CursorState.TrueHighlight : CursorState.FalseHighlight;
        SetState(target);
    }

    /// <summary>
    /// Call when not hovering over anything relevant.
    /// </summary>
    public void ShowNormal()
    {
        SetState(CursorState.Normal);
    }

    private void SetState(CursorState newState)
    {
        // Guard against redundant native calls — Cursor.SetCursor has
        // real (if small) cost and doesn't need to be called every
        // frame if the state hasn't actually changed.
        if (newState == currentState) return;
        currentState = newState;

        switch (newState)
        {
            case CursorState.Normal:
                Cursor.SetCursor(normalCursor, hotspot, CursorMode.Auto);
                break;
            case CursorState.TrueHighlight:
                Cursor.SetCursor(trueHighlightCursor, hotspot, CursorMode.Auto);
                break;
            case CursorState.FalseHighlight:
                Cursor.SetCursor(falseHighlightCursor, hotspot, CursorMode.Auto);
                break;
        }
    }
}