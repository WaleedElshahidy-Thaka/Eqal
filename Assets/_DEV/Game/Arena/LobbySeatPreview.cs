using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One of the six lobby stand-in robots - one per display position, all local (no networking). Replaces the
// single LobbyPreviewCar so the lobby always looks full, as in the mockup.
//
// Positions are per viewer: position 0 (the centre car) is always YOU, and positions 1..5 show the other players
// who have joined, in join order (seat order - seats are handed out from 0 as players join), with no gaps when
// someone leaves. So every player sees their own robot first, whoever hosts.
//
//   Ring / glow  - tinted with the shown player's seat colour from SeatPalette (blue, yellow, pink, green,
//                  purple, orange), the same colour that player has everywhere else (lobby list)
//   Name         - your name at position 0; the joined player's name elsewhere; "BOT" only for empty
//                  positions when Show Empty Seats As Bots is on
//   Hand-over    - once that player's real networked car is visible in the lobby (you're both in
//                  the lobby), this stand-in hides and the real car takes its place, with the same
//                  name, ring colour and seat. When the match starts, all stand-ins hide (bots fill
//                  the empty seats then).
//
// It never moves the car or touches the camera: place each robot yourself.
public class LobbySeatPreview : MonoBehaviour
{
    [SerializeField] MatchmakingFlowController flow;
    [Tooltip("Display position 0..5. 0 = you (the centre car); 1..5 = the other joined players in join order.")]
    [SerializeField, Range(0, 5)] int seat;

    [Header("Parts")]
    [SerializeField] GameObject visual;
    [SerializeField] GameObject nameTag;
    [Tooltip("The name + level plate on the name tag. Hidden on the first screen (Idle: FIND MATCH), shown from " +
             "Searching on. The rest of the name tag (the ring) stays.")]
    [SerializeField] GameObject nameplate;
    [SerializeField] TMP_Text nameLabel;
    [Tooltip("Optional: the seat's lobby level (yours from the launch args, others from PlayerLobbyProfile).")]
    [SerializeField] TMP_Text levelLabel;
    // An empty seat's name: tag_bot in GameLocalization.csv.

    [Header("Robot (optional): the seat's chosen lobby robot + skin")]
    [Tooltip("Holds one child per lobby robot, named exactly as in BotSkinLibrary (usually the same object as Visual).")]
    [SerializeField] Transform robotsParent;
    [SerializeField] BotSkinLibrary skinLibrary;

    [Header("Ready status (on the name tag)")]
    [Tooltip("The icon on the name tag: a tick when this player has voted READY, a spinner while not.")]
    [SerializeField] Image statusIcon;
    [SerializeField] Sprite readySprite;    // the tick
    [SerializeField] Sprite waitingSprite;  // the spinner ring
    [SerializeField] float spinnerDegreesPerSecond = 270f;
    [Tooltip("Tint the icon with the seat colour (like the lobby list). Off = keep the sprite's own colour.")]
    [SerializeField] bool tintStatusIcon = true;
    [Tooltip("Hide this stand-in when that player's real car appears in the lobby. Off (new flow): real cars " +
             "wait at their match start spots, so the stand-ins stay up for the whole lobby.")]
    [SerializeField] bool handOverToRealCars = false;
    [Tooltip("Off (default): an empty seat shows nothing - only you and the players who have joined the lobby " +
             "appear, each popping in as they join. On: empty seats show a robot named BOT.")]
    [SerializeField] bool showEmptySeatsAsBots = false;
    [Tooltip("How long a robot takes to pop in when its player joins (seconds). 0 = appears at once.")]
    [SerializeField, Min(0f)] float popInSeconds = 0.3f;

    [Header("Seat colour (the ring, frames, pointer)")]
    [SerializeField] Renderer[] tintRenderers;
    [SerializeField] Graphic[] tintGraphics;
    [SerializeField] SpriteRenderer[] tintSprites;
    [SerializeField] bool tintEmission = true;
    [SerializeField, Min(0f)] float emissionIntensity = 2f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int LegacyColor = Shader.PropertyToID("_Color");
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    bool shown = true;
    string shownName;
    int shownLevel = -1;
    string shownBot, shownSkin;
    int shownSlot = int.MinValue; // the network seat this position shows (-1 = nobody)

