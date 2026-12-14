using UnityEngine;

// Hides the mouse cursor while a match is being played (from the 3-2-1 countdown to the end),
// and shows it everywhere else: lobby, matchmaking, intro fade, pause menu, How To Play, results.
//
// Only sets Cursor.visible - CursorManager / CursorHoverWatcher (01 Skills copies) still pick the image.
// Put it on CurserHandler in Game-Arena.
public class MatchCursorVisibility : MonoBehaviour
{
    [SerializeField] MatchmakingFlowController flowController;

    void Update()
    {
        bool hide = InMatchPlay() && !PauseUI.IsOpen && !HowToPlayOpen();
        if (Cursor.visible == hide) Cursor.visible = !hide;
    }

    void OnDisable() => Cursor.visible = true; // never leave it hidden

    bool InMatchPlay()
    {
        if (flowController == null || flowController.Phase.IsPreMatch()) return false;
        var timer = MatchTimerState.Instance;
        return timer != null && timer.Object != null && timer.Object.IsValid &&
               timer.IsPlaying && !timer.InIntro; // countdown + match; Finished -> results -> shown
    }

    static bool HowToPlayOpen() => HowToPlayPopup.Instance != null && HowToPlayPopup.Instance.IsOpen;
}
