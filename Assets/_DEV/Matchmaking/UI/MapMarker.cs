using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One location pin on the map selector (MapSelectorUI). Its RectTransform pivot is the tip of the pin, so
// drag the marker in the Scene view to put the tip on the location; its anchors follow the map art, which
// stretches with the screen.
//
//   Arena Index -1  -> COMING SOON: the padlock pin, the location's mist stays on; a tap shows the
//                      COMING SOON bubble (MapSelectorUI). No name, so future maps stay a surprise.
//   Arena Index 0+  -> a playable map (index in ArenaManager's list): name label, mist hidden, click to
//                      select / unselect. Hover shows the glow frame.
//
// The name comes from the Localized Label on Name (a GameLocalization.csv key).
public class MapMarker : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("Index in ArenaManager's arenas list. -1 = locked (not playable yet).")]
    [SerializeField] int arenaIndex = -1;
    [Tooltip("This location's layer under Map > Mist. Hidden while the location is playable.")]
    [SerializeField] GameObject mist;

    [Header("Parts")]
    [SerializeField] GameObject lockedRoot;
    [SerializeField] GameObject unlockedRoot;
    [SerializeField] Image label;
    [SerializeField] Image tip;
    [SerializeField] GameObject check;
    [SerializeField] GameObject hover;
    [Tooltip("NEW badge: shown from a map's release until it is played once (MapSelectorUI).")]
    [SerializeField] GameObject newBadge;

    [Header("Sprites")]
    [SerializeField] Sprite labelSelected;
    [SerializeField] Sprite labelUnselected;
    [SerializeField] Sprite tipSelected;
    [SerializeField] Sprite tipUnselected;

    public int ArenaIndex => arenaIndex;
    public bool IsLocked => arenaIndex < 0;
    public bool IsSelected { get; private set; }

    // Raised when the player clicks a playable marker. MapSelectorUI decides whether it toggles.
    public event Action<MapMarker> Clicked;
    // Raised when the player taps a locked (coming soon) pin.
    public event Action<MapMarker> LockedClicked;

    bool hovered;
    bool isNew;
    bool revealing;

    void Awake() => Refresh();

    void OnDisable()
    {
        hovered = false;
        if (revealing && mist != null) // disabled mid-reveal: the coroutine is gone, so finish it
        {
            MistDrift.Held.Remove((RectTransform)mist.transform);
            var image = mist.GetComponent<Graphic>();
            if (image != null) { var c = image.color; c.a = 1f; image.color = c; }
            revealing = false;
        }
        Refresh();
    }

    public void SetSelected(bool selected)
    {
        IsSelected = selected && !IsLocked;
        Refresh();
    }

    public void SetNew(bool value)
    {
        isNew = value && !IsLocked;
        Refresh();
    }

    // FD-12 §6, first sight of a released map: its cloud slides outward and fades, then goes.
    public void PlayReveal(float seconds, float distance)
    {
        if (IsLocked || mist == null || !isActiveAndEnabled) return;
        StartCoroutine(Reveal(seconds, distance));
    }

    IEnumerator Reveal(float seconds, float distance)
    {
        revealing = true;
        mist.SetActive(true);
        var rect = (RectTransform)mist.transform;
        var image = mist.GetComponent<UnityEngine.UI.Graphic>();
        MistDrift.Held.Add(rect);
        Vector2 start = rect.anchoredPosition;
        Color color = image != null ? image.color : Color.white;
        // Outward = away from the map's centre, through this pin.
        Vector2 dir = ((RectTransform)transform).anchorMin - new Vector2(0.5f, 0.5f);
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;

        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            rect.anchoredPosition = start + dir * (distance * k);
            if (image != null) image.color = new Color(color.r, color.g, color.b, color.a * (1f - k));
            yield return null;
        }

        rect.anchoredPosition = start;
        if (image != null) image.color = color;
        MistDrift.Held.Remove(rect);
        revealing = false;
        Refresh();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (IsLocked) LockedClicked?.Invoke(this);
        else Clicked?.Invoke(this);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Refresh();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        Refresh();
    }

    void Refresh()
    {
        bool locked = IsLocked;
        SetActive(lockedRoot, locked);
        SetActive(unlockedRoot, !locked);
        if (!revealing) SetActive(mist, locked);
        if (locked) return;

        if (label != null) label.sprite = IsSelected ? labelSelected : labelUnselected;
        if (tip != null) tip.sprite = IsSelected ? tipSelected : tipUnselected;
        SetActive(check, IsSelected);
        SetActive(hover, hovered);
        SetActive(newBadge, isNew);
    }

    static void SetActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active) go.SetActive(active);
    }

#if UNITY_EDITOR
    // Locking / unlocking in the Inspector updates the pin and the mist straight away.
    void OnValidate()
    {
        if (!Application.isPlaying) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Refresh(); };
    }
#endif
}
