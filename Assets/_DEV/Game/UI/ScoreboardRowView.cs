using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One row of the in-game scoreboard (FD-01): seat colour, rank, name, score, delta to the leader,
// and a crown marker on the holder. Every field is optional, so it fits whatever the row prefab has.
// Only touches the UI when a value actually changes - InGameUI refreshes it every frame.
public class ScoreboardRowView : MonoBehaviour
{
    [SerializeField] Image frame;
    [SerializeField] TMP_Text rankText;
    [SerializeField] TMP_Text nameText;
    [Tooltip("Shows the sheet's score_pts text (\"{0} pts\").")]
    [SerializeField] TMP_Text scoreText;
    [Tooltip("FD-01: \"the most important number on the scoreboard\" - e.g. -140 on every non-leader row.")]
    [SerializeField] TMP_Text deltaText;
    [Tooltip("Shown on the Crown holder's row.")]
    [SerializeField] GameObject crownIcon;
    [SerializeField] Image crownHolderBorder;
    [Tooltip("Shown on your own row (FD-01: your row is persistently highlighted).")]
    [SerializeField] GameObject localHighlight;

    [Header("Colours")]
    [SerializeField] Color localNameColor = Color.white;
    [SerializeField] Color otherNameColor = new Color(1f, 1f, 1f, 0.85f);

    int lastRank = -1, lastScore = int.MinValue, lastDelta = int.MinValue;
    string lastName;
    Color lastSeat;
    bool lastLocal, lastCrown, initialised;

    public void Show(int rank, string playerName, int score, int deltaToLeader, Color seatColor, bool isLocal, bool hasCrown)
    {
        if (!initialised || seatColor != lastSeat)
        {
            if (frame != null) frame.color = seatColor;
            lastSeat = seatColor;
        }

        if (rankText != null && rank != lastRank) UIText.Set(rankText, UIText.Number("{0}", rank));

        if (nameText != null && (playerName != lastName || isLocal != lastLocal || !initialised))
        {
            UIText.Set(nameText, string.IsNullOrEmpty(playerName) ? UIText.Get("player_default") : playerName.ToUpperInvariant());
            nameText.color = isLocal ? localNameColor : otherNameColor;
            nameText.fontStyle = isLocal ? FontStyles.Bold : FontStyles.Normal;
        }

        if (scoreText != null && score != lastScore)
            UIText.SetFormat(scoreText, "score_pts", score);

        if (deltaText != null && deltaToLeader != lastDelta)
            UIText.Set(deltaText, deltaToLeader > 0 ? UIText.Number("-{0}", deltaToLeader) : ""); // leader shows nothing

        if (crownIcon != null && (hasCrown != lastCrown || !initialised))
        {
            crownIcon.SetActive(hasCrown);
            if (crownHolderBorder != null) crownHolderBorder.enabled = hasCrown;
        }
        if (localHighlight != null && (isLocal != lastLocal || !initialised)) localHighlight.SetActive(isLocal);

        lastRank = rank; lastName = playerName; lastScore = score; lastDelta = deltaToLeader;
        lastLocal = isLocal; lastCrown = hasCrown; initialised = true;
    }
}
