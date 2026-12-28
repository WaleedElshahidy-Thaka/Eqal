using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The lobby's map strip: one card per released map with a live "votes: N" badge.
// A vote = a real player in the lobby who picked that map on the World Map (PlayerMatchState.MapPicks,
// sent with FIND MATCH). Each player picks at least two maps, so the totals can add up to more
// than the number of players. Bots never vote.
//
// Card looks (sprites from _Art2D/map selection lobby):
//   most voted  - the map(s) with the most votes. A tie highlights every leader: the host draws the
//                 match's map among them at the start (ArenaManager.ChooseArenaForMatch), so showing
//                 only one could promise a map that then doesn't load.
//   not picked  - a map you didn't pick yourself
//   normal      - everything else
// No logic of its own beyond counting: the map is still chosen by ArenaManager.MostPicked.
public class LobbyMapVote : MonoBehaviour
{
    [System.Serializable]
    public class Card
    {
        [Tooltip("ArenaManager arena index. Cards past the arenas that exist are hidden.")]
        public int arenaIndex;
        public GameObject root;
        public Image frame;
        public Image badge;
        public TMP_Text votes;
        public TMP_Text title;
        [System.NonSerialized] public int lastVotes = -1;
        [System.NonSerialized] public int lastLook = -1;
    }

    [SerializeField] Card[] cards = new Card[0];

    [Header("Card frames")]
    [SerializeField] Sprite frameNormal;
    [SerializeField] Sprite frameMostVoted;
    [SerializeField] Sprite frameNotPicked;

    [Header("Vote badges")]
    [SerializeField] Sprite badgeNormal;
    [SerializeField] Sprite badgeMostVoted;
    [SerializeField] Sprite badgeNotPicked;

    [SerializeField] Color titleColor = Color.white;
    [SerializeField] Color notPickedTextColor = new Color(1f, 1f, 1f, 0.6f);

    readonly List<int> picks = new List<int>();

    void OnEnable()
    {
        foreach (var c in cards) { c.lastVotes = -1; c.lastLook = -1; }
        ZeroOne.LocalizationKit.GameLanguage.Changed += ForceRefresh;
        Refresh();
    }

    void OnDisable() => ZeroOne.LocalizationKit.GameLanguage.Changed -= ForceRefresh;

    void Update() => Refresh();

    void ForceRefresh()
    {
        foreach (var c in cards) c.lastVotes = -1;
        Refresh();
    }

    void Refresh()
    {
        int arenaCount = ArenaManager.Instance != null ? ArenaManager.Instance.Count : cards.Length;
        GatherPicks();
        Show(Tally(picks, arenaCount), MapSelectorUI.LocalPicks);
    }

    // Puts counts on the cards. counts[i] = votes for arena i; mine = your own picks bitmask.
    // Public so the editor can preview any lobby (2-6 players) without a network.
    public void Show(IList<int> counts, int mine)
    {
        int best = 0;
        foreach (var n in counts) best = Mathf.Max(best, n);

        foreach (var c in cards)
        {
            bool exists = c.arenaIndex >= 0 && c.arenaIndex < counts.Count;
            if (c.root != null && c.root.activeSelf != exists) c.root.SetActive(exists);
            if (!exists) continue;

            int n = counts[c.arenaIndex];
            int look = Look(n, best, mine, c.arenaIndex);

            if (n != c.lastVotes)
            {
                c.lastVotes = n;
                if (c.votes != null) UIText.SetFormat(c.votes, "lobby_votes", n);
            }
            if (look != c.lastLook)
            {
                c.lastLook = look;
                Apply(c, look);
            }
        }
    }

    public const int Normal = 0, MostVoted = 1, NotPicked = 2;

    // most voted (every leader in a tie) > not picked by you > normal. Nobody voted: no leader.
    public static int Look(int votes, int best, int mine, int arena) =>
        best > 0 && votes == best ? MostVoted
        : (mine & (1 << arena)) == 0 ? NotPicked
        : Normal;

    // One bitmask per voting player (bit i = arena i) -> votes per arena. Bits past arenaCount are ignored.
    public static int[] Tally(IList<int> picks, int arenaCount)
    {
        var counts = new int[Mathf.Max(0, arenaCount)];
        foreach (var p in picks)
            for (int a = 0; a < counts.Length && a < 31; a++)
                if ((p & (1 << a)) != 0) counts[a]++;
        return counts;
    }

    // Who is in the lobby: the same rule as LobbyUI's player list (searching and arrived, plus
    // yourself). Your own picks come from MapSelectorUI so they show before the network echoes them.
    void GatherPicks()
    {
        picks.Clear();
        var local = PlayerRoster.Local;
        bool localCounted = false;
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == null || !p.HasState || p.IsBot || !p.IsSearching) continue;
            if (p != local && !p.InLobby) continue;
            if (p == local) localCounted = true;
            picks.Add(p == local ? MapSelectorUI.LocalPicks : p.MapPicks);
        }
        if (!localCounted) picks.Add(MapSelectorUI.LocalPicks); // before your car exists you still see your own vote
    }

    void Apply(Card c, int look)
    {
        var frame = look == MostVoted ? frameMostVoted : look == NotPicked ? frameNotPicked : frameNormal;
        var badge = look == MostVoted ? badgeMostVoted : look == NotPicked ? badgeNotPicked : badgeNormal;
        SetSprite(c.frame, frame);
        SetSprite(c.badge, badge);

        var textColor = look == NotPicked ? notPickedTextColor : titleColor;
        if (c.title != null) c.title.color = textColor;
        if (c.votes != null) c.votes.color = textColor;
    }

    // The most-voted art is bigger (it carries its glow), so each sprite keeps its own size.
    static void SetSprite(Image image, Sprite sprite)
    {
        if (image == null || sprite == null) return;
        image.sprite = sprite;
        image.SetNativeSize();
    }
}
