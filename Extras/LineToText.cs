using TMPro;
using UnityEngine;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras
{
    // A line from a label to its value (a row and its value). The value's end stays where it is; the other
    // end stops `gap` short of the label's text, whose width changes with the language. On the mockup's English
    // layout this gives the lengths it was drawn with.
    public class LineToText : MonoBehaviour
    {
        public TMP_Text text;
        public float gap = 22f;

        bool dirty;

        void OnEnable()
        {
            GameLanguage.Changed += MarkDirty;
            dirty = true;
        }

        void OnDisable() => GameLanguage.Changed -= MarkDirty;

        void MarkDirty() => dirty = true;

        // In LateUpdate, once the label has its text and a mirrored screen has moved both.
        void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            var line = (RectTransform)transform;
            var label = text.rectTransform;
            float width = text.GetPreferredValues(text.text).x;
            float labelMin = label.localPosition.x + label.rect.xMin;
            float labelMax = label.localPosition.x + label.rect.xMax;
            bool alignedRight = text.horizontalAlignment == HorizontalAlignmentOptions.Right;
            float textStart = alignedRight ? labelMax - width : labelMin;
            float textEnd = alignedRight ? labelMax : labelMin + width;

            float lineMin = line.localPosition.x + line.rect.xMin;
            float lineMax = line.localPosition.x + line.rect.xMax;
            bool afterText = lineMin + lineMax > textStart + textEnd;
            float min = afterText ? textEnd + gap : lineMin;
            float max = afterText ? lineMax : textStart - gap;

            line.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0f, max - min));
            line.localPosition += Vector3.right * (min - (line.localPosition.x + line.rect.xMin));
        }
    }
}
