using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;

// The event feed (bottom left) and the centre banner ("CROWN CAPTURED!") from the in-game mockup.
// FD-04 event feed: "worth a lot at 5-6 players where much happens off-camera".
//
// Read-only: every peer watches the replicated match state and notices the changes itself - the Crown
// appearing, changing hands, someone taking the lead - so nothing extra is sent over the network.
//
//   Feed lines      "The Crown has spawned!" / "<name> has captured / stolen / recaptured the crown" /
//                   "<name> took the lead!" - names in their seat colour. Lines don't time out:
//                   the newest is bright and each older one is fainter, until a new line pushes
//                   the oldest off the list (Max Lines)
//   Event Panel     "YOU : CAPTURED THE EQAL" when you take it, "<thief> : STOLE THE EQAL" when it's
//   (banner)        taken from you - only about you, so it never shouts about other people
public class MatchEventsUI : MonoBehaviour
{
    [Header("Event feed")]
    [Tooltip("Has a VerticalLayoutGroup; newest line goes at the bottom.")]
    [SerializeField] Transform feedContainer;
    [Tooltip("A single TextMeshPro line with Rich Text on.")]
    [SerializeField] TMP_Text feedLinePrefab;
    [SerializeField, Min(1)] int maxLines = 6;
    [Tooltip("Each line is this much as opaque as the one below it (newest = 1): 0.65 gives " +
             "1, 0.65, 0.42, 0.27, 0.18... Lower = stronger fade.")]
    [SerializeField, Range(0.1f, 1f)] float fadePerLine = 0.65f;
    [Tooltip("No line goes fainter than this.")]
    [SerializeField, Range(0f, 1f)] float minAlpha = 0.15f;
    [Tooltip("How quickly a line eases to its new opacity when a newer line arrives (per second).")]
    [SerializeField, Min(0.1f)] float alphaEaseSpeed = 6f;

    // Feed and banner text: feed_* and banner_* keys in GameLocalization.csv ({0} = the coloured name).
    const string crownSpawned = "feed_crown_spawned";
    const string captured = "feed_captured";
    const string stolen = "feed_stolen";
    const string recaptured = "feed_recaptured";
    const string tookLead = "feed_took_lead";
    const string droppedOil = "feed_dropped_oil";
    const string firedRepulse = "feed_fired_repulse";
    const string playerLeft = "feed_player_left";
    // Event Panel: "YOU : CAPTURED THE EQAL" / "<thief> : STOLE THE EQAL" - only these two.
    const string youWord = "banner_you";
    const string youCaptured = "banner_you_captured";
    const string youLost = "banner_stole_from_you";

    [Tooltip("Also list Oil Slick drops and Repulse Pulses.")]
    [SerializeField] bool showActivations = true;

    [Header("Centre banner")]
    [Tooltip("The banner panel. Give it a UITransition to slide or pop in.")]
    [SerializeField] GameObject banner;
    [SerializeField] TMP_Text bannerText;
    [SerializeField, Min(0.2f)] float bannerSeconds = 1.6f;

    struct Line { public TMP_Text text; }
    readonly List<Line> lines = new List<Line>();

    bool running;
    bool crownWasPresent;
    float nextCrownCheck;
    NetworkId lastHolder;
    NetworkId holderBefore; // who held it before lastHolder - for "recaptured"
    NetworkId lastLeader;
    float bannerHideAt = -1f;

    void OnEnable()
    {
        OilPatch.Dropped += OnOilDropped;
        RepulsePulse.Fired += OnRepulseFired;
        PlayerMatchState.PlayerLeftMatch += OnPlayerLeft;
        SetBanner(false, animate: false);
    }

    void OnDisable()
    {
        OilPatch.Dropped -= OnOilDropped;
        RepulsePulse.Fired -= OnRepulseFired;
        PlayerMatchState.PlayerLeftMatch -= OnPlayerLeft;
    }

