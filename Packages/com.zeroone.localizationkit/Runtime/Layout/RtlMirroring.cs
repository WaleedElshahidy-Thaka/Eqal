using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// The horizontal mirror of each UI setting <see cref="RtlMirror"/> touches. Every operation is its own inverse:
    /// applying it twice gives back the original, so English is restored by mirroring again, not from a cache.
    /// That also keeps any change other code made in between (a moved panel stays moved).
    /// </summary>
    public static class RtlMirroring
    {
        /// <summary>
        /// Mirrors a rect around its parent's vertical centre line. Anchors, pivot and position are raw values on
        /// RectTransform (the setters don't compensate like the Inspector does), so the result is exact for point
        /// anchors and stretched rects alike; size is unchanged.
        /// </summary>
        public static void Mirror(RectTransform rect)
        {
            Vector2 min = rect.anchorMin;
            Vector2 max = rect.anchorMax;
            rect.anchorMin = new Vector2(1f - max.x, min.y);
            rect.anchorMax = new Vector2(1f - min.x, max.y);
            rect.pivot = new Vector2(1f - rect.pivot.x, rect.pivot.y);
            rect.anchoredPosition = new Vector2(-rect.anchoredPosition.x, rect.anchoredPosition.y);

            // A tilted element tilts the other way in the mirror.
            Quaternion q = rect.localRotation;
            if (q != Quaternion.identity) rect.localRotation = new Quaternion(q.x, -q.y, -q.z, q.w);
        }

        public static void Mirror(HorizontalOrVerticalLayoutGroup group)
        {
            if (group is HorizontalLayoutGroup horizontal) horizontal.reverseArrangement = !horizontal.reverseArrangement;
            MirrorCommon(group);
        }

        public static void Mirror(GridLayoutGroup grid)
        {
            grid.startCorner = Mirror(grid.startCorner);
            MirrorCommon(grid);
        }

        // The setters mark the layout dirty; editing the RectOffset in place would not.
        private static void MirrorCommon(LayoutGroup group)
        {
            RectOffset p = group.padding;
            group.padding = new RectOffset(p.right, p.left, p.top, p.bottom);
            group.childAlignment = Mirror(group.childAlignment);
        }

        /// <summary>Alignment and the left / right margins (space a label leaves for a checkbox or icon beside it).</summary>
        public static void Mirror(TMP_Text label)
        {
            label.horizontalAlignment = Mirror(label.horizontalAlignment);
            Vector4 margin = label.margin;   // x left, y top, z right, w bottom
            if (!Mathf.Approximately(margin.x, margin.z)) label.margin = new Vector4(margin.z, margin.y, margin.x, margin.w);
        }

        public static void Mirror(Text label) => label.alignment = Mirror(label.alignment);

        public static void Mirror(Slider slider)
        {
            if (slider.direction == Slider.Direction.LeftToRight) slider.direction = Slider.Direction.RightToLeft;
            else if (slider.direction == Slider.Direction.RightToLeft) slider.direction = Slider.Direction.LeftToRight;
        }

        /// <summary>True for fills that have a left/right side (horizontal and radial). Vertical fills stay.</summary>
        public static bool HasHorizontalFill(Image image) =>
            image.type == Image.Type.Filled && image.fillMethod != Image.FillMethod.Vertical;

        public static void Mirror(Image image)
        {
            if (!HasHorizontalFill(image)) return;
            image.fillOrigin = MirrorFillOrigin(image.fillMethod, image.fillOrigin);
            if (image.fillMethod != Image.FillMethod.Horizontal) image.fillClockwise = !image.fillClockwise;
        }

        public static TextAnchor Mirror(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAnchor.UpperRight;
                case TextAnchor.UpperRight: return TextAnchor.UpperLeft;
                case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
                case TextAnchor.MiddleRight: return TextAnchor.MiddleLeft;
                case TextAnchor.LowerLeft: return TextAnchor.LowerRight;
                case TextAnchor.LowerRight: return TextAnchor.LowerLeft;
                default: return anchor;
            }
        }

        /// <summary>Left and right swap; centre, justified, flush and geometry stay.</summary>
        public static HorizontalAlignmentOptions Mirror(HorizontalAlignmentOptions alignment)
        {
            switch (alignment)
            {
                case HorizontalAlignmentOptions.Left: return HorizontalAlignmentOptions.Right;
                case HorizontalAlignmentOptions.Right: return HorizontalAlignmentOptions.Left;
                default: return alignment;
            }
        }

        public static GridLayoutGroup.Corner Mirror(GridLayoutGroup.Corner corner)
        {
            switch (corner)
            {
                case GridLayoutGroup.Corner.UpperLeft: return GridLayoutGroup.Corner.UpperRight;
                case GridLayoutGroup.Corner.UpperRight: return GridLayoutGroup.Corner.UpperLeft;
                case GridLayoutGroup.Corner.LowerLeft: return GridLayoutGroup.Corner.LowerRight;
                default: return GridLayoutGroup.Corner.LowerLeft;
            }
        }

        /// <summary>
        /// Origins as Unity numbers them. Horizontal: Left 0, Right 1. Radial90: BottomLeft 0, TopLeft 1,
        /// TopRight 2, BottomRight 3. Radial180 and Radial360: Bottom 0, Left 1, Top 2, Right 3.
        /// </summary>
        public static int MirrorFillOrigin(Image.FillMethod method, int origin)
        {
            switch (method)
            {
                case Image.FillMethod.Horizontal: return origin == 0 ? 1 : origin == 1 ? 0 : origin;
                case Image.FillMethod.Radial90: return 3 - origin;
                case Image.FillMethod.Radial180:
                case Image.FillMethod.Radial360: return origin == 1 ? 3 : origin == 3 ? 1 : origin;
                default: return origin;
            }
        }
    }
}
