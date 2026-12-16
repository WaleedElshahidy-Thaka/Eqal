using System.Collections.Generic;
using TMPro;
using UnityEngine.TextCore;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// The only code that puts text with Arabic onto a TMP label. Text with an Arabic letter is joined and laid out
    /// right to left; anything else is set unchanged. Use it for every label, in both languages (an Arabic player
    /// name must be joined in English too). Never add RTLTMPro's RTLTextMeshPro component as well: text shaped twice
    /// comes out backwards. Main thread only.
    /// </summary>
    public static class ArabicText
    {
        private static readonly Shaper Shaper = new Shaper();

        public static void Set(TMP_Text label, string text)
        {
            if (label == null) return;
            text ??= "";
            bool rtl = Shaper.ContainsArabicLetter(text);
            // The shaped text is stored reversed; TMP's right-to-left mode wraps it into lines in the right order.
            label.isRightToLeftText = rtl;
            // TMP kerning on pre-shaped Arabic pushes letters apart (ر vanished in "المرحلة"). Kept for Latin.
            SetKerning(label, !rtl);
            label.text = rtl ? Shaper.Shape(text) : text;
        }

        /// <summary>The text as a right-to-left TMP label must store it. For code that assigns text itself.</summary>
        public static string Shape(string text) => Shaper.Shape(text);

        /// <summary>True when the text has at least one Arabic letter (Arabic digits alone don't count).</summary>
        public static bool HasArabicLetter(string text) => Shaper.ContainsArabicLetter(text);

        private static void SetKerning(TMP_Text label, bool enabled)
        {
            List<OTL_FeatureTag> current = label.fontFeatures;
            if (current.Contains(OTL_FeatureTag.kern) == enabled) return;
            // Assign a new list: TMP lays the text out again only when the setter runs.
            var features = new List<OTL_FeatureTag>(current);
            if (enabled) features.Add(OTL_FeatureTag.kern);
            else features.Remove(OTL_FeatureTag.kern);
            label.fontFeatures = features;
        }
    }
}
