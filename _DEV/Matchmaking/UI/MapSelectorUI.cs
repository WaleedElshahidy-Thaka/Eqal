using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// The World Map's picking rules (FD-12 §2, §6, §7): the map pins, the MAPS box in the side panel, the
// title's subtitle and the COMING SOON bubble.
//
//   Minimum        floor(released / 2) + 1, so any two players always share a map. Below it FIND MATCH
//                  (MatchMakingUI) is off and the hint asks for more. Deselecting is always allowed.
//                  With only that many released maps, every map is on and the toggles are locked.
//   First time     every released map is on.
//   Saved          on the device, by map id (ArenaManager entry id). A saved pick that is no longer
//                  released is dropped; if that leaves too few, every released map is turned back on.
//   New map        the first time a map is seen released, its cloud slides away, its pin shows NEW and it
//                  is turned on, even over a saved selection. NEW stays until the map is played once.
//   Searching      can't change: MatchMakingUI hides and locks the whole screen outside Idle.
//
// LocalPicks is the vote: one bit per ArenaManager index, sent to the host when the search starts.
public class MapSelectorUI : MonoBehaviour
{
    const string SelectedKey = "MapSelector.SelectedMaps";
    const string RevealedKey = "MapSelector.RevealedMaps";
    const string PlayedKey = "MapSelector.PlayedMaps";

    [Tooltip("Every pin on the map, locked ones included.")]
    [SerializeField] MapMarker[] markers = new MapMarker[0];
    [Tooltip("Gives each released pin its map id (saves) and checks it is a real arena. Empty = found in the scene.")]
    [SerializeField] ArenaManager arenas;

    [Header("Texts")]
    [Tooltip("\"2/3\": the picked count in the highlight colour, then / and the number of released maps.")]
    [SerializeField] TMP_Text countText;
    [Tooltip("Under the MAPS box: mm_maps_hint_vote, or mm_maps_min(_2) while below the minimum.")]
    [SerializeField] TMP_Text hintText;
    [Tooltip("Under the title: mm_choose_maps_sub(_2), with the minimum.")]
    [SerializeField] TMP_Text subtitleText;
    [SerializeField] Color countColor = new Color32(0x3F, 0xE9, 0xFF, 0xFF);

    [Header("Coming soon bubble (tapping a lock pin)")]
    [SerializeField] RectTransform comingSoonBubble;
    [SerializeField, Min(0.1f)] float bubbleSeconds = 2f;
    [Tooltip("Bubble position above the tapped pin's tip.")]
    [SerializeField] Vector2 bubbleOffset = new Vector2(0f, 92f);

    [Header("Release reveal")]
    [SerializeField, Min(0.1f)] float revealSeconds = 1.2f;
    [Tooltip("How far the cloud slides outward while it fades (px at 1920x1080).")]
    [SerializeField, Min(0f)] float revealDistance = 160f;

    public static int LocalPicks { get; private set; }

    public event Action SelectionChanged;

    public int SelectedCount { get; private set; }
    public int ReleasedCount { get; private set; }
    public int MinSelected => ReleasedCount <= 0 ? 0 : Mathf.Min(ReleasedCount, ReleasedCount / 2 + 1);
    public bool HasEnoughMaps => SelectedCount >= MinSelected;
    public bool TogglesLocked => ReleasedCount <= MinSelected;

    public IReadOnlyList<int> SelectedArenas
    {
        get
        {
            var list = new List<int>();
            foreach (var m in Released()) if (m.IsSelected) list.Add(m.ArenaIndex);
            return list;
        }
    }

    readonly List<MapMarker> toReveal = new List<MapMarker>();
    Coroutine bubbleRoutine;

    void Awake()
    {
        if (arenas == null) arenas = FindFirstObjectByType<ArenaManager>();
        if (comingSoonBubble != null) comingSoonBubble.gameObject.SetActive(false);

        var saved = LoadSet(SelectedKey, out bool hasSaved);
        var revealed = LoadSet(RevealedKey, out _);
        var played = LoadSet(PlayedKey, out _);

        ReleasedCount = 0;
        foreach (var m in Released()) ReleasedCount++;

        foreach (var m in markers)
        {
            if (m == null) continue;
            m.Clicked += Toggle;
            m.LockedClicked += ShowComingSoon;
        }

        foreach (var m in Released())
        {
            string id = MapId(m);
            bool isNew = !revealed.Contains(id);
            if (isNew)
            {
                revealed.Add(id);
                toReveal.Add(m);
            }
            m.SetSelected(!hasSaved || saved.Contains(id) || isNew || TogglesLocked);
            m.SetNew(!played.Contains(id));
        }

        // Saved picks that aren't released any more were dropped above; too few left -> all on.
        if (CountSelected() < MinSelected)
            foreach (var m in Released()) m.SetSelected(true);

        SaveSet(RevealedKey, revealed);
        Save();
        Recount();
    }

