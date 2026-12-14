using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;
using UnityEngine.UI;

// "HOST LEFT THE MATCH" - shown on every remaining player's screen when the host drops mid-match.
//
//   1. The host drops - seen as soon as it goes silent (no server tick for Host Silence Seconds),
//      not only when Photon reports it, which after a crash or lost connection takes several
//      seconds; or at once when Photon reports a clean exit (flow phase Reconnecting): everything stops where it is, like a pause - time
//      stops on this screen (Time.timeScale 0), the arena is held as it was (FrozenWorld), the camera
//      stays put, and the view turns black and white with the panel on top. All at once, no fades.
//   2. While the other players reconnect: "A bot will take over. / Reconnecting players..." - no number.
//   3. Everyone back (or the 10 s window over): MatchmakingSessionState sets one resume tick for all,
//      and the number counts 3, 2, 1 from it, so every screen shows the same second.
//   4. Play resumes: panel, grey and the time stop all go at once.
//
// Lobby host migrations are not shown here (the lobby has its own Reconnecting panel): only when a
// match timer exists. Text: host_left_* keys in GameLocalization.csv.
public class HostLeftOverlay : MonoBehaviour
{
    [SerializeField] MatchmakingFlowController flowController;

    [Header("Parts")]
    [Tooltip("Everything that shows; toggled on and off at once (no fades).")]
    [SerializeField] CanvasGroup overlay;
    [Tooltip("Full-screen dimming layer under the panel. Also stops clicks reaching the HUD meanwhile.")]
    [FormerlySerializedAs("frozenFrame")]
    [SerializeField] Graphic dimLayer;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text bodyText;
    [SerializeField] TMP_Text countText;

    [Header("Look")]
    [Tooltip("Camera saturation while shown: -100 = black and white.")]
    [SerializeField, Range(-100f, 0f)] float saturation = -100f;
    [Tooltip("Priority of the black-and-white volume; above the arena's own post-processing.")]
    [SerializeField] float volumePriority = 100f;

    [Header("Timing")]
    [Tooltip("Clients: show the panel once nothing has come from the host for this long, rather than " +
             "waiting for Photon to report the host gone (several seconds after a crash or lost " +
             "connection). If the host turns out to be fine, the panel goes and play carries on.")]
    [SerializeField, Min(0.5f)] float hostSilenceSeconds = 1.5f;

    const string TitleKey = "host_left_title";
    const string BotKey = "host_left_bot";
    const string WaitingKey = "host_left_waiting";
    const string ResumingKey = "host_left_resuming";
    const string CountKey = "host_left_count";

    // True while the panel is up (MatchTransitionFade stays out of the way meanwhile).
    public static bool IsShowing { get; private set; }

    bool shown;
    bool stoppedTime;         // we set Time.timeScale to 0 and owe it back
    float timeScaleBefore = 1f;
    int shownSeconds = int.MinValue; // what the number shows: -1 = waiting, else seconds

    Volume greyVolume;
    VolumeProfile greyProfile;

    void Awake()
    {
        if (flowController == null) flowController = FindFirstObjectByType<MatchmakingFlowController>();
        HideNow();
    }

    void OnEnable()
    {
        if (flowController != null) flowController.PhaseChanged += OnPhaseChanged;
    }

    void OnDisable()
    {
        if (flowController != null) flowController.PhaseChanged -= OnPhaseChanged;
        HideNow();
    }

    void OnDestroy()
    {
        if (greyVolume != null) Destroy(greyVolume.gameObject);
        if (greyProfile != null) Destroy(greyProfile);
    }

    void OnPhaseChanged(MatchmakingPhase phase)
    {
        if (phase != MatchmakingPhase.Reconnecting || shown) return;

        // Mid-match only: in the lobby there is no timer yet, and the lobby shows its own panel.
        var timer = MatchTimerState.Instance;
        if (timer == null || timer.Object == null || !timer.Object.IsValid) return;

        Show();
    }

    void Show()
    {
        UIText.SetKey(titleText, TitleKey);
        shownSeconds = int.MinValue;
        RefreshCountdown();

        SetGrey(1f);
        overlay.alpha = 1f;
        overlay.gameObject.SetActive(true);
        StopTime();
        shown = true;
        IsShowing = true;
    }