    void Start()
    {
        if (flow == null) flow = FindFirstObjectByType<MatchmakingFlowController>();
    }

    void LateUpdate()
    {
        int slot = SlotShownHere();
        if (slot != shownSlot)
        {
            // A different player now stands here: their colour, and re-apply their robot / name / level.
            shownSlot = slot;
            ApplySeatColor(SeatPalette.Get(slot >= 0 ? slot : seat));
            shownBot = shownSkin = shownName = null;
            shownLevel = -1;
        }

        PlayerMatchState occupant = Occupant(slot);
        bool show = ShouldShow(occupant, slot);

        if (show != shown)
        {
            shown = show;
            if (visual != null) visual.SetActive(show);
            if (nameTag != null) nameTag.SetActive(show);
            if (show) shownAt = Time.unscaledTime; // pop in
        }

        if (!show) return;
        PopIn();

        bool plate = flow == null || flow.Phase != MatchmakingPhase.Idle;
        if (nameplate != null && nameplate.activeSelf != plate) nameplate.SetActive(plate);

        string name = occupant != null ? NameOf(occupant)
                    : slot == LocalSeat() ? PlayerIdentity.LocalDisplayName
                    : UIText.Get("tag_bot");
        if (nameLabel != null && name != shownName)
        {
            UIText.Set(nameLabel, name);
            shownName = name;
        }

        if (levelLabel != null)
        {
            int level = PlayerLobbyProfile.DisplayLevel(occupant != null ? PlayerLobbyProfile.LevelOf(occupant)
                                                        : slot == LocalSeat() ? PlayerLobbyProfile.LocalLevel
                                                        : 0);
            if (level != shownLevel)
            {
                UIText.Set(levelLabel, PlayerLobbyProfile.LevelLabel(level));
                shownLevel = level;
            }
        }

        RefreshStatus(occupant, slot);
        RefreshRobot(occupant, slot);

        if (nameTag != null) CameraFacing.FaceUpright(nameTag.transform);
    }

    // Your seat: your robot from the launch args. A joined player's seat: their synced PlayerLobbyProfile.
    // A BOT / empty seat keeps the robot as authored. Applied only on change.
    void RefreshRobot(PlayerMatchState occupant, int slot)
    {
        if (robotsParent == null || skinLibrary == null) return;

        string bot, skin;
        bool mine = occupant != null ? occupant == PlayerRoster.Local : slot == LocalSeat();
        if (mine)
        {
            bot = DataTransferHandler.selectedBotName;
            skin = DataTransferHandler.selectedSkinName;
        }
        else if (occupant != null && occupant.TryGetComponent(out PlayerLobbyProfile profile)
                 && profile.Object != null && profile.Object.IsValid)
        {
            bot = profile.BotName.ToString();
            skin = profile.SkinName.ToString();
        }
        else return;

        if (string.IsNullOrEmpty(bot) || (bot == shownBot && skin == shownSkin)) return;
        shownBot = bot;
        shownSkin = skin;
        RobotSwitcher.Show(robotsParent, skinLibrary, bot, skin);
    }

    // ─── Who sits here ───────────────────────────────────────────────────

    // Which network seat this display position shows: position 0 = your seat; position k = the k-th other
    // player who has joined, in seat (= join) order, skipping empty seats. -1 = nobody for this position.
    int SlotShownHere()
    {
        int mine = LocalSeat();
        if (seat == 0) return mine;

        int found = 0;
        for (int s = 0; s < LobbyLayout.SlotCount; s++)
        {
            if (s == mine || !HasJoined(s)) continue;
            if (++found == seat) return s;
        }
        return -1;
    }

    // A real player has finished joining this seat (same rule as the lobby list).
    static bool HasJoined(int slot)
    {
        var car = PlayerAt(slot);
        return car != null && (car == PlayerRoster.Local || car.InLobby);
    }

    // The player whose car holds this seat in the current session (searching), if any.
    PlayerMatchState Occupant(int slot) => slot < 0 ? null : PlayerAt(slot);

