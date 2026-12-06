using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One row of the results board (mockup: # / LV / NAME / BOT-YOU tag / POSSESSION / SCORE PTS).
// Every field is optional, so it fits whatever the row prefab has.
public class ResultRowView : MonoBehaviour
{
    [Tooltip("Row background, tinted with the seat colour. Draw it white/grey so the tint shows true.")]
    [SerializeField] Image frame;
    [SerializeField, Range(0f, 1f)] float frameAlpha = 0.85f;
    [SerializeField] TMP_Text rankText;
    [Tooltip("The player's lobby level ('LV. n'; bots / unknown show LV. 1).")]
    [SerializeField] TMP_Text levelText;
    [SerializeField] TMP_Text nameText;

    [Header("Tag (BOT / YOU)")]
    [SerializeField] GameObject tagBadge;
    [Tooltip("Shows the sheet's tag_bot / tag_you text.")]
    [SerializeField] TMP_Text tagText;

    [Header("Numbers")]
    [SerializeField] TMP_Text possessionText;
    [Tooltip("Just the number - put \"PTS\" in its own small text in the prefab, as in the mockup.")]
    [SerializeField] TMP_Text scoreText;

    [Header("Highlight")]
    [Tooltip("The glowing outline. Shown on your row: gold when you won, cyan when you didn't.")]
    [SerializeField] Graphic highlight;

    public void Show(int rank, MatchResultEntry entry, Color seatColor, bool highlighted, Color highlightColor)
    {
        if (frame != null)
        {
            seatColor.a = frameAlpha;
            frame.color = seatColor;
        }

        UIText.Set(rankText, UIText.Number("{0}", rank));
        UIText.Set(levelText, PlayerLobbyProfile.LevelLabel(entry.level));
        UIText.Set(nameText, entry.name != null ? PlayerNames.Display(entry.name, entry.isBot).ToUpperInvariant() : UIText.Get("player_default"));

        string label = entry.isLocal ? UIText.Get("tag_you") : entry.isBot ? UIText.Get("tag_bot") : null;
        if (tagBadge != null) tagBadge.SetActive(label != null);
        if (label != null) UIText.Set(tagText, label);

        UIText.Set(possessionText, ResultFormat.Time(entry.possessionSeconds));
        UIText.Set(scoreText, UIText.Number("{0}", entry.score));

        // Switch the outline's Graphic on/off, never its GameObject: if the highlight is on the row's
        // own object (or a parent of the row's content), SetActive(false) would hide the whole row.
        if (highlight != null)
        {
            highlight.gameObject.SetActive(highlighted);
            if (highlighted) highlight.color = highlightColor;
        }
    }

    // Shows or hides a child part of the row. Refuses to hide the row itself (or anything above it),
    // which would make the whole row disappear - a wrongly assigned field can't blank the board.
    public void SetVisible(GameObject part, bool visible)
    {
        if (part == null) return;
        if (part == gameObject || transform.IsChildOf(part.transform))
        {
            Debug.LogWarning($"[ResultRowView] '{part.name}' is the row itself - assign a child object instead.", this);
            return;
        }
        if (part.activeSelf != visible) part.SetActive(visible);
    }
}

// Shared number formats for the results screen. Arabic digits in Arabic.
public static class ResultFormat
{
    // 0:34
    public static string Time(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return UIText.Number("{0}:{1:00}", s / 60, s % 60);
    }

    // 1.9 KM, or 850 M under a kilometre.
    public static string Distance(float metres) =>
        metres >= 1000f ? UIText.Format("res_km", metres / 1000f) : UIText.Format("res_m", Mathf.RoundToInt(metres));
}