    void Update()
    {
        // Read every frame: the session keeps its silence bookkeeping current this way.
        var session = flowController != null ? flowController.Session : null;
        bool hostSilent = session != null && session.HostSilentSeconds >= hostSilenceSeconds;

        if (!shown)
        {
            if (hostSilent && MatchRunning())
            {
                session.FreezeView(); // hold the picture now, before anything drifts
                Show();
            }
            return;
        }

        if (hostSilent || StillNeeded()) RefreshCountdown();
        else HideNow();
    }

    // A match in play on this screen (not the lobby, not the results).
    bool MatchRunning()
    {
        if (flowController.Phase != MatchmakingPhase.Starting) return false;
        var timer = MatchTimerState.Instance;
        return timer != null && timer.Object != null && timer.Object.IsValid && !timer.Finished;
    }

    // Up while the session is moving to the new host, and while the restored match is held still.
    // (Between those the flow passes through Starting for a frame, which is why IsFrozen is read too.)
    bool StillNeeded()
    {
        if (flowController == null) return false;
        var phase = flowController.Phase;
        if (phase == MatchmakingPhase.Reconnecting || phase == MatchmakingPhase.Resuming) return true;
        var session = flowController.Session;
        return session != null && session.IsFrozen;
    }

    void RefreshCountdown()
    {
        var session = flowController != null ? flowController.Session : null;
        float remaining = session != null && session.IsFrozen ? session.ResumeSecondsRemaining : -1f;
        int seconds = remaining < 0f ? -1 : Mathf.Max(1, Mathf.CeilToInt(remaining));
        if (seconds == shownSeconds) return;
        shownSeconds = seconds;

        bool counting = seconds > 0;
        UIText.Set(bodyText, UIText.Get(BotKey) + "\n" + UIText.Get(counting ? ResumingKey : WaitingKey));

        if (countText != null)
        {
            countText.gameObject.SetActive(counting);
            if (counting) UIText.SetFormat(countText, CountKey, seconds);
        }
    }

    void HideNow()
    {
        shown = false;
        IsShowing = false;
        ResumeTime();
        FrozenWorld.Clear(); // normally gone already, when the restored objects arrived
        SetGrey(0f);
        if (overlay != null)
        {
            overlay.alpha = 0f;
            overlay.gameObject.SetActive(false);
        }
    }

    // ─── Time stop ───────────────────────────────────────────────────────

    // Everything local that animates on scaled time holds still: particles, animators, shader
    // motion, the chase camera, HUD tweens. The network simulation runs on unscaled time
    // (NetworkProjectConfig SimulationUpdateTimeMode), so the reconnect and the synced countdown
    // carry on underneath; this panel and its countdown read unscaled/tick time too.
    void StopTime()
    {
        if (stoppedTime) return;
        timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        stoppedTime = true;
    }

    void ResumeTime()
    {
        if (!stoppedTime) return;
        Time.timeScale = timeScaleBefore;
        stoppedTime = false;
    }

    // ─── Black and white ─────────────────────────────────────────────────

    // A global volume of its own, made at runtime, that overrides only saturation: the arena's own
    // post-processing (exposure, contrast, colour filter) stays as it is, just without colour.
    // On the Default layer, which the game camera's volume mask includes.
    void SetGrey(float weight)
    {
        if (weight <= 0f && greyVolume == null) return;
        EnsureVolume();
        greyVolume.weight = weight;
        greyVolume.enabled = weight > 0f;
    }

    void EnsureVolume()
    {
        if (greyVolume != null) return;

        greyProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        greyProfile.name = "HostLeft Black And White";
        var colour = greyProfile.Add<ColorAdjustments>();
        colour.saturation.Override(saturation);

        var go = new GameObject("HostLeft Black And White Volume") { layer = 0 };
        greyVolume = go.AddComponent<Volume>();
        greyVolume.isGlobal = true;
        greyVolume.priority = volumePriority;
        greyVolume.sharedProfile = greyProfile;
        greyVolume.weight = 0f;
    }
}
