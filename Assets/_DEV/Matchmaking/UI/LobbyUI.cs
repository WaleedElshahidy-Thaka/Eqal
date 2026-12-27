using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The lobby half of the UI. The in-game half is InGameUI. Put this on the LobbyUI object (the
// parent of the lobby panels), NOT on a Canvas shared with the in-game UI: hiding the lobby fades
// this object's CanvasGroup, and a CanvasGroup hides everything underneath it.
// A view for MatchmakingFlowController: shows and fills the lobby panels and forwards button clicks.
// No matchmaking logic of its own - when the match starts is decided by MatchStartRule.
//
//   PlayerListPanel         - one row per seat: players who pressed READY, then "FINDING PLAYER ..."
//   WaitingForPlayersPanel  - title + six robot icons, lit for each ready player
//   CountdownPanel          - "GAME WILL START IN N SEC", 120 s down to 0
//   ReadyButton             - READY starts the countdown (finds a match), CANCEL stops it
//   LeaveLobbyButton        - also cancels, whenever backing out is allowed
//
// The match starts at 0, or at once when six players are ready.
// The lobby fades out when the match starts and back in when the player returns to the lobby.
// It never touches a Canvas component, so it can't hide the in-game UI by accident.
//
// Transitions: any panel, button, row or icon with a UITransition animates in and out instead of
// popping; without one it simply switches on and off. Rows and icons pop as players join.
[RequireComponent(typeof(CanvasGroup))]
public class LobbyUI : MonoBehaviour
{
    [SerializeField] MatchmakingFlowController flowController;

    [Header("Panels")]
    [SerializeField] GameObject background;
    [SerializeField] GameObject lobbyBranding;
    [SerializeField] GameObject playerListPanel;
    [SerializeField] GameObject waitingForPlayersPanel;
    [SerializeField] GameObject countdownPanel;
    [SerializeField] GameObject lobbyActionsPanel;
    [Tooltip("Optional. The map strip with live votes (LobbyMapVote).")]
    [SerializeField] GameObject mapVotePanel;

    [Header("Player list")]
    [SerializeField] TMP_Text playerListTitle;
    [SerializeField] Transform playerSlotsContainer;
    [Tooltip("Optional. Used to add rows if the container has fewer than six PlayerSlot instances.")]
    [SerializeField] PlayerSlotView playerSlotPrefab;

    [Header("Waiting for players")]
    [SerializeField] TMP_Text waitingTitle;
    [SerializeField] Transform playerCountContainer;
    [Tooltip("Optional. Used to add icons if the container has fewer than six PlayerCountIcon instances.")]
    [SerializeField] Image playerCountIconPrefab;
    [SerializeField] Color iconReadyColor = Color.white;
    [SerializeField] Color iconEmptyColor = new Color(1f, 1f, 1f, 0.3f);

    [Header("Countdown")]
    [SerializeField] TMP_Text countdownTitle;
    [SerializeField] TMP_Text countdownText;

    [Header("Actions")]
    [SerializeField] Button readyButton;
    [SerializeField] TMP_Text readyButtonText;
    [SerializeField] Button leaveLobbyButton;
    [Tooltip("GameRulesBTN: opens the shared HOW TO PLAY pop-up.")]
    [SerializeField] Button gameRulesButton;

    // Text: lobby_* keys in GameLocalization.csv. Ready button: lobby_start_with_bots (alone, after 30 s),
    // lobby_ready (with other players), lobby_waiting_vote (after voting, until everyone has).
    // Timer: lobby_searching + lobby_search_seconds ({0} = seconds searched, up to the 120 s limit).
    [Tooltip("Let a player take their READY vote back by pressing again.")]
    [SerializeField] bool allowUnready = false;

    [Header("Transitions")]
    [Tooltip("How long the whole lobby takes to fade out when the match starts (and back in).")]
    [SerializeField, Min(0f)] float canvasFadeSeconds = 0.4f;
    [Tooltip("Coming from the World Map (FIND MATCH): wait this long before the lobby comes in, so it fades " +
             "in while the map's dive (WorldMapZoomTransition) is finishing - a soft overlap, not a cross-fade.")]
    [SerializeField, Min(0f)] float fadeInDelayFromWorldMap = 0.4f;

    [Header("Seat colours (seat 0 first) - row frames and status icons")]
    [SerializeField]
    Color[] seatColors =
    {
        new Color(0.30f, 0.55f, 1.00f), // blue
        new Color(0.10f, 0.85f, 0.95f), // cyan (yellow is kept for the HOST badge)
        new Color(1.00f, 0.20f, 0.45f), // pink
        new Color(0.15f, 0.90f, 0.55f), // green
        new Color(0.65f, 0.35f, 1.00f), // purple
        new Color(1.00f, 0.55f, 0.15f), // orange
    };

    CanvasGroup canvasGroup;
    bool lobbyVisible;
    Coroutine canvasFade;
    bool appliedOnce;
    MatchmakingPhase lastPhase = MatchmakingPhase.Idle;
    Coroutine delayedEntrance;
    int lastReadyCount;
    readonly List<PlayerSlotView> slots = new List<PlayerSlotView>();
    readonly List<Image> countIcons = new List<Image>();
    readonly List<PlayerMatchState> readyPlayers = new List<PlayerMatchState>();

    void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        WarnIfSharedCanvas();
        CollectRows();
        readyButton.onClick.AddListener(OnReadyButton);
        leaveLobbyButton.onClick.AddListener(OnLeaveButton);
        if (gameRulesButton != null) gameRulesButton.onClick.AddListener(OpenGameRules);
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

    // ─── Which panels show ───────────────────────────────────────────────

    void OnPhaseChanged(MatchmakingPhase phase)
    {
        if (delayedEntrance != null) { StopCoroutine(delayedEntrance); delayedEntrance = null; }
        bool fromWorldMap = lastPhase == MatchmakingPhase.Idle && phase.IsCancellable();
        lastPhase = phase;

        if (fromWorldMap && appliedOnce && fadeInDelayFromWorldMap > 0f && isActiveAndEnabled)
        {
            delayedEntrance = StartCoroutine(EnterAfterWorldMap());
            return;
        }
        ApplyPhase(phase);
    }

    System.Collections.IEnumerator EnterAfterWorldMap()
    {
        yield return new WaitForSecondsRealtime(fadeInDelayFromWorldMap);
        delayedEntrance = null;
        ApplyPhase(flowController.Phase);
    }

    void ApplyPhase(MatchmakingPhase phase)
    {
        // Idle and searching are the lobby. Everything after (the match, a host migration) belongs
        // to the in-game UI, so the lobby fades out - the component stays enabled so it
        // can switch back on when the player returns to the lobby.
        // The lobby screen is the search itself: Searching, Found, WaitingSolo, WaitingReady.
        // Idle (before Find Match) belongs to MatchMakingUI.
        bool searching = phase.IsCancellable();
        bool inLobby = searching;

        // The first time (scene start) everything is placed instantly - no animations on load.
        bool animate = appliedOnce;
        appliedOnce = true;

        FadeCanvas(inLobby, animate);

        SetActive(background, inLobby, animate);
        SetActive(lobbyBranding, inLobby, animate);
        SetActive(lobbyActionsPanel, inLobby, animate);
        SetActive(playerListPanel, searching, animate);
        // A guest plays offline with bots only: nobody to wait for, no countdown.
        SetActive(waitingForPlayersPanel, searching && !GameLaunch.IsGuest, animate);
        SetActive(countdownPanel, searching && !GameLaunch.IsGuest, animate);
        SetActive(leaveLobbyButton.gameObject, searching, animate);
        SetActive(mapVotePanel, searching, animate);

        if (!searching) lastReadyCount = 0; // the rows' entrance does the work next time
        Refresh();
    }

    void Update()
    {
        if (lobbyVisible) Refresh();
    }

    // Fades the lobby in or out with this object's CanvasGroup. Hidden = alpha 0 and no clicks;
    // the panels underneath are switched off by OnPhaseChanged, so a hidden lobby costs nothing.
    void FadeCanvas(bool visible, bool animate)
    {
        if (canvasFade != null) StopCoroutine(canvasFade);
        lobbyVisible = visible;
        canvasGroup.blocksRaycasts = visible;
        canvasGroup.interactable = visible;

        if (!animate || canvasFadeSeconds <= 0f || !isActiveAndEnabled)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            return;
        }

        canvasFade = StartCoroutine(FadeRoutine(visible));
    }

    System.Collections.IEnumerator FadeRoutine(bool visible)
    {
        float from = canvasGroup.alpha;
        float to = visible ? 1f : 0f;
        float time = 0f;
        while (time < canvasFadeSeconds)
        {
            time += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(time / canvasFadeSeconds));
            yield return null;
        }
        canvasGroup.alpha = to;
        canvasFade = null;
    }

    // The bug this prevents: LobbyUI on the root Canvas fades the root, and the in-game UI (a child
    // of the same root) fades with it.
    void WarnIfSharedCanvas()
    {
        if (GetComponentInChildren<InGameUI>(true) != null)
            Debug.LogError("[LobbyUI] The in-game UI is underneath this object, so hiding the lobby hides it too. " +
                           "Move LobbyUI onto the LobbyUI object (the parent of the lobby panels only).", this);
    }

    void Refresh()
    {
        var phase = flowController.Phase;
        if (!phase.IsCancellable()) return;

        RefreshReadyButton(phase);

        GatherReadyPlayers();
        RefreshPlayerList();
        RefreshPlayerCount(phase);
        RefreshCountdown(phase, flowController.Session);
    }

    // ─── Player list and robot icons ─────────────────────────────────────

    // Pressing READY puts a player in the search, so "ready" = searching and visible in the lobby.
    // You always see yourself, even before anyone else has joined. Sorted by seat.
    void GatherReadyPlayers()
    {
        readyPlayers.Clear();
        var local = PlayerRoster.Local;
        var cars = PlayerRoster.Active;

        for (int i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (car == null || !car.HasState || !car.IsSearching) continue;
            if (car != local && !car.InLobby) continue;
            readyPlayers.Add(car);
        }

        readyPlayers.Sort((a, b) => a.Slot.CompareTo(b.Slot));
    }

    void RefreshPlayerList()
    {
        var local = PlayerRoster.Local;
        UIText.SetKey(playerListTitle, "lobby_title");

        // Someone just joined: pop their row and their robot icon.
        if (readyPlayers.Count > lastReadyCount && lastReadyCount > 0)
        {
            for (int i = lastReadyCount; i < readyPlayers.Count; i++)
            {
                if (i < slots.Count) Punch(slots[i].gameObject);
                if (i < countIcons.Count) Punch(countIcons[i].gameObject);
            }
        }
        lastReadyCount = readyPlayers.Count;

        for (int i = 0; i < slots.Count; i++)
        {
            if (i < readyPlayers.Count)
            {
                var player = readyPlayers[i];
                // Lobby level (PlayerLobbyProfile, networked); unknown shows LV. 1.
                // Tick = voted READY, spinner = not yet.
                slots[i].ShowPlayer(PlayerNames.Of(player), SeatLevel(player), SeatColor(player.Slot),
                                    ready: player.IsReady, isLocal: player == local,
                                    isHost: player.WasHost); // WasHost follows the host through a host migration
            }
            else
            {
                slots[i].ShowEmpty();
            }
        }
    }

    // Unknown level shows as LV. 1, like every other level text.
    static int SeatLevel(PlayerMatchState player) => PlayerLobbyProfile.DisplayLevel(PlayerLobbyProfile.LevelOf(player));

    void RefreshPlayerCount(MatchmakingPhase phase)
    {
        string title =
            phase == MatchmakingPhase.Found ? "lobby_player_found" :
            EveryoneReady() ? "lobby_all_ready" :
            "lobby_waiting_players";
        UIText.SetKey(waitingTitle, title);

        for (int i = 0; i < countIcons.Count; i++)
        {
            bool found = i < readyPlayers.Count;
            countIcons[i].color = found ? iconReadyColor : iconEmptyColor;

            // A found player's icon stands still; empty seats keep hopping ("still searching").
            if (countIcons[i].TryGetComponent(out UIHopOffset hop)) hop.Hop = !found;
        }
    }

    // ─── Countdown ───────────────────────────────────────────────────────

    void RefreshCountdown(MatchmakingPhase phase, IActiveQuickMatchSession session)
    {
        if (phase == MatchmakingPhase.Found && session != null)
        {
            UIText.SetKey(countdownTitle, "lobby_joining_in");
            UIText.SetFormat(countdownText, "lobby_seconds", Mathf.CeilToInt(session.LobbyJoinSecondsRemaining));
            return;
        }

        // Counts UP from 0 s; at the limit (120 s) the match starts in any case.
        int seconds = Mathf.Min(Mathf.FloorToInt(ElapsedSeconds(session)), Mathf.RoundToInt(MatchmakingConfig.SearchDurationSeconds));
        UIText.SetKey(countdownTitle, "lobby_searching");
        UIText.SetFormat(countdownText, "lobby_search_seconds", seconds);
    }

    // The same timer the host uses: your own while alone, the lobby's shared timer once together.
    float ElapsedSeconds(IActiveQuickMatchSession session) =>
        session != null ? session.ElapsedSeconds : flowController.SearchElapsedSeconds;

    bool EveryoneReady()
    {
        if (readyPlayers.Count < 2) return false;
        foreach (var p in readyPlayers) if (!p.IsReady) return false;
        return true;
    }

    // ─── Buttons ─────────────────────────────────────────────────────────

    // No button until the choice unlocks at 30 s; then
    //   alone        -> START WITH BOTS
    //   with others  -> READY, and once you've voted, WAITING FOR THE OTHER PLAYERS TO VOTE
    void RefreshReadyButton(MatchmakingPhase phase)
    {
        bool solo = phase == MatchmakingPhase.WaitingSolo;
        bool vote = phase == MatchmakingPhase.WaitingReady;
        SetActive(readyButton.gameObject, solo || vote, animate: true);
        if (!solo && !vote) return;

        var session = flowController.Session;
        bool voted = vote && session != null && session.IsReady;

        UIText.SetKey(readyButtonText, solo ? "lobby_start_with_bots" : voted ? "lobby_waiting_vote" : "lobby_ready");

        bool interactable = !voted || allowUnready;
        if (readyButton.interactable != interactable) readyButton.interactable = interactable;
    }

    void OnReadyButton()
    {
        Punch(readyButton.gameObject);
        var phase = flowController.Phase;
        var session = flowController.Session;

        if (phase == MatchmakingPhase.WaitingSolo)
        {
            flowController.RequestStartWithBots();
        }
        else if (phase == MatchmakingPhase.WaitingReady && session != null)
        {
            if (!session.IsReady || allowUnready) flowController.ToggleReady();
        }
    }

    void OpenGameRules()
    {
        if (HowToPlayPopup.Instance != null) HowToPlayPopup.Instance.Open();
    }

    void OnLeaveButton()
    {
        if (flowController.Phase.IsCancellable()) flowController.Cancel();
    }

    // ─── Setup and helpers ───────────────────────────────────────────────

    // Uses the PlayerSlot / PlayerCountIcon instances already in the containers and tops them up to
    // six from the prefabs, so the scene can hold anywhere from zero to six of each.
    void CollectRows()
    {
        int seats = MatchmakingConfig.MaxPlayers;

        slots.Clear();
        if (playerSlotsContainer != null)
        {
            foreach (Transform child in playerSlotsContainer)
                if (child.TryGetComponent(out PlayerSlotView view)) slots.Add(view);

            while (slots.Count < seats && playerSlotPrefab != null)
                slots.Add(Instantiate(playerSlotPrefab, playerSlotsContainer));
        }

        countIcons.Clear();
        if (playerCountContainer != null)
        {
            foreach (Transform child in playerCountContainer)
                if (child.TryGetComponent(out Image icon)) countIcons.Add(icon);

            while (countIcons.Count < seats && playerCountIconPrefab != null)
                countIcons.Add(Instantiate(playerCountIconPrefab, playerCountContainer));
        }

        if (slots.Count < seats)
            Debug.LogWarning($"[LobbyUI] {slots.Count} player rows for {seats} seats - add PlayerSlots or assign the prefab.", this);
        if (countIcons.Count < seats)
            Debug.LogWarning($"[LobbyUI] {countIcons.Count} robot icons for {seats} seats - add PlayerCountIcons or assign the prefab.", this);
    }

    Color SeatColor(int slot) =>
        seatColors != null && seatColors.Length > 0 ? seatColors[Mathf.Abs(slot) % seatColors.Length] : Color.white;

    // With a UITransition: animate in/out (or place instantly the first time). Without: plain on/off.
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

    static void Punch(GameObject go)
    {
        if (go != null && go.TryGetComponent(out UITransition transition)) transition.Punch();
    }
}