    // The count is built from numbers, so it's rebuilt for the new language's digits.
    void OnEnable() => ZeroOne.LocalizationKit.GameLanguage.Changed += Recount;
    void OnDisable() => ZeroOne.LocalizationKit.GameLanguage.Changed -= Recount;

    void Start()
    {
        foreach (var m in toReveal) m.PlayReveal(revealSeconds, revealDistance);
        toReveal.Clear();
    }

    void OnDestroy()
    {
        foreach (var m in markers)
        {
            if (m == null) continue;
            m.Clicked -= Toggle;
            m.LockedClicked -= ShowComingSoon;
        }
    }

    // Called by ArenaManager when a map is loaded for a match: its NEW badge goes.
    public static void MarkPlayed(string mapId)
    {
        if (string.IsNullOrEmpty(mapId)) return;
        var played = LoadSet(PlayedKey, out _);
        if (!played.Add(mapId)) return;
        SaveSet(PlayedKey, played);
        foreach (var selector in FindObjectsByType<MapSelectorUI>(FindObjectsSortMode.None))
            foreach (var m in selector.Released())
                if (selector.MapId(m) == mapId) m.SetNew(false);
    }

    void Toggle(MapMarker marker)
    {
        if (TogglesLocked) return; // only as many maps as the minimum: they all stay on
        marker.SetSelected(!marker.IsSelected);
        Save();
        Recount();
        SelectionChanged?.Invoke();
    }

    void ShowComingSoon(MapMarker marker)
    {
        if (comingSoonBubble == null) return;
        var pin = (RectTransform)marker.transform;
        comingSoonBubble.anchorMin = comingSoonBubble.anchorMax = pin.anchorMin;
        comingSoonBubble.anchoredPosition = pin.anchoredPosition + bubbleOffset;
        comingSoonBubble.gameObject.SetActive(true);
        comingSoonBubble.SetAsLastSibling();
        if (bubbleRoutine != null) StopCoroutine(bubbleRoutine);
        bubbleRoutine = StartCoroutine(HideBubbleLater());
    }

    IEnumerator HideBubbleLater()
    {
        yield return new WaitForSecondsRealtime(bubbleSeconds);
        comingSoonBubble.gameObject.SetActive(false);
        bubbleRoutine = null;
    }

    void Recount()
    {
        int selected = 0, picks = 0;
        foreach (var m in Released())
        {
            if (!m.IsSelected) continue;
            selected++;
            if (m.ArenaIndex < 31) picks |= 1 << m.ArenaIndex;
        }
        SelectedCount = selected;
        LocalPicks = picks;

        string color = ColorUtility.ToHtmlStringRGB(countColor);
        UIText.Set(countText, UIText.Number("<color=#" + color + ">{0}</color>/{1}", selected, ReleasedCount));
        if (HasEnoughMaps) UIText.SetKey(hintText, "mm_maps_hint_vote");
        else SetWithMinimum(hintText, "mm_maps_min");
        SetWithMinimum(subtitleText, "mm_choose_maps_sub");
    }

    // Arabic says "two" with its own word (dual), so 2 has its own key; 3 and up fill in {0}.
    void SetWithMinimum(TMP_Text label, string key)
    {
        if (MinSelected == 2) UIText.SetKey(label, key + "_2");
        else UIText.SetFormat(label, key, MinSelected);
    }

    IEnumerable<MapMarker> Released()
    {
        foreach (var m in markers)
            if (m != null && !m.IsLocked) yield return m;
    }

    int CountSelected()
    {
        int n = 0;
        foreach (var m in Released()) if (m.IsSelected) n++;
        return n;
    }

    string MapId(MapMarker m)
    {
        var entry = arenas != null ? arenas.Entry(m.ArenaIndex) : null;
        return entry != null && !string.IsNullOrEmpty(entry.id) ? entry.id : "arena_" + m.ArenaIndex;
    }

    void Save()
    {
        var ids = new HashSet<string>();
        foreach (var m in Released()) if (m.IsSelected) ids.Add(MapId(m));
        SaveSet(SelectedKey, ids);
    }

    static HashSet<string> LoadSet(string key, out bool exists)
    {
        exists = PlayerPrefs.HasKey(key);
        var set = new HashSet<string>();
        if (!exists) return set;
        foreach (var part in PlayerPrefs.GetString(key).Split(','))
            if (part.Length > 0) set.Add(part);
        return set;
    }

    static void SaveSet(string key, HashSet<string> set)
    {
        PlayerPrefs.SetString(key, string.Join(",", set));
        PlayerPrefs.Save();
    }
}
