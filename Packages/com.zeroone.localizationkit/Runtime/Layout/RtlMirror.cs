using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Parts = ZeroOne.LocalizationKit.RtlMirrorState.Parts;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Mirrors a screen right to left while the game is in Arabic, and back in English. Put one on each screen root.
    /// Everything below it is mirrored: positions, layout groups (order, alignment, padding), grid start corner, text
    /// alignment and margins, sliders, horizontal / radial fills. Art is not flipped.
    /// Exceptions: <see cref="KeepLeftToRight"/>. Directional icons: <see cref="FlipInRtl"/>.
    /// </summary>
    /// <remarks>
    /// Runs in OnEnable, early (<see cref="ExecutionOrder"/>), so a screen is mirrored before its open animation
    /// starts. A script that lays out UI in Awake must run earlier still: give it
    /// <c>[DefaultExecutionOrder(RtlMirror.ExecutionOrder - 100)]</c>. Content added later (cards from server data)
    /// is mirrored in the same frame it appears. Rects placed by a layout group, and a slider's fill / handle, are
    /// left to their owner. Animations that move UI to fixed x positions must negate them in Arabic themselves.
    /// Play mode only, so a scene is never saved mirrored.
    /// </remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ExecutionOrder)]
    [AddComponentMenu("Localization Kit/RTL Mirror")]
    public sealed class RtlMirror : MonoBehaviour
    {
        public const int ExecutionOrder = -100;

        [Tooltip("Also mirror this object's own position inside its parent. Off: only what is inside it moves.")]
        [SerializeField] private bool mirrorSelf;

        private readonly List<(Transform node, Parts parts)> _nodes = new List<(Transform, Parts)>();
        private readonly HashSet<RectTransform> _ownedBySelectable = new HashSet<RectTransform>();
        private readonly List<ScrollRect> _scrollViews = new List<ScrollRect>();
        private bool _rightToLeft;
        private int _scrollViewsDirtyFrame = -1;
        private int _hierarchyCount = -1;

        public bool IsMirrored => _rightToLeft;

        private void OnEnable()
        {
            GameLanguage.Changed += Refresh;
            Refresh();   // also catches a language change made while this screen was hidden
        }

        private void OnDisable() => GameLanguage.Changed -= Refresh;

        // New children change hierarchyCount: one comparison per frame. LateUpdate runs before the canvas rebuilds,
        // so new content is never drawn unmirrored.
        private void LateUpdate()
        {
            if (_rightToLeft && transform.hierarchyCount != _hierarchyCount) Apply(true);
            if (_scrollViewsDirtyFrame >= 0 && Time.frameCount > _scrollViewsDirtyFrame) ResizeScrollViews();
        }

        // A scroll view sizes its viewport beside its scroll bar only in its own layout pass. After a mirror the text
        // is laid out again in the same frame, so scroll views measure again a frame later.
        private void ResizeScrollViews()
        {
            _scrollViewsDirtyFrame = -1;
            GetComponentsInChildren(false, _scrollViews);
            foreach (ScrollRect scrollView in _scrollViews)
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)scrollView.transform);
        }

        /// <summary>Mirrors or restores to match the current language. Call after building UI from code, if needed.</summary>
        public void Refresh() => Apply(GameLanguage.IsArabic);

        /// <summary>Mirrors (true) or restores English (false), whatever the language. Used by tests.</summary>
        public void Apply(bool rightToLeft)
        {
            _rightToLeft = rightToLeft;
            _nodes.Clear();
            _ownedBySelectable.Clear();
            Collect(transform, isRoot: true);
            SetAll(rightToLeft);
            _hierarchyCount = transform.hierarchyCount;
            _scrollViewsDirtyFrame = Time.frameCount;
        }

        private void SetAll(bool mirrored)
        {
            foreach ((Transform node, Parts wanted) in _nodes)
            {
                if (mirrored)
                {
                    RtlMirrorState state = RtlMirrorState.Of(node.gameObject);
                    Parts todo = wanted & ~state.Mirrored;
                    if (todo == Parts.None) continue;
                    Mirror(node, todo);
                    state.Mirrored |= todo;
                }
                else
                {
                    // Undo what was done, not what would be done now.
                    if (!node.TryGetComponent(out RtlMirrorState state) || state.Mirrored == Parts.None) continue;
                    Mirror(node, state.Mirrored);
                    state.Mirrored = Parts.None;
                }
            }
        }

        // Depth-first, parents before children, so a slider registers its fill and handle before they're reached.
        private void Collect(Transform node, bool isRoot)
        {
            if (!isRoot)
            {
                // A nested mirror owns everything inside it. Its own position is still ours unless it mirrors itself.
                if (node.TryGetComponent(out RtlMirror nested))
                {
                    if (!nested.mirrorSelf) Add(node, RectPart(node));
                    return;
                }
                if (node.TryGetComponent(out KeepLeftToRight keep))
                {
                    if (keep.Mode == KeepLeftToRight.Keep.Children) Add(node, RectPart(node));
                    return;
                }
            }

            Parts parts = Parts.Settings;
            if (!isRoot || mirrorSelf) parts |= RectPart(node);
            RegisterOwnedRects(node);
            Add(node, parts);
            foreach (Transform child in node) Collect(child, isRoot: false);
        }

        private void Add(Transform node, Parts parts)
        {
            if (parts != Parts.None) _nodes.Add((node, parts));
        }

        private Parts RectPart(Transform node) =>
            node is RectTransform rect && !IsPlacedByOwner(rect) ? Parts.Rect : Parts.None;

        private void RegisterOwnedRects(Transform node)
        {
            if (node.TryGetComponent(out Slider slider))
            {
                if (slider.fillRect != null) _ownedBySelectable.Add(slider.fillRect);
                if (slider.handleRect != null) _ownedBySelectable.Add(slider.handleRect);
            }
            // Scrollbars keep their direction: ScrollRect positions are geometric, so a mirrored content rect
            // already lines up with an unmirrored bar.
            if (node.TryGetComponent(out Scrollbar scrollbar) && scrollbar.handleRect != null)
                _ownedBySelectable.Add(scrollbar.handleRect);
        }

        // Rects whose anchors and position another component sets on every layout pass.
        private bool IsPlacedByOwner(RectTransform rect)
        {
            if (_ownedBySelectable.Contains(rect)) return true;
            Transform parent = rect.parent;
            if (parent == null || !parent.TryGetComponent(out LayoutGroup group) || !group.enabled) return false;
            return !(rect.TryGetComponent(out ILayoutIgnorer ignorer) && ignorer.ignoreLayout);
        }

        // Every part is its own inverse, so the same call mirrors and restores.
        private static void Mirror(Transform node, Parts parts)
        {
            if ((parts & Parts.Rect) != 0 && node is RectTransform rect) RtlMirroring.Mirror(rect);
            if ((parts & Parts.Settings) != 0) MirrorSettings(node);
        }

        private static void MirrorSettings(Transform node)
        {
            if (node.TryGetComponent(out FlipInRtl flip)) flip.Toggle();

            if (node.TryGetComponent(out HorizontalOrVerticalLayoutGroup group)) RtlMirroring.Mirror(group);
            else if (node.TryGetComponent(out GridLayoutGroup grid)) RtlMirroring.Mirror(grid);

            if (node.TryGetComponent(out TMP_Text label)) RtlMirroring.Mirror(label);
            else if (node.TryGetComponent(out Text legacyLabel)) RtlMirroring.Mirror(legacyLabel);

            if (node.TryGetComponent(out Slider slider)) RtlMirroring.Mirror(slider);
            if (node.TryGetComponent(out Image image)) RtlMirroring.Mirror(image);   // only horizontal / radial fills change
        }
    }
}
