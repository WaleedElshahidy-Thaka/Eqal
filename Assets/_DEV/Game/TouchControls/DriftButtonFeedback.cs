using UnityEngine;
using UnityEngine.UI;

// FD-11 §2 feedback: with no boost button, all boost feedback lives on the DRIFT button.
//   Ring   fills clockwise from the top with the drift reserve. Stage thresholds land on the three pips
//          (1/3, 2/3, full), so the ring reads "how close is the next boost" at a glance.
//   Pips   one per stage; lit once the stage is reached, flared when its boost fires.
//   Release  the ring dims. It shows the TRUE reserve: the chain keeps it for StageResetTicks, so a quick
//          re-hop carries on from it; when the chain times out the reserve - and the ring - drop to 0.
//   Haptic one short pulse per stage boost.
// Display only: reads the local car's replicated drift state, never decides anything itself.
public class DriftButtonFeedback : MonoBehaviour
{
    [SerializeField] TouchButton driftButton;

    [Header("Button face")]
    [SerializeField] Image face;
    [SerializeField] Sprite faceDefault;
    [Tooltip("Shown once stage 3 is reached in the current chain.")]
    [SerializeField] Sprite faceGolden;
    [SerializeField] Image pressHighlight;
    [SerializeField] Sprite highlightDefault;
    [SerializeField] Sprite highlightGolden;

    [Header("Reserve ring")]
    [Tooltip("Image Type = Filled, Radial 360, origin Top, clockwise.")]
    [SerializeField] Image ringFill;
    [SerializeField, Range(0f, 1f)] float releasedAlpha = 0.4f;
    [Tooltip("How fast the ring catches up with the reserve (fill per second). Drops snap.")]
    [SerializeField, Min(0.1f)] float fillSpeed = 6f;

    [Header("Stage pips (stage 1, 2, 3)")]
    [SerializeField] Image[] pips = new Image[3];
    [SerializeField] Sprite pipEmpty;
    [SerializeField] Sprite pipLit;
    [Tooltip("Stage 3's pip once reached.")]
    [SerializeField] Sprite pipTop;
    [SerializeField, Min(1f)] float pipFlareScale = 1.6f;

    [Header("Stage flare")]
    [SerializeField] Image flare;
    [SerializeField] Sprite flareStage;
    [Tooltip("Stage 3's flare.")]
    [SerializeField] Sprite flareTop;
    [SerializeField, Min(0.05f)] float flareSeconds = 0.4f;

    [Header("Haptic")]
    [SerializeField, Min(0)] int hapticMilliseconds = 25;
    [SerializeField, Range(1, 255)] int hapticAmplitude = 180;

    PlayerMatchState local;
    PlayerMovement movement;
    bool initialized;
    int lastStageReached;
    int lastBoostTick;
    float shownFill;
    float flareTime;
    int flaredPip = -1;
    Vector3[] pipBaseScale;

    void Awake()
    {
        pipBaseScale = new Vector3[pips.Length];
        for (int i = 0; i < pips.Length; i++) pipBaseScale[i] = pips[i] != null ? pips[i].rectTransform.localScale : Vector3.one;
        SetFlareAlpha(0f);
        ShowIdle();
    }