    void Update()
    {
        var timer = MatchTimerState.Instance;
        bool nowRunning = timer != null && timer.Object != null && timer.Object.IsValid &&
                          (timer.InCountdown || timer.IsPlaying) && !timer.Finished;

        if (!nowRunning)
        {
            if (running) ResetForNextMatch();
            running = false;
            return;
        }

        // The match came back after the host left: pick up where it stands without announcing the
        // Crown, its holder or the leader again.
        if (!running && timer.Runner != null && timer.Runner.IsResume) CatchUpSilently();
        running = true;

        WatchCrownSpawn();
        WatchHolder();
        WatchLeader();
        AgeLines();

        if (bannerHideAt > 0f && Time.unscaledTime >= bannerHideAt)
        {
            bannerHideAt = -1f;
            SetBanner(false, animate: true);
        }
    }

    // ─── Watching the match ──────────────────────────────────────────────

    void WatchCrownSpawn()
    {
        if (Time.unscaledTime < nextCrownCheck) return;
        nextCrownCheck = Time.unscaledTime + 0.25f;

        bool present = FindFirstObjectByType<DataCrown>() != null;
        if (present && !crownWasPresent) Push(UIText.Get(crownSpawned));
        crownWasPresent = present;
    }

    void WatchHolder()
    {
        var crown = CrownMatchState.Instance;
        NetworkId holder = crown != null && crown.HasHolder ? crown.HolderId : default;
        if (holder == lastHolder) return;

        var local = PlayerRoster.Local;
        PlayerMatchState newHolder = FindCar(holder);

        if (newHolder != null)
        {
            string format = lastHolder == default ? captured
                          : holder == holderBefore ? recaptured
                          : stolen;
            Push(format, newHolder);

            if (newHolder == local) ShowBanner(UIText.Insert(youCaptured, Coloured(UIText.Get(youWord), local)));
        }

        // You had it and someone else took it.
        if (local != null && lastHolder == local.Object.Id && newHolder != null && newHolder != local)
            ShowBanner(UIText.Insert(youLost, Coloured(NameOf(newHolder), newHolder)));

        holderBefore = lastHolder;
        lastHolder = holder;
    }

    // Leader = strictly the highest score. A tie isn't a lead, so the feed doesn't flicker.
    void WatchLeader()
    {
        PlayerMatchState best = null;
        int bestScore = 0, second = 0;
        var cars = PlayerRoster.Active;
        for (int i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (car == null || !car.HasState) continue;
            if (car.Score > bestScore) { second = bestScore; bestScore = car.Score; best = car; }
            else if (car.Score > second) second = car.Score;
        }

        if (best == null || bestScore <= second) return;
        NetworkId id = best.Object.Id;
        if (id == lastLeader) return;
        lastLeader = id;

        Push(tookLead, best);
    }

    void OnOilDropped(OilPatch patch)
    {
        if (!running || !showActivations || patch == null) return;
        var car = FindCar(patch.DropperId);
        if (car != null) Push(droppedOil, car);
    }

    void OnRepulseFired(RepulsePulse pulse)
    {
        if (!running || !showActivations || pulse == null) return;
        if (pulse.TryGetComponent(out PlayerMatchState car)) Push(firedRepulse, car);
    }

    // A player left mid-match and a bot took their car. Raised on every peer; the name is the one they had.
    void OnPlayerLeft(PlayerMatchState car, string playerName)
    {
        if (!running || car == null) return;
        if (string.IsNullOrEmpty(playerName)) playerName = UIText.Get("player_default_feed");
        Push(UIText.Insert(playerLeft, Coloured(playerName, car)));
    }

    void CatchUpSilently()
    {
        crownWasPresent = FindFirstObjectByType<DataCrown>() != null;
        nextCrownCheck = Time.unscaledTime + 0.25f;

        var crown = CrownMatchState.Instance;
        lastHolder = crown != null && crown.HasHolder ? crown.HolderId : default;
        holderBefore = default;

        PlayerMatchState best = null;
        int bestScore = 0;
        var cars = PlayerRoster.Active;
        for (int i = 0; i < cars.Count; i++)
            if (cars[i] != null && cars[i].HasState && cars[i].Score > bestScore) { bestScore = cars[i].Score; best = cars[i]; }
        lastLeader = best != null ? best.Object.Id : default;
    }

