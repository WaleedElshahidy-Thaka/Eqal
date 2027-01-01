using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// FD-11 §3: the Android HUD. Lives on the touch-controls root (a child of Canvas(UI), above the HUD and
// below the pause/results screens). On any platform that isn't touch it switches itself off in Awake,
// so the desktop HUD is never touched. On touch it:
//   - shows the controls only while the match HUD is up, and stops them while paused
//   - draws the power-up slot into the POWER-UP button and hides the desktop power-up panel
//   - hides the desktop DRIFT bar (all boost feedback is on the DRIFT button)
//   - shows the full scoreboard (or, with compactScoreboard on, only leader / second / you), and hides the event feed
//   - nudges the streak panel left so the pause button has the top-right
//   - excludes the controls from Android's back/navigation edge gestures during the round
//
// The HUD is mirrored in Arabic by RtlMirror (OnEnable, order -100). Everything that MOVES a HUD panel
// therefore happens in Awake at order -200, in left-to-right terms, so the mirror flips it with the rest.
// The pause button sits in its own mirrored "TopBar", so in Arabic it takes the top-left, mirroring the
// HUD's top corners; the stick and buttons are not mirrored.
[DefaultExecutionOrder(-200)]
public class TouchHudLayout : MonoBehaviour
{
    [SerializeField] TouchControls controls;
    [SerializeField] CanvasGroup controlsGroup;
    [SerializeField, Min(0f)] float fadeSeconds = 0.2f;

    [Header("Power-up button (the slot InGameUI draws into)")]
    [SerializeField] InGameUI inGameUI;
    [SerializeField] GameObject powerUpSlotRoot;
    [SerializeField] Image powerUpIcon;
    [SerializeField] TMP_Text powerUpName;
    [SerializeField] CanvasGroup[] powerUpGroups;

    [Header("Desktop HUD pieces moved or hidden on touch")]
    [SerializeField] GameObject driftMeterPanel;
    [SerializeField] RectTransform scoreboardPanel;
    [Tooltip("Off: the full scoreboard, every player (as on desktop). On: leader, second and you only.")]
    [SerializeField] bool compactScoreboard = false;
    [Tooltip("Scoreboard height with three rows (title + leader, second, you).")]
    [SerializeField, Min(0f)] float compactScoreboardHeight = 230f;
    [Tooltip("Hidden on touch; desktop keeps it.")]
    [SerializeField] RectTransform eventFeed;
    [SerializeField] RectTransform streakPanel;
    [SerializeField] Vector2 streakPanelShift = new Vector2(-120f, 0f);

    [Header("Gesture exclusion (screen rects taken from these)")]
    [SerializeField] RectTransform[] gestureExcludedRects;

    bool live;
    bool liveApplied;
    Vector2Int exclusionScreen;

    void Awake()
    {
        if (!InputPlatform.IsTouch)
        {
            gameObject.SetActive(false); // desktop: nothing here runs, the HUD stays exactly as built
            return;
        }
        // Phones run from 4:3 tablets to 21:9. The canvas is built for 1920x1080 and its scaler matches width and
        // height half-and-half, which on a 20:9 phone leaves only ~966 units of height (panels overlap) and on a
        // 4:3 tablet only ~1660 units of width (How To Play is cut off). Expand always keeps at least 1920x1080
        // units, so every screen fits; the extra room goes to the sides (wide phones) or top/bottom (tablets).
        var scaler = GetComponentInParent<CanvasScaler>();
        if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // The game draws under the camera cutout (no black bar, no status-bar gap); every screen's panels move into
        // a safe-area container so none of them sits under it. Before RtlMirror runs (order -100), like the rest here.
        var canvas = GetComponentInParent<Canvas>();
        if (canvas != null) SafeAreaScreens.Install((RectTransform)canvas.rootCanvas.transform, transform);

        if (controlsGroup != null)
        {
            controlsGroup.alpha = 0f;
            controlsGroup.blocksRaycasts = false;
        }

        // Positions first, before RtlMirror mirrors the HUD (see the class comment).
        if (compactScoreboard && scoreboardPanel != null) CompactScoreboard();
        HideEventFeed();
        if (streakPanel != null) streakPanel.anchoredPosition += streakPanelShift;
    }

    void Start()
    {
        if (inGameUI != null)
        {
            inGameUI.SetCompactScoreboard(compactScoreboard);
            if (powerUpSlotRoot != null) inGameUI.UseTouchPowerUpSlot(powerUpSlotRoot, powerUpIcon, powerUpName, powerUpGroups);
        }
        HideDriftMeter();
    }

    void Update()
    {
        var timer = MatchTimerState.Instance;
        live = timer != null && timer.HasStateSafe() && timer.IsStartedOrPlaying() && !timer.Finished;

        if (controls != null) controls.Accepting = live && !PauseUI.IsOpen;

        if (controlsGroup != null)
        {
            float target = live ? 1f : 0f;
            controlsGroup.alpha = fadeSeconds > 0f
                ? Mathf.MoveTowards(controlsGroup.alpha, target, Time.unscaledDeltaTime / fadeSeconds)
                : target;
            controlsGroup.blocksRaycasts = live; // the pause button
            controlsGroup.interactable = live;
        }

        HideDriftMeter(); // its own transitions may try to show it
        HideEventFeed();
        UpdateGestureExclusion();
    }

    void OnDisable()
    {
        if (liveApplied) AndroidGestureExclusion.Clear();
        liveApplied = false;
    }

    void HideDriftMeter()
    {
        if (driftMeterPanel != null && driftMeterPanel.activeSelf) driftMeterPanel.SetActive(false);
    }

    // Keep the top edge where it is and shrink to three rows.
    void CompactScoreboard()
    {
        var rt = scoreboardPanel;
        float top = rt.anchoredPosition.y + rt.sizeDelta.y * (1f - rt.pivot.y);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, compactScoreboardHeight);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, top - compactScoreboardHeight * (1f - rt.pivot.y));
    }

    // The event feed is hidden on Android (desktop keeps it). Its position and layout are left untouched.
    void HideEventFeed()
    {
        if (eventFeed != null && eventFeed.gameObject.activeSelf) eventFeed.gameObject.SetActive(false);
    }

    void UpdateGestureExclusion()
    {
        var screen = new Vector2Int(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height);
        if (live == liveApplied && (!live || screen == exclusionScreen)) return;
        liveApplied = live;
        exclusionScreen = screen;

        if (!live || gestureExcludedRects == null)
        {
            AndroidGestureExclusion.Clear();
            return;
        }

        var rects = new List<Rect>();
        var corners = new Vector3[4];
        foreach (var rt in gestureExcludedRects)
        {
            if (rt == null) continue;
            rt.GetWorldCorners(corners); // overlay canvas: world = screen pixels
            rects.Add(Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y));
        }
        AndroidGestureExclusion.Set(rects);
    }
}
