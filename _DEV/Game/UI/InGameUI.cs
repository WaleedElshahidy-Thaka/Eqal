using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The in-game half of the UI (InGameUI). The lobby half is LobbyUI. Read-only: it shows replicated
// match state and changes nothing.
//
//   ScoreBoardPanel   - live scores, sorted, with delta to leader and the Crown holder marked (FD-01)
//   TimerPanel        - "STARTS IN 3" during the countdown, then M:SS; red + pulse in the last 10 s
//   PowerUPPanel      - your one slot: empty, reveal roll on pickup, held item, effect running (FD-04)
//   StreakScorePanel  - YOUR current streak score: points earned since you took the Crown
//
// Visible from the start countdown until the final whistle; the results screen takes over after.
// Panels with a UITransition animate in and out.
[RequireComponent(typeof(CanvasGroup))]
public class InGameUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] GameObject scoreBoardPanel;
    [SerializeField] GameObject timerPanel;
    [SerializeField] GameObject powerUpPanel;
    [SerializeField] GameObject streakScorePanel;
    [SerializeField, Min(0f)] float fadeSeconds = 0.3f;

    [Header("Scoreboard")]
    [SerializeField] TMP_Text scoreboardTitle;
    [SerializeField] Transform playerSlotContainer;
    [Tooltip("Optional. Used to add rows if the container has fewer than six.")]
    [SerializeField] ScoreboardRowView rowPrefab;

    [Header("Timer")]
    [SerializeField] TMP_Text timerTitle;
    [SerializeField] TMP_Text timerText;
    [Tooltip("Pulses once a second in the final seconds. Usually TimerPanel/Content.")]
    [SerializeField] Transform timerContent;
    [SerializeField] Color timerNormalColor = Color.white;
    [SerializeField] Color timerFinalColor = new Color(1f, 0.3f, 0.3f);
    [Tooltip("FD-01: colour shift and pulse for the final 10 s.")]
    [SerializeField, Min(0)] int finalSeconds = 10;
    [Tooltip("02:30 instead of 2:30 (mockup).")]
    [SerializeField] bool padMinutes = true;

    [Header("Power-up slot")]
    [SerializeField] Image powerUpIcon;
    [Tooltip("One per item, in PowerUpType order: Overdrive, Grapple Field, Damper Field, Oil Slick, Repulse Pulse.")]
    [SerializeField] Sprite[] itemSprites = new Sprite[5];
    [Tooltip("The empty slot stays visible so players learn it exists (FD-04).")]
    [SerializeField] Sprite emptySprite;
    [SerializeField] Color emptyColor = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] Color heldColor = Color.white;
    [SerializeField] Color activeColor = new Color(0.4f, 1f, 1f);
    [Tooltip("Optional key prompt next to the icon.")]
    [SerializeField] TMP_Text keyPromptText;
    [Tooltip("Optional: the held item's name next to the key prompt (\"Overdrive\").")]
    [SerializeField] TMP_Text powerUpNameText;

    // Sheet keys of the item names, in PowerUpType order like the sprites. Text: GameLocalization.csv.
    static readonly string[] ItemNameKeys = { "pu_overdrive", "pu_grapple", "pu_damper", "pu_oil", "pu_repulse" };

    [Header("Power-up section fade")]
    [Tooltip("CanvasGroups that light up while you have a power-up, e.g. the item name (Power-UpTitle) or the whole " +
             "KeyInfo row. Alpha 1 with an item; Empty Alpha without. The name text is never cleared - it fades out " +
             "with these groups, and snaps back to alpha 1 whenever it changes to a new item.")]
    [SerializeField] CanvasGroup[] powerUpGroups;
    [Tooltip("Alpha of those groups while the slot is empty. 0 = hidden, 0.35 = dimmed.")]
    [SerializeField, Range(0f, 1f)] float powerUpEmptyAlpha = 0f;
    [Tooltip("Also stay lit while a used item's effect is still running (Damper, Grapple, Repulse charging).")]
    [SerializeField] bool powerUpLitWhileEffectRuns = true;
    [SerializeField, Min(0f)] float powerUpFadeSeconds = 0.25f;
    [SerializeField] string keyPrompt = "F";
    [Tooltip("FD-04 reveal: the slot rolls through items for about half a second, then settles.")]
    [SerializeField, Min(0f)] float revealSeconds = 0.5f;
    [SerializeField, Min(0.02f)] float revealStepSeconds = 0.06f;

    [Header("Streak (yours only)")]
    [SerializeField] TMP_Text streakScoreText;
    [Tooltip("Off: always shown (0 while you don't hold the Crown). On: only shown while you hold it.")]
    [SerializeField] bool hideWhenNotHolding = false;


    CanvasGroup group;
    bool visible;
    bool appliedOnce;

    readonly List<ScoreboardRowView> rows = new List<ScoreboardRowView>();
    readonly List<PlayerMatchState> sorted = new List<PlayerMatchState>();
    readonly Dictionary<NetworkId, int> lastRank = new Dictionary<NetworkId, int>();

    int lastTimerSecond = -1;
    float timerPulse;
    Vector3 timerBaseScale = Vector3.one;

    PowerUpType lastHeld = PowerUpType.None;
    PowerUpType lastShownItem = PowerUpType.None; // what the name showed last frame (None = faded out)
    float revealEndsAt;
    float iconPulse;
    Vector3 iconBaseScale = Vector3.one;

    bool wasHolding;
    int streakStartScore;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (timerContent != null) timerBaseScale = timerContent.localScale;
        if (powerUpIcon != null) iconBaseScale = powerUpIcon.rectTransform.localScale;
        UIText.Set(keyPromptText, keyPrompt); // a key name (F): the same in every language
        CollectRows();
        ApplyVisible(false, animate: false);
    }

    void Update()
    {
        var timer = MatchTimerState.Instance;
        bool show = timer != null && timer.HasStateSafe() && timer.IsStartedOrPlaying() && !timer.Finished;

        if (show != visible || !appliedOnce)
            ApplyVisible(show, animate: appliedOnce);
        appliedOnce = true;

        if (!show) return;

        RefreshTimer(timer);
        RefreshScoreboard();
        RefreshPowerUp();
        RefreshStreak();
        AnimatePulses();
    }

    // ─── Show / hide ─────────────────────────────────────────────────────

    void ApplyVisible(bool show, bool animate)
    {
        visible = show;
        group.blocksRaycasts = false; // HUD only - never steals clicks
        group.interactable = false;

        if (!animate || fadeSeconds <= 0f) group.alpha = show ? 1f : 0f;
        else StartFade(show ? 1f : 0f);

        SetActive(scoreBoardPanel, show, animate);
        SetActive(timerPanel, show, animate);
        SetActive(powerUpPanel, show, animate);
        SetActive(streakScorePanel, show && !hideWhenNotHolding, animate);

        if (!show)
        {
            // Fresh state for the next match.
            lastRank.Clear();
            lastTimerSecond = -1;
            lastHeld = PowerUpType.None;
            wasHolding = false;
        }
    }

    Coroutine fade;
    void StartFade(float to)
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeRoutine(to));
    }

    System.Collections.IEnumerator FadeRoutine(float to)
    {
        float from = group.alpha;
        float time = 0f;
        while (time < fadeSeconds)
        {
            time += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(time / fadeSeconds));
            yield return null;
        }
        group.alpha = to;
        fade = null;
    }

    // ─── Timer ───────────────────────────────────────────────────────────

    void RefreshTimer(MatchTimerState timer)
    {
        if (timer.InIntro)
        {
            // Just arrived in the arena, before the 3-2-1.
            UIText.SetKey(timerTitle, "hud_get_ready");
            UIText.Set(timerText, "");
            return;
        }

        if (timer.InCountdown)
        {
            UIText.SetKey(timerTitle, "hud_starts_in");
            UIText.Set(timerText, UIText.Number("{0}", Mathf.CeilToInt(timer.CountdownSecondsRemaining)));
            SetColor(timerText, timerNormalColor);
            return;
        }

        int seconds = Mathf.CeilToInt(timer.SecondsRemaining);
        bool final = seconds <= finalSeconds;

        UIText.SetKey(timerTitle, "hud_time");
        UIText.Set(timerText, UIText.Number(padMinutes ? "{0:00}:{1:00}" : "{0}:{1:00}", seconds / 60, seconds % 60));
        SetColor(timerText, final ? timerFinalColor : timerNormalColor);

        // One pulse per second in the final stretch.
        if (final && seconds != lastTimerSecond && seconds > 0) timerPulse = 1f;
        lastTimerSecond = seconds;
    }

    // ─── Scoreboard ──────────────────────────────────────────────────────

    void RefreshScoreboard()
    {
        UIText.SetKey(scoreboardTitle, "hud_scoreboard");

        sorted.Clear();
        var cars = PlayerRoster.Active;
        for (int i = 0; i < cars.Count; i++)
            if (cars[i] != null && cars[i].HasState) sorted.Add(cars[i]);

        // Highest score first; ties keep seat order so rows don't flicker.
        sorted.Sort((a, b) => b.Score != a.Score ? b.Score.CompareTo(a.Score) : a.Slot.CompareTo(b.Slot));

        int leaderScore = sorted.Count > 0 ? sorted[0].Score : 0;
        var crown = CrownMatchState.Instance;
        var local = PlayerRoster.Local;
        int localRank = compactScoreboard ? sorted.IndexOf(local) : -1;

        for (int i = 0; i < rows.Count; i++)
        {
            int rank = RankShownInRow(i, localRank);   // index into sorted, -1 = row unused
            bool used = rank >= 0;
            if (rows[i].gameObject.activeSelf != used) rows[i].gameObject.SetActive(used);
            if (!used) continue;

            var car = sorted[rank];
            bool hasCrown = crown != null && crown.IsHolder(car.Object);

            rows[i].Show(rank + 1, PlayerNames.Of(car), car.Score, leaderScore - car.Score,
                         SeatColor(car.Slot), car == local, hasCrown);

            // Moved up: bounce the row. FD-01 - "the animation is the feedback".
            NetworkId id = car.Object.Id;
            if (lastRank.TryGetValue(id, out int previous) && rank < previous) Punch(rows[i].gameObject);
            lastRank[id] = rank;
        }
    }

    // Full board: row i shows rank i. Compact (FD-11 touch): leader, second, and you if you're lower.
    int RankShownInRow(int row, int localRank)
    {
        if (!compactScoreboard) return row < sorted.Count ? row : -1;
        if (row < 2) return row < sorted.Count ? row : -1;
        if (row == 2 && localRank >= 2) return localRank;
        return -1;
    }

    // ─── FD-11 touch layout hooks (TouchHudLayout calls these on Android only) ─

    bool compactScoreboard;

    public void SetCompactScoreboard(bool compact) => compactScoreboard = compact;

    // The power-up becomes a button on touch: draw the same slot (icon, name, reveal roll, effect blink)
    // into the button instead of the desktop panel, which is hidden.
    public void UseTouchPowerUpSlot(GameObject panel, Image icon, TMP_Text nameText, CanvasGroup[] groups)
    {
        if (powerUpPanel != null && powerUpPanel != panel)
        {
            if (powerUpPanel.TryGetComponent(out UITransition t)) t.SetVisibleImmediate(false);
            powerUpPanel.SetActive(false);
        }

        powerUpPanel = panel;
        powerUpIcon = icon;
        powerUpNameText = nameText;
        powerUpGroups = groups;
        keyPromptText = null; // no key on touch
        if (powerUpIcon != null) iconBaseScale = powerUpIcon.rectTransform.localScale;
        lastShownItem = PowerUpType.None;
        SetActive(powerUpPanel, visible, false);
    }

    // ─── Power-up slot ───────────────────────────────────────────────────

    void RefreshPowerUp()
    {
        var local = PlayerRoster.Local;
        PowerUpType held = PowerUpType.None;
        if (local != null && local.TryGetComponent(out PowerUpInventory inventory)) held = inventory.HeldItem;

        // Just picked something up: roll, then settle (FD-04 reveal).
        if (held != PowerUpType.None && lastHeld == PowerUpType.None)
            revealEndsAt = Time.unscaledTime + revealSeconds;
        lastHeld = held;

        bool revealing = held != PowerUpType.None && revealEndsAt - Time.unscaledTime > 0f;
        PowerUpType effect = ActiveEffect(local);

        // What the name shows: the held item once the roll has settled, otherwise a running effect.
        PowerUpType shown = held != PowerUpType.None
            ? (revealing ? PowerUpType.None : held)
            : (powerUpLitWhileEffectRuns ? effect : PowerUpType.None);

        // The name is never blanked: an empty slot only fades the groups out, so the text fades
        // with them instead of vanishing. Every update - a new item, or the same item picked up
        // again - sets the name and snaps the groups straight to full alpha.
        if (shown != PowerUpType.None && shown != lastShownItem)
        {
            UIText.Set(powerUpNameText, ItemName(shown));
            SetPowerUpGroupsAlpha(1f);
        }
        lastShownItem = shown;
        FadePowerUpGroups(shown != PowerUpType.None ? 1f : powerUpEmptyAlpha);

        if (powerUpIcon == null) return;

        if (held != PowerUpType.None)
        {
            if (revealing)
            {
                float left = revealEndsAt - Time.unscaledTime;
                int step = Mathf.FloorToInt((revealSeconds - left) / revealStepSeconds);
                SetIcon(SpriteAt(step), heldColor);
                return;
            }

            if (powerUpIcon.sprite != ItemSprite(held)) iconPulse = 1f; // the settle
            SetIcon(ItemSprite(held), heldColor);
            SetActive(keyPromptText != null ? keyPromptText.gameObject : null, true, false);
            return;
        }

        SetActive(keyPromptText != null ? keyPromptText.gameObject : null, false, false);

        // Slot empty but an effect is running: show it, gently blinking.
        if (effect != PowerUpType.None)
        {
            Color c = activeColor;
            c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
            SetIcon(ItemSprite(effect), c);
            return;
        }

        SetIcon(emptySprite, emptyColor);
    }

    static PowerUpType ActiveEffect(PlayerMatchState local)
    {
        if (local == null) return PowerUpType.None;
        if (local.TryGetComponent(out DamperField damper) && damper.IsActive) return PowerUpType.DamperField;
        if (local.TryGetComponent(out GrappleField grapple) && grapple.IsActive) return PowerUpType.GrappleField;
        if (local.TryGetComponent(out RepulsePulse repulse) && repulse.IsCharging) return PowerUpType.RepulsePulse;
        return PowerUpType.None;
    }

    void SetPowerUpGroupsAlpha(float alpha)
    {
        if (powerUpGroups == null) return;
        foreach (var g in powerUpGroups) if (g != null) g.alpha = alpha;
    }

    // Eases each group toward the target alpha; never blocks clicks (it's a HUD).
    void FadePowerUpGroups(float target)
    {
        if (powerUpGroups == null) return;
        float step = powerUpFadeSeconds > 0f ? Time.unscaledDeltaTime / powerUpFadeSeconds : 1f;
        foreach (var g in powerUpGroups)
        {
            if (g == null) continue;
            g.alpha = Mathf.MoveTowards(g.alpha, target, step);
            g.blocksRaycasts = false;
        }
    }

    static string ItemName(PowerUpType item)
    {
        int index = (int)item - 1; // None = 0
        return index >= 0 && index < ItemNameKeys.Length ? UIText.Get(ItemNameKeys[index]) : "";
    }

    Sprite ItemSprite(PowerUpType item)
    {
        int index = (int)item - 1; // None = 0
        return itemSprites != null && index >= 0 && index < itemSprites.Length ? itemSprites[index] : emptySprite;
    }

    Sprite SpriteAt(int step) =>
        itemSprites != null && itemSprites.Length > 0 ? itemSprites[step % itemSprites.Length] : emptySprite;

    void SetIcon(Sprite sprite, Color color)
    {
        if (powerUpIcon.sprite != sprite) powerUpIcon.sprite = sprite;
        if (powerUpIcon.color != color) powerUpIcon.color = color;
        powerUpIcon.enabled = sprite != null;
    }

    // ─── Your streak ─────────────────────────────────────────────────────

    // Each player sees only their own streak: the points earned since they took the Crown.
    // Losing the Crown ends the streak and it drops back to 0. Uses the replicated score, so it's exact.
    void RefreshStreak()
    {
        var local = PlayerRoster.Local;
        var crown = CrownMatchState.Instance;
        bool holding = local != null && crown != null && crown.IsHolder(local.Object);

        if (holding && !wasHolding)
        {
            streakStartScore = local.Score; // a new streak starts from the score you had at pickup
            Punch(streakScorePanel);
        }
        wasHolding = holding;

        if (hideWhenNotHolding) SetActive(streakScorePanel, holding, true);

        int streak = holding ? Mathf.Max(0, local.Score - streakStartScore) : 0;
        UIText.Set(streakScoreText, UIText.Number("{0}", streak));
    }

    // ─── Pulses ──────────────────────────────────────────────────────────

    void AnimatePulses()
    {
        float decay = Time.unscaledDeltaTime * 5f;

        if (timerContent != null)
        {
            timerPulse = Mathf.Max(0f, timerPulse - decay);
            timerContent.localScale = timerBaseScale * (1f + 0.15f * timerPulse);
        }

        if (powerUpIcon != null)
        {
            iconPulse = Mathf.Max(0f, iconPulse - decay);
            powerUpIcon.rectTransform.localScale = iconBaseScale * (1f + 0.25f * iconPulse);
        }
    }

    // ─── Helpers ─────────────────────────────────────────────────────────

    void CollectRows()
    {
        rows.Clear();
        if (playerSlotContainer == null) return;

        foreach (Transform child in playerSlotContainer)
            if (child.TryGetComponent(out ScoreboardRowView row)) rows.Add(row);

        while (rows.Count < MatchmakingConfig.MaxPlayers && rowPrefab != null)
            rows.Add(Instantiate(rowPrefab, playerSlotContainer));

        if (rows.Count < MatchmakingConfig.MaxPlayers)
            Debug.LogWarning($"[InGameUI] {rows.Count} scoreboard rows for {MatchmakingConfig.MaxPlayers} cars - " +
                             "add ScoreboardRowView to each PlayerSlot or assign the row prefab.", this);
    }

    // Same colour as the car's ring and the other half of the UI (SeatPalette).
    static Color SeatColor(int slot) => SeatPalette.Get(slot);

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

    static void SetColor(TMP_Text label, Color color)
    {
        if (label != null && label.color != color) label.color = color;
    }
}

// Small readability helpers over MatchTimerState's public surface.
static class MatchTimerStateUIExtensions
{
    // The timer object can exist before its networked state is readable.
    public static bool HasStateSafe(this MatchTimerState timer) =>
        timer.Object != null && timer.Object.IsValid;

    // Countdown or match running.
    public static bool IsStartedOrPlaying(this MatchTimerState timer) =>
        timer.InCountdown || timer.IsPlaying;
}