    void Update()
    {
        if (!ResolveLocal())
        {
            initialized = false;
            ShowIdle();
            return;
        }

        int reached = Mathf.Clamp(movement.DriftStageReached, 0, 3);
        int boostTick = movement.LastBoostTick;

        // A stage boost fired: the stage went up and a boost started. Overdrive starts boosts without a
        // stage, so it never flares a pip or buzzes.
        if (initialized && reached > lastStageReached && boostTick != lastBoostTick)
        {
            Flare(reached);
            AndroidHaptics.Pulse(hapticMilliseconds, hapticAmplitude);
        }
        initialized = true;
        lastStageReached = reached;
        lastBoostTick = boostTick;

        // Ring
        float target = ReserveToFill(movement.DriftReserveValue);
        shownFill = target < shownFill ? target : Mathf.MoveTowards(shownFill, target, fillSpeed * Time.unscaledDeltaTime);
        bool active = movement.CurrentDriftPhase != DriftPhase.Neutral || (driftButton != null && driftButton.IsHeld);
        if (ringFill != null)
        {
            ringFill.fillAmount = shownFill;
            Color c = ringFill.color;
            c.a = Mathf.MoveTowards(c.a, active ? 1f : releasedAlpha, Time.unscaledDeltaTime * 4f);
            ringFill.color = c;
        }

        bool golden = reached >= 3;
        SetSprite(face, golden ? faceGolden : faceDefault);
        SetSprite(pressHighlight, golden ? highlightGolden : highlightDefault);

        for (int i = 0; i < pips.Length; i++)
        {
            if (pips[i] == null) continue;
            bool lit = i < reached;
            SetPipSprite(pips[i], !lit ? pipEmpty : (i == 2 && pipTop != null ? pipTop : pipLit));
        }

        AnimateFlare();
    }

    // Piecewise: each stage's threshold sits on its pip (1/3, 2/3, full).
    float ReserveToFill(float reserve)
    {
        HandlingValues h = HandlingValuesProvider.Current;
        if (h == null || h.Stage3Threshold <= 0f) return 0f;
        float t1 = h.Stage1Threshold, t2 = h.Stage2Threshold, t3 = h.Stage3Threshold;
        if (reserve <= t1) return Mathf.Clamp01(reserve / Mathf.Max(0.01f, t1)) / 3f;
        if (reserve <= t2) return (1f + (reserve - t1) / Mathf.Max(0.01f, t2 - t1)) / 3f;
        return Mathf.Clamp01((2f + (reserve - t2) / Mathf.Max(0.01f, t3 - t2)) / 3f);
    }

    void Flare(int stage)
    {
        flareTime = flareSeconds;
        flaredPip = stage - 1;
        if (flare != null) flare.sprite = stage >= 3 && flareTop != null ? flareTop : flareStage;
    }

    void AnimateFlare()
    {
        if (flareTime <= 0f) return;
        flareTime = Mathf.Max(0f, flareTime - Time.unscaledDeltaTime);
        float k = flareTime / flareSeconds; // 1 -> 0
        SetFlareAlpha(k);
        if (flare != null) flare.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.08f, k);

        for (int i = 0; i < pips.Length; i++)
        {
            if (pips[i] == null) continue;
            float s = i == flaredPip ? Mathf.Lerp(1f, pipFlareScale, k) : 1f;
            pips[i].rectTransform.localScale = pipBaseScale[i] * s;
        }
    }

    void ShowIdle()
    {
        shownFill = 0f;
        lastStageReached = 0;
        if (ringFill != null) ringFill.fillAmount = 0f;
        SetSprite(face, faceDefault);
        SetSprite(pressHighlight, highlightDefault);
        for (int i = 0; i < pips.Length; i++)
        {
            if (pips[i] == null) continue;
            SetPipSprite(pips[i], pipEmpty);
            pips[i].rectTransform.localScale = pipBaseScale != null ? pipBaseScale[i] : Vector3.one;
        }
        flareTime = 0f;
        SetFlareAlpha(0f);
    }

    void SetFlareAlpha(float a)
    {
        if (flare == null) return;
        Color c = flare.color;
        c.a = a;
        flare.color = c;
        flare.enabled = a > 0.001f;
    }

    // Pip sprites differ in size (the lit ones carry a glow), so each is shown at its own size.
    static void SetPipSprite(Image image, Sprite sprite)
    {
        if (image == null || sprite == null || image.sprite == sprite) return;
        image.sprite = sprite;
        image.SetNativeSize();
    }

    static void SetSprite(Image image, Sprite sprite)
    {
        if (image != null && sprite != null && image.sprite != sprite) image.sprite = sprite;
    }

    bool ResolveLocal()
    {
        var current = PlayerRoster.Local;
        if (current != local)
        {
            local = current;
            movement = local != null ? local.GetComponent<PlayerMovement>() : null;
            initialized = false;
        }
        return local != null && local.HasState && movement != null && local.Object != null && local.Object.IsValid;
    }
}
