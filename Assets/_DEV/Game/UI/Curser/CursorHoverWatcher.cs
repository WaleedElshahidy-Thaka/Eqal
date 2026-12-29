using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Lives alongside CursorManager in the bootstrap scene (DontDestroyOnLoad).
/// Each frame the pointer moves, raycasts the full EventSystem stack and
/// looks for the topmost Button or Button2 under the cursor. Works for
/// both types since they share the Selectable base — no edits to either
/// button class required.
/// </summary>
public class CursorHoverWatcher : MonoBehaviour
{
    // Reused every frame to avoid GC churn from repeated allocation.
    private PointerEventData pointerEventData;
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

    private Vector3 lastMousePosition;

    private void Awake()
    {
        pointerEventData = new PointerEventData(EventSystem.current);
    }

    private void Update()
    {
        // Skip all work entirely if the mouse hasn't moved since last frame.
        if (Input.mousePosition == lastMousePosition) return;
        lastMousePosition = Input.mousePosition;

        if (EventSystem.current == null) return; // e.g. during scene transition

        pointerEventData.position = Input.mousePosition;
        raycastResults.Clear();
        EventSystem.current.RaycastAll(pointerEventData, raycastResults);

        Selectable hoveredSelectable = FindTopmostButtonSelectable();

        if (hoveredSelectable != null)
            CursorManager.Instance.ShowHover(hoveredSelectable.interactable);
        else if (IsOverPlayableMap())
            CursorManager.Instance.ShowHover(true);
        else
            CursorManager.Instance.ShowNormal();
    }

    // The World Map pins are MapMarkers, not Buttons. Only the topmost hit counts, so a pin behind a
    // popup is ignored; the pin's graphics are children of the marker. Locked pins keep the normal cursor.
    private bool IsOverPlayableMap()
    {
        if (raycastResults.Count == 0) return false;
        var marker = raycastResults[0].gameObject.GetComponentInParent<MapMarker>();
        return marker != null && !marker.IsLocked;
    }

    /// <summary>
    /// Walks raycast hits top-to-bottom and returns the first one that is
    /// specifically a Button or Button2 (not other Selectables like
    /// Toggle/Slider, which we don't want this cursor swap applied to).
    /// </summary>
    private Selectable FindTopmostButtonSelectable()
    {
        foreach (var result in raycastResults)
        {
            // Button covers stock UnityEngine.UI.Button; Button2 is the
            // project's custom class. Both derive from Selectable, so
            // .interactable works identically on either.
            var button = result.gameObject.GetComponent<Button>();
            if (button != null) return button;

            var button2 = result.gameObject.GetComponent<Button2>();
            if (button2 != null) return button2;
        }
        return null;
    }
}