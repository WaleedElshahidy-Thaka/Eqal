using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// The matchmaking screen (MatchMakingUI): the screen before a search - logo, match info
// (ROBOTS 6 / ROUND 90s / MODE FREE FOR ALL), the map selector (MapSelectorUI) and FIND MATCH. Shown while the flow is Idle: at start,
// and again after Return to Main Menu / Exit to Main Menu.
//
//   FIND MATCH  -> starts the search; this screen fades out and LobbyUI takes over (timer 0 -> 120 s)
//   Back arrow  -> whatever you hook to On Back (there's no main menu yet - e.g. quit, or a menu later)
//
// Fades only its own CanvasGroup, like the other screens.
[RequireComponent(typeof(CanvasGroup))]
public class MatchMakingUI : MonoBehaviour
{
    [SerializeField] MatchmakingFlowController flowController;

    [Header("Panels (shown on this screen; give them a UITransition to animate)")]
    [Tooltip("Blur-BG, LobbyBranding, MatchMackingInfo, MatchMackingActionsPanel, BackToGameBTN.")]
    [SerializeField] GameObject[] panels;
    [SerializeField, Min(0f)] float fadeSeconds = 0.3f;
    [Tooltip("Dive into the map instead of a plain fade (FIND MATCH) and back out (CANCEL). Empty = fade.")]
    [SerializeField] WorldMapZoomTransition zoomTransition;

    [Header("Buttons")]
    [SerializeField] Button findMatchButton;
    [SerializeField] Button backButton;
    [Tooltip("GameRulesBTN: opens the shared HOW TO PLAY pop-up.")]
    [SerializeField] Button gameRulesButton;
    [Tooltip("What the back arrow does. Empty = back to 01 Skills (GameLaunch.ReturnToLobby).")]
    [SerializeField] UnityEvent onBack;
    [Tooltip("The map selector: FIND MATCH stays off until it has enough maps picked. Empty = always on.")]
    [SerializeField] MapSelectorUI mapSelector;

    [Header("Match info")]
    [SerializeField] TMP_Text robotsText;
    [SerializeField] TMP_Text roundText;
    [SerializeField] TMP_Text modeText;
    // Text: mm_round_seconds ({0} = the match length read from the CrownMatchState prefab) and mm_mode_ffa
    // in GameLocalization.csv.
    [Tooltip("The prefab in a Resources folder that carries MatchTimerState (its Duration Seconds is the round length).")]
    [SerializeField] string matchStatePrefab = "CrownMatchState";
    [Tooltip("Key for the ROBOTS value, {0} = seats (e.g. mm_robots_count = \"{0} ROBOTS\"). Empty = the number alone.")]
    [SerializeField] string robotsKey = "";
    [Tooltip("Key for the ROUND value, {0} = seconds (mm_round_seconds = \"{0}s\", mm_round_seconds_long = \"{0} SECONDS\").")]
    [SerializeField] string roundKey = "mm_round_seconds";

    CanvasGroup group;
    Coroutine fade;
    bool visible;
    bool appliedOnce;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (flowController == null) flowController = FindFirstObjectByType<MatchmakingFlowController>();

        if (findMatchButton != null) findMatchButton.onClick.AddListener(OnFindMatch);
        if (backButton != null) backButton.onClick.AddListener(OnBack);
        if (gameRulesButton != null) gameRulesButton.onClick.AddListener(OpenGameRules);
        if (mapSelector != null) mapSelector.SelectionChanged += RefreshFindMatch;

        FillInfo();
    }

    void OnEnable()
    {
        flowController.PhaseChanged += OnPhaseChanged;
        OnPhaseChanged(flowController.Phase);
    }

    void OnDisable()
    {
        flowController.PhaseChanged -= OnPhaseChanged;
    }

    void OnDestroy()
    {
        if (mapSelector != null) mapSelector.SelectionChanged -= RefreshFindMatch;
    }

    bool HasEnoughMaps => mapSelector == null || mapSelector.HasEnoughMaps;

    void RefreshFindMatch()
    {
        if (findMatchButton != null && visible && flowController.Phase == MatchmakingPhase.Idle)
            findMatchButton.interactable = HasEnoughMaps;
    }

    void OnPhaseChanged(MatchmakingPhase phase)
    {
        bool show = phase == MatchmakingPhase.Idle;
        bool animate = appliedOnce;
        appliedOnce = true;
        if (show == visible && animate) return;

        visible = show;
        group.blocksRaycasts = show;
        group.interactable = show;
        if (show && findMatchButton != null) findMatchButton.interactable = HasEnoughMaps;

        if (fade != null) StopCoroutine(fade);
        if (!animate || !isActiveAndEnabled)
        {
            if (zoomTransition != null) zoomTransition.SetImmediate(group, show);
            else group.alpha = show ? 1f : 0f;
        }
        else if (zoomTransition != null)
            fade = StartCoroutine(show ? zoomTransition.PlayIn(group) : zoomTransition.PlayOut(group));
        else if (fadeSeconds <= 0f) group.alpha = show ? 1f : 0f;
        else fade = StartCoroutine(Fade(show ? 1f : 0f));

        if (panels != null)
            foreach (var panel in panels) SetActive(panel, show, animate);
    }

    void OnFindMatch()
    {
        if (flowController.Phase != MatchmakingPhase.Idle || !HasEnoughMaps) return;
        findMatchButton.interactable = false; // one press is enough
        flowController.FindMatch();
    }

    void OpenGameRules()
    {
        if (HowToPlayPopup.Instance != null) HowToPlayPopup.Instance.Open();
    }

    void OnBack()
    {
        if (onBack != null && onBack.GetPersistentEventCount() > 0)
        {
            onBack.Invoke();
            return;
        }
        GameLaunch.ReturnToLobby(); // nothing hooked: still go back to 01 Skills, never to the desktop
    }

    // ROBOTS = seats per match, ROUND = the match length on the prefab, MODE = the mode name.
    void FillInfo()
    {
        if (string.IsNullOrEmpty(robotsKey)) UIText.Set(robotsText, UIText.Number("{0}", MatchmakingConfig.MaxPlayers));
        else UIText.SetFormat(robotsText, robotsKey, MatchmakingConfig.MaxPlayers);
        UIText.SetKey(modeText, "mm_mode_ffa");

        if (roundText != null)
        {
            var prefab = Resources.Load<GameObject>(matchStatePrefab);
            var timer = prefab != null ? prefab.GetComponent<MatchTimerState>() : null;
            int seconds = timer != null ? Mathf.RoundToInt(timer.ConfiguredDurationSeconds) : 90;
            UIText.SetFormat(roundText, string.IsNullOrEmpty(roundKey) ? "mm_round_seconds" : roundKey, seconds);
        }
    }

    System.Collections.IEnumerator Fade(float to)
    {
        float from = group.alpha, time = 0f;
        while (time < fadeSeconds)
        {
            time += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(time / fadeSeconds));
            yield return null;
        }
        group.alpha = to;
        fade = null;
    }

    static void SetActive(GameObject go, bool active, bool animate)
    {
        if (go == null) return;
        if (go.TryGetComponent(out UITransition transition))
        {
            if (!animate) transition.SetVisibleImmediate(active);
            else if (active) transition.Show();
            else transition.Hide();
            return;
        }
        if (go.activeSelf != active) go.SetActive(active);
    }
}