    static PlayerMatchState PlayerAt(int slot)
    {
        var cars = PlayerRoster.Active;
        for (int i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (car != null && car.HasState && car.Slot == slot && !car.IsBot && car.IsSearching) return car;
        }
        return null;
    }

    // Your network seat once the session has given you one; seat 0 before that (not searching yet, or
    // connecting). Whatever it is, you are always shown at display position 0 (the centre car).
    static int LocalSeat()
    {
        var local = PlayerRoster.Local;
        return local != null && local.HasState ? local.Slot : 0;
    }

    bool ShouldShow(PlayerMatchState occupant, int slot)
    {
        // Lobby only: the match (and its bots) take over when it starts.
        if (flow != null && !flow.Phase.IsPreMatch()) return false;
        var session = MatchmakingSessionState.Local;
        if (session != null && session.MatchStarting) return false;

        // Who's actually here: you, or a player who has finished joining the lobby (same rule as the
        // lobby list). An empty seat stays empty unless Show Empty Seats As Bots is on.
        var me = PlayerRoster.Local;
        bool mySeat = slot >= 0 && slot == LocalSeat();
        bool joined = occupant != null && (occupant == me || occupant.InLobby);
        if (!showEmptySeatsAsBots && !mySeat && !joined) return false;

        if (!handOverToRealCars) return true;

        // The real car is visible here (same rule as PlayerLobbyVisibility): step aside for it.
        var own = PlayerRoster.Local;
        bool realCarVisible = occupant != null && own != null && own.InLobby && occupant.InLobby;
        return !realCarVisible;
    }

    // Grows from nothing to full size with a little overshoot when the robot appears.
    float shownAt = -999f;
    Vector3 visualScale = Vector3.zero;

    void PopIn()
    {
        if (visual == null || popInSeconds <= 0f) return;
        if (visualScale == Vector3.zero) visualScale = visual.transform.localScale;

        float t = Mathf.Clamp01((Time.unscaledTime - shownAt) / popInSeconds);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float k = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); // ease out, small bounce
        visual.transform.localScale = visualScale * Mathf.Max(0f, k);
    }

    // Ready -> tick. Not ready -> spinning ring. No player in the session yet (before searching) -> no icon.
    // The same READY vote the lobby list shows, read from the player's replicated state.
    void RefreshStatus(PlayerMatchState occupant, int slot)
    {
        if (statusIcon == null) return;

        bool inSession = occupant != null;
        if (statusIcon.gameObject.activeSelf != inSession) statusIcon.gameObject.SetActive(inSession);
        if (!inSession) return;

        bool ready = occupant.IsReady;
        Sprite sprite = ready ? readySprite : waitingSprite;
        if (sprite != null && statusIcon.sprite != sprite) statusIcon.sprite = sprite;
        if (tintStatusIcon) statusIcon.color = WithAlpha(SeatPalette.Get(slot >= 0 ? slot : seat), statusIcon.color.a);

        if (ready) statusIcon.rectTransform.localRotation = Quaternion.identity;
        else statusIcon.rectTransform.Rotate(0f, 0f, -spinnerDegreesPerSecond * Time.unscaledDeltaTime);
    }

    static string NameOf(PlayerMatchState car)
    {
        string name = car.DisplayName.ToString();
        return string.IsNullOrEmpty(name) ? "PLAYER" : name;
    }

    // ─── Looks ───────────────────────────────────────────────────────────

    void ApplySeatColor(Color color)
    {
        if (tintGraphics != null)
            foreach (var g in tintGraphics) if (g != null) g.color = WithAlpha(color, g.color.a);
        if (tintSprites != null)
            foreach (var s in tintSprites) if (s != null) s.color = WithAlpha(color, s.color.a);

        if (tintRenderers == null) return;
        var block = new MaterialPropertyBlock();
        foreach (var r in tintRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            block.SetColor(LegacyColor, color);
            if (tintEmission) block.SetColor(EmissionColor, color * emissionIntensity);
            r.SetPropertyBlock(block);
        }
    }

    static Color WithAlpha(Color c, float a) { c.a = a; return c; }
}