    // ─── Feed ────────────────────────────────────────────────────────────

    // key: a feed_* sheet key with {0} for the name.
    void Push(string key, PlayerMatchState car)
    {
        Push(UIText.Insert(key, Coloured(NameOf(car), car)));
    }

    void Push(string message)
    {
        if (feedContainer == null || feedLinePrefab == null || string.IsNullOrEmpty(message)) return;

        var text = Instantiate(feedLinePrefab, feedContainer);
        UIText.Set(text, message);
        text.transform.SetAsLastSibling(); // newest at the bottom
        text.alpha = 1f;
        lines.Add(new Line { text = text });

        while (lines.Count > maxLines) RemoveLine(0);
    }

    // Opacity by position, not by time: newest 1, each older line fadePerLine times the one below.
    // Eased, so lines dim smoothly as newer ones arrive (unscaled: keeps working while paused).
    void AgeLines()
    {
        for (int i = lines.Count - 1; i >= 0; i--)
            if (lines[i].text == null) lines.RemoveAt(i);

        float step = Mathf.Clamp01(alphaEaseSpeed * Time.unscaledDeltaTime);
        int last = lines.Count - 1;
        for (int i = 0; i <= last; i++)
        {
            int fromNewest = last - i;
            float target = Mathf.Max(minAlpha, Mathf.Pow(fadePerLine, fromNewest));
            var text = lines[i].text;
            text.alpha = Mathf.Lerp(text.alpha, target, step);
        }
    }

    void RemoveLine(int index)
    {
        if (lines[index].text != null) Destroy(lines[index].text.gameObject);
        lines.RemoveAt(index);
    }

    // ─── Banner ──────────────────────────────────────────────────────────

    // message: the finished line (already localized and coloured).
    void ShowBanner(string message)
    {
        if (banner == null || string.IsNullOrEmpty(message)) return;
        UIText.Set(bannerText, message);

        bool alreadyShown = banner.activeSelf && bannerHideAt > 0f;
        SetBanner(true, animate: true);
        if (alreadyShown && banner.TryGetComponent(out UITransition t)) t.Punch(); // a new message on top
        bannerHideAt = Time.unscaledTime + bannerSeconds;
    }

    void SetBanner(bool show, bool animate)
    {
        if (banner == null) return;
        if (banner.TryGetComponent(out UITransition transition))
        {
            if (!animate) transition.SetVisibleImmediate(show);
            else if (show) transition.Show();
            else transition.Hide();
            return;
        }
        if (banner.activeSelf != show) banner.SetActive(show);
    }

    // ─── Helpers ─────────────────────────────────────────────────────────

    void ResetForNextMatch()
    {
        for (int i = lines.Count - 1; i >= 0; i--) RemoveLine(i);
        crownWasPresent = false;
        lastHolder = holderBefore = lastLeader = default;
        bannerHideAt = -1f;
        SetBanner(false, animate: false);
    }

    static string NameOf(PlayerMatchState car)
    {
        string name = PlayerNames.Of(car);
        return string.IsNullOrEmpty(name) ? UIText.Get("player_default_feed") : name;
    }

    // text in the car's seat colour
    static string Coloured(string text, PlayerMatchState car) =>
        $"<color=#{ColorUtility.ToHtmlStringRGB(SeatPalette.Get(car.Slot))}>{text}</color>";

    static PlayerMatchState FindCar(NetworkId id)
    {
        if (id == default) return null;
        var cars = PlayerRoster.Active;
        for (int i = 0; i < cars.Count; i++)
            if (cars[i] != null && cars[i].HasState && cars[i].Object.Id == id) return cars[i];
        return null;
    }